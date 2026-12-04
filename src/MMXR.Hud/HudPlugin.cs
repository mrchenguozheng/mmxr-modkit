using System;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using Mm24f.Core;
using UnityEngine;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 纯 HUD 插件：敌人信息卡 + 常驻距离 + 小地图敌人标记 + 队友箭头 + 小地图实心。
    /// 不碰任何游戏状态，坏了只影响显示，跟车辆逻辑完全解耦。
    /// 热键由 MxHotkey 统一分配（默认 F3 敌人信息三档、F5 小地图实心）。
    /// </summary>
    [BepInPlugin(MxId.Hud, "MMXR 信息界面", "1.20.58")]
    public class HudPlugin : BaseUnityPlugin
    {
        internal static Harmony Harmony;
        internal static readonly List<Type> Pending = new List<Type>();

        // 消费者标签：只影响日志与面板文字，改字不改结构
        private const string BarConsumer = "信息界面·血条";
        internal const string MinimapConsumer = "信息界面·小地图";
        private const string TagConsumer = "信息界面·距离";
        /// <summary>敌人信息档位：0 不显示、1 仅距离、2 全部（信息卡+距离）。</summary>
        internal static int Mode = 2;
        private float _nextRetry;

        private void Awake()
        {
            // 键位存进本插件自己的 BepInEx\config：改了 cfg 就是改了键
            MxHotkey.UseConfig("MMXR 信息界面", Config);
            MxDeps.RequireShared("MMXR 信息界面", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.Hud, "MMXR 信息界面", Info.Metadata.Version.ToString(), "信息卡、距离、小地图与属性图标");
            Harmony = new Harmony(MxId.Hud);
            // 多态声明：插件自己说清有几档、每档叫什么，面板直接显示 [档位名]
            MxHotkey.RegisterCycle("MMXR 信息界面", "unitinfo.mode", "敌人信息",
                new string[] { "不显示", "仅距离", "全部" }, KeyCode.F3, false,
                "准星附近敌人的信息：不显示 / 仅距离 / 全部（信息卡+距离）", 10);
            MxHotkey.RegisterCycle("MMXR 信息界面", "unitinfo.minimap", "小地图",
                new string[] { "原版", "实心", "隐藏" }, KeyCode.F4, false,
                "三档循环：原版 / 实心（去半透明） / 隐藏", 10);
            // 介入层：这两个是游戏里随手切的显示档，不必先开 F1 面板
            MxHotkey.SetAlways("unitinfo.mode", true);
            MxHotkey.SetAlways("unitinfo.minimap", true);
            // F2 留给键位条自己：左下角那条插件键位条显隐。它是「条的开关」，所以不列在条里
            MxHotkey.Register("MMXR 键位条", "keybar.toggle", "键位条", KeyCode.F2, false,
                "F2 收起/展开左下角插件键位条", 5);
            MxHotkey.SetAlways("keybar.toggle", true);
            MxHotkey.SetState("keybar.toggle", NativeKeyBar.Shown);
            // 敌人清单登记成共享库服务：信息显示切到「不显示」时两个消费者都释放，扫描随之停掉
            MxService.Provide(MxService.EnemyTargets, "MMXR 信息界面", "敌人目标",
                "全场景敌人清单（1 Hz 扫描），血条与距离标签共用");
            // 小地图图标常驻：敌人图标与队友箭头都要这两份数据，不随信息显示档位停
            MxService.Demand(MxService.EnemyTargets, MinimapConsumer);
            MxService.Demand(MxService.WorldVehicles, MinimapConsumer);
            Mode = 2;
            ApplyMode(false);
            MxHotkey.SetState("unitinfo.minimap", PatchMiniMapSolid.Mode);
            // Loading/读图期间所有常驻面板一起收起来：判据放在 HUD 插件里，其它插件只需要问 MxUiGate
            MxUiGate.SetProbe(IsLoading);
            MxPatches.PatchAll(Harmony, GetType().Assembly, "HUD", Pending);
        }

        /// <summary>游戏的 LoadingPanel 只在读图时 Show（GameObject 激活），其余时间 Hide。</summary>
        private static bool IsLoading()
        {
            try
            {
                LoadingPanel lp = Singleton<LoadingPanel>.Instance;
                return lp != null && lp.gameObject.activeInHierarchy;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void Update()
        {
            if (Pending.Count > 0 && Time.unscaledTime >= _nextRetry)
            {
                _nextRetry = Time.unscaledTime + 3f;
                MxPatches.Retry(Harmony, "HUD", Pending);
            }

            // 键位由快捷键中心统一分配，这里只问"这一帧按了没有"
            if (MxHotkey.Pressed("unitinfo.mode"))
            {
                Mode = (Mode + 1) % 3;
                ApplyMode(true);
            }
            if (MxHotkey.Pressed("unitinfo.minimap"))
            {
                int mode = PatchMiniMapSolid.Cycle();
                MxHotkey.SetState("unitinfo.minimap", mode);
                MxLog.I("小地图 档位：" + PatchMiniMapSolid.ModeName(mode));
            }
            if (MxHotkey.Pressed("keybar.toggle"))
            {
                NativeKeyBar.Shown = !NativeKeyBar.Shown;
                MxHotkey.SetState("keybar.toggle", NativeKeyBar.Shown);
                MxLog.I("插件键位条 " + (NativeKeyBar.Shown ? "展开" : "收起"));
            }

            EnemyHpBar.Tick();
            TargetDistanceTag.Tick();
            NativeEnemyInfoPanel.Tick();
            NativeKeyBar.Tick();
        }

        /// <summary>
        /// 三档：0 不显示、1 只显示距离、2 全部（信息卡 + 距离）。
        /// 距离优先，信息卡见到距离已在画就自己往下让，两个开关不再各自翻转。
        /// </summary>
        private static void ApplyMode(bool announce)
        {
            EnemyHpBar.Enabled = Mode == 2;
            TargetDistanceTag.Enabled = Mode >= 1;
            SyncServiceDemand();
            MxHotkey.SetState("unitinfo.mode", Mode);
            if (announce)
            {
                MxLog.I("敌人信息 档位：" + ModeName(Mode));
            }
        }

        /// <summary>把两个消费方的开关同步成服务引用计数；服务自己会按 0 → 停、>0 → 启 打日志。</summary>
        private static void SyncServiceDemand()
        {
            if (EnemyHpBar.Enabled)
            {
                MxService.Demand(MxService.EnemyTargets, BarConsumer);
            }
            else
            {
                MxService.Release(MxService.EnemyTargets, BarConsumer);
            }
            if (TargetDistanceTag.Enabled)
            {
                MxService.Demand(MxService.EnemyTargets, TagConsumer);
            }
            else
            {
                MxService.Release(MxService.EnemyTargets, TagConsumer);
            }
        }

        private static string ModeName(int mode)
        {
            if (mode == 0)
            {
                return "不显示";
            }
            return mode == 1 ? "仅距离" : "全部（信息卡+距离）";
        }

        private void OnGUI()
        {
            // 血条是纯展示，只画 Repaint 这一遍
            if (Event.current.type != EventType.Repaint) { return; }
            if (MxUiGate.Hidden) { return; }
            // 距离先画（它优先）；敌人信息只走原版大面板，旧 IMGUI 小卡不再回退
            TargetDistanceTag.Draw();
        }

        private void OnDestroy()
        {
            try
            {
                if (Harmony != null)
                {
                    Harmony.UnpatchSelf();
                }
            }
            catch (Exception)
            {
            }
            MxService.Release(MxService.EnemyTargets, BarConsumer);
            MxService.Release(MxService.EnemyTargets, TagConsumer);
            MxService.Release(MxService.EnemyTargets, MinimapConsumer);
            MxService.Release(MxService.WorldVehicles, MinimapConsumer);
            PatchMiniMapEnemyIcons.Cleanup();
            PatchMiniMapPartyIcons.Cleanup();
            TargetDistanceTag.Reset();
            NativeEnemyInfoPanel.Reset();
            NativeKeyBar.Reset();
        }
    }
}
