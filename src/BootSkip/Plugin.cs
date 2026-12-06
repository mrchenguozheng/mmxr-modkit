using System;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Mm24f.UI;
using UnityEngine;

namespace MMXR.BootSkip
{
    /// <summary>
    /// 跳过开场企业 Logo（KADOKAWA / 24frame）。纯补丁版：不再每 0.4 s 轮询场景、逐帧反射找 Animator。
    ///
    /// 判据来自反编译（out\decompile\CompanyLogo.cs + AppInitializer.cs）：
    ///   整个启动流程只卡在一个静态字段上——CompanyLogo._end，唯一的读取点是 AppInitializer 的两处
    ///   WaitUntil(() =&gt; CompanyLogo.IsEnd())；而 _end 只在 Exec() 协程末尾置 true。
    ///   所以只要在 Start 那一刻把 _end 置上、并跳过 Exec 的启动，Logo 演出就完全不播，启动照常往下走。
    ///
    /// 两件事都在一个 Start 前缀里做完，全程零轮询、零逐帧开销：
    ///   1. 反射把 _end 置 true（等价于原版播完之后的状态）；
    ///   2. 关掉 CompanyLogo 宿主，避免那几块 Canvas 在等 Title 的时候空亮一帧。
    ///
    /// 这是正式件（BootSkip.dll）：开机跳 Logo 对所有人都是纯收益，进核心投放清单。
    /// 开发件不会再产出第二份——同 guid 的 dll 同时加载会起两个实例、打两遍补丁。
    /// </summary>
    [BepInPlugin("mmxr.bootskip", "MMXR 开机跳过", MxVersion.Value)]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        private Harmony _harmony;

        private void Awake()
        {
            Log = Logger;
            if (Log == null)
            {
                Log = BepInEx.Logging.Logger.CreateLogSource("MMXR 开机跳过");
            }
            _harmony = new Harmony("mmxr.bootskip");
            _harmony.PatchAll(typeof(PatchCompanyLogoStart));
        }

        private void OnDestroy()
        {
            if (_harmony != null)
            {
                _harmony.UnpatchSelf();
            }
        }
    }

    [HarmonyPatch(typeof(CompanyLogo), "Start")]
    internal static class PatchCompanyLogoStart
    {
        private static bool Prefix(CompanyLogo __instance)
        {
            // 不启动 Exec 协程，整段 Logo 演出（MenuIn → kadokawa → 24frame → MenuOut）直接不存在
            if (Plugin.Log != null)
            {
                Plugin.Log.LogInfo("开机 Logo 已跳过：不启动 Exec，_end 直接置 true");
            }
            try
            {
                FieldInfo end = AccessTools.Field(typeof(CompanyLogo), "_end");
                if (end != null)
                {
                    end.SetValue(null, true);
                }
            }
            catch (Exception e)
            {
                if (Plugin.Log != null)
                {
                    Plugin.Log.LogWarning("置 _end 失败: " + e.Message);
                }
            }
            try
            {
                if (__instance != null && __instance.gameObject.activeSelf)
                {
                    __instance.gameObject.SetActive(false);
                }
            }
            catch (Exception)
            {
            }
            return false;
        }
    }
}
