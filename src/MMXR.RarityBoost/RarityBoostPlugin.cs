using System;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using Mm24f.Core;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 掉落/经济插件：把掉落、制造、商店的产出星级强制到最高。
    /// 唯一会碰物品数据的一块，独立挂载，这个补丁挂不上也不影响别的插件。
    /// </summary>
    [BepInPlugin(MxId.RarityBoost, "MMXR 产出星级", "1.20.122")]
    public class RarityBoostPlugin : BaseUnityPlugin
    {
        internal static Harmony Harmony;
        internal static readonly List<Type> Pending = new List<Type>();
        private float _nextRetry;

        private void Awake()
        {
            MxDeps.RequireShared("MMXR 产出星级", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.RarityBoost, "MMXR 产出星级", Info.Metadata.Version.ToString(), "掉落、制造、商店产出按概率抬星（默认 +1/+2/+3/+4 = 30/10/5/2 %）");
            MxHotkey.RegisterPassive("MMXR 产出星级", "loottier.passive", "掉落", "MMXR 掉落品质 被动生效，无按键");
            Harmony = new Harmony(MxId.RarityBoost);
            MxPatches.PatchWhenReady(Harmony, GetType().Assembly, "LOOT", Pending, InMap);
        }

        /// <summary>进图判据：游戏里已经有主角实体，才说明离开了标题/载入画面。</summary>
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

        private void Update()
        {
            if (Pending.Count > 0 && Time.unscaledTime >= _nextRetry)
            {
                _nextRetry = Time.unscaledTime + 3f;
                MxPatches.Retry(Harmony, "LOOT", Pending);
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
