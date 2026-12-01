using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Character.Movement;
using Mm24f.Core;
using Mm24f.Map;
using Mm24f.Library;
using MMXR.Shared;
using UnityEngine;
using UnityEngine.AI;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 让「有人乘坐、但不是玩家在开」的战车在非战斗时也留在场景里显示，并跟着队伍走。
    ///
    /// 原版行为（VehicleAiInput.GetTransition）：车有司机且司机不是领队时，
    ///   - 战斗（BattleManager.IsInWar）→ FOLLOW，车开出来跟着打；
    ///   - 非战斗 → HIDING，CharacterDitherFade.Hide() 隐形 + 关物理 + 关 AI，
    ///     每帧把 transform 贴到玩家身上。所以平时看不到队友的车，一开打才冒出来。
    ///
    /// 做法：
    ///   1. Patch GetTransition：同样的条件，非战斗返回 FOLLOW 而不是 HIDING；
    ///   2. Patch UpdateFollowState：非战斗时自己接管驱动，跟随方式为「一字纵队跟随」——
    ///      槽位就是玩家车头正后方的一串点：最近的一辆 10 m，之后每辆再往后 10 m
    ///      （按车身尺寸排序，小的排最前）。没有尾迹、没有左右路、不瞬移；
    ///      速度用「玩家速度 + 到槽位距离的收敛项」，全程只写 rigidbody.velocity，贴地贴坡；
    ///      战斗时恢复原版驱动方式并 return true；
    ///   3. 每 0.5s 扫一遍场上的车，把仍处于 HIDING 的纠正回 FOLLOW，并打诊断日志。
    ///
    /// 旧版（≤1.9.1）是用极坐标选位（左后/右后 40°×9 m + 正后 15 m）算编队点，
    /// 玩家一拐弯就得重新挑位、还会左右换边，看着像没头苍蝇。1.10.0 起全部换成尾迹。
    /// </summary>
    [BepInPlugin(MxId.Vehicle, "MMXR 队伍与战斗", "1.17.1")]
    public class VehiclePlugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        private Harmony _harmony;
        private float _nextScan;

        private void Awake()
        {
            MxDeps.RequireShared("MMXR 队伍与战斗", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.Vehicle, "MMXR 队伍与战斗", Info.Metadata.Version.ToString(), "队友跟随、警戒缩放、SE 连射与迎击");
            // SE 连射和迎击互保的射程/伤害/命中数据来自 MasterData 表改写（mmxr_overrides.txt），
            // 由 Master Overrides 插件在 MasterManager 就绪后应用。缺了它机制仍在，只是数值回原版。
            MxDeps.Require("MMXR 队伍与战斗", MxId.MasterOverrides, "0.2.0", true);
            // 正常由 BepInEx 加载时 Logger/Config 已经注入；经 PvShell 运行时注入，
            // 手动 AddComponent 拿不到这两个属性，这里自己兜一个日志源。
            Log = Logger;
            if (Log == null)
            {
                Log = BepInEx.Logging.Logger.CreateLogSource("MMXR");
            }
            _harmony = new Harmony(MxId.Vehicle);
            MxHotkey.Register("MMXR 队伍与战斗", "squad.diag", "跟随诊断", KeyCode.F9, false, "立刻打印一次队友跟随诊断");
            MxHotkey.Register("MMXR 队伍与战斗", "squad.telemetry", "CSV 遥测", KeyCode.F10, false, "开始/结束跟随遥测记录");
            // 「警戒抑制」已拆到 MMXR Battle（改的是敌人 AI，不是战车跟随），F8 连同实现一起搬走。
            // 不能整包 PatchAll：只要有一个补丁类在挂载时把游戏类型提前初始化（例如 ShopItem 的静态
            // 构造里读 Const，此时配置还没就绪就抛 NRE），Harmony 会中断整个 PatchAll，排在后面的补丁
            // 全部丢失——队友战车不显示就是这个原因。改成逐类挂 + 失败的排队重试。
            PatchClasses();

            // 步行队友走自己的跟随（尾迹 + partyIndex 错位），
            // 同样单独挂，挂不上不影响车那套。
            try
            {
                MethodInfo humanFollow = AccessTools.Method(typeof(HumanAiInput), "UpdateFollowState");
                MethodInfo humanPrefix = typeof(HumanFollow).GetMethod("Prefix",
                    BindingFlags.NonPublic | BindingFlags.Static);
                if (humanFollow != null && humanPrefix != null)
                {
                    _harmony.Patch(humanFollow, prefix: new HarmonyMethod(humanPrefix));
                }
            }
            catch (Exception e)
            {
                Log.LogWarning("步行跟随补丁未挂上: " + e.Message);
            }

            // 遥控接口（TCP 47777）已整体停用，代码挪到 src\_parked\RemoteDrive\，
            // 不再编译、不占端口、不参与跟随。要恢复见那个目录的 README。

            Log.LogInfo("版本 1.17.4 已加载（热重载）：非战斗时队友的战车保持可见并跟随");
        }

        private void OnDestroy()
        {
            if (_harmony != null)
            {
                _harmony.UnpatchSelf();
            }
            // 小地图箭头/敌人图标由 PvHud 自己清理，核心插件不再越界动别人的场景对象
        }

        /// <summary>关键事件：写日志文件，同时也弹到游戏内调试面板（左下角，F7 开关）。</summary>
        internal static void Event(string msg)
        {
            Log.LogInfo(msg);
            MMXR.Shared.MxDiag.Log(msg);
        }


        /// <summary>准星指着的那只敌人头顶的细血条（IMGUI，纯数字，不占固定 HUD）。</summary>
        private void OnGUI()
        {
        }

        /// <summary>兜底：补丁没覆盖到的路径（比如车已在 HIDING 且不会再自己出来）强制拉回 FOLLOW。</summary>
        internal static readonly System.Collections.Generic.List<Type> PendingPatches =
            new System.Collections.Generic.List<Type>();
        private float _nextPatchRetry;

        /// <summary>逐个补丁类挂载，失败的只影响自己，不再拖垮整批。</summary>
        private void PatchClasses()
        {
            PendingPatches.Clear();
            Type[] all = typeof(VehiclePlugin).Assembly.GetTypes();
            int ok = 0;
            for (int i = 0; i < all.Length; i++)
            {
                Type ty = all[i];
                if (ty == null || !ty.IsClass)
                {
                    continue;
                }
                bool marked;
                try
                {
                    marked = ty.GetCustomAttributes(typeof(HarmonyPatch), true).Length > 0;
                }
                catch (Exception)
                {
                    marked = false;
                }
                if (!marked)
                {
                    continue;
                }
                try
                {
                    _harmony.CreateClassProcessor(ty).Patch();
                    ok++;
                }
                catch (Exception e)
                {
                    PendingPatches.Add(ty);
                    Exception inner = e.InnerException ?? e;
                    Log.LogWarning("补丁暂挂 " + ty.Name + ": " + inner.GetType().Name + " " + inner.Message);
                }
            }
            Log.LogInfo("补丁挂载完成 ok=" + ok + " 暂挂=" + PendingPatches.Count);
        }

        private void Update()
        {
            if (PendingPatches.Count > 0 && Time.unscaledTime >= _nextPatchRetry)
            {
                _nextPatchRetry = Time.unscaledTime + 3f;
                for (int i = PendingPatches.Count - 1; i >= 0; i--)
                {
                    Type ty = PendingPatches[i];
                    try
                    {
                        _harmony.CreateClassProcessor(ty).Patch();
                        PendingPatches.RemoveAt(i);
                        Log.LogInfo("补丁补挂成功 " + ty.Name);
                    }
                    catch (Exception)
                    {
                        // 时机还没到，下轮再试
                    }
                }
            }

            // 参数热读：只改 BepInEx\config\mmxr-tuning.json 里的数值就生效，不用重编译
            PatchUpdateFollowState.TickTuning();

            // 键位由快捷键中心统一分配，这里只问"这一帧按了没有"
            if (MxHotkey.Pressed("squad.diag"))
            {
                PatchUpdateFollowState.ForceLog();
                Event("诊断键 已打印跟随诊断");
            }
            // 开始/结束 CSV 遥测（BepInEx\config\mmxr-telemetry.csv）
            if (MxHotkey.Pressed("squad.telemetry"))
            {
                Event("CSV 遥测 " + (PatchUpdateFollowState.ToggleTelemetry() ? "开始" : "停止"));
            }

            // 测试时让野外敌人不追人 —— 已拆到 MMXR Battle（F8），这里不再管

            // 灯光/HUD/宝箱光效已拆成独立插件（PvLights / PvHud / PvTreasure），这里只保留跟随核心

            // 原来这里每帧往调试面板钉一条 "MMXR 版本号"，
            // 结果左下角一直挂着一行版本号。版本只写日志文件（"版本 X 已加载"），不进 HUD。

            if (Time.unscaledTime < _nextScan)
            {
                return;
            }
            _nextScan = Time.unscaledTime + 0.5f;

            if (BattleManager.IsInWar)
            {
                return;
            }

            GameManager gm = Singleton<GameManager>.Instance;
            if (gm == null)
            {
                return;
            }

            VehicleEntity playerVehicle = null;
            try
            {
                HumanEntity leader = gm.GetLeaderHumanEntity(considerIronbase: true);
                if (leader != null)
                {
                    playerVehicle = leader.GetVehicle();
                }
            }
            catch (Exception)
            {
            }

            VehicleAiInput[] all = UnityEngine.Object.FindObjectsOfType<VehicleAiInput>();
            for (int i = 0; i < all.Length; i++)
            {
                VehicleAiInput ai = all[i];
                if (ai == null)
                {
                    continue;
                }
                VehicleBrain brain = ai.GetComponent<VehicleBrain>();
                if (brain == null)
                {
                    continue;
                }
                VehicleEntity ent = brain.GetEntity();
                if (ent == null)
                {
                    continue;
                }
                if (playerVehicle != null && ent.EntityId == playerVehicle.EntityId)
                {
                    continue;
                }
                if (!ent.IsOwned || ent.GetDriver() == null)
                {
                    continue;
                }
                if (ai.AiState == VehicleAiInput.State.HIDING)
                {
                    Event("强制脱离 HIDING: " + ent.EntityId);
                    ai.SetState(VehicleAiInput.State.FOLLOW);
                }
            }
        }
    }
}
