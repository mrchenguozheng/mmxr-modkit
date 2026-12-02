using System;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 灯光插件：只对车辆/人形的 Spot 做 Postfix 调参，不参与任何逻辑或状态机。
    /// 只改战车聚光灯；参数全部走 mmxr-tuning.json 的 VehLight*。
    /// </summary>
    [BepInPlugin(MxId.Headlamp, "MMXR 车灯", "1.19.6")]
    public class HeadlampPlugin : BaseUnityPlugin
    {
        internal static Harmony Harmony;
        internal static readonly List<Type> Pending = new List<Type>();
        private float _nextRetry;

        private void Awake()
        {
            MxDeps.RequireShared("MMXR 车灯", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.Headlamp, "MMXR 车灯", Info.Metadata.Version.ToString(), "车辆与人形聚光灯亮度、射程");
            MxHotkey.RegisterPassive("MMXR 车灯", "headlamp.passive", "灯光", "MMXR 车灯 被动生效，无按键");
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
