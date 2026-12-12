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
    ///   1. 队友补位：被瞄准那一方的迎击完全交回原版（`VehicleBattleBrain.OnFired` /
    ///      `HumanBattleBrain.OnFired` 的「愛国者」）——原版的逐把掷骰、成功即停、60% 闸门
    ///      一行不改。本类只在原版之外再让队伍其它车各试一次，属于额外的一层，不替代原版。
    ///   2. 拦截成功在弹体位置弹一个 STATE 型伤害飘字「INTERCEPT」，玩家能立刻看见。
    ///   3. 迎击件表里没有制导/瞬中武器：9 把 INTERCEPT 全是激光弹体，无需按特效二次过滤；
    ///      机枪通道（制导弹永远打不中飞行弹体）1.21.66 整段去掉。
    ///   4. 补位车赶不赶得上逐台各算各的（见 CanReachGate）：原版闸门量的是「弹到自己车体
    ///      的距离降到 60%」，所以只有横向偏移小于 0.75×纵向距离、闸门早于弹命中被瞄准方、
    ///      激光来得及飞完，这台车才掷骰；算下来赶不上就整台车不参与，不扣弹也不放空炮。
    ///      闸门时刻与发射本身全部由原版 `VehicleBrain.Intercept` 协程执行，不提前发。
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
        /// 只做队友补位。被瞄准那一方自己的迎击原样交回原版（`VehicleBattleBrain.OnFired` /
        /// `HumanBattleBrain.OnFired` 的「愛国者」），这里不掷骰、不干扰。
        /// victim 为被瞄准的车（步行队员被瞄准时传 null），victimPosition 是它的位置——
        /// 补位车赶不赶得上跟受害者位置有关（弹什么时候会命中它）。
        /// </summary>
        internal static bool HandleHelpers(BattleBrainBase victim, FX_BulletBehaviourBase bullet, Vector3 victimPosition)
        {
            if (bullet == null || !bullet.Interceptable || TeamGuard < 0.5f)
            {
                return false;
            }

            List<VehicleBattleBrain> candidates = Candidates(victim, bullet);
#if DEBUG
            if (Probe >= 0.5f)
            {
                Core.Log.LogInfo("迎击候选 目标=" + (victim != null ? victim.gameObject.name : "null") +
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

        /// <summary>候选车：队伍里除被瞄准那台以外，有人开、没死的车，全部都要试。</summary>
        private static List<VehicleBattleBrain> Candidates(BattleBrainBase selfBrain, FX_BulletBehaviourBase bullet)
        {
            List<VehicleBattleBrain> list = new List<VehicleBattleBrain>();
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

        /// <summary>
        /// 一台补位车对同一发弹：先算自己赶不赶得上（一次，跟武器无关——原版闸门量的是车体到弹），
        /// 赶不上就整台车不参与，一颗子弹都不扣；赶得上再按每件迎击 SE 各自掷骰、各自起原版协程。
        /// 发射时刻、闸门、特效全部交给原版 `VehicleBattleBrain.Intercept`，这里只决定「值不值得掷这一次骰」。
        /// </summary>
        private static bool TryOne(VehicleBattleBrain brain, FX_BulletBehaviourBase bullet,
            Vector3 victimPosition)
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

            List<ItemVehicleWeaponEntity> usable = new List<ItemVehicleWeaponEntity>();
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
                usable.Add(w);
            }
            if (usable.Count == 0)
            {
                return false;
            }

            float slack;
            if (!CanReachGate(brain.transform.position, bullet, victimPosition, out slack))
            {
                // 这一发它赶不上：不掷骰、不扣弹
                return false;
            }
#if DEBUG
            if (Probe >= 0.5f)
            {
                Core.Log.LogInfo("补位参与 " + brain.gameObject.name + " 余量=" +
                                 slack.ToString("F3") + " 件数=" + usable.Count);
            }
#endif

            float chip = ChipOf(ve);
            if (chip <= 0f)
            {
                chip = 1f;
            }

            int fired = 0;
            for (int i = 0; i < usable.Count; i++)
            {
                ItemVehicleWeaponEntity w = usable[i];
                int chance = Mathf.CeilToInt((float)w.Accuracy * chip);
                if (chance < UnityEngine.Random.Range(0, 100))
                {
                    continue;
                }
                try
                {
                    w.UseBullet();
                    // 原版协程：自己量 initialMagnitude（车体到弹），等到弹到自己 60% 距离才发，
                    // 这里不掺和时刻、不掺和几何——一台车与两台车的相对速度差异自然各算各的
                    brain.GetBrain().Intercept(bullet, w);
                    fired++;
                }
                catch (Exception e)
                {
                    Core.Log.LogWarning("补位开火失败: " + e.Message);
                }
            }
            return fired > 0;
        }

        /// <summary>
        /// 这台车赶不赶得上这一发。原版闸门是「弹到自己车体的距离降到初始距离的 60%」才开火，
        /// 所以只要三件事同时成立就赶得上：
        ///   ① 弹道会从自己 0.6×初始距离 以内掠过（横向偏移比闸门值还大就永远降不到，协程会空等）；
        ///   ② 闸门时刻还在弹命中被瞄准方之前；
        ///   ③ 激光从车体飞到闸门点的时间还够。
        /// 三件事都能解析算，不用逐帧扫描。方向取「弹当前→被瞄准方」：导弹前段会拐，但后半段基本直。
        /// 速度取全场最快 155 算，结果更保守——真弹更慢只会更充裕，不会出现「预算说来得及、
        /// 实际闸门等不到」的空炮。
        /// </summary>
        private static bool CanReachGate(Vector3 here, FX_BulletBehaviourBase bullet,
            Vector3 victimPosition, out float slack)
        {
            slack = 0f;
            Vector3 bulletPosition = bullet.transform.position;
            Vector3 toVictim = victimPosition - bulletPosition;
            float d = toVictim.magnitude;
            if (d <= 2f)
            {
                // 弹已经贴到被瞄准方身上，谁补都来不及
                return false;
            }
            Vector3 u = toVictim / d;
            Vector3 rel = bulletPosition - here;
            float d0 = rel.magnitude;
            if (d0 <= 2f)
            {
                slack = 0.5f;
                return true;
            }
            float a = Vector3.Dot(rel, u);
            float gate = 0.6f * d0;
            float lateral2 = d0 * d0 - a * a;

            float tGate;
            if (d0 <= gate)
            {
                // 弹已经在自己的 60% 距离内，原版协程下一帧就发
                tGate = 0f;
            }
            else
            {
                if (lateral2 > gate * gate)
                {
                    // 横向偏移比闸门值还大：距离最小值也降不到 60%，原版协程会一直空等
                    return false;
                }
                // 沿弹道第一次降到自己 60% 处的位置（相对弹当前位置）
                float s = -Mathf.Sqrt(gate * gate - lateral2);
                float t = (s - a) / EnemySpeedMax;
                if (t < 0f)
                {
                    // 闸门点在自己身后：弹正在远离
                    return false;
                }
                tGate = t;
            }

            float tHit = d / EnemySpeedMax;          // 弹命中被瞄准方的时刻
            float margin = Mathf.Max(0.02f, tHit * 0.05f);

            // 闸门之后再按原版激光的「追着弹体伸长」算：从闸门时刻起，激光每 0.005 秒推进
            // LaserSpeed，弹每 0.005 秒沿 u 前进 EnemySpeedMax，看能不能在命中之前碰到。
            for (float t = tGate; t <= tHit; t += 0.005f)
            {
                Vector3 p = rel + u * (EnemySpeedMax * t);
                if (LaserSpeed * (t - tGate) >= p.magnitude)
                {
                    slack = tHit - t;
                    return slack > margin;
                }
            }
            return false;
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
        internal static void Show(FX_BulletBehaviourBase bullet)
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

    /// <summary>标记「这发弹已经弹过迎击飘字」，多台车同时开火也只弹一次。</summary>
    internal class InterceptShown : MonoBehaviour
    {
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
                // 我方被瞄准：队友补位在这里判，被瞄准那台车的迎击交回原版（return true）
                // 原版自己的「逐把掷骰、成功即停 + 60% 闸门」一行不改地跑
                TeamIntercept.HandleHelpers(__instance, bullet, __instance.transform.position);
                return true;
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
                // 步行队员被瞄准：队友车补位在这里判；原版「愛国者」技能照常跑
                TeamIntercept.HandleHelpers(null, bullet, __instance.transform.position);
                return true;
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("步战迎击补丁异常: " + e.Message);
                return true;
            }
        }
    }

    /// <summary>
    /// 迎击光束真正发出的那一刻弹飘字。挂在这里而不是自己那条链路里，
    /// 是因为被瞄准那台车现在走原版协程，也要同步显示。
    /// </summary>
    [HarmonyPatch(typeof(VehicleFxController), "EmitIntercepter")]
    internal static class PatchEmitIntercepter
    {
        private static void Postfix(VehicleFxController __instance, ReferenceHelper target)
        {
            try
            {
                if (__instance == null || target == null || target.Object == null)
                {
                    return;
                }
                VehicleBattleBrain brain = __instance.GetComponent<VehicleBattleBrain>();
                if (brain == null || !TeamIntercept.IsPartyVehicle(brain.GetEntity()))
                {
                    return;
                }
                TeamIntercept.Show(target.Object.GetComponent<FX_BulletBehaviourBase>());
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("迎击飘字补丁异常: " + e.Message);
            }
        }
    }
}