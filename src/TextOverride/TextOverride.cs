using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;

namespace MMXR.TextOverride
{
    /// <summary>
    /// 验证用：把标题菜单「開新遊戲」那条文本在内存里改掉，确认改表能落到界面上。
    /// 四个语言槽一起改，避免语言设置不同看不出来。
    /// </summary>
    [BepInPlugin("mmxr.textoverride", "Text Override", "0.1.0")]
    public class Plugin : BaseUnityPlugin
    {
        private ManualLogSource _log;
        private bool _done;
        private int _frame;

        private const string TargetId = "ui_600_00_0003";

        private void Awake()
        {
            _log = Logger;
            _log.LogInfo("TextOverride awake");
        }

        private void Update()
        {
            if (_done) { return; }
            if (++_frame % 20 != 0) { return; }

            try
            {
                var t = FindType("Mm24f.Core.MasterManager");
                if (t == null) { return; }
                var mgr = GetSingleton(t);
                if (mgr == null) { return; }
                Apply(mgr, t);
                _done = true;
            }
            catch (Exception e)
            {
                _log.LogError("TextOverride failed: " + e);
                _done = true;
            }
        }

        private void Apply(object mgr, Type t)
        {
            var tableField = FindField(t, "_messageText");
            if (tableField == null) { _log.LogError("_messageText field not found"); return; }

            var table = tableField.GetValue(mgr);
            if (table == null) { _log.LogError("_messageText instance null"); return; }

            var listField = FindField(table.GetType(), "_list");
            if (listField == null) { _log.LogError("_list field not found on " + table.GetType().Name); return; }

            var list = listField.GetValue(table) as IList;
            if (list == null) { _log.LogError("_list not IList"); return; }

            int changed = 0;
            foreach (var row in list)
            {
                if (row == null) { continue; }
                var idField = FindField(row.GetType(), "_msgId");
                if (idField == null) { continue; }
                var id = idField.GetValue(row) as string;
                if (id != TargetId) { continue; }

                var textsField = FindField(row.GetType(), "_texts");
                if (textsField == null) { _log.LogError("_texts field not found"); return; }
                var texts = textsField.GetValue(row) as IList;
                if (texts == null) { _log.LogError("_texts not IList"); return; }

                SetSlot(texts, 0, "MOD テスト");
                SetSlot(texts, 1, "MOD TEST");
                SetSlot(texts, 2, "MOD 測試");
                SetSlot(texts, 3, "MOD 테스트");
                changed++;
                _log.LogInfo("patched " + id + " -> " + string.Join(" | ", ToStrings(texts)));
            }

            _log.LogInfo("messageText rows=" + list.Count + " patched=" + changed);
        }

        private static void SetSlot(IList texts, int idx, string value)
        {
            if (idx >= 0 && idx < texts.Count) { texts[idx] = value; }
        }

        private static string[] ToStrings(IList texts)
        {
            var arr = new string[texts.Count];
            for (int i = 0; i < texts.Count; i++) { arr[i] = Convert.ToString(texts[i]); }
            return arr;
        }

        private static Type FindType(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = null;
                try { t = asm.GetType(fullName, false); } catch { }
                if (t != null) { return t; }
            }
            return null;
        }

        private static FieldInfo FindField(Type t, string name)
        {
            for (var cur = t; cur != null && cur != typeof(object); cur = cur.BaseType)
            {
                var f = cur.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (f != null) { return f; }
            }
            return null;
        }

        private static object GetSingleton(Type t)
        {
            foreach (var f in t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (!t.IsAssignableFrom(f.FieldType)) { continue; }
                try
                {
                    var v = f.GetValue(null);
                    if (v != null) { return v; }
                }
                catch { }
            }
            try { return UnityEngine.Object.FindObjectOfType(t); } catch { }
            return null;
        }
    }
}
