using System;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 车灯插件：不再碰原版那两盏 Spot，在玩家车的 __LIGHT_00 / __LIGHT_01 上另挂一套自己的灯。
    /// F7 循环三档（原版 / 更远 / 远光），跟昼夜无关，白天也亮。倍数走 mmxr-tuning.json 的
    /// VehLampFarRangeMul / VehLampFarIntensityMul / VehLampBrightRangeMul / VehLampBrightIntensityMul。
    /// </summary>
    [BepInPlugin(MxId.Headlamp, "MMXR 车灯", "1.20.104")]
    public class HeadlampPlugin : BaseUnityPlugin
    {
        private const string ModeId = "headlamp.mode";
        private static readonly string[] ModeNames = { "原版", "更远", "远光" };

        internal static Harmony Harmony;
        internal static readonly List<Type> Pending = new List<Type>();
        private float _nextRetry;

        private void Awake()
        {
            // 键位存进本插件自己的 BepInEx\config：改了 cfg 就是改了键
            MxHotkey.UseConfig("MMXR 车灯", Config);
            MxDeps.RequireShared("MMXR 车灯", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.Headlamp, "MMXR 车灯", Info.Metadata.Version.ToString(), "战车车灯三档照射距离");
            MxHotkey.RegisterCycle("MMXR 车灯", ModeId, "车灯", ModeNames, KeyCode.F4, false,
                "F4 三档循环：原版（交给游戏按昼夜开关）/ 更远 / 远光（比更远再远一截，只略亮一点）", 30);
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
            // 自己维护那套独立灯：建灯 / 换车重建 / 按档位写参数，都在这里驱动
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
