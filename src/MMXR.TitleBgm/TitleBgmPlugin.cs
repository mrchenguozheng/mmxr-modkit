using System;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using MMXR.Shared;

namespace MMXR.TitleBgm
{
    /// <summary>
    /// 标题画面放点唱机的曲子：进标题后掐掉原版主题曲，按随机歌单轮播 24 张唱片的 BGM。
    /// 开关走 mmxr-tuning.json 的 TitleBgm（0 关）；单曲上限 TitleBgmTrackSec。
    /// </summary>
    [BepInPlugin(MxId.TitleBgm, "MMXR 标题曲", "1.20.108")]
    public class TitleBgmPlugin : BaseUnityPlugin
    {
        internal static Harmony Harmony;
        internal static readonly List<Type> Pending = new List<Type>();

        private void Awake()
        {
            MxDeps.RequireShared("MMXR 标题曲", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.TitleBgm, "MMXR 标题曲", Info.Metadata.Version.ToString(),
                "标题画面轮播点唱机的 24 首 BGM");
            Harmony = new Harmony(MxId.TitleBgm);
            MxPatches.PatchAll(Harmony, GetType().Assembly, "TITLEBGM", Pending);
        }

        private void Update()
        {
            if (Pending.Count > 0)
            {
                MxPatches.Retry(Harmony, "TITLEBGM", Pending);
            }
            TitleBgm.Poll();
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
