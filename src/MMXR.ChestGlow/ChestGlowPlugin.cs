using System;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 宝箱光效插件：从 Addressables 取原版 FX_MAP_Treasure_Scrap_01，只实例化给离玩家最近的道具箱（资源点不处理）。
    /// 唯一长期持有资源引用的模块，单独一个 dll，出问题停用它就行。
    /// </summary>
    [BepInPlugin(MxId.ChestGlow, "MMXR 宝箱光效", MxVersion.Value)]
    public class ChestGlowPlugin : BaseUnityPlugin
    {
        internal static Harmony Harmony;

        private void Awake()
        {
            MxDeps.RequireShared("MMXR 宝箱光效", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.ChestGlow, "MMXR 宝箱光效", Info.Metadata.Version.ToString(), "只给离玩家最近的道具箱挂原版光效");
            MxHotkey.RegisterPassive("MMXR 宝箱光效", "pickupglow.passive", "宝藏", "MMXR 宝箱光效 被动生效，无按键");
            // 本插件没有 Harmony 补丁，保留 Harmony 实例只为了将来扩展时行为一致
            Harmony = new Harmony(MxId.ChestGlow);
        }

        private void Update()
        {
            ChestGlow.Tick();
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
