using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using BepInEx;
using BepInEx.Configuration;
using MMXR.Shared;
using UnityEngine;

namespace MMXR.BackgroundFps
{
    /// <summary>
    /// 窗口失去焦点或最小化时把帧率压到设定值，回到前台原样还原。
    ///
    /// 为什么这不影响游戏逻辑：Mm24f.Core.TimeManager 不用 Time.deltaTime，而是每帧读
    /// Time.realtimeSinceStartup 差分，钳在 Time.maximumDeltaTime（0.1 s）后喂 SystemTime / InGameTime。
    /// 降渲染帧率只放大每帧步长，总积分速率不变——前提是帧率 ≥ 10（1 / maximumDeltaTime）。
    /// 低于 10 时步长被截断，游戏时钟与 FixedUpdate 物理一起等比变慢（实测 5 fps 只剩 49% 速率），
    /// 所以配置下限硬夹在 10。
    ///
    /// 另一个硬约束：Unity 在 vSyncCount != 0 时直接忽略 targetFrameRate，所以后台必须先关垂直同步，
    /// 回前台再把进后台那一刻的 vSync / targetFrameRate 原值写回去（本机原版是 vSync=1、target=-1）。
    ///
    /// 判断「后台」不能只看 Application.isFocused：本作开着 runInBackground，这个值连最小化、
    /// 切到浏览器都恒报 true。真正可靠的是 GetForegroundWindow 的进程 id 是否本进程，外加 IsIconic 补最小化。
    ///
    /// 实测（第 36 天夜间场景，20 s 窗口）：前台 60 fps → 1.60 游戏分/真实秒；
    /// 后台最小化 20 fps → 1.58；前台 10 fps → 1.57；5 fps → 0.78。
    /// </summary>
    [BepInPlugin(MxId.BackgroundFps, "MMXR 后台限帧", MxVersion.Value)]
    public class BackgroundFpsPlugin : BaseUnityPlugin
    {
        internal static BackgroundFpsPlugin Instance;

        private const int MinFps = 10;
        private const int MaxFps = 240;
        private const float CheckInterval = 0.2f;

        private ConfigEntry<bool> _enabled;
        private ConfigEntry<int> _backgroundFps;

        private bool _inBackground;
        private bool _limited;
        private int _bgTicks;
        private int _restoreVSync;
        private int _restoreTarget;
        private float _nextCheck;

        private void Awake()
        {
            Instance = this;
            MxDeps.RequireShared("MMXR 后台限帧", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.BackgroundFps, "MMXR 后台限帧", Info.Metadata.Version.ToString(),
                "窗口失焦/最小化时压帧率；游戏时钟、物理与 AI 不受影响");
            MxHotkey.RegisterPassive("MMXR 后台限帧", "bgfps.passive", "后台限帧",
                "MMXR 后台限帧 被动生效，无按键");

            _enabled = Config.Bind("限帧", "启用", true,
                "窗口失去焦点或最小化时限制帧率；回前台自动还原");
            _backgroundFps = Config.Bind("限帧", "后台帧率", 20,
                "后台目标帧率。10 是安全下限：低于 10 时 Time.maximumDeltaTime=0.1 会截断逻辑步长，" +
                "游戏时钟与物理等比变慢（5 fps 实测只剩 49%）。范围 " + MinFps + "~" + MaxFps);

            // 进后台那一刻的引擎状态：退出/停用插件时要还原成它，而不是假定原版就是 vSync=1
            _restoreVSync = QualitySettings.vSyncCount;
            _restoreTarget = Application.targetFrameRate;
            // 初始一律当作前台，交给 Update 的防抖逻辑接管（启动时 Steam 窗口在前，第一秒内就会自己限上）
            _inBackground = false;
            _bgTicks = 0;

            Logger.LogInfo("MMXR 后台限帧 版本 " + Info.Metadata.Version + " 已加载："
                + (_enabled.Value ? "失焦/最小化限 " + Fps() + " fps（安全下限 " + MinFps + "）" : "已关闭"));
        }

        private void OnDestroy()
        {
            try
            {
                Restore();
            }
            catch (Exception)
            {
            }
        }

