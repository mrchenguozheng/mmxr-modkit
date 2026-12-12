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
    ///      队友的车完全不管。这里接管命中判定，按「被瞄准的车 → 队伍其余战车（由近到远）」
    ///      的顺序逐台掷骰，谁先成功谁拦，同一发弹只拦一次。
    ///   2. 拦截成功在弹体位置弹一个 STATE 型伤害飘字「INTERCEPT」，玩家能立刻看见。
    ///   3. 只认激光类迎击 SE：主炮/机枪是制导弹，命中要求敌弹身上有 HitCollider，永远打不中；
    ///      机枪通道原本靠这个假命中弹飘字，1.21.66 整段去掉。
    ///   4. 队友补位的开火闸门按「被瞄准的那台车」算，并且先过一条距离/时间预算，
    ///      避免补位车掷骰成功却赶不上（原版协程按发射者自己到弹的距离算，补位车会晚到甚至不发）。
    ///   大破（LARGE_BROKEN）按原版处理：IsShotPossible 为 false，不能迎击。
    ///
    /// 步行队员被瞄准（HumanBattleBrain.OnFired）也走同一套，车不替他挡时保留原版「愛国者」技能判定。
    /// 参数读 BepInEx\config\mmxr-intercept.json，改完存盘即生效，不用重编译、不重载。
    /// </summary>
    internal static class TeamIntercept
    {
        // 调参项（mmxr-intercept.json）
        internal static float TeamGuard = 1f;    // 1 = 队友车补位；0 = 只有被瞄准的车自己拦
        internal static float MaxHelpers = 2f;  // 最多几台队友车参与本次判定（不含自己）
        internal static float Popup = 1f;       // 1 = 拦截成功弹飘字

        // 预算判据用的两个速度：原版可迎击招式末速最快 155 m/s，激光弹体生长速度默认 100。
        // 都按「最不利」取值，宁可不补位，也不要掷骰成功却赶不上。
        private const float EnemySpeedMax = 155f;
        private const float LaserSpeed = 100f;

        private static readonly Dictionary<string, bool> _laserCache = new Dictionary<string, bool>();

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
                        "{\n  \"TeamGuard\": 1,\n  \"MaxHelpers\": 2,\n  \"Popup\": 1,\n  \"Probe\": 0\n}\n");
#else
                    File.WriteAllText(_path,
                        "{\n  \"TeamGuard\": 1,\n  \"MaxHelpers\": 2,\n  \"Popup\": 1\n}\n");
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
                MaxHelpers = ReadFloat(text, "MaxHelpers", MaxHelpers);
                Popup = ReadFloat(text, "Popup", Popup);
#if DEBUG
                Probe = ReadFloat(text, "Probe", Probe);
