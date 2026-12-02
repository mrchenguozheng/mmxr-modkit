using System;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 宝箱光效插件：从 Addressables 取原版 FX_MAP_Treasure_Scrap_01 并只实例化给最近的箱子。
    /// 唯一长期持有资源引用的模块，单独一个 dll，出问题停用它就行。
    /// </summary>
    [BepInPlugin(MxId.PickupGlow, "MMXR 宝箱光效", "1.19.3")]
    public class PickupGlowPlugin : BaseUnityPlugin
    {
        internal static Harmony Harmony;

        private void Awake()
        {
            MxDeps.RequireShared("MMXR 宝箱光效", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.PickupGlow, "MMXR 宝箱光效", Info.Metadata.Version.ToString(), "宝箱与资源点的光效提示");
            MxHotkey.RegisterPassive("MMXR 宝箱光效", "pickupglow.passive", "宝藏", "MMXR 宝箱光效 被动生效，无按键");
            // 本插件没有 Harmony 补丁，保留 Harmony 实例只为了将来扩展时行为一致
            Harmony = new Harmony(MxId.PickupGlow);
        }

        private void Update()
        {
            PickupGlow.Tick();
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
