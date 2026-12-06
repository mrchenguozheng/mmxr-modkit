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
    ///   - Ctrl+F11 跟随诊断 / Ctrl+F12 CSV 遥测（仅 -Dev 构建）
    ///
    /// 不在这里的：警戒视距缩放（MMXR 警戒）、SE 连射与迎击互保（MMXR 战斗改造）、
    /// DLC 存档闸门（MMXR DLC 闸门）。
    /// </summary>
    [BepInPlugin(MxId.VehicleFollow, "MMXR 队友战车跟随", "1.21.8")]
    public class VehicleFollowPlugin : BaseUnityPlugin
    {
        internal static VehicleFollowPlugin Instance;
        private Harmony _harmony;
        private float _nextScan;

        /// <summary>补丁没覆盖到的路径（比如车已在 HIDING 且不会再自己出来）强制拉回 FOLLOW。</summary>
        internal static readonly System.Collections.Generic.List<Type> PendingPatches =
            new System.Collections.Generic.List<Type>();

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
            MxHotkey.Register("MMXR 队友战车跟随", "party.diag", "跟随诊断", KeyCode.F11, true,
                "立刻打印一次队友跟随诊断", 60);
            MxHotkey.Register("MMXR 队友战车跟随", "party.telemetry", "CSV 遥测", KeyCode.F12, true,
                "开始/结束跟随遥测记录", 60);
#endif

            // 场上载具清单登记成服务：HUD 小地图队友箭头也读这一份，不再各自扫
            MxService.Provide(MxService.WorldVehicles, "MMXR 队友战车跟随", "场上载具",
                "场上所有载具（1 Hz 扫描），队伍跟随与小地图队友箭头共用");
            MxService.Demand(MxService.WorldVehicles, "队伍跟随");

            // 补丁推迟到进图后再挂：载具 AI、跟随状态这些目标在标题期不会被调用，
            // 而每条补丁在这台 mono 上要 60~110 ms，压在启动期就是那段白窗。
            MxPatches.PatchWhenReady(_harmony, GetType().Assembly, "PARTY", PendingPatches, InMap);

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

        /// <summary>进图判据：主角实体存在才算离开了标题/载入画面，这时才挂补丁。</summary>
        private static bool InMap()
        {
            try
            {
                GameManager gm = Singleton<GameManager>.Instance;
                return gm != null && gm.GetLeaderHumanEntity() != null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void Update()
        {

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

            // 玩家在车上时保持原版 HIDING：车贴在玩家车上，换乘距离为 0。
            // 这里不再强拉 FOLLOW，否则每 0.5 s 又把车排回玩家身后。
            CharacterBrainBase playerBrain = gm.GetPlayerBrain(nullable: true);
            if (playerBrain == null || playerBrain is VehicleBrain)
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
