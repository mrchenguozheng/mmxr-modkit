using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Logging;
using MMXR.Shared;
using UnityEngine;

namespace MMXR.Overrides
{
    /// <summary>
    /// 配置驱动的 MasterData 表改写。
    /// 等 MasterManager 出现后，按 BepInEx\config\mmxr_overrides.txt 的规则改内存里的表。
    ///
    /// 规则格式，一行一条，竖线分隔：
    ///   表名 | id字段 | 匹配值 | 目标字段 | 新值
    /// 目标字段可带下标，用于改数组/列表元素：_texts[2]
    /// 匹配值留空表示该表所有行都改。
    /// </summary>
    [BepInPlugin(MxId.MasterOverrides, "Master Overrides", MxVersion.Value)]
    public class Plugin : BaseUnityPlugin
    {
        private ManualLogSource _log;
        private List<Rule> _rules = new List<Rule>();
        private bool _done;
        private int _frame;

        private void Awake()
        {
            _log = Logger;
            MxDeps.RequireShared("Master Overrides", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.MasterOverrides, "Master Overrides", Info.Metadata.Version.ToString(), "按配置改写 MasterData 表");
            MxHotkey.RegisterPassive("Master Overrides", "mastertables.passive", "改表", "Master Overrides 被动生效，无按键");
            LoadRules();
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
                _log.LogError("overrides failed: " + e);
                _done = true;
            }
        }

        private string RulePath
        {
            get { return Path.Combine(Paths.ConfigPath, "mmxr_overrides.txt"); }
        }

        private void LoadRules()
        {
            try
            {
                if (!File.Exists(RulePath))
                {
                    var sample = new StringBuilder();
                    sample.AppendLine("# 表名|id字段|匹配值|目标字段|新值");
                    sample.AppendLine("# 表名不带前导下划线；目标字段带下标可改数组元素；匹配值留空=全部行");
                    sample.AppendLine("messageText|_msgId|ui_600_00_0001|_texts[2]|MOD 继续");
                    sample.AppendLine("systemConst|_name|SECONDS_IN_DAY|_value|90");
                    File.WriteAllText(RulePath, sample.ToString(), new UTF8Encoding(false));
                    _log.LogInfo("no rule file, wrote sample: " + RulePath);
                }

                foreach (var raw in File.ReadAllLines(RulePath))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) { continue; }
                    var parts = line.Split('|');
                    if (parts.Length < 5)
                    {
                        _log.LogWarning("bad rule line: " + line);
                        continue;
                    }
                    // 新值可能自带竖线（文本里很常见），所以第五段之后全部拼回去
                    var value = parts.Length > 5
                        ? string.Join("|", parts, 4, parts.Length - 4)
                        : parts[4];

                    _rules.Add(new Rule
                    {
                        Table = parts[0].Trim(),
                        IdField = parts[1].Trim(),
                        Match = parts[2].Trim(),
                        FieldSpec = parts[3].Trim(),
                        Value = value
                    });
                }

