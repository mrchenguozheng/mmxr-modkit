using System;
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
    ///   2. 大破时仍可迎击，但命中率乘 BrokenFactor（默认 0.5）；原版是直接判 false。
    ///   3. 拦截成功在弹体位置弹一个 STATE 型伤害飘字「INTERCEPT」，玩家能立刻看见是谁拦的。
    ///
    /// 步行队员被瞄准（HumanBattleBrain.OnFired）也走同一套，车不替他挡时保留原版「愛国者」技能判定。
    /// 参数热读 BepInEx\config\mmxr-intercept.json，改完存盘即生效，不用重编译、不重载。
    /// </summary>
    internal static class TeamIntercept
    {
        // 调参项（mmxr-intercept.json）
        internal static float TeamGuard = 1f;    // 1 = 队友车补位；0 = 只有被瞄准的车自己拦
        internal static float MaxHelpers = 2f;  // 最多几台队友车参与本次判定（不含自己）
        internal static float BrokenFactor = 0.5f; // 大破（LARGE_BROKEN）时命中率系数
        internal static float Popup = 1f;       // 1 = 拦截成功弹飘字
        internal static float EnemyBulletIntercept = 1f;     // 1 = 敌人的实体弹一律标成可迎击
        internal static float EnemyBulletInterceptBeam = 0f; // 1 = 敌人的光束弹也算可迎击
        internal static float Probe = 0f;                    // 1 = 把每发敌弹的弹型写进 mmxr-bullet-probe.log

        private static string _path;
#if DEBUG
        private static DateTime _stamp = DateTime.MinValue;
        private static float _next;
#else
        private static bool _loaded;
#endif
        private static int _logLeft = 200;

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
                        "{\n  \"TeamGuard\": 1,\n  \"MaxHelpers\": 2,\n  \"BrokenFactor\": 0.5,\n  \"Popup\": 1,\n  \"EnemyBulletIntercept\": 1,\n  \"EnemyBulletInterceptBeam\": 0,\n  \"Probe\": 0\n}\n");
#else
                    // 发布版不生成弹型探针项，Probe 恒为 0
                    File.WriteAllText(_path,
                        "{\n  \"TeamGuard\": 1,\n  \"MaxHelpers\": 2,\n  \"BrokenFactor\": 0.5,\n  \"Popup\": 1,\n  \"EnemyBulletIntercept\": 1,\n  \"EnemyBulletInterceptBeam\": 0\n}\n");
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
                BrokenFactor = ReadFloat(text, "BrokenFactor", BrokenFactor);
                Popup = ReadFloat(text, "Popup", Popup);
                EnemyBulletIntercept = ReadFloat(text, "EnemyBulletIntercept", EnemyBulletIntercept);
                EnemyBulletInterceptBeam = ReadFloat(text, "EnemyBulletInterceptBeam", EnemyBulletInterceptBeam);
#if DEBUG
                Probe = ReadFloat(text, "Probe", Probe);