#endif
                Core.Log.LogInfo("迎击参数已更新 TeamGuard=" + TeamGuard +
                                               " MaxHelpers=" + MaxHelpers +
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
            for (int i = 0; i < candidates.Count; i++)
            {
                VehicleBattleBrain brain = candidates[i];
                if (brain == null)
                {
                    continue;
                }
                bool isSelf = selfBrain != null && brain.gameObject == selfBrain.gameObject;
                if (TryOne(brain, bullet, victimPosition, isSelf))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>候选车：自己被最先，然后队伍里其它有人开的车（按到弹体的距离）。</summary>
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
            int limit = Mathf.Max(0, Mathf.RoundToInt(MaxHelpers));
            if (limit <= 0)
            {
                return list;
            }

            List<VehicleBattleBrain> helpers = new List<VehicleBattleBrain>();
            List<Vector3> points = new List<Vector3>();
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
                    points.Add(brain.transform.position);
                }
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("队伍车收集失败: " + e.Message);
            }

            if (helpers.Count == 0)
            {
                return list;
            }
            Vector3 p = bullet != null ? bullet.transform.position : Vector3.zero;
            List<int> order = new List<int>();
            for (int i = 0; i < helpers.Count; i++)
            {
                int at = order.Count;
                float d = (points[i] - p).sqrMagnitude;
                for (int j = 0; j < order.Count; j++)
                {
                    if ((points[order[j]] - p).sqrMagnitude > d)
                    {
                        at = j;
                        break;
                    }
                }
                order.Insert(at, i);
            }
            int max = (selfIsVehicle ? limit + 1 : limit);
            for (int i = 0; i < order.Count && list.Count < max; i++)
            {
                list.Add(helpers[order[i]]);
            }
            return list;
        }

        /// <summary>一台车对同一发弹的所有迎击 SE 依次掷骰（和原版「逐件判定、成功即停」一致）。</summary>
        private static bool TryOne(VehicleBattleBrain brain, FX_BulletBehaviourBase bullet,
            Vector3 victimPosition, bool isSelf)
        {
            VehicleEntity ve = brain.GetEntity();
            if (ve == null)
            {
                return false;
            }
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
                // 只有激光弹体（FX_LaserBulletBehaviour）命中时会调敌弹的 Intercepted()，
                // 制导/瞬中弹体永远拦不住，别让它们参与掷骰，也就不会白弹飘字。
                if (!IsLaserWeapon(w))
                {
                    continue;
                }
                // 大破（LARGE_BROKEN）时 IsShotPossible 为 false，按原版：不能迎击
                if (!w.IsShotPossible())
                {
                    continue;
                }
                if (!isSelf && !CanReach(brain.transform.position, bullet.transform.position, victimPosition))
                {
                    continue;
                }

                int chance = Mathf.CeilToInt((float)w.Accuracy * chip);
                int roll = UnityEngine.Random.Range(0, 100);
                if (chance < roll)
                {
                    continue;
                }

                w.UseBullet();
                bullet.gameObject.AddComponent<InterceptClaimed>();
                if (isSelf)
                {
                    // 自己被瞄准：闸门天然就是「自己到弹」的距离，走原版协程最稳
                    brain.GetBrain().Intercept(bullet, w);
                }
                else
                {
                    StartHelperShot(brain, w, bullet, victimPosition);
                }
                Show(bullet.transform.position);
                return true;
            }
            return false;
        }

        /// <summary>车上的武器里有没有激光弹体：看攻击特效 BULLET 帧的资源名。</summary>
        private static bool IsLaserWeapon(ItemVehicleWeaponEntity w)
        {
            string id = w.MasterData.AttackEffectId;
            bool cached;
            if (_laserCache.TryGetValue(id, out cached))
            {
                return cached;
            }
            bool ok = false;
            string bulletAsset = "-";
            try
            {
                MmBattleEffect.Param param = Singleton<MasterManager>.Instance.BattleEffects.Find(id);
                if (param != null && param.EffectRecords != null)
                {
                    for (int i = 0; i < param.EffectRecords.Count; i++)
                    {
                        MmBattleEffect.EffectRecord r = param.EffectRecords[i];
                        if (r.FrameType != MmBattleEffect.FrameType.BULLET)
                        {
                            continue;
                        }
                        if (!string.IsNullOrEmpty(r.AssetName))
                        {
                            bulletAsset = r.AssetName;
                        }
                        if (r.AssetName != null &&
                            r.AssetName.IndexOf("Beam", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            ok = true;
                            break;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("迎击特效识别失败 " + id + ": " + e.Message);
            }
            _laserCache[id] = ok;
            // 每种特效只打一行，方便实机确认哪几把 SE 被认成激光
            Core.Log.LogInfo("迎击武器识别 " + id + " BULLET=" + bulletAsset + " 激光=" + (ok ? "是" : "否"));
            return ok;
        }

        /// <summary>
        /// 补位车的距离/时间预算：弹飞到被瞄准方 60% 的时刻，激光还来不来得及在命中前接上。
        /// 判据 Dh / (V + v) &lt; 0.6 * Dv / v，等价于 Dh &lt; Dv * (1 + V/v)；v 取最快弹速，宁严勿松。
        /// </summary>
        private static bool CanReach(Vector3 helperPosition, Vector3 bulletPosition, Vector3 victimPosition)
        {
            Vector3 toVictim = victimPosition - bulletPosition;
            float dv = toVictim.magnitude;
            if (dv <= 2f)
            {
                return true;
            }
            Vector3 atGate = bulletPosition + toVictim / dv * (dv * 0.4f);
            float dh = (atGate - helperPosition).magnitude;
            float tLeft = 0.6f * dv / EnemySpeedMax;
            float tLaser = dh / (LaserSpeed + EnemySpeedMax);
            return tLaser < tLeft;
        }

        private static void StartHelperShot(VehicleBattleBrain brain, ItemVehicleWeaponEntity weapon,
            FX_BulletBehaviourBase bullet, Vector3 victimPosition)
        {
            try
            {
                brain.StartCoroutine(CoHelperShot(brain, weapon, bullet, victimPosition));
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("队友迎击协程启动失败，退回原版: " + e.Message);
                FallbackVanilla(brain, weapon, bullet);
            }
        }

        /// <summary>
        /// 队友补位的发射：闸门用被瞄准方的位置（60%），到点后按原版同一条链路发射：
        /// PrepareFxInfo → LoadEffect → EmitIntercepter（内部 noMiss，不会二次掷骰）。
        /// </summary>
        private static IEnumerator CoHelperShot(VehicleBattleBrain brain, ItemVehicleWeaponEntity weapon,
            FX_BulletBehaviourBase bullet, Vector3 victimPosition)
        {
            if (bullet == null || weapon == null || !weapon.IsShotPossible())
            {
                yield break;
            }
            float gate = (bullet.transform.position - victimPosition).magnitude * 0.6f;
            while (bullet != null && weapon.IsShotPossible() &&
                   (bullet.transform.position - victimPosition).magnitude > gate)
            {
                yield return null;
            }
            if (bullet == null || !weapon.IsShotPossible())
            {
                yield break;
            }

            VehicleWeaponBehavior behavior = FindWeaponBehavior(brain, weapon);
            VehicleFxController fx = brain.GetComponent<VehicleFxController>();
            MmBattleEffect.Param param = null;
            try
            {
                param = Singleton<MasterManager>.Instance.BattleEffects.Find(weapon.MasterData.AttackEffectId);
            }
            catch (Exception)
            {
            }
            if (behavior == null || fx == null || param == null)
            {
                Core.Log.LogWarning("队友迎击缺少枪口/特效入口，退回原版");
                FallbackVanilla(brain, weapon, bullet);
                yield break;
            }

            ReferenceHelper target = null;
            string key = null;
            IEnumerator loading = null;
            try
            {
                target = ReferenceHelper.Get(bullet.gameObject, false, false);
                key = fx.PrepareFxInfo(param, new AttackRangeParam(new InterceptRangeParam()),
                    behavior.gameObject, null, new ReferenceHelper[1] { target }, false, false, false);
                loading = fx.LoadEffect(param.FxId);
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("队友迎击准备失败，退回原版: " + e.Message);
                FallbackVanilla(brain, weapon, bullet);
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
            try
            {
                fx.EmitIntercepter(key, target);
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("队友迎击发射失败: " + e.Message);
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
                Core.Log.LogWarning("队友迎击退回原版也失败: " + e.Message);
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

        /// <summary>弹体位置弹一个 STATE 飘字，沿用原版伤害飘字预制体，不另造 UI。</summary>
        private static void Show(Vector3 position)
        {
            if (Popup < 0.5f)
            {
                return;
            }
            try
            {
                if (GameObject.Find("Canvas - ScreenOverlay/DamagePopupCanvas") == null)
                {
                    return;
                }
                DamagePopup.Create(DamagePopup.TextType.STATE, position + Vector3.up * 2f, "INTERCEPT",
                    new Color(0.62f, 0.95f, 1f), new Color(0.12f, 0.5f, 0.85f));
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("迎击飘字失败: " + e.Message);
            }
        }
    }

    /// <summary>标记「这发弹已经安排拦截」，避免同一发弹被多台车各拦一次。</summary>
    internal class InterceptClaimed : MonoBehaviour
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