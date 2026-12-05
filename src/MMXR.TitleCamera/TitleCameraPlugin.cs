using System;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using MMXR.Shared;

namespace MMXR.TitleCamera
{
    /// <summary>
    /// 标题画面让战车和角色整体缓慢自转，相机不动。
    /// 开关走 mmxr-tuning.json 的 TitleCam（0 关）；转速 TitleCamDegPerSec（度/秒）；轴心高度偏移 TitleCamPivotY。
    /// </summary>
    [BepInPlugin(MxId.TitleCamera, "MMXR 标题转台", "1.20.121")]
    public class TitleCameraPlugin : BaseUnityPlugin
    {
        internal static Harmony Harmony;
        internal static readonly List<Type> Pending = new List<Type>();

        private void Awake()
        {
            MxDeps.RequireShared("MMXR 标题转台", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.TitleCamera, "MMXR 标题转台", Info.Metadata.Version.ToString(),
                "标题画面让战车和角色整体缓慢自转");
            Harmony = new Harmony(MxId.TitleCamera);
            MxPatches.PatchAll(Harmony, GetType().Assembly, "TITLESPIN", Pending);
        }

        private void Update()
        {
            if (Pending.Count > 0)
            {
                MxPatches.Retry(Harmony, "TITLESPIN", Pending);
            }
            TitleSpin.Poll();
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
