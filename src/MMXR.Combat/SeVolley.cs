using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using BepInEx;
using HarmonyLib;
using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Core;
using Mm24f.Item;
using Mm24f.Master;
using Mm24f.UI;
using UnityEngine;

namespace MMXR.Combat
{
    /// <summary>
    /// 主动 SE 的体验改造：让 SE 从「占掉一次行动、打得比主炮还少」变成「搭主武器顺风车」的副武装。
    ///
    /// 原版一台车有 5 个武器穴，但一次行动只能打一件武器（VehicleBrain.AttackCoroutine 只取
    /// actionInfo.data1 那一件，Fire 里 UseBullet 只扣一发）。于是第二件武器的边际价值是 0，
    /// 主动 SE 单发 1367 又打不过主炮 2195，玩家永远没理由点它。
    ///
    /// 原版其实已经有「一个行动打多件」的代码路径：RashAttack（芯片触发），它按每件武器自己的
    /// RangeShapeType / RangeSize 重算目标、各扣一发弹、等全部弹体释放完才结束行动；SE_RUSH
    /// 芯片就是把主动 SE 全塞进这条路径。这里不重写战斗流程，只把这条路径从「要占一个芯片槽」
    /// 变成「主武器打完后自动追加一次」，时序完全沿用原版块状结构。
    ///
    /// 另外补一条战后回满：战斗结束时（BattleManager.IsInWar 由 true 转 false）把队伍所有车的
    /// 主动 SE 弹补满，让「每场固定几发」成为可控的资源，而不是逼玩家跑旅馆。
    ///
    /// 参数热读 BepInEx\config\mmxr-se.json，改完存盘即生效，不用重编译、不重载。
    /// </summary>
    internal static class SeVolley
    {
        // 调参项（mmxr-se.json）
        internal static float Volley = 1f;     // 1 = 主武器攻击后追加一次 SE 齐射；0 = 关闭
        internal static float BattleReload = 1f; // 1 = 战后回满主动 SE 弹；0 = 只保留原版补给
        internal static float MaxSe = 0f;      // 每次齐射最多打几件 SE，0 = 不限（按车上的实际件数）
        internal static float ReloadScope = 0f; // 回弹范围：0 = 只补 SE；1 = 连主炮、机枪一起补满
        internal static float MgFollow = 1f;    // 主炮 / SE 之后跟一件机枪；0 = 关闭，>1 = 按孔位取前几件

        private static string _path;
#if DEBUG
        private static DateTime _stamp = DateTime.MinValue;
        private static float _next;
#else
        private static bool _loaded;
#endif
        private static int _logLeft = 10;
    private static int _reloadLogLeft = 30;

        // 齐射正在跑：万一 RashAttack 内部又回到 AttackCoroutine，用这个标记挡住套娃。
        // 只靠 finally 复位，不做超时兜底 —— 真残留就让它残留，宁可下次齐射不生效，也不掩盖异常。
        private static int _volleyDepth;

