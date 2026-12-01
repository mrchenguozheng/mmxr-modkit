using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;

namespace MMXR.Dumper
{
    /// <summary>
    /// 运行时把 MasterManager 持有的 45 张表反射导出成 JSON。
    /// 表数据在 resources.assets 里且被剥掉了 typetree，离线读不出来，
    /// 只能等游戏自己加载完再从内存里拿。
    /// </summary>
    [BepInPlugin("mmxr.masterdata.dumper", "MasterData Dumper", "0.1.0")]
    public class DumpPlugin : BaseUnityPlugin
    {
        private ManualLogSource _log;
        private bool _done;
        private int _frame;
        private string _outDir;

        private void Awake()
        {
            _log = Logger;
            _outDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                @"Documents\mmxr-masterdata");
            try { Directory.CreateDirectory(_outDir); } catch { }
            _log.LogInfo("MasterDataDumper awake, out=" + _outDir);
        }

        private void Update()
        {
            if (_done) { return; }
            if (++_frame % 30 != 0) { return; }

            try
            {
                var t = FindType("Mm24f.Core.MasterManager");
                if (t == null) { return; }

                object mgr = GetSingleton(t);
                if (mgr == null) { return; }

                DumpAll(mgr, t);
                _done = true;
                _log.LogInfo("MasterData dump finished -> " + _outDir);
            }
            catch (Exception e)
            {
                _log.LogError("dump failed: " + e);
                _done = true;
            }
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

        private object GetSingleton(Type t)
        {
            // 1) 静态字段持有实例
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

            // 2) 静态属性
            foreach (var p in t.GetProperties(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (!t.IsAssignableFrom(p.PropertyType)) { continue; }
                try
                {
                    var v = p.GetValue(null, null);
                    if (v != null) { return v; }
                }
                catch { }
            }

            // 3) 场景里找（MasterManager 可能是 MonoBehaviour）
            try { return UnityEngine.Object.FindObjectOfType(t); } catch { }
            return null;
        }

        private static List<FieldInfo> AllFields(Type t)
        {
            var list = new List<FieldInfo>();
            for (var cur = t; cur != null && cur != typeof(object); cur = cur.BaseType)
            {
                list.AddRange(cur.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));
            }
            return list;
        }

        private void DumpAll(object mgr, Type t)
        {
            var fields = t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            int count = 0;

            foreach (var f in fields)
            {
                if (!f.Name.StartsWith("_")) { continue; }
                if (f.Name == "_onLoaded" || f.Name == "_completed") { continue; }

                object table = null;
                try { table = f.GetValue(mgr); } catch { continue; }
                if (table == null) { continue; }
                if (table is UnityEngine.Object && !(UnityEngine.Object)table) { continue; }

                var sb = new StringBuilder();
                try
                {
                    WriteValue(sb, table, 0, true);
                }
                catch (Exception e)
                {
                    sb.Clear();
                    sb.Append("\"serialize error: ").Append(Escape(e.Message)).Append("\"");
                }

                var name = f.Name.TrimStart('_');
                File.WriteAllText(Path.Combine(_outDir, name + ".json"), sb.ToString(), new UTF8Encoding(false));
                _log.LogInfo(name + " type=" + table.GetType().FullName + " fields=" + AllFields(table.GetType()).Count + " -> " + sb.Length + " chars");
                count++;
            }

            _log.LogInfo("tables written: " + count);
        }

        private void WriteValue(StringBuilder sb, object o, int depth, bool expand)
        {
            if (o == null) { sb.Append("null"); return; }
            if (depth > 12) { sb.Append("\"...\""); return; }

            var ty = o.GetType();

            if (o is string) { sb.Append('"').Append(Escape((string)o)).Append('"'); return; }
            if (o is bool) { sb.Append(((bool)o) ? "true" : "false"); return; }
            if (o is char) { sb.Append('"').Append(Escape(o.ToString())).Append('"'); return; }
            if (ty.IsEnum) { sb.Append('"').Append(Escape(o.ToString())).Append('"'); return; }
            if (o is float) { sb.Append(FloatText((float)o)); return; }
            if (o is double) { sb.Append(FloatText((double)o)); return; }
            if (ty.IsPrimitive) { sb.Append(o.ToString()); return; }

            if (typeof(UnityEngine.Object).IsAssignableFrom(ty))
            {
                if (!expand)
                {
                    sb.Append('"').Append(Escape(((UnityEngine.Object)o).name)).Append('"');
                    return;
                }
            }

            if (o is IDictionary)
            {
                sb.Append('{');
                bool first = true;
                foreach (DictionaryEntry kv in (IDictionary)o)
                {
                    if (!first) { sb.Append(','); }
                    first = false;
                    sb.Append('"').Append(Escape(Convert.ToString(kv.Key))).Append("\":");
                    WriteValue(sb, kv.Value, depth + 1, false);
                }
                sb.Append('}');
                return;
            }

            if (o is IEnumerable)
            {
                sb.Append('[');
                bool first = true;
                foreach (var item in (IEnumerable)o)
                {
                    if (!first) { sb.Append(','); }
                    first = false;
                    WriteValue(sb, item, depth + 1, false);
                }
                sb.Append(']');
                return;
            }

            sb.Append('{');
            bool firstField = true;
            foreach (var f in AllFields(ty))
            {
                if (f.IsStatic) { continue; }
                if (f.FieldType == typeof(IntPtr) || f.FieldType == typeof(UIntPtr)) { continue; }

                object v;
                try { v = f.GetValue(o); } catch { continue; }

                if (!firstField) { sb.Append(','); }
                firstField = false;
                sb.Append('"').Append(Escape(f.Name)).Append("\":");
                WriteValue(sb, v, depth + 1, false);
            }
            sb.Append('}');
        }

        private static string FloatText(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) { return "null"; }
            var s = v.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            return s;
        }

        private static string Escape(string s)
        {
            if (s == null) { return ""; }
            var sb = new StringBuilder(s.Length);
            foreach (var c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ' || c > '\u007e')
                        {
                            sb.Append("\\u").Append(((int)c).ToString("x4"));
                        }
                        else { sb.Append(c); }
                        break;
                }
            }
            return sb.ToString();
        }
    }
}
