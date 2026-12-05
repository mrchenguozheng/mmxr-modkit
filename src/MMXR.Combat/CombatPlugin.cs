using System;
using BepInEx;
using HarmonyLib;
using MMXR.Shared;
using UnityEngine;
using Mm24f.Core;

namespace MMXR.Combat
{
    /// <summary>
    /// 战斗改造：SE 连射与迎击互保。只管机制，射程/伤害/命中数值来自 MasterData 表，
    /// 由 Master Overrides 插件按 mmxr_overrides.txt 改写。
    ///
    /// 从 MMXR.Vehicle（现已退役）拆出来的部分：
    ///   - SeVolley：主武器攻击后追加一次主动 SE 齐射 + 战后回满（mmxr-se.json）
    ///   - TeamIntercept：全队互保迎击、大破仍可迎击、拦截飘字（mmxr-intercept.json）
    /// </summary>
    [BepInPlugin(MxId.Combat, "MMXR 战斗改造", "1.20.122")]
    public class CombatPlugin : BaseUnityPlugin
    {
        private Harmony _harmony;

        internal static readonly System.Collections.Generic.List<Type> PendingPatches =
            new System.Collections.Generic.List<Type>();
        private float _nextPatchRetry;

        private void Awake()
        {
            MxDeps.RequireShared("MMXR 战斗改造", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.Combat, "MMXR 战斗改造", Info.Metadata.Version.ToString(),
                "SE 连射与迎击互保（数值由 Master Overrides 提供）");
            // 缺 Master Overrides 时机制仍在，只是数值回原版。
            MxDeps.Require("MMXR 战斗改造", MxId.MasterOverrides, "0.2.0", true);

            Core.Log = Logger;
            if (Core.Log == null)
            {
                Core.Log = BepInEx.Logging.Logger.CreateLogSource("MMXR 战斗改造");
            }

            MxHotkey.RegisterPassive("MMXR 战斗改造", "combat.passive", "连射/迎击",
                "MMXR 战斗改造 被动生效，无按键");

            _harmony = new Harmony(MxId.Combat);
            MxPatches.PatchWhenReady(_harmony, GetType().Assembly, "COMBAT", PendingPatches, InMap);
            Core.Log.LogInfo("MMXR 战斗改造 版本 " + Info.Metadata.Version + " 已加载");
        }

        private void OnDestroy()
        {
            if (_harmony != null)
            {
                _harmony.UnpatchSelf();
            }
        }

        /// <summary>重试暂挂的补丁（进图后才挂的那批，失败了每秒再试）。</summary>
        private void Update()
        {
            if (PendingPatches.Count > 0 && Time.unscaledTime >= _nextPatchRetry)
            {
                _nextPatchRetry = Time.unscaledTime + 3f;
                MxPatches.Retry(_harmony, "COMBAT", PendingPatches);
            }
        }

        /// <summary>进图判据：游戏里已经有主角实体，说明离开了标题/载入画面。</summary>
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
    }
}