        internal static bool VolleyActive()
        {
            return _volleyDepth > 0;
        }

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
                    _path = Path.Combine(Paths.ConfigPath, "mmxr-se.json");
                }
                if (!File.Exists(_path))
                {
                    File.WriteAllText(_path,
                        "{\n  \"Volley\": 1,\n  \"BattleReload\": 1,\n  \"MaxSe\": 0,\n  \"ReloadScope\": 0,\n  \"MgFollow\": 1\n}\n");
#if DEBUG
                    _stamp = File.GetLastWriteTimeUtc(_path);
#endif
                    Core.Log.LogInfo("已生成主动 SE 参数模板 " + _path);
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
                Volley = ReadFloat(text, "Volley", Volley);
                BattleReload = ReadFloat(text, "BattleReload", BattleReload);
                MaxSe = ReadFloat(text, "MaxSe", MaxSe);
                ReloadScope = ReadFloat(text, "ReloadScope", ReloadScope);
                MgFollow = ReadFloat(text, "MgFollow", MgFollow);
                Core.Log.LogInfo("主动 SE 参数已更新 Volley=" + Volley +
                                               " BattleReload=" + BattleReload + " MaxSe=" + MaxSe +
                                               " MgFollow=" + MgFollow);
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("主动 SE 参数读取失败: " + e.Message);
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

        /// <summary>这件武器算不算「可搭车的主动 SE」：SE 类型、有攻击判定、不是迎击/增益件、当前打得出去。</summary>
        internal static bool IsActiveSe(ItemVehicleWeaponEntity w)
        {
            if (w == null || w.MasterData == null || string.IsNullOrEmpty(w.ItemId))
            {
                return false;
            }
            if (w.MasterData.Type != MmItemVehicleWeapon.VehicleWeaponType.SE)
            {
                return false;
            }
            if (w.MasterData.RangeShapeType == RangeShapeType.INTERCEPT ||
                w.MasterData.RangeShapeType == RangeShapeType.NOT_WEAPON)
            {
                return false;
            }
            if (!w.IsAttackWeapon())
            {
                return false;
            }
            return w.IsShotPossible();
        }

        /// <summary>车上的主动 SE 列表，按装备顺序；MaxSe &gt; 0 时只取前几件。</summary>
        internal static List<ItemVehicleWeaponEntity> PickSe(VehicleEntity ve)
        {
            List<ItemVehicleWeaponEntity> list = new List<ItemVehicleWeaponEntity>();
            if (ve == null)
            {
                return list;
            }
            int cap = MaxSe > 0.5f ? Mathf.RoundToInt(MaxSe) : int.MaxValue;
            try
            {
                List<ItemVehicleWeaponEntity> all = ve.GetAllWeapons(includeBroken: false);
                if (all == null)
                {
                    return list;
                }
                for (int i = 0; i < all.Count && list.Count < cap; i++)
                {
                    ItemVehicleWeaponEntity w = all[i];
                    if (IsActiveSe(w))
                    {
                        list.Add(w);
                    }
                }
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("主动 SE 收集失败: " + e.Message);
            }
            return list;
        }

        /// <summary>按孔位顺序取前 count 件能打的机枪。大破件本来就不在 GetAllWeapons 里，不用额外顺延。</summary>
        internal static List<ItemVehicleWeaponEntity> PickMg(VehicleEntity ve, int count)
        {
            List<ItemVehicleWeaponEntity> list = new List<ItemVehicleWeaponEntity>();
            if (ve == null || count <= 0)
            {
                return list;
            }
            try
            {
                List<ItemVehicleWeaponEntity> all = ve.GetAllWeapons(includeBroken: false);
                if (all == null)
                {
                    return list;
                }
                for (int i = 0; i < all.Count && list.Count < count; i++)
                {
                    ItemVehicleWeaponEntity w = all[i];
                    if (w == null || w.MasterData == null)
                    {
                        continue;
                    }
                    if (w.MasterData.Type != MmItemVehicleWeapon.VehicleWeaponType.MACHINE_GUN)
                    {
                        continue;
                    }
                    if (!w.IsAttackWeapon() || !w.IsShotPossible())
                    {
                        continue;
                    }
                    list.Add(w);
                }
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("跟随机枪收集失败: " + e.Message);
            }
            return list;
        }

        /// <summary>
        /// 主武器打完后补一轮跟随攻击，直接复用原版 RashAttack：列表里每件按自己的范围重算目标，
        /// 混装 SE 和机枪是安全的（RashAttack 逐件通用）。
        /// volley 由调用方按触发者类型拼好，这里不再收集。
        /// </summary>
        internal static IEnumerator Run(IEnumerator head, VehicleBrain brain, SelectionInfo actionInfo,
            List<ItemVehicleWeaponEntity> volley)
        {
            yield return head;

            if (Volley < 0.5f)
            {
                yield break;
            }
            if (brain == null || actionInfo == null)
            {
                yield break;
            }

            VehicleEntity ve;
            try
            {
                ve = brain.GetEntity();
            }
            catch (Exception)
            {
                yield break;
            }
            if (ve == null)
            {
                yield break;
            }

            List<ItemVehicleWeaponEntity> list = volley;
            if (list == null || list.Count == 0)
            {
                yield break;
            }

            IEnumerator rash = null;
            try
            {
                MethodInfo mi = AccessTools.Method(typeof(VehicleBrain), "RashAttack");
                if (mi != null)
                {
                    rash = mi.Invoke(brain, new object[] { actionInfo, list }) as IEnumerator;
                }
            }
            catch (Exception e)
            {
                if (_logLeft > 0)
                {
                    _logLeft--;
                    Core.Log.LogWarning("SE 齐射启动失败: " + (e.InnerException ?? e).Message);
                }
                yield break;
            }
            if (rash == null)
            {
                yield break;
            }

            if (_logLeft > 0)
            {
                _logLeft--;
                Core.Log.LogInfo("SE 齐射 " + ve.EntityId + " 件数=" + list.Count);
            }

            _volleyDepth++;
            try
            {
                yield return rash;
            }
            finally
            {
                _volleyDepth--;
            }
        }

        /// <summary>按开关决定要不要回弹，why 只用来区分日志来源。</summary>
        internal static void ReloadIfEnabled(string why)
        {
            Tick();
            if (BattleReload < 0.5f)
            {
                return;
            }
            ReloadAll(why);
        }

        /// <summary>
        /// 把队伍所有车的主动 SE 弹补满。
        /// 两条来源：队员当前/最后乘坐的车，加上本场景里存在的全部自有车。
        /// 只靠前者会漏：队员在战斗里被打死会被踢下车并清 _lastVehicleId，
        /// 那台车从此拿不到，SE 一直停在 0 发。
        /// </summary>
        internal static void ReloadAll(string why)
        {
            GameManager gm = Singleton<GameManager>.Instance;
            if (gm == null)
            {
                return;
            }
            int count = 0;
            int vehicles = 0;
            bool allScope = ReloadScope > 0.5f;
            HashSet<string> seen = new HashSet<string>();
            try
            {
                foreach (HumanEntity member in gm.GetAllPartyMembers(includeDog: true))
                {
                    if (member == null)
                    {
                        continue;
                    }
                    ReloadVehicle(member.GetVehicle(), seen, allScope, ref vehicles, ref count);
                    ReloadVehicle(member.GetLastVehicle(), seen, allScope, ref vehicles, ref count);
                }

                VehicleEntity[] all = gm.GetAllVehicleEntities();
                if (all != null)
                {
                    for (int i = 0; i < all.Length; i++)
                    {
                        VehicleEntity ve = all[i];
                        if (ve == null || gm.FindVehicleGameObject(ve) == null)
                        {
                            continue;   // 不在本场景的车不补
                        }
                        ReloadVehicle(ve, seen, allScope, ref vehicles, ref count);
                    }
                }
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("SE 回弹失败(" + why + "): " + e.Message);
                return;
            }
            Core.Log.LogInfo("SE 回弹(" + why + ") 车=" + vehicles + " 件=" + count);
        }

        /// <summary>补一台车的弹。同一台车只补一次（队员同乘、两条来源重叠都会走到这里）。</summary>
        private static void ReloadVehicle(VehicleEntity ve, HashSet<string> seen, bool allScope,
            ref int vehicles, ref int count)
        {
            if (ve == null || string.IsNullOrEmpty(ve.EntityId) || !seen.Add(ve.EntityId))
            {
                return;
            }
            vehicles++;
            List<ItemVehicleWeaponEntity> all;
            try
            {
                // includeBroken：大破件也要补。战斗里被打坏的 SE，修好之后不该还是 0 发。
                all = ve.GetAllWeapons(includeBroken: true);
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("SE 回弹取武器失败 " + ve.EntityId + ": " + e.Message);
                return;
            }
            if (all == null)
            {
                return;
            }
            for (int i = 0; i < all.Count; i++)
            {
                ItemVehicleWeaponEntity w = all[i];
                if (w == null || w.MasterData == null)
                {
                    continue;
                }
                if (w.MasterData.Magazine == 0)
                {
                    continue;   // 无限弹，没什么可补
                }
                bool isSe = w.MasterData.Type == MmItemVehicleWeapon.VehicleWeaponType.SE;
                if (!isSe && !allScope)
                {
                    // 不是 SE 就不碰。但「打空了又没恢复」的每一件都记一笔，
                    // 方便分辨到底是 SE 漏补，还是本来就该走补给的主炮/机枪。
                    if (w.BulletCount <= 0 && _reloadLogLeft > 0)
                    {
                        _reloadLogLeft--;
                        Core.Log.LogInfo("回弹略过(非SE) " + w.ItemId + " 类型=" + w.MasterData.Type
                            + " 弹=0/" + w.MasterData.Magazine);
                    }
                    continue;
                }
                if (w.MasterData.RangeShapeType == RangeShapeType.INTERCEPT ||
                    w.MasterData.RangeShapeType == RangeShapeType.NOT_WEAPON)
                {
                    continue;   // 迎击件、非武器件不吃回弹
                }
                int before = w.BulletCount;
                w.ReloadBullets();
                count++;
                if (before < w.BulletCount && _reloadLogLeft > 0)
                {
                    _reloadLogLeft--;
                    Core.Log.LogInfo("回弹明细 " + w.ItemId + " " + w.MasterData.Type
                        + " " + before + "->" + w.BulletCount);
                }
            }
        }
    }

