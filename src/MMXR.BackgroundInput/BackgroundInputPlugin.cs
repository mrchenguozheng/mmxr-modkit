using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using MMXR.Shared;
using UnityEngine;

namespace MMXR.BackgroundInput
{
    /// <summary>
    /// 切到别的窗口之后，游戏照样吃键盘：在浏览器里打字用到的 J，能把标题选单的「继续游戏」点掉。
    ///
    /// 根因是 Application.isFocused 在本作上恒为 true（开着 runInBackground；后台限帧插件最早发现
    /// 这个值连最小化都不变）。于是两处「失焦就停」的判断全部失效：
    ///   1. Rewired 的 ignoreInputWhenAppNotInFocus 实测为 True，但它内部也是拿这个焦点值做判断，形同虚设；
    ///      Rewired 的键盘走全局输入，窗口在后台照样能读到按键；
    ///   2. RewiredStandaloneInputModule 的 m_HasFocus 只在 OnApplicationFocus 回调里更新，同样一直是 true。
    ///
    /// 修法分两层：
    ///   - 每帧把真实前台（GetForegroundWindow 的 pid）喂给 UI 模块的 m_HasFocus；
    ///   - 失焦时直接把 Rewired 的 Keyboard / Mouse 控制器 enabled 置 false，回前台还原原值。
    /// 实测：标题选单上切后台再连按 J 三次，画面不动；回前台按键照常。
    /// </summary>
    [BepInPlugin(MxId.BackgroundInput, "MMXR 后台输入隔离", MxVersion.Value)]
    public class BackgroundInputPlugin : BaseUnityPlugin
    {
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<bool> LogOnce;

        private Harmony _harmony;

        private void Awake()
        {
            MxDeps.RequireShared("MMXR 后台输入隔离", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.BackgroundInput, "MMXR 后台输入隔离", Info.Metadata.Version.ToString(),
                "切到别的窗口后不再响应键鼠");

            Enabled = Config.Bind("后台", "启用", true, "非前台时屏蔽 Rewired 键鼠，并让 UI 模块停止处理输入");
            LogOnce = Config.Bind("后台", "日志", true, "首次生效与前后台切换各记一条");

            _harmony = new Harmony(MxId.BackgroundInput);
            Type module = AccessTools.TypeByName("Rewired.Integration.UnityUI.RewiredStandaloneInputModule");
            if (module == null)
            {
                MxLog.W("后台输入：没找到 RewiredStandaloneInputModule，UI 那层跳过");
            }
            else
            {
                MethodInfo process = AccessTools.Method(module, "Process");
                FieldInfo hasFocus = AccessTools.Field(module, "m_HasFocus");
                if (process == null || hasFocus == null)
                {
                    MxLog.W("后台输入：Process / m_HasFocus 对不上，UI 那层跳过");
                }
                else
                {
                    UiFocusPrefix.HasFocus = hasFocus;
                    _harmony.Patch(process, prefix: new HarmonyMethod(typeof(UiFocusPrefix), nameof(UiFocusPrefix.Prefix)));
                    MxLog.I("后台输入：已挂到 " + module.FullName + ".Process");
                }
            }
            MxLog.I("后台输入：就绪");
        }

        private void Update()
        {
            if (Enabled == null || !Enabled.Value)
            {
                return;
            }
            RewiredInput.Tick();
        }

        private void OnDestroy()
        {
            if (_harmony != null)
            {
                _harmony.UnpatchSelf();
            }
            RewiredInput.Restore();
        }
    }

    /// <summary>把真实前台写进 UI 模块的焦点状态，再让它按自己的逻辑走。</summary>
    internal static class UiFocusPrefix
    {
        internal static FieldInfo HasFocus;

        internal static void Prefix(object __instance)
        {
            if (HasFocus == null || __instance == null)
            {
                return;
            }
            if (BackgroundInputPlugin.Enabled != null && !BackgroundInputPlugin.Enabled.Value)
            {
                return;
            }
            HasFocus.SetValue(__instance, Win.IsOwnForeground());
        }
    }