                _log.LogInfo("rules loaded: " + _rules.Count + " <- " + RulePath);
            }
            catch (Exception e)
            {
                _log.LogError("load rules failed: " + e.Message);
            }
        }

        private void Apply(object mgr, Type mgrType)
        {
            foreach (var rule in _rules)
            {
                try
                {
                    ApplyOne(mgr, mgrType, rule);
                }
                catch (Exception e)
                {
                    _log.LogError("rule " + rule.Table + "/" + rule.Match + " failed: " + e.Message);
                }
            }
        }

        private void ApplyOne(object mgr, Type mgrType, Rule rule)
        {
            var tableField = FindField(mgrType, "_" + rule.Table);
            if (tableField == null) { _log.LogWarning("no table field _" + rule.Table); return; }

            var table = tableField.GetValue(mgr);
            if (table == null) { _log.LogWarning("table _" + rule.Table + " is null"); return; }

            var listField = FindField(table.GetType(), "_list");
            if (listField == null) { _log.LogWarning("_" + rule.Table + " has no _list"); return; }

            var list = listField.GetValue(table) as IList;
            if (list == null) { _log.LogWarning("_" + rule.Table + "._list not IList"); return; }

            int changed = 0;
            foreach (var row in list)
            {
                if (row == null) { continue; }

                if (rule.Match.Length > 0)
                {
                    var idField = FindField(row.GetType(), rule.IdField);
                    if (idField == null) { continue; }
                    var id = Convert.ToString(idField.GetValue(row), CultureInfo.InvariantCulture);
                    if (id != rule.Match) { continue; }
                }

                if (SetValue(row, rule))
                {
                    changed++;
                }
            }

            _log.LogInfo(string.Format("{0} [{1}] -> {2} : {3} row(s)",
                rule.Table, rule.Match.Length > 0 ? rule.Match : "*", rule.FieldSpec, changed));
        }

        private bool SetValue(object row, Rule rule)
        {
            string fieldName = rule.FieldSpec;
            int index = -1;
            var bracket = fieldName.IndexOf('[');
            if (bracket >= 0 && fieldName.EndsWith("]"))
            {
                index = int.Parse(fieldName.Substring(bracket + 1, fieldName.Length - bracket - 2));
                fieldName = fieldName.Substring(0, bracket);
            }

            var field = FindField(row.GetType(), fieldName);
            if (field == null) { _log.LogWarning("no field " + fieldName + " on " + row.GetType().Name); return false; }

            var current = field.GetValue(row);

            if (index >= 0)
            {
                var list = current as IList;
                if (list == null) { _log.LogWarning(fieldName + " is not IList"); return false; }
                if (index >= list.Count) { _log.LogWarning(fieldName + " index out of range"); return false; }
                var slotType = list[index] == null ? typeof(string) : list[index].GetType();
                list[index] = Compute(rule.Value, list[index], slotType);
                return true;
            }

            var targetType = field.FieldType;
            var converted = Compute(rule.Value, current, targetType);
            if (converted == null && !targetType.IsValueType) { return false; }
            field.SetValue(row, converted);
            return true;
        }

        /// <summary>
        /// 新值语法：绝对值、*N 乘、+N 加、-N 减、A-B 区间随机。
        /// 字符串与枚举只认绝对值。
        /// </summary>
        private object Compute(string spec, object current, Type type)
        {
            spec = spec.Trim();

            if (type == typeof(string)) { return spec; }
            if (type == typeof(bool)) { return bool.Parse(spec); }
            if (type.IsEnum) { return Enum.Parse(type, spec, true); }

            double cur = current == null ? 0 : Convert.ToDouble(current, CultureInfo.InvariantCulture);
            double num;

            if (spec.Length > 1 && spec[0] == '*')
            {
                num = Convert.ToDouble(spec.Substring(1), CultureInfo.InvariantCulture) * cur;
                return Coerce(num, type);
            }

            if (spec.Length > 1 && spec[0] == '+')
            {
                num = cur + Convert.ToDouble(spec.Substring(1), CultureInfo.InvariantCulture);
                return Coerce(num, type);
            }

            // A-B 是区间；-B 是减法。两种写法都以 '-' 出现，先认区间
            var range = System.Text.RegularExpressions.Regex.Match(spec, @"^(\d+)-(\d+)$");
            if (range.Success)
            {
                int lo = int.Parse(range.Groups[1].Value, CultureInfo.InvariantCulture);
                int hi = int.Parse(range.Groups[2].Value, CultureInfo.InvariantCulture);
                return Coerce(UnityEngine.Random.Range(lo, hi + 1), type);
            }

            if (spec.Length > 1 && spec[0] == '-')
            {
                num = cur - Convert.ToDouble(spec.Substring(1), CultureInfo.InvariantCulture);
                return Coerce(num, type);
            }

            return Convert.ChangeType(spec, type, CultureInfo.InvariantCulture);
        }

        private static object Coerce(double value, Type type)
        {
            if (type == typeof(int)) { return (int)Math.Round(value); }
            if (type == typeof(long)) { return (long)Math.Round(value); }
            if (type == typeof(float)) { return (float)value; }
            if (type == typeof(double)) { return value; }
            return Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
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

        private class Rule
        {
            public string Table;
            public string IdField;
            public string Match;
            public string FieldSpec;
            public string Value;
        }
    }
}