    /// <summary>
    /// 包住 VehicleBrain.AttackCoroutine：先把原协程完整跑完（主武器照原样打、弹体等完），
    /// 再从原版 RashAttack 补一轮 SE。这个方法是载具攻击的唯一入口（ActionType.VEHICLE_ATTACK 分支），
    /// 技能、道具、防御走别的分支，不会被波及。
    /// 跟随规则：主炮 → 全部主动 SE + 一件机枪；机枪 → 全部主动 SE；SE → 一件机枪。
    /// 「SE 触发 SE」留给原版 SE_RUSH 芯片，「机枪触发机枪」留给原版机枪连击芯片。
    /// 齐射过程中的攻击不再触发（SeVolley.VolleyActive），作为递归保险。
    /// </summary>
    [HarmonyPatch(typeof(VehicleBrain), "AttackCoroutine")]
    internal static class PatchSeVolley
    {
        private static MethodInfo _orig;
        private static bool _reenter;

        private static bool Prefix(VehicleBrain __instance, SelectionInfo actionInfo,
            ItemVehicleWeaponEntity weapon, IReadOnlyList<ReferenceHelper> targetsOverride,
            bool aimTarget, ref IEnumerator __result)
        {
            // 反射回头取原协程时，这一次必须放行给原版本身
            if (_reenter)
            {
                return true;
            }
            try
            {
                SeVolley.Tick();
                // 齐射正在跑：这一发是齐射内部打出来的，不再追加，否则 SE 会套娃
                if (SeVolley.VolleyActive())
                {
                    return true;
                }
                if (__instance == null || actionInfo == null || weapon == null || weapon.MasterData == null)
                {
                    return true;
                }

                MmItemVehicleWeapon.VehicleWeaponType type = weapon.MasterData.Type;
                bool isCannon = type == MmItemVehicleWeapon.VehicleWeaponType.CANNON;
                bool isMg = type == MmItemVehicleWeapon.VehicleWeaponType.MACHINE_GUN;
                bool isSe = type == MmItemVehicleWeapon.VehicleWeaponType.SE;
                // 三种攻击都允许，但各自能带什么不同：
                //   主炮 → 全部主动 SE + 一件机枪
                //   机枪 → 全部主动 SE（机枪触发机枪留给原版机枪连击芯片）
                //   SE   → 只带一件机枪（SE 触发 SE 留给原版 SE_RUSH 芯片）
                if (!isCannon && !isMg && !isSe)
                {
                    return true;
                }
                if (!weapon.IsAttackWeapon())
                {
                    return true;
                }

                VehicleEntity ve = __instance.GetEntity();
                List<ItemVehicleWeaponEntity> volley = new List<ItemVehicleWeaponEntity>();
                if (!isSe)
                {
                    volley.AddRange(SeVolley.PickSe(ve));
                }
                if (!isMg && SeVolley.MgFollow > 0.5f)
                {
                    volley.AddRange(SeVolley.PickMg(ve, Mathf.RoundToInt(SeVolley.MgFollow)));
                }
                if (volley.Count == 0)
                {
                    return true;
                }
                if (_orig == null)
                {
                    _orig = AccessTools.Method(typeof(VehicleBrain), "AttackCoroutine");
                }
                if (_orig == null)
                {
                    return true;
                }

                IEnumerator head = null;
                _reenter = true;
                try
                {
                    head = _orig.Invoke(__instance,
                        new object[] { actionInfo, weapon, targetsOverride, aimTarget }) as IEnumerator;
                }
                finally
                {
                    _reenter = false;
                }
                if (head == null)
                {
                    return true;
                }
                __result = SeVolley.Run(head, __instance, actionInfo, volley);
                return false;
            }
            catch (Exception e)
            {
                _reenter = false;
                Core.Log.LogWarning("SE 搭车补丁异常: " + e.Message);
                return true;
            }
        }
    }