        /// <summary>焦点变化时立刻复查，不用等下一次轮询。</summary>
        private void OnApplicationFocus(bool hasFocus)
        {
            _nextCheck = 0f;
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextCheck)
            {
                return;
            }
            _nextCheck = Time.unscaledTime + CheckInterval;

            if (!_enabled.Value)
            {
                if (_limited)
                {
                    Restore();
                }
                return;
            }

            string why;
            bool bg = InBackground(out why);
            if (bg)
            {
                _bgTicks++;
            }
            else
            {
                _bgTicks = 0;
            }
            // 后台要连续两次（0.4 s）确认：输入法、通知弹窗这类一闪而过的前台抢占不该触发限帧。
            // 回前台不做防抖，用户切回来就该立刻是满帧。
            bool want = _bgTicks >= 2;
            if (want == _inBackground)
            {
                return;
            }
            _inBackground = want;
            if (want)
            {
                Limit(why);
            }
            else
            {
                Restore();
            }
        }

        /// <summary>
        /// 是否处于后台。Application.isFocused 在本作（runInBackground=true）上几乎恒为 true，
        /// 连最小化、切到浏览器都报 true，不能单独用；真正可靠的是前台窗口的进程 id。
        /// </summary>
        private static bool InBackground(out string why)
        {
            if (!Application.isFocused)
            {
                why = "失焦";
                return true;
            }
            if (!Win.IsOwnForeground())
            {
                why = "失焦";
                return true;
            }
            if (Win.Minimized())
            {
                why = "最小化";
                return true;
            }
            why = "前台";
            return false;
        }

        private int Fps()
        {
            int v = _backgroundFps.Value;
            if (v < MinFps)
            {
                v = MinFps;
            }
            if (v > MaxFps)
            {
                v = MaxFps;
            }
            return v;
        }

        private void Limit(string reason)
        {
            _restoreVSync = QualitySettings.vSyncCount;
            _restoreTarget = Application.targetFrameRate;
            int fps = Fps();
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = fps;
            _limited = true;
            Logger.LogInfo("窗口" + reason + "：限帧 " + fps + "（原 vSync=" + _restoreVSync
                + " target=" + _restoreTarget + "；逻辑按真实时间积分，不受影响）");
        }

        private void Restore()
        {
            if (_limited)
            {
                QualitySettings.vSyncCount = _restoreVSync;
                Application.targetFrameRate = _restoreTarget;
                _limited = false;
                Logger.LogInfo("窗口回前台：还原 vSync=" + _restoreVSync + " target=" + _restoreTarget);
            }
            else
            {
                // 没限过也刷新基线：期间游戏设置面板可能改过 vSync
                _restoreVSync = QualitySettings.vSyncCount;
                _restoreTarget = Application.targetFrameRate;
            }
        }

        /// <summary>前台窗口 / 最小化检测。Process.MainWindowHandle 偶尔取不到，退到 FindWindow(产品名)。</summary>
        private static class Win
        {
            [DllImport("user32.dll")]
            private static extern bool IsIconic(IntPtr hWnd);

            [DllImport("user32.dll")]
            private static extern IntPtr GetForegroundWindow();

            [DllImport("user32.dll")]
            private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

            [DllImport("user32.dll", CharSet = CharSet.Unicode)]
            private static extern IntPtr FindWindow(string cls, string title);

            private static IntPtr _hwnd;
            private static float _nextResolve;

            /// <summary>前台窗口属于本进程。这是唯一可靠的前台判据：isFocused 连切到浏览器都报 true。</summary>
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

            internal static bool Minimized()
            {
                try
                {
                    if (_hwnd == IntPtr.Zero && Time.unscaledTime >= _nextResolve)
                    {
                        _nextResolve = Time.unscaledTime + 5f;
                        _hwnd = Process.GetCurrentProcess().MainWindowHandle;
                        if (_hwnd == IntPtr.Zero)
                        {
                            _hwnd = FindWindow(null, Application.productName);
                        }
                    }
                    return _hwnd != IntPtr.Zero && IsIconic(_hwnd);
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }
    }
}
