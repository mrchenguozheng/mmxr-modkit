using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using BepInEx;
using HarmonyLib;
using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Core;
using Mm24f.Item;
using Mm24f.Master;
using Mm24f.Effect.Bullet;
using UnityEngine;

namespace MMXR.Combat
{
    /// <summary>
    /// 迎击 SE 的体验改造（数据侧由 MasterOverrides 改表，这里只管机制）：
    ///   1. 全队互保：原版只有「被瞄准的那台车」自己掷骰（VehicleBattleBrain.OnFired），
    ///      队友的车完全不管。这里接管命中判定，队里每台车各自独立尝试：各掷各的骰、
    ///      各发各的激光，都赶得上就都打，不设「谁先成功谁拦、其余不打」。
    ///   2. 拦截成功在弹体位置弹一个 STATE 型伤害飘字「INTERCEPT」，玩家能立刻看见。
    ///   3. 迎击件表里没有制导/瞬中武器：9 把 INTERCEPT 全是激光弹体，无需按特效二次过滤；
    ///      机枪通道（制导弹永远打不中飞行弹体）1.21.66 整段去掉。
    ///   4. 能不能接上逐台各算各的：激光收拢率是 V 减「弹体相对枪口的径向速度」，车在弹体
    ///      前方、侧面、后方差得很远，同一发弹近的车追不上、远的车迎面反而接得上——所以按
    ///      每台车自己的位置推时间线（见 CanCatch）。开火一律等原版那条 60% 闸门，不提前发；
    ///      闸门点算下来接不上的车不掷骰、不发，避免放空炮。
    ///   大破（LARGE_BROKEN）按原版处理：IsShotPossible 为 false，不能迎击。
    ///
    /// 步行队员被瞄准（HumanBattleBrain.OnFired）也走同一套，车不替他挡时保留原版「愛国者」技能判定。
    /// 参数读 BepInEx\config\mmxr-intercept.json，改完存盘即生效，不用重编译、不重载。
    /// </summary>
    internal static class TeamIntercept
    {
        // 调参项（mmxr-intercept.json）
        internal static float TeamGuard = 1f;    // 1 = 队友车补位；0 = 只有被瞄准的车自己拦
        internal static float Popup = 1f;       // 1 = 拦截成功弹飘字

        // 预算判据用的两个速度：原版可迎击招式末速最快 155 m/s；
        // 迎击激光 FX_VW_MachineGun_Beam_Bullet_01~04 的 _velocity 实测 200（out\bullet-speed.csv）。
        private const float EnemySpeedMax = 155f;
        private const float LaserSpeed = 200f;

        private static string _path;
#if DEBUG
        internal static float Probe = 0f;       // 1 = 打印迎击候选诊断（仅 Debug 版）
        private static DateTime _stamp = DateTime.MinValue;
        private static float _next;
#else
        private static bool _loaded;
#endif

        internal static void Tick()
        {
#if DEBUG
            // Debug：每秒最多查一次 mtime，文件改了就整份重读
            if (Time.unscaledTime < _next)
            {
                return;
            }
            _next = Time.unscaledTime + 1f;
#else
            // Release：只读一次，之后不再碰磁盘
            if (_loaded)
            {
                return;
            }
            _loaded = true;
#endif
            try
            {
                if (_path == null)
                {
                    _path = Path.Combine(Paths.ConfigPath, "mmxr-intercept.json");
                }
                if (!File.Exists(_path))
                {
#if DEBUG
                    File.WriteAllText(_path,
                        "{\n  \"TeamGuard\": 1,\n  \"Popup\": 1,\n  \"Probe\": 0\n}\n");
#else
                    File.WriteAllText(_path,
                        "{\n  \"TeamGuard\": 1,\n  \"Popup\": 1\n}\n");
#endif
#if DEBUG
                    _stamp = File.GetLastWriteTimeUtc(_path);
#endif
                    Core.Log.LogInfo("已生成迎击参数模板 " + _path);
                    return;
                }
#if DEBUG
                DateTime st = File.GetLastWriteTimeUtc(_path);
                if (st == _stamp)
                {
                    return;
                }
                _stamp = st;
#endif
                string text = File.ReadAllText(_path);
                TeamGuard = ReadFloat(text, "TeamGuard", TeamGuard);
                Popup = ReadFloat(text, "Popup", Popup);
#if DEBUG
                Probe = ReadFloat(text, "Probe", Probe);
#endif
                Core.Log.LogInfo("迎击参数已更新 TeamGuard=" + TeamGuard +
                                               " Popup=" + Popup);
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("迎击参数读取失败: " + e.Message);
            }
        }