    /// <summary>三个时机的公共入口，异常只记一次日志，不往战斗流程里抛。</summary>
    internal static class BattleReloadHooks
    {
        internal static void Run(string why)
        {
            try
            {
                SeVolley.ReloadIfEnabled(why);
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("SE 回弹(" + why + ")补丁异常: " + e.Message);
            }
        }
    }

    /// <summary>
    /// 战斗开始：IsInWar 置 true 之后唯一的入场回调。CleanUp 会把监听器全清掉再重新挂，
    /// OnBattleIn 这个方法本身永远在列表里，所以补在这里不会因为切场景丢。
    /// 这一帧玩家刚用车上武器或车体触发战斗，_ridingVehicleId 一定有值。
    /// </summary>
    [HarmonyPatch(typeof(BattleManager), "OnBattleIn")]
    internal static class PatchBattleIn
    {
        private static void Postfix()
        {
            BattleReloadHooks.Run("战斗开始");
        }
    }

    /// <summary>战斗结束：敌方清空、IsInWar 归 false 时走这里。</summary>
    [HarmonyPatch(typeof(BattleManager), "OnBattleOut")]
    internal static class PatchBattleOut
    {
        private static void Postfix()
        {
            BattleReloadHooks.Run("战斗结束");
        }
    }

    /// <summary>
    /// 强制清理：地图跳转、切场景、回据点时 CleanUp 把 IsInWar 硬设 false，
    /// 既不经过 CheckBattleStateUpdate 也不发 OnBattleOut，只能单独补一次。
    /// </summary>
    [HarmonyPatch(typeof(BattleManager), "CleanUp")]
    internal static class PatchBattleCleanUp
    {
        private static void Postfix()
        {
            BattleReloadHooks.Run("强制清理");
        }
    }
}
