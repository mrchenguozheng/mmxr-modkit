using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Mm24f.Core;
using Mm24f.Master;
using UnityEngine;
using MMXR.Shared;

namespace MMXR.Achievements
{
    /// <summary>
    /// 成就补齐：只缺 ACH_METAL_TO_THE_MAX 这第 43 条（Steam 侧显示为 42/43；内部 ID MMXR_WSRGG1SQ）时把它自己补上。
    ///
    /// 原版缺陷（out\decompile-all.cs 90321 与 trophies.json 对照得出）：
    /// UnlockTrophy 里那段「集齐就解锁」硬编码的是 MMXR_7MRIQJ5V，
    /// 而它在表里是 GOLD / ACH_BOUNTY_HUNTER；
    /// 真正的第 43 条 MMXR_WSRGG1SQ 在整个 Assembly-CSharp 里零引用，
    /// 于是 Steam 永远收不到 SetAchievement → 卡 42/43（PS4 版由平台在 42 条之后自动发这条，所以没暴露）。
    ///
    /// 做法（保守）：除这第 43 条外的 42 条全部已在存档里，才 UnlockTrophy(第 43 条)。
    /// 不伪造任何其他成就、不论证赏金猎人的派生逻辑、不改老存档的其他字段。
    /// 补进存档后，游戏自带的 AchievementManager.Update 会在 2 秒内把它推给 Steam。
    /// </summary>
    [BepInPlugin(MxId.Achievements, "MMXR 成就", "1.20.102")]
    public class AchievementsPlugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static readonly List<Type> Pending = new List<Type>();
        private Harmony _harmony;
        private float _nextRetry;
        private float _nextProbe;

        private void Awake()
        {
            // 纯补丁件：不登记到插件中心一览（不进 F1 面板），只声明依赖与身份供依赖检查用
            MxDeps.RequireShared("MMXR 成就", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.Achievements, "MMXR 成就", Info.Metadata.Version.ToString(), "补齐原版永远不解锁的第 43 条成就（其余 42 条齐了才结算）");
            Log = Logger;
            if (Log == null)
            {
                Log = BepInEx.Logging.Logger.CreateLogSource("MMXR");
            }
            _harmony = new Harmony(MxId.Achievements);
            MxPatches.PatchAll(_harmony, GetType().Assembly, "ACHIEVEMENTS", Pending);
        }

        private void Update()
        {
            if (Pending.Count > 0 && Time.unscaledTime >= _nextRetry)
            {
                _nextRetry = Time.unscaledTime + 3f;
                MxPatches.Retry(_harmony, "ACHIEVEMENTS", Pending);
            }

            if (TrophyFix.Settled || Time.unscaledTime < _nextProbe)
            {
                return;
            }
            _nextProbe = Time.unscaledTime + 2f;
            TrophyFix.TryGrant(Singleton<GameManager>.Instance);
        }

        private void OnDestroy()
        {
            if (_harmony != null)
            {
                _harmony.UnpatchSelf();
            }
        }
    }

    internal static class TrophyFix
    {
        /// <summary>第 43 条 ACH_METAL_TO_THE_MAX 的内部成就 ID（out\masterdata\trophies.json 第 1 条）。</summary>
        internal const string Platinum = "MMXR_WSRGG1SQ";

        private const string BountyHunter = "MMXR_7MRIQJ5V";

        /// <summary>本轮存档已完整判定过一次；之后的进展由 UnlockTrophy 钩子接。</summary>
        internal static bool Settled;

        private static bool _grinding;

        internal static void OnSaveReady(GameManager gm)
        {
            Settled = false;
            TryGrant(gm);
        }

        internal static void TryGrant(GameManager gm)
        {
            if (gm == null || _grinding)
            {
                return;
            }
            MasterManager mm = Singleton<MasterManager>.Instance;
            if (mm == null || !mm.IsCompleted)
            {
                return;   // 主数据还没好，下轮再试
            }
            MmTrophy trophies;
            try
            {
                trophies = mm.Trophies;
            }
            catch (Exception)
            {
                return;
            }
            if (trophies == null || trophies.List == null || trophies.List.Count == 0)
            {
                return;
            }

            try
            {
                if (gm.IsUnlockedTrophy(Platinum))
                {
                    Settled = true;
                    return;
                }
                // 除第 43 条外必须 42 条全在（含由原版派生逻辑补的赏金猎人 MMXR_7MRIQJ5V）
                for (int i = 0; i < trophies.List.Count; i++)
                {
                    MmTrophy.Param p = trophies.List[i];
                    if (p == null || p.TrophyId == Platinum)
                    {
                        continue;
                    }
                    if (!gm.IsUnlockedTrophy(p.TrophyId))
                    {
                        Settled = true;   // 判定完成：还缺别的，按保守做法不做任何事
                        return;
                    }
                }

                _grinding = true;
                gm.UnlockTrophy(Platinum);
                MxLog.I("成就 补发第 43 条 " + Platinum + "（ACH_METAL_TO_THE_MAX）");
                Settled = true;
            }
            catch (Exception e)
            {
                MxLog.W("成就 补发异常: " + e.Message);
            }
            finally
            {
                _grinding = false;
            }
        }
    }

    [HarmonyPatch(typeof(GameManager), "UnlockTrophy")]
    internal static class PatchUnlockTrophyMeta
    {
        private static void Postfix(GameManager __instance, string id)
        {
            if (id == TrophyFix.Platinum)
            {
                return;
            }
            TrophyFix.TryGrant(__instance);
        }
    }

    [HarmonyPatch(typeof(GameManager), "PostInitializeSaveData")]
    internal static class PatchSaveReadyMeta
    {
        private static void Postfix(GameManager __instance)
        {
            TrophyFix.OnSaveReady(__instance);
        }
    }
}
