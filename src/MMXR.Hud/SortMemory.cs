using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Mm24f.UI;
using Mm24f.UI.MainMenu;
using MMXR.Shared;
using TMPro;
using UnityEngine;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 商店（ItemMenu）每个列表记住上次的排序档位，跨重启保留。
    ///
    /// 原版只把档位存在 ListController._sortCount 这个内存字段里，ClearSortType 也不清它，
    /// 所以同一次运行内关掉商店再进是记住的；退出游戏就回到「預設順序」。
    /// 这里把档位写进 PlayerPrefs（不是 mmxr-tuning.json，不碰热读配置那条线），
    /// 打开列表时按字段名取回。
    ///
    /// 列表身份用 ItemMenu 上的字段名（_listControllerCannon / _listControllerWeapon …），
    /// 不用界面标题：标题是本地化文本，换语言就变；字段名是 prefab 结构，游戏不再更新之后是稳定的。
    ///
    /// 顺带补原版一处：Initialize 恢复档位时只换 _sortCount，不刷新 _sortNameText，
    /// 列表顺序变了、右上角还写着上一档的名字，所以这里补一次文本同步。
    /// </summary>
    internal static class SortMemory
    {
        private const string KeyPrefix = "mmxr.sort.";

        private static readonly FieldInfo SortCountField = AccessTools.Field(typeof(ListController), "_sortCount");
        private static readonly FieldInfo SortListField = AccessTools.Field(typeof(ListController), "_sortList");
        private static readonly FieldInfo SortNameField = AccessTools.Field(typeof(ListController), "_sortName");
        private static readonly FieldInfo SortNameTextField = AccessTools.Field(typeof(ListController), "_sortNameText");

        private static readonly FieldInfo[] MenuFields = typeof(ItemMenu).GetFields(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        /// <summary>ListController 实例 → 它在 ItemMenu 里的字段名。实例常驻，解析一次就够。</summary>
        private static readonly Dictionary<ListController, string> Keys = new Dictionary<ListController, string>();

        /// <summary>上次写进 PlayerPrefs 的值，避免每次翻档都写盘。</summary>
        private static readonly Dictionary<string, int> LastSaved = new Dictionary<string, int>();

        private static ItemMenu _menu;

        internal static void Install(Harmony harmony)
        {
            if (SortCountField == null || SortListField == null || SortNameField == null)
            {
                MxLog.W("排序记忆：ListController 字段结构与预期不符，功能不启用");
                return;
            }
            MethodInfo init = FindSingle(typeof(ListController), "Initialize");
            MethodInfo sort = FindSingle(typeof(ListController), "SortFactor");
            if (init == null || sort == null)
            {
                MxLog.W("排序记忆：找不到 Initialize / SortFactor，功能不启用");
                return;
            }
            MethodInfo beforeInit = typeof(SortMemory).GetMethod(nameof(BeforeInitialize), BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo afterInit = typeof(SortMemory).GetMethod(nameof(AfterInitialize), BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo afterSort = typeof(SortMemory).GetMethod(nameof(AfterSort), BindingFlags.Static | BindingFlags.NonPublic);
            harmony.Patch(init, new HarmonyMethod(beforeInit), new HarmonyMethod(afterInit));
            harmony.Patch(sort, null, new HarmonyMethod(afterSort));
        }

        /// <summary>按名找方法；重载不止一个就放弃，宁可不挂也不猜。</summary>
        private static MethodInfo FindSingle(Type type, string name)
        {
            MethodInfo found = null;
            MethodInfo[] all = type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].Name != name)
                {
                    continue;
                }
                if (found != null)
                {
                    return null;
                }
                found = all[i];
            }
            return found;
        }

        /// <summary>Initialize 之前把记住的档位塞回 _sortCount，原版随后会按它 SetSortType。</summary>
        private static void BeforeInitialize(ListController __instance)
        {
            try
            {
                string key = KeyOf(__instance);
                if (key == null)
                {
                    return;
                }
                int count = CountOf(__instance);
                if (count <= 0)
                {
                    return;
                }
                int saved = PlayerPrefs.GetInt(KeyPrefix + key, 0);
                if (saved < 0)
                {
                    saved = 0;
                }
                if (saved > count - 1)
                {
                    saved = count - 1;
                }
                SortCountField.SetValue(__instance, saved);
            }
            catch (Exception)
            {
            }
        }

        /// <summary>原版恢复档位不刷新标题文字，这里补上，避免顺序变了名字还是旧的。</summary>
        private static void AfterInitialize(ListController __instance)
        {
            try
            {
                if (KeyOf(__instance) == null)
                {
                    return;
                }
                List<string> names = SortNameField.GetValue(__instance) as List<string>;
                int index = (int)SortCountField.GetValue(__instance);
                if (names == null || index < 0 || index >= names.Count)
                {
                    return;
                }
                TextMeshProUGUI text = SortNameTextField.GetValue(__instance) as TextMeshProUGUI;
                if (text != null)
                {
                    text.text = names[index];
                }
            }
            catch (Exception)
            {
            }
        }

        /// <summary>SortFactor 已经把 _sortCount 推过一格并重排，这里落盘。</summary>
        private static void AfterSort(ListController __instance)
        {
            try
            {
                string key = KeyOf(__instance);
                if (key == null)
                {
                    return;
                }
                int value = (int)SortCountField.GetValue(__instance);
                int old;
                if (LastSaved.TryGetValue(key, out old) && old == value)
                {
                    return;
                }
                LastSaved[key] = value;
                PlayerPrefs.SetInt(KeyPrefix + key, value);
                PlayerPrefs.Save();
            }
            catch (Exception)
            {
            }
        }

        /// <summary>列表属于 ItemMenu 的哪个字段；不属于商店的列表（图鉴、合成等）返回 null，一律不管。</summary>
        private static string KeyOf(ListController list)
        {
            if (list == null)
            {
                return null;
            }
            string cached;
            if (Keys.TryGetValue(list, out cached))
            {
                return cached;
            }
            ItemMenu menu = Menu();
            if (menu == null)
            {
                return null;
            }
            for (int i = 0; i < MenuFields.Length; i++)
            {
                FieldInfo f = MenuFields[i];
                if (!typeof(ListController).IsAssignableFrom(f.FieldType))
                {
                    continue;
                }
                object value;
                try
                {
                    value = f.GetValue(menu);
                }
                catch (Exception)
                {
                    continue;
                }
                if (!ReferenceEquals(value, list))
                {
                    continue;
                }
                Keys[list] = f.Name;
                return f.Name;
            }
            return null;
        }

        private static int CountOf(ListController list)
        {
            IList factors = SortListField.GetValue(list) as IList;
            return factors == null ? 0 : factors.Count;
        }

        private static ItemMenu Menu()
        {
            if (_menu != null)
            {
                return _menu;
            }
            try
            {
                // ItemMenu.Load 之后实例常驻，关闭时只是 SetActive(false)，所以这里能找到
                ItemMenu[] all = Resources.FindObjectsOfTypeAll<ItemMenu>();
                if (all != null && all.Length > 0)
                {
                    _menu = all[0];
                }
            }
            catch (Exception)
            {
            }
            return _menu;
        }
    }
}