    /// <summary>Rewired 键鼠控制器的失焦开关。全部走反射，插件不引用 Rewired 程序集。</summary>
    internal static class RewiredInput
    {
        private static object _keyboard;
        private static object _mouse;
        private static PropertyInfo _kbEnabled;
        private static PropertyInfo _mouseEnabled;
        private static float _nextResolve;
        private static bool _muted;
        private static bool _savedKb = true;
        private static bool _savedMouse = true;

        /// <summary>按真实前台切换静音状态；每帧调，内部只在状态变化时动手。</summary>
        internal static void Tick()
        {
            bool bg = !Win.IsOwnForeground();
            if (bg == _muted)
            {
                return;
            }
            if (!Resolve())
            {
                return;
            }
            _muted = bg;
            if (bg)
            {
                _savedKb = Read(_kbEnabled, _keyboard, true);
                _savedMouse = Read(_mouseEnabled, _mouse, true);
                Write(_kbEnabled, _keyboard, false);
                Write(_mouseEnabled, _mouse, false);
                Log("转到后台，已屏蔽 Rewired 键鼠");
            }
            else
            {
                Write(_kbEnabled, _keyboard, _savedKb);
                Write(_mouseEnabled, _mouse, _savedMouse);
                Log("回到前台，已恢复 Rewired 键鼠");
            }
        }

        internal static void Restore()
        {
            if (!_muted)
            {
                return;
            }
            Write(_kbEnabled, _keyboard, _savedKb);
            Write(_mouseEnabled, _mouse, _savedMouse);
            _muted = false;
        }

        private static bool Resolve()
        {
            if (_keyboard != null && _mouse != null)
            {
                return true;
            }
            if (Time.unscaledTime < _nextResolve)
            {
                return false;
            }
            _nextResolve = Time.unscaledTime + 1f;
            try
            {
                Type reInput = AccessTools.TypeByName("Rewired.ReInput");
                if (reInput == null)
                {
                    return false;
                }
                object ctrls = GetProp(reInput, null, "controllers");
                if (ctrls == null)
                {
                    return false;
                }
                _keyboard = GetProp(ctrls.GetType(), ctrls, "Keyboard");
                _mouse = GetProp(ctrls.GetType(), ctrls, "Mouse");
                _kbEnabled = EnabledProp(_keyboard);
                _mouseEnabled = EnabledProp(_mouse);
                return _keyboard != null && _mouse != null && _kbEnabled != null && _mouseEnabled != null;
            }
            catch (Exception e)
            {
                MxLog.W("后台输入：解析 Rewired 控制器失败 " + e.GetType().Name);
                return false;
            }
        }

        private static object GetProp(Type t, object instance, string name)
        {
            for (Type bt = t; bt != null && bt != typeof(object); bt = bt.BaseType)
            {
                PropertyInfo p = bt.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);
                if (p != null)
                {
                    return p.GetValue(instance, null);
                }
            }
            return null;
        }

        private static PropertyInfo EnabledProp(object controller)
        {
            if (controller == null)
            {
                return null;
            }
            for (Type t = controller.GetType(); t != null && t != typeof(object); t = t.BaseType)
            {
                PropertyInfo p = t.GetProperty("enabled", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                if (p != null && p.CanWrite)
                {
                    return p;
                }
            }
            return null;
        }

        private static bool Read(PropertyInfo p, object o, bool fallback)
        {
            try
            {
                return p == null ? fallback : (bool)p.GetValue(o, null);
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        private static void Write(PropertyInfo p, object o, bool value)
        {
            try
            {
                if (p != null && o != null)
                {
                    p.SetValue(o, value, null);
                }
            }
            catch (Exception)
            {
            }
        }

        private static void Log(string msg)
        {
            if (BackgroundInputPlugin.LogOnce != null && BackgroundInputPlugin.LogOnce.Value)
            {
                MxLog.I("后台输入：" + msg);
            }
        }
    }

    /// <summary>真实前台的唯一可靠判据。Application.isFocused 在本作上不可用。</summary>
    internal static class Win
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

        internal static bool IsOwnForeground()
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero)
                {
                    return false;
                }
                uint pid;
                GetWindowThreadProcessId(fg, out pid);
                return pid == (uint)Process.GetCurrentProcess().Id;
            }
            catch (Exception)
            {
                return true;
            }
        }
    }
}