        private static float ReadFloat(string text, string key, float fallback)
        {
            Match m = Regex.Match(text, "\"" + key + "\"\\s*:\\s*(-?[0-9.]+)");
            if (!m.Success)
            {
                return fallback;
            }
            float v;
            if (!float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
            {
                return fallback;
            }
            return v;
        }

        /// <summary>被瞄准的一方是不是玩家队伍：车辆看司机是否在队伍里，人类看 partyIndex。</summary>
        internal static bool IsPartyVehicle(VehicleEntity vehicle)
        {
            if (vehicle == null)
            {
                return false;
            }
            HumanEntity driver = vehicle.GetDriver();
            if (driver == null)
            {
                return false;
            }
            return IsPartyHuman(driver);
        }

        internal static bool IsPartyHuman(HumanEntity human)
        {
            if (human == null)
            {
                return false;
            }
            try
            {
                GameManager gm = Singleton<GameManager>.Instance;
                return gm != null && gm.GetPartyIndex(human.EntityId) >= 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// 接管一发可迎击子弹的判定。self 为被瞄准的车（步行队员被瞄准时传 null），
        /// victimPosition 是被瞄准那一方的位置——队友补位的开火闸门按它算。
        /// 返回值：true 表示这一发已经安排拦截；false 表示全队都没安排（或早被别的通道认领）。
        /// </summary>
        internal static bool Handle(BattleBrainBase selfBrain, FX_BulletBehaviourBase bullet, Vector3 victimPosition)
        {
            if (bullet == null || !bullet.Interceptable)
            {
                return false;
            }
            // 别的通道（原版/其它补丁）已经安排拦截过的弹不再重复掷骰
            if (bullet.GetComponent<InterceptClaimed>() != null)
            {
                return true;
            }

            List<VehicleBattleBrain> candidates = Candidates(selfBrain, bullet);
#if DEBUG
            if (Probe >= 0.5f)
            {
                Core.Log.LogInfo("迎击候选 目标=" + (selfBrain != null ? selfBrain.gameObject.name : "null") +
                                 " 候选=" + candidates.Count + " " + bullet.gameObject.name);
            }
#endif
            int fired = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                VehicleBattleBrain brain = candidates[i];
                if (brain == null)
                {
                    continue;
                }
                if (TryOne(brain, bullet, victimPosition))
                {
                    fired++;
                }
            }
            return fired > 0;
        }

        /// <summary>候选车：被瞄准的车自己最先，然后队伍里其它有人开、没死的车，全部都要试。</summary>
        private static List<VehicleBattleBrain> Candidates(BattleBrainBase selfBrain, FX_BulletBehaviourBase bullet)
        {
            List<VehicleBattleBrain> list = new List<VehicleBattleBrain>();
            bool selfIsVehicle = selfBrain is VehicleBattleBrain;
            if (selfIsVehicle)
            {
                VehicleBattleBrain self = (VehicleBattleBrain)selfBrain;
                if (!self.IsDead && self.GetEntity() != null)
                {
                    list.Add(self);
                }
            }
            if (TeamGuard < 0.5f)
            {
                return list;
            }
            GameManager gm = Singleton<GameManager>.Instance;
            if (gm == null)
            {
                return list;
            }
            List<VehicleBattleBrain> helpers = new List<VehicleBattleBrain>();
            try
            {
                foreach (HumanEntity member in gm.GetAllPartyMembers(includeDog: true))
                {
                    if (member == null || member.Hp <= 0)
                    {
                        continue;
                    }
                    VehicleEntity ve = member.GetVehicle();
                    if (ve == null || ve.GetDriver() == null)
                    {
                        continue;
                    }
                    VehicleBrain vb = gm.FindVehicleGameObject(ve);
                    if (vb == null)
                    {
                        continue;
                    }
                    VehicleBattleBrain brain = vb.GetComponent<VehicleBattleBrain>();
                    if (brain == null || brain.IsDead)
                    {
                        continue;
                    }
                    if (selfBrain != null && brain.gameObject == selfBrain.gameObject)
                    {
                        continue;
                    }
                    if (helpers.Contains(brain))
                    {
                        continue;
                    }
                    helpers.Add(brain);
                }
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("队伍车收集失败: " + e.Message);
            }
            list.AddRange(helpers);
            return list;
        }

        /// <summary>一台车对同一发弹的每件迎击 SE 各自掷骰、各自开火：一件打出去了，其余照样投掷。</summary>
        private static bool TryOne(VehicleBattleBrain brain, FX_BulletBehaviourBase bullet,
            Vector3 victimPosition)
        {
            VehicleEntity ve = brain.GetEntity();
            if (ve == null)
            {
                return false;
            }
            // 原版闸门是「弹飞到剩余 60% 距离时才开火」，补位车一律照这个闸门走，不许提前发。
            // 能不能接上按闸门那一刻的位置算，起点用这件 SE 自己的枪口（见 MuzzleOf）。
            Vector3 here = bullet.transform.position;
            Vector3 toVictim = victimPosition - here;
            float dv = toVictim.magnitude;
            List<ItemVehicleWeaponEntity> weapons;
            try
            {
                weapons = ve.GetAllWeapons(includeBroken: true);
            }
            catch (Exception)
            {
                return false;
            }
            if (weapons == null)
            {
                return false;
            }

            float chip = ChipOf(ve);
            if (chip <= 0f)
            {
                chip = 1f;
            }

            int fired = 0;
            for (int i = 0; i < weapons.Count; i++)
            {
                ItemVehicleWeaponEntity w = weapons[i];
                if (w == null || w.MasterData == null)
                {
                    continue;
                }
                if (w.MasterData.RangeShapeType != RangeShapeType.INTERCEPT)
                {
                    continue;
                }
                // 口径已核：全表 9 把 INTERCEPT 型武器都是 SE，BULLET 帧全是
                // FX_VW_MachineGun_Beam_Bullet_*，没有制导/瞬中的迎击件（见 docs\intercept.md），
                // 所以不需要再按特效做二次过滤。
                // 大破（LARGE_BROKEN）时 IsShotPossible 为 false，按原版：不能迎击
                if (!w.IsShotPossible())
                {
                    continue;
                }

                VehicleWeaponBehavior behavior = FindWeaponBehavior(brain, w);
                VehicleFxController fx = brain.GetComponent<VehicleFxController>();
                MmBattleEffect.Param param = null;
                try
                {
                    param = Singleton<MasterManager>.Instance.BattleEffects.Find(w.MasterData.AttackEffectId);
                }
                catch (Exception)
                {
                }
                if (behavior == null || fx == null || param == null)
                {
                    // 入口不全就当场交回原版（原版在发射时量初始距离，还能按它自己的闸门开火），
                    // 不能拖到闸门点再退——那时原版量到的初始距离已经缩水，等于永远不开火。
                    Core.Log.LogWarning("迎击缺少枪口/特效入口，退回原版");
                    FallbackVanilla(brain, w, bullet);
                    fired++;
                    continue;
                }

                if (dv > 2f)
                {
                    Vector3 dir = toVictim / dv;
                    float slack;
                    if (!CanCatchFrom(MuzzleOf(brain, behavior, param), here + dir * (dv * 0.4f), dir,
                            dv * 0.6f / EnemySpeedMax, out slack))
                    {
                        // 这个枪口接不上，换同一台车的下一件迎击件再试
                        continue;
                    }
                }

                int chance = Mathf.CeilToInt((float)w.Accuracy * chip);
                int roll = UnityEngine.Random.Range(0, 100);
                if (chance < roll)
                {
                    continue;
                }

                w.UseBullet();
                if (bullet.GetComponent<InterceptClaimed>() == null)
                {
                    bullet.gameObject.AddComponent<InterceptClaimed>();
                }
                StartHelperShot(brain, w, bullet, victimPosition, dv * 0.6f, behavior, fx, param);
                fired++;
            }
            return fired > 0;
        }

        /// <summary>
        /// 这台车来不来得及接上：把弹体当成以 EnemySpeedMax 沿「弹体→被瞄准方」直线飞，
        /// 激光每帧按 LaserSpeed 伸长，接上的条件是 V·t ≥ |弹体(t) − 枪口|。解出最早 t，
        /// 要求比命中时刻早一截（slack）。逐台各算各的——车在弹体前方、侧面、后方，径向
        /// 收拢速度差一个数量级，没有任何距离不等式能代替这个时间线。
        /// v 取最快弹速；余量取「剩余时间的 10%，但不少于 0.02 秒」——近距离交火时剩余时间本来就短，
/// 写死 0.1 秒会把整场都判成接不上。
        /// </summary>
        private static bool CanCatch(Vector3 muzzle, Vector3 bulletPosition, Vector3 victimPosition,
            out float slack)
        {
            slack = 0f;
            Vector3 toVictim = victimPosition - bulletPosition;
            float dv = toVictim.magnitude;
            if (dv <= 2f)
            {
                // 已经贴脸，原版也会赌一把，这里不拦
                slack = 0.5f;
                return true;
            }
            return CanCatchFrom(muzzle, bulletPosition, toVictim / dv, dv / EnemySpeedMax, out slack);
        }

        /// <summary>从给定起点和剩余时间推：激光能不能抢在命中前接上。</summary>
        private static bool CanCatchFrom(Vector3 muzzle, Vector3 bulletPosition, Vector3 dir,
            float tRemain, out float slack)
        {
            slack = 0f;
            Vector3 a = bulletPosition - muzzle;
            Vector3 w = dir * EnemySpeedMax;
            float need = Mathf.Max(0.02f, tRemain * 0.1f);
            for (float t = 0.02f; t <= tRemain; t += 0.02f)
            {
                if (LaserSpeed * t >= (a + w * t).magnitude)
                {
                    slack = tRemain - t;
                    return slack > need;
                }
            }
            return false;
        }

        private static void StartHelperShot(VehicleBattleBrain brain, ItemVehicleWeaponEntity weapon,
            FX_BulletBehaviourBase bullet, Vector3 victimPosition, float gateDistance,
            VehicleWeaponBehavior behavior, VehicleFxController fx, MmBattleEffect.Param param)
        {
            try
            {
                brain.StartCoroutine(CoHelperShot(brain, weapon, bullet, victimPosition, gateDistance,
                    behavior, fx, param));
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("迎击协程启动失败，退回原版: " + e.Message);
                FallbackVanilla(brain, weapon, bullet);
            }
        }

        /// <summary>
        /// 弹体真正从这里冒出来：原版 ShowEffect 是按 BULLET 帧的 Origin/Locator/Position 定的，
        /// 这里照同一条路径算——Origin 决定挂在哪个物体（OWNER 用大脑所在物体、WEAPON 用枪口
        /// 物体），Locator 用 LocatorFinder 找节点，最后叠 record.Position 偏移。
        /// </summary>
        private static Vector3 MuzzleOf(VehicleBattleBrain brain, VehicleWeaponBehavior behavior,
            MmBattleEffect.Param param)
        {
            Transform node = behavior.transform;
            Vector3 offset = Vector3.zero;
            try
            {
                foreach (MmBattleEffect.EffectRecord rec in param.EffectRecords)
                {
                    if (rec == null || rec.FrameType != MmBattleEffect.FrameType.BULLET)
                    {
                        continue;
                    }
                    GameObject owner = behavior.gameObject;
                    if (rec.Origin == MmBattleEffect.Origin.OWNER)
                    {
                        owner = brain.gameObject;
                    }
                    offset = rec.Position;
                    if (!string.IsNullOrEmpty(rec.Locator))
                    {
                        Transform found = LocatorFinder.Find(owner, rec.Locator, false, 0);
                        if (found != null)
                        {
                            node = found;
                        }
                    }
                    break;
                }
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("枪口定位失败，退回枪口物体位置: " + e.Message);
            }
            return node.TransformPoint(offset);
        }

        /// <summary>
        /// 发射：先按原版顺序把特效准备好（PrepareFxInfo → LoadEffect），再等原版那条闸门——
        /// 弹飞到被瞄准方剩余 60% 距离时才开火，不提前发。到点后按实际位置复核一次，
        /// 接不上就不发（宁可不出手，也不放一发注定打空的激光）。飘字挂在真正发射这一刻。
        /// </summary>
        private static IEnumerator CoHelperShot(VehicleBattleBrain brain, ItemVehicleWeaponEntity weapon,
            FX_BulletBehaviourBase bullet, Vector3 victimPosition, float gateDistance,
            VehicleWeaponBehavior behavior, VehicleFxController fx, MmBattleEffect.Param param)
        {
            if (bullet == null || weapon == null || !weapon.IsShotPossible())
            {
                yield break;
            }

            ReferenceHelper target;
            string key;
            IEnumerator loading;
            try
            {
                target = ReferenceHelper.Get(bullet.gameObject, false, false);
                key = fx.PrepareFxInfo(param, new AttackRangeParam(new InterceptRangeParam()),
                    behavior.gameObject, null, new ReferenceHelper[1] { target }, false, false, false);
                loading = fx.LoadEffect(param.FxId);
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("迎击准备失败: " + e.Message);
                yield break;
            }
            if (key == null || loading == null)
            {
                yield break;
            }
            yield return loading;
            if (bullet == null || !weapon.IsShotPossible())
            {
                yield break;
            }

            if (gateDistance > 0f)
            {
                while (bullet != null && weapon.IsShotPossible() &&
                       (bullet.transform.position - victimPosition).magnitude > gateDistance)
                {
                    yield return null;
                }
                if (bullet == null || !weapon.IsShotPossible())
                {
                    yield break;
                }
            }

            float slack;
            Vector3 here = bullet.transform.position;
            if ((victimPosition - here).magnitude > 2f &&
                !CanCatch(MuzzleOf(brain, behavior, param), here, victimPosition, out slack))
            {
                yield break;
            }

            try
            {
                fx.EmitIntercepter(key, target);
                Show(bullet);
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("迎击发射失败: " + e.Message);
            }
        }

        private static void FallbackVanilla(VehicleBattleBrain brain, ItemVehicleWeaponEntity weapon,
            FX_BulletBehaviourBase bullet)
        {
            try
            {
                brain.GetBrain().Intercept(bullet, weapon);
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("迎击退回原版也失败: " + e.Message);
            }
        }

        private static VehicleWeaponBehavior FindWeaponBehavior(VehicleBattleBrain brain, ItemVehicleWeaponEntity weapon)
        {
            try
            {
                VehicleWeaponBehavior[] all = brain.GetComponentsInChildren<VehicleWeaponBehavior>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    VehicleWeaponBehavior b = all[i];
                    if (b != null && b.GetEntity() == weapon)
                    {
                        return b;
                    }
                }
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("枪口查找失败: " + e.Message);
            }
            // 兜底：挂载对象不一定挂在车物体下，全场景按武器实体再找一次
            try
            {
                VehicleWeaponBehavior[] scene = UnityEngine.Object.FindObjectsOfType<VehicleWeaponBehavior>();
                for (int i = 0; i < scene.Length; i++)
                {
                    VehicleWeaponBehavior b = scene[i];
                    if (b != null && b.GetEntity() == weapon)
                    {
                        return b;
                    }
                }
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("枪口全场景查找失败: " + e.Message);
            }
            return null;
        }

        /// <summary>车上迎击芯片的倍率合计（ProcessType.GEIGEKI 的 Params[0] 相加），没有芯片返回 0。</summary>
        private static float ChipOf(VehicleEntity ve)
        {
            float chip = 0f;
            try
            {
                foreach (ItemVehicleTraitChipEntity c in ve.GetAllTraitChip())
                {
                    if (c != null && c.MasterData != null && c.MasterData.ProcessType == ProcessType.GEIGEKI)
                    {
                        chip += c.MasterData.Params[0];
                    }
                }
            }
            catch (Exception)
            {
                return 0f;
            }
            return chip;
        }

        /// <summary>弹体位置弹一个 STATE 飘字，沿用原版伤害飘字预制体，不另造 UI。同一发弹只弹一次。</summary>
        private static void Show(FX_BulletBehaviourBase bullet)
        {
            if (Popup < 0.5f || bullet == null)
            {
                return;
            }
            if (bullet.GetComponent<InterceptShown>() != null)
            {
                return;
            }
            try
            {
                if (GameObject.Find("Canvas - ScreenOverlay/DamagePopupCanvas") == null)
                {
                    return;
                }
                bullet.gameObject.AddComponent<InterceptShown>();
                DamagePopup.Create(DamagePopup.TextType.STATE, bullet.transform.position + Vector3.up * 2f,
                    "INTERCEPT", new Color(0.62f, 0.95f, 1f), new Color(0.12f, 0.5f, 0.85f));
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("迎击飘字失败: " + e.Message);
            }
        }
    }

