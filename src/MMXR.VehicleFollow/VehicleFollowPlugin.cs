using System;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Core;
using Mm24f.Map;
using MMXR.Shared;
using UnityEngine;

namespace MMXR.VehicleFollow
{
    /// <summary>
    /// 队友跟随：让「有人乘坐、但不是玩家在开」的战车在非战斗时也留在场景里，
    /// 并按玩家车头方向的一字纵队跟着走；步行队员不接管，走游戏原版的跟随（按队伍序号保持 3/4.2/5.2 m 间距）。
    ///
    /// 从 MMXR.Vehicle（现已退役）拆出来的部分：
    ///   - VehicleAiInput.GetTransition：非战斗返回 FOLLOW 而不是 HIDING（DrivePatches）
    ///   - VehicleAiInput.UpdateFollowState：接管驱动、编队、掉队恢复（FollowStatePatch）
    ///   - 步行队员：不挂 HumanAiInput.UpdateFollowState，原版跟随照常工作
    ///   - F9 跟随诊断 / F10 CSV 遥测（仅 -Dev 构建）
    ///
    /// 不在这里的：警戒视距缩放（MMXR 警戒）、SE 连射与迎击互保（MMXR 战斗改造）、
    /// DLC 存档闸门（MMXR DLC 闸门）。
    /// </summary>
    [BepInPlugin(MxId.VehicleFollow, "MMXR 队友战车跟随", "1.20.102")]
    public class VehicleFollowPlugin : BaseUnityPlugin
    {
        internal static VehicleFollowPlugin Instance;
        private Harmony _harmony;
        private float _nextScan;

        /// <summary>补丁没覆盖到的路径（比如车已在 HIDING 且不会再自己出来）强制拉回 FOLLOW。</summary>
        internal static readonly System.Collections.Generic.List<Type> PendingPatches =
            new System.Collections.Generic.List<Type>();
        private float _nextPatchRetry;

        private void Awake()
        {
            Instance = this;
            // 键位存进本插件自己的 BepInEx\config：改了 cfg 就是改了键
            MxHotkey.UseConfig("MMXR 队友战车跟随", Config);
            MxDeps.RequireShared("MMXR 队友战车跟随", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.VehicleFollow, "MMXR 队友战车跟随", Info.Metadata.Version.ToString(),
                "队友战车一字纵队跟随；步行队员走原版跟随");
            // 正常由 BepInEx 加载时 Logger 已经注入；经 PvShell 运行时注入时自己兜一个日志源。
            Core.Log = Logger;
            if (Core.Log == null)
            {
                Core.Log = BepInEx.Logging.Logger.CreateLogSource("MMXR 队友战车跟随");
            }
            _harmony = new Harmony(MxId.VehicleFollow);
#if MMXR_DEVTOOLS
            // 诊断与遥测只在开发构建里注册：正式包里既没有这两个键，也没有对应代码
            MxHotkey.Register("MMXR 队友战车跟随", "party.diag", "跟随诊断", KeyCode.F11, false,
                "立刻打印一次队友跟随诊断", 60);
            MxHotkey.Register("MMXR 队友战车跟随", "party.telemetry", "CSV 遥测", KeyCode.F12, false,
                "开始/结束跟随遥测记录", 60);
#endif

            // 场上载具清单登记成服务：HUD 小地图队友箭头也读这一份，不再各自扫
            MxService.Provide(MxService.WorldVehicles, "MMXR 队友战车跟随", "场上载具",
                "场上所有载具（1 Hz 扫描），队伍跟随与小地图队友箭头共用");
            MxService.Demand(MxService.WorldVehicles, "队伍跟随");

            // 不能整包 PatchAll：只要有一个补丁类在挂载时把游戏类型提前初始化，Harmony 会中断整批。
            // 改成逐类挂 + 失败的排队重试。
            PatchClasses();

            // 步行队员不接管：原版 HumanAiInput.UpdateFollowState 本来就会跟（按队伍序号分间距），
            // 只有战车需要这套补丁——原版把「有人乘坐但玩家没开」的车藏起来。
            Core.Log.LogInfo("MMXR 队友战车跟随 版本 " + Info.Metadata.Version + " 已加载：非战斗时队友战车一字纵队跟随；步行队员走原版跟随");
        }

        private void OnDestroy()
        {
            MxService.Release(MxService.WorldVehicles, "队伍跟随");
            VehicleScan.Reset();
            if (_harmony != null)
            {
                _harmony.UnpatchSelf();
            }
        }

        /// <summary>逐个补丁类挂载，失败的只影响自己，不再拖垮整批。</summary>
        private void PatchClasses()
        {
            PendingPatches.Clear();
            Type[] all = typeof(VehicleFollowPlugin).Assembly.GetTypes();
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
                    Core.Log.LogWarning("补丁暂挂 " + ty.Name + ": " + inner.GetType().Name + " " + inner.Message);
                }
            }
            Core.Log.LogInfo("补丁挂载完成 ok=" + ok + " 暂挂=" + PendingPatches.Count);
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
                        Core.Log.LogInfo("补丁补挂成功 " + ty.Name);
                    }
                    catch (Exception)
                    {
                        // 时机还没到，下轮再试
                    }
                }
            }

            // 参数热读：只改 BepInEx\config\mmxr-tuning.json 里的数值就生效，不用重编译
            PatchUpdateFollowState.TickTuning();

#if MMXR_DEVTOOLS
            if (MxHotkey.Pressed("party.diag"))
            {
                PatchUpdateFollowState.ForceLog();
                Core.Event("诊断键 已打印跟随诊断");
            }
            if (MxHotkey.Pressed("party.telemetry"))
            {
                Core.Event("CSV 遥测 " + (PatchUpdateFollowState.ToggleTelemetry() ? "开始" : "停止"));
            }
#endif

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

            VehicleAiInput[] all = VehicleScan.All();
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
                    Core.Event("强制脱离 HIDING: " + ent.EntityId);
                    ai.SetState(VehicleAiInput.State.FOLLOW);
                }
            }
        }
    }
}
