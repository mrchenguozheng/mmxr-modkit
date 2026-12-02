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
    /// 热键由 MxHotkey 统一分配（默认 F3 信息显示三档、F5 小地图实心）。
    /// </summary>
    [BepInPlugin(MxId.Hud, "MMXR 信息界面", "1.18.13")]
    public class HudPlugin : BaseUnityPlugin
    {
        internal static Harmony Harmony;
        internal static readonly List<Type> Pending = new List<Type>();
        /// <summary>信息显示档位：0 不显示、1 仅距离、2 全部（信息卡+距离）。</summary>
        internal static int Mode = 2;
        private float _nextRetry;

        private void Awake()
        {
            MxDeps.RequireShared("MMXR 信息界面", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.Hud, "MMXR 信息界面", Info.Metadata.Version.ToString(), "信息卡、距离、小地图与属性图标");
            Harmony = new Harmony(MxId.Hud);
            // 多态声明：插件自己说清有几档、每档叫什么，面板直接显示 [档位名]
            MxHotkey.RegisterCycle("MMXR 信息界面", "unitinfo.mode", "信息显示",
                new string[] { "不显示", "仅距离", "全部" }, KeyCode.F3, false,
                "三档循环：不显示 / 仅距离 / 全部（信息卡+距离）");
            MxHotkey.Register("MMXR 信息界面", "unitinfo.minimap", "小地图实心", KeyCode.F5, false, "小地图底色改为实心");
            Mode = 2;
            ApplyMode(false);
            MxHotkey.SetState("unitinfo.minimap", PatchMiniMapSolid.Enabled);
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
                bool on = !PatchMiniMapSolid.Enabled;
                PatchMiniMapSolid.Enabled = on;
                MxHotkey.SetState("unitinfo.minimap", on);
                MxLog.I("小地图实心 " + (on ? "已开启" : "已关闭"));
            }

            EnemyHpBar.Tick();
            TargetDistanceTag.Tick();
        }

        /// <summary>
        /// 三档：0 不显示、1 只显示距离、2 全部（信息卡 + 距离）。
        /// 距离优先，信息卡见到距离已在画就自己往下让，两个开关不再各自翻转。
        /// </summary>
        private static void ApplyMode(bool announce)
        {
            EnemyHpBar.Enabled = Mode == 2;
            TargetDistanceTag.Enabled = Mode >= 1;
            MxHotkey.SetState("unitinfo.mode", Mode);
            if (announce)
            {
                MxLog.I("信息显示 档位：" + ModeName(Mode));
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
            // 距离先画（它优先），信息卡随后画时能直接读到本帧的距离位置来避让
            TargetDistanceTag.Draw();
            EnemyHpBar.Draw();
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
            PatchMiniMapEnemyIcons.Cleanup();
            PatchMiniMapPartyIcons.Cleanup();
            TargetDistanceTag.Reset();
        }
    }
}