    /// <summary>标记「这发弹已经安排拦截」，避免同一发弹被别的通道再判一次。</summary>
    internal class InterceptClaimed : MonoBehaviour
    {
    }

    /// <summary>标记「这发弹已经弹过迎击飘字」，多台车同时开火也只弹一次。</summary>
    internal class InterceptShown : MonoBehaviour
    {
    }

    /// <summary>
    /// 原版发射迎击激光时用的射程参数（ElementaryRangeParam 是 internal，这里按同一组值自建一份）。
    /// </summary>
    internal sealed class InterceptRangeParam : IAttackRangeParam
    {
        public RangeShapeType RangeShapeType => RangeShapeType.WHOLE_AREA;

        public float RangeSize => 0f;

        public RangePickType RangePickType => RangePickType.ALL;

        public int AimCount => 0;

        public bool AimEach => true;

        public float AimInterval => 0f;

        public int FireCount => 1;

        public float FireInterval => 0f;

        public float RangeDistance => 0f;
    }

    [HarmonyPatch(typeof(VehicleBattleBrain), "OnFired")]
    internal static class PatchVehicleOnFired
    {
        private static bool Prefix(VehicleBattleBrain __instance, FX_BulletBehaviourBase bullet)
        {
            try
            {
                TeamIntercept.Tick();
                if (bullet == null || !bullet.Interceptable)
                {
                    return true;
                }
                if (__instance == null || __instance.IsDead)
                {
                    return true;
                }
                if (!TeamIntercept.IsPartyVehicle(__instance.GetEntity()))
                {
                    return true;
                }
                // 我方被瞄准：全队互保判定，成败都在这里定，原版那套不再跑（避免同一发弹掷两次骰）
                TeamIntercept.Handle(__instance, bullet, __instance.transform.position);
                return false;
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("迎击补丁异常: " + e.Message);
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(HumanBattleBrain), "OnFired")]
    internal static class PatchHumanOnFired
    {
        private static bool Prefix(HumanBattleBrain __instance, FX_BulletBehaviourBase bullet)
        {
            try
            {
                TeamIntercept.Tick();
                if (bullet == null || !bullet.Interceptable)
                {
                    return true;
                }
                if (__instance == null || !TeamIntercept.IsPartyHuman(__instance.GetEntity()))
                {
                    return true;
                }
                if (TeamIntercept.Handle(null, bullet, __instance.transform.position))
                {
                    // 车拦下了：这一发已处理，跳过原版「愛国者」技能判定
                    return false;
                }
                return true;
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("步战迎击补丁异常: " + e.Message);
                return true;
            }
        }
    }
}