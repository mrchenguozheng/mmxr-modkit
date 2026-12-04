using System;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 灯光插件：只改玩家战车的两盏原版 Spot，不参与任何逻辑或状态机。
    /// F11 循环三档，range 按原版倍数放大（默认 2× / 3×），走 mmxr-tuning.json 的
    /// VehLightRangeFarMul / VehLightRangeFarthestMul；亮度、颜色、角度等一律沿用原版。
    /// </summary>
    [BepInPlugin(MxId.Headlamp, "MMXR 车灯", "1.20.46")]
    public class HeadlampPlugin : BaseUnityPlugin
    {
        private const string ModeId = "headlamp.mode";
        private static readonly string[] ModeNames = { "原版", "更远", "最远" };

        internal static Harmony Harmony;
        internal static readonly List<Type> Pending = new List<Type>();
        private float _nextRetry;

        private void Awake()
        {
            // 键位存进本插件自己的 BepInEx\config：改了 cfg 就是改了键
            MxHotkey.UseConfig("MMXR 车灯", Config);
            MxDeps.RequireShared("MMXR 车灯", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.Headlamp, "MMXR 车灯", Info.Metadata.Version.ToString(), "战车车灯三档照射距离");
            MxHotkey.RegisterCycle("MMXR 车灯", ModeId, "车灯", ModeNames, KeyCode.F11, false,
                "F11 三档循环：原版 / 更远 / 最远；亮度始终用原版数值");
            // 介入层：行车中直接按，不必先开 F1 面板
            MxHotkey.SetAlways(ModeId, true);
            MxHotkey.SetState(ModeId, PatchVehicleLight.Mode);
            Harmony = new Harmony(MxId.Headlamp);
            MxPatches.PatchAll(Harmony, GetType().Assembly, "LIGHTS", Pending);
        }

        private void Update()
        {
            if (Pending.Count > 0 && Time.unscaledTime >= _nextRetry)
            {
                _nextRetry = Time.unscaledTime + 3f;
                MxPatches.Retry(Harmony, "LIGHTS", Pending);
            }

            if (MxHotkey.Pressed(ModeId))
            {
                int next = MxHotkey.Cycle(ModeId);
                PatchVehicleLight.SetMode(next);
                MxLog.I("车灯档位：" + ModeNames[next] + "（" + MxHotkey.Describe(ModeId) + "）");
            }
            // 不只是 SetSpotlight 触发时才压参数：灯已经在场上时也要按当前档位生效
            PatchVehicleLight.Refresh();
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
        }
    }
}