#endif
                Core.Log.LogInfo("迎击参数已更新 TeamGuard=" + TeamGuard +
                                               " MaxHelpers=" + MaxHelpers + " BrokenFactor=" + BrokenFactor +
                                               " 敌方实弹可迎击=" + EnemyBulletIntercept);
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

        /// <summary>敌弹 GameObject 名形如 «EZ507_00_CANNON:FX_EZ507_00_Cannon_Bullet_00(Clone)»，冒号前就是 effect_id。</summary>
        internal static string EffectIdOf(FX_BulletBehaviourBase bullet)
        {
            if (bullet == null || bullet.gameObject == null)
            {
                return null;
            }
            string n = bullet.gameObject.name;
            if (string.IsNullOrEmpty(n))
            {
                return null;
            }
            int cut = n.IndexOf(':');
            return cut > 0 ? n.Substring(0, cut) : n;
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
        /// 接管一发可迎击子弹的判定。self 为被瞄准的车（步行队员被瞄准时传 null）。
        /// 返回值：true 表示真的拦下来了；false 表示全队都没拦下（或这一发早被别的通道认领）。
        /// </summary>
        internal static bool Handle(BattleBrainBase selfBrain, FX_BulletBehaviourBase bullet)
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
            if (Probe >= 0.5f)
            {
                Core.Log.LogInfo("迎击候选 目标=" + (selfBrain != null ? selfBrain.gameObject.name : "null") +
                                 " 候选=" + candidates.Count + " " + bullet.gameObject.name);
            }
            for (int i = 0; i < candidates.Count; i++)
            {
                VehicleBattleBrain brain = candidates[i];
                if (brain == null)
                {
                    continue;
                }
                if (TryOne(brain, bullet))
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
            if (selfBrain is VehicleBattleBrain)
            {
                VehicleBattleBrain self = (VehicleBattleBrain)selfBrain;
                if (!self.IsDead && self.GetEntity() != null)
                {
                    list.Add(self);
                }
            }
            // 大弾：只许被瞄准的那台车自己拦，队友车不补位
            if (BulletClassTable.Of(EffectIdOf(bullet)) == BulletKind.SelfOnly)
            {
                return list;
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
            for (int i = 0; i < order.Count && list.Count < limit + 1; i++)
            {
                list.Add(helpers[order[i]]);
            }
            return list;
        }

        /// <summary>一台车对同一发弹的所有迎击 SE 依次掷骰（和原版「逐件判定、成功即停」一致）。</summary>
        private static bool TryOne(VehicleBattleBrain brain, FX_BulletBehaviourBase bullet)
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
                chip = 0f;
            }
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
                BrokenVehiclePartUtils.DamagedCondition cond = w.RequestDamagedCondition();
                bool broken = cond == BrokenVehiclePartUtils.DamagedCondition.LARGE_BROKEN;
                if (broken)
                {
                    if (!(w.IsBulletInfinity || w.BulletCount > 0))
                    {
                        continue;
                    }
                }
                else if (!w.IsShotPossible())
                {
                    continue;
                }

                float acc = (float)w.Accuracy;
                if (broken)
                {
                    acc *= BrokenFactor;
                }
                int chance = Mathf.CeilToInt(acc * chip);
                int roll = UnityEngine.Random.Range(0, 100);
                if (chance < roll)
                {
                    continue;
                }

                w.UseBullet();
                if (broken)
                {
                    // 原版拦截协程开头就查 IsShotPossible，大破会被它直接 yield break。
                    // 这里给这件武器开一个短时放行窗口，协程才会走到 EmitIntercepter。
                    BrokenInterceptAllow.Allow(w);
                }
                brain.GetBrain().Intercept(bullet, w);
                bullet.gameObject.AddComponent<InterceptClaimed>();
                Show(bullet.transform.position);
                if (_logLeft > 0)
                {
                    _logLeft--;
                    Core.Log.LogInfo("迎击 " + ve.EntityId + " 命中率=" + chance +
                                                   (broken ? "（大破减半）" : "") + " 掷出=" + roll);
                }
                return true;
            }
            return false;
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
                if (_logLeft > 0)
                {
                    Core.Log.LogWarning("迎击飘字失败: " + e.Message);
                }
            }
        }
    }

    /// <summary>标记「这发弹已经安排拦截」，避免同一发弹被多台车各拦一次。</summary>
    internal class InterceptClaimed : MonoBehaviour
    {
    }

    /// <summary>
    /// 大破后仍要能迎击：原版拦截协程在入口和命中间点各查一次 weapon.IsShotPossible()，
    /// 大破一律 false，协程直接退出。这里对「刚被判为大破迎击」的那件武器开 3 s 放行窗口。
    /// 只影响迎击型 SE（它们本来就不作为普通武器开火），窗口过期自动失效。
    /// </summary>
    internal static class BrokenInterceptAllow
    {
        private static readonly Dictionary<ItemVehicleWeaponEntity, float> Expiry =
            new Dictionary<ItemVehicleWeaponEntity, float>();

        internal static void Allow(ItemVehicleWeaponEntity weapon)
        {
            if (weapon == null)
            {
                return;
            }
            Expiry[weapon] = Time.time + 3f;
        }

        internal static bool IsAllowed(ItemVehicleWeaponEntity weapon)
        {
            if (weapon == null || Expiry.Count == 0)
            {
                return false;
            }
            float until;
            if (!Expiry.TryGetValue(weapon, out until))
            {
                return false;
            }
            if (Time.time > until)
            {
                Expiry.Remove(weapon);
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(ItemVehicleWeaponEntity), "IsShotPossible")]
    internal static class PatchBrokenShotPossible
    {
        private static void Postfix(ItemVehicleWeaponEntity __instance, ref bool __result)
        {
            if (__result)
            {
                return;
            }
            try
            {
                if (BrokenInterceptAllow.IsAllowed(__instance))
                {
                    __result = true;
                }
            }
            catch (Exception)
            {
            }
        }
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
                TeamIntercept.Handle(__instance, bullet);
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
                // 大弾只许被瞄准的那台车自己拦。步战「愛国者」是独立通道，只认 Interceptable，
                // 不认弹型，必须在这里掐掉，否则大弾会被步战 buff 代拦。
                if (BulletClassTable.Of(TeamIntercept.EffectIdOf(bullet)) == BulletKind.SelfOnly)
                {
                    if (TeamIntercept.Probe >= 0.5f)
                    {
                        Core.Log.LogInfo("步战不代拦大弾 " + bullet.gameObject.name);
                    }
                    return false;
                }
                if (TeamIntercept.Handle(null, bullet))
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
