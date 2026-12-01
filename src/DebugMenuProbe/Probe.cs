using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;

namespace MMXR.DebugProbe
{
    /// <summary>
    /// 只做一件事：把 Mm24f.DebugMenu 命名空间下的类型结构打到日志里，
    /// 然后尝试自己实例化 DebugSystemMenu 并调 Open()。
    /// 跑一次就够，结果看 BepInEx\LogOutput.log。
    /// </summary>
    [BepInPlugin("mmxr.debugprobe", "Debug Menu Probe", "0.3.0")]
    public class Probe : BaseUnityPlugin
    {
        private ManualLogSource _log;
        private bool _done;
        private int _frame = 999; // 第一帧之后就轮到

        private void Awake()
        {
            _log = Logger;
        }

        private void Update()
        {
            if (_done) { return; }
            if (++_frame % 30 != 0) { return; }

            var t = FindType("Mm24f.Core.MasterManager");
            if (t == null) { return; }
            if (GetSingleton(t) == null) { return; }

            _done = true;

            try { DumpNamespace(); }
            catch (Exception e) { _log.LogError("dump failed: " + e); }

            try { TryOpen(); }
            catch (Exception e) { _log.LogError("open failed: " + e); }
        }

        private void DumpNamespace()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== Mm24f.DebugMenu types ===");

            foreach (var type in AllTypes())
            {
                if (type == null || type.Namespace != "Mm24f.DebugMenu") { continue; }

                sb.AppendLine();
                sb.AppendLine(string.Format("[{0}] base={1} abstract={2} unity={3}",
                    type.Name,
                    type.BaseType != null ? type.BaseType.FullName : "-",
                    type.IsAbstract,
                    typeof(UnityEngine.Object).IsAssignableFrom(type)));

                // 字段：只看本层声明，避免基类噪声
                foreach (var f in type.GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    sb.AppendLine(string.Format("  F {0} {1}{2}", f.FieldType.Name, f.Name, f.IsStatic ? " (static)" : ""));
                }

                var methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                foreach (var m in methods)
                {
                    if (m.IsSpecialName && !m.Name.StartsWith("get_") && !m.Name.StartsWith("set_")) { continue; }
                    var ps = m.GetParameters();
                    var list = new List<string>();
                    foreach (var p in ps) { list.Add(p.ParameterType.Name + " " + p.Name); }
                    sb.AppendLine(string.Format("  M {0} {1}({2})", m.ReturnType.Name, m.Name, string.Join(", ", list.ToArray())));
                }
            }

            _log.LogInfo(sb.ToString());
        }

        private void TryOpen()
        {
            var t = FindType("Mm24f.DebugMenu.DebugSystemMenu");
            if (t == null) { _log.LogWarning("DebugSystemMenu not found"); return; }

            var existing = UnityEngine.Object.FindObjectOfType(t);
            if (existing != null)
            {
                _log.LogInfo("DebugSystemMenu already alive in scene: " + Describe(existing));
                InvokeOpen(t, existing);
                return;
            }

            _log.LogInfo("DebugSystemMenu not in scene, trying to create");

            GameObject go = null;
            Component comp = null;
            try
            {
                go = new GameObject("MMXR_DebugSystemMenu");
                comp = go.AddComponent(t);
            }
            catch (Exception e)
            {
                _log.LogError("AddComponent failed: " + e.GetType().Name + ": " + e.Message);
            }

            if (comp == null)
            {
                _log.LogWarning("create failed, nothing to open");
                if (go != null) { UnityEngine.Object.Destroy(go); }
                return;
            }

            _log.LogInfo("created: " + Describe(comp));
            InvokeOpen(t, comp);
        }

        private void InvokeOpen(Type t, UnityEngine.Object instance)
        {
            var open = t.GetMethod("Open", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (open == null) { _log.LogWarning("no Open method"); return; }

            var ps = open.GetParameters();
            if (ps.Length > 0)
            {
                _log.LogWarning("Open needs " + ps.Length + " arg(s): " + string.Join(", ",
                    Array.ConvertAll(ps, p => p.ParameterType.Name + " " + p.Name)));
                return;
            }

            try
            {
                open.Invoke(instance, null);
                _log.LogInfo("Open() invoked ok");
            }
            catch (TargetInvocationException e)
            {
                var inner = e.InnerException ?? e;
                _log.LogError("Open() threw " + inner.GetType().Name + ": " + inner.Message);
            }
        }

        private string Describe(UnityEngine.Object o)
        {
            if (o == null) { return "null"; }
            var sb = new StringBuilder(o.GetType().Name);
            sb.Append(" active=").Append((o as GameObject) != null ? (o as GameObject).activeSelf.ToString() : "-");
            var behaviours = o as MonoBehaviour;
            if (behaviours != null) { sb.Append(" enabled=").Append(behaviours.enabled); }
            sb.Append(" on=").Append(o.name);
            return sb.ToString();
        }

        private static IEnumerable<Type> AllTypes()
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = asm.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types; }
                catch { continue; }

                if (types == null) { continue; }
                foreach (var t in types) { if (t != null) { yield return t; } }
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
