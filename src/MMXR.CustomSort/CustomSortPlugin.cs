using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Mm24f.Core;
using Mm24f.UI;
using Mm24f.UI.MainMenu;
using MMXR.Shared;
using UnityEngine;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 改造兵器四页（大砲 / 機銃 / SE / エンジン）各有独立的 ListController，
    /// 当前排序档位是它的私有 _sortCount。原版每开一次菜单都会重建四页的档表，
    /// 新建的 Controller 从 0 档起，玩家上回选的排序就丢了。
    ///
    /// 这里只做两件事：按 Y 换档时把 _sortCount 存进本插件 cfg，每页装完档表后按 cfg 恢复。
    /// 恢复不改写排序逻辑，仍旧调原版 SortFactor()，让它自己 ++、重排、刷新档名与列表。
    /// </summary>
    [BepInPlugin(MxId.CustomSort, "MMXR 改造菜单排序", MxVersion.Value)]
    public class CustomSortPlugin : BaseUnityPlugin
    {
        internal static Harmony Harmony;
        internal static readonly List<Type> Pending = new List<Type>();
        internal static ConfigEntry<int> Cannon;
        internal static ConfigEntry<int> MachineGun;
        internal static ConfigEntry<int> Se;
        internal static ConfigEntry<int> Engine;

        private void Awake()
        {
            MxDeps.RequireShared("MMXR 改造菜单排序", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.CustomSort, "MMXR 改造菜单排序", Info.Metadata.Version.ToString(),
                "改造兵器四页各自的排序档位记住，重开菜单或换页签都回到上次的排序");
            MxHotkey.RegisterPassive("MMXR 改造菜单排序", "sort.passive", "排序",
                "改造兵器四页排序档位记忆，被动生效，无按键");
            Cannon = Config.Bind("排序记忆", "cannon", 0,
                "大砲页排序档位下标（0 起；对应 Y 键第几档）");
            MachineGun = Config.Bind("排序记忆", "machinegun", 0,
                "機銃页排序档位下标（0 起）");
            Se = Config.Bind("排序记忆", "se", 0,
                "SE 页排序档位下标（0 起）");
            Engine = Config.Bind("排序记忆", "engine", 0,
                "エンジン页排序档位下标（0 起；该页比武器页多一个「默认」档）");
            Harmony = new Harmony(MxId.CustomSort);
            SortMemory.Init();
            MxPatches.PatchWhenReady(Harmony, GetType().Assembly, "SORT", Pending, InMap);
        }

        /// <summary>进图判据：改造菜单只在据点场景，标题/读图期不挂。</summary>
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

        private void OnDestroy()
        {
            try
            {
                SortMemory.Flush();
            }
            catch (Exception)
            {
            }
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

    /// <summary>
    /// Controller → cfg 键的登记表。只在菜单 Init 期间有效：Init 开头清空，
    /// 四页 MakeXxxList 各自登记，按 Y 时反查该写哪个键。
    /// </summary>
    internal static class SortMemory
    {
        private static readonly Dictionary<ListController, ConfigEntry<int>> Pages =
            new Dictionary<ListController, ConfigEntry<int>>();
        private static readonly int[] Saved = new int[4];
        private static FieldInfo _countField;
        private static FieldInfo _listField;

        /// <summary>记下 cfg 文件当前的四页值。落盘前只跟这份比，转一圈按回原档就不写盘。</summary>
        internal static void Init()
        {
            ConfigEntry<int>[] entries = Entries();
            for (int i = 0; i < entries.Length; i++)
            {
                Saved[i] = entries[i].Value;
            }
        }

        /// <summary>关改造菜单或退出游戏时统一落盘一次；四键同属一份 cfg，只写一 file。</summary>
        internal static void Flush()
        {
            try
            {
                ConfigEntry<int>[] entries = Entries();
                ConfigFile file = null;
                bool changed = false;
                for (int i = 0; i < entries.Length; i++)
                {
                    if (entries[i].Value == Saved[i])
                    {
                        continue;
                    }
                    Saved[i] = entries[i].Value;
                    file = entries[i].ConfigFile;
                    changed = true;
                }
                if (changed && file != null)
                {
                    file.Save();
                }
            }
            catch (Exception e)
            {
                MxLog.W("改造菜单排序落盘失败：" + e.Message);
            }
        }

        private static ConfigEntry<int>[] Entries()
        {
            return new ConfigEntry<int>[]
            {
                CustomSortPlugin.Cannon,
                CustomSortPlugin.MachineGun,
                CustomSortPlugin.Se,
                CustomSortPlugin.Engine,
            };
        }

        internal static void Clear()
        {
            Pages.Clear();
        }

        internal static void Bind(WeaponCustomMenu menu, string field, ConfigEntry<int> entry)
        {
            if (menu == null || entry == null)
            {
                return;
            }
            ListController controller;
            try
            {
                FieldInfo fi = AccessTools.Field(typeof(WeaponCustomMenu), field);
                controller = fi != null ? fi.GetValue(menu) as ListController : null;
            }
            catch (Exception)
            {
                return;
            }
            if (controller == null)
            {
                return;
            }
            Pages[controller] = entry;
            Restore(controller, entry);
        }

        /// <summary>把列表恢复到 cfg 里的档位。已在目标档位就直接跳过，不白打一行 warning。</summary>
        private static void Restore(ListController controller, ConfigEntry<int> entry)
        {
            try
            {
                int count = SortCount(controller);
                if (count <= 0)
                {
                    return;
                }
                int target = Mathf.Clamp(entry.Value, 0, count - 1);
                int now = Current(controller);
                if (now == target)
                {
                    return;
                }
                // SortFactor 自己会 ++，所以先退一格让它刚好停在 target
                CountField().SetValue(controller, target - 1);
                controller.SortFactor();
                MxLog.I("改造菜单排序恢复：" + entry.Definition.Key + " → 第 " + (target + 1) + " 档");
            }
            catch (Exception e)
            {
                MxLog.W("改造菜单排序恢复失败（" + entry.Definition.Key + "）：" + e.Message);
            }
        }

        /// <summary>玩家按 Y 走完 SortFactor 后只改内存值；真正落盘留到关菜单或退出游戏。</summary>
        internal static void Record(ListController controller)
        {
            ConfigEntry<int> entry;
            if (controller == null || !Pages.TryGetValue(controller, out entry))
            {
                return;
            }
            try
            {
                entry.Value = Current(controller);
            }
            catch (Exception e)
            {
                MxLog.W("改造菜单排序写入内存失败：" + e.Message);
            }
        }

        private static int Current(ListController controller)
        {
            object value = CountField().GetValue(controller);
            return value is int ? (int)value : 0;
        }

        private static int SortCount(ListController controller)
        {
            IList list = ListField().GetValue(controller) as IList;
            return list != null ? list.Count : 0;
        }

        private static FieldInfo CountField()
        {
            if (_countField == null)
            {
                _countField = AccessTools.Field(typeof(ListController), "_sortCount");
            }
            return _countField;
        }

        private static FieldInfo ListField()
        {
            if (_listField == null)
            {
                _listField = AccessTools.Field(typeof(ListController), "_sortList");
            }
            return _listField;
        }
    }

    [HarmonyPatch(typeof(WeaponCustomMenu), "Init")]
    internal static class PatchSortMenuInit
    {
        private static void Prefix()
        {
            SortMemory.Clear();
        }
    }

    [HarmonyPatch(typeof(WeaponCustomMenu), "MakeCannonList")]
    internal static class PatchSortCannon
    {
        private static void Postfix(WeaponCustomMenu __instance)
        {
            SortMemory.Bind(__instance, "_listControllerCannon", CustomSortPlugin.Cannon);
        }
    }

    [HarmonyPatch(typeof(WeaponCustomMenu), "MakeMachineGunList")]
    internal static class PatchSortMachineGun
    {
        private static void Postfix(WeaponCustomMenu __instance)
        {
            SortMemory.Bind(__instance, "_listControllerMachineGun", CustomSortPlugin.MachineGun);
        }
    }

    [HarmonyPatch(typeof(WeaponCustomMenu), "MakeSeList")]
    internal static class PatchSortSe
    {
        private static void Postfix(WeaponCustomMenu __instance)
        {
            SortMemory.Bind(__instance, "_listControllerSe", CustomSortPlugin.Se);
        }
    }

    [HarmonyPatch(typeof(WeaponCustomMenu), "MakeEngineList")]
    internal static class PatchSortEngine
    {
        private static void Postfix(WeaponCustomMenu __instance)
        {
            SortMemory.Bind(__instance, "_listControllerEngine", CustomSortPlugin.Engine);
        }
    }

    [HarmonyPatch(typeof(WeaponCustomMenu), "MenuEnd")]
    internal static class PatchSortMenuEnd
    {
        private static void Postfix()
        {
            SortMemory.Flush();
        }
    }

    [HarmonyPatch(typeof(ListController), "SortFactor")]
    internal static class PatchSortRecord
    {
        private static void Postfix(ListController __instance)
        {
            SortMemory.Record(__instance);
        }
    }
}
