using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Logging;

namespace MMXR.Shared
{
    /// <summary>
    /// 拆分后的公共日志入口。各插件都写同一个日志源，消息里自带 / 功能前缀，便于一起 grep。
    /// </summary>
    public static class MxLog
    {
        private static ManualLogSource _log;

        public static ManualLogSource Log
        {
            get
            {
                if (_log == null)
                {
                    _log = BepInEx.Logging.Logger.CreateLogSource("MMXR");
                }
                return _log;
            }
        }

        public static void I(string msg)
        {
            try { Log.LogInfo(Stamp(msg)); } catch (Exception) { }
        }

        public static void W(string msg)
        {
            try { Log.LogWarning(Stamp(msg)); } catch (Exception) { }
        }

        public static void E(string msg)
        {
            try { Log.LogError(Stamp(msg)); } catch (Exception) { }
        }

        /// <summary>
        /// 调试构建给每行加「进程启动至今的毫秒数」，用来量启动各段耗时。
        /// Release 编译时整段去掉，日志格式不变。
        /// </summary>
        private static string Stamp(string msg)
        {
#if DEBUG
            return "[" + BootClock.ElapsedMilliseconds + "ms] " + msg;
#else
            return msg;
#endif
        }

#if DEBUG
        private static readonly System.Diagnostics.Stopwatch BootClock = System.Diagnostics.Stopwatch.StartNew();
#endif

        /// <summary>
        /// 临时诊断用。标了 [Conditional("DEBUG")]，Release 编译时调用点整条消失，
        /// 所以排查完不用回头删代码：本机调试走 Debug 构建（<c>deploy.ps1 -DebugBuild</c>）才输出。
        /// 走 Info 而不是 LogDebug：BepInEx 默认 LogLevel 是 Info，LogDebug 会被整段吞掉。
        /// 注意参数仍会被求值检查，别在这里塞有副作用的表达式。
        /// </summary>
        [System.Diagnostics.Conditional("DEBUG")]
        public static void D(string msg)
        {
            try { Log.LogInfo("[dbg] " + msg); } catch (Exception) { }
        }
    }

    /// <summary>
    /// mmxr-tuning.json 的共享读取器。键名与旧版一致，所以老的配置文件不用改。
    ///
    /// 热重载只在 Debug 构建里存在：每秒查一次文件 mtime，变了就重新解析，
    /// 改完存盘一两秒内生效（<c>deploy.ps1 -DebugBuild</c> 编的那套）。
    /// Release 构建只读一次，之后不再碰磁盘；正式包里改这个 json 要重启游戏才生效，
    /// 既没有每秒一次的文件时间戳查询，也不给「运行中改数值」留口子。
    /// </summary>
    public static class MxTuning
    {
        private static readonly Dictionary<string, float> _values = new Dictionary<string, float>();
#if DEBUG
        private static DateTime _stamp = DateTime.MinValue;
        private static float _nextCheck = -1f;
#else
        private static bool _loaded;
#endif

        private static string Path
        {
            get { return System.IO.Path.Combine(Paths.ConfigPath, "mmxr-tuning.json"); }
        }

        public static float Get(string key, float fallback)
        {
            Reload();
            float v;
            return _values.TryGetValue(key, out v) ? v : fallback;
        }

        /// <summary>运行时覆盖某个键（例如 F3 切换小地图实心），不落盘，下次改文件仍以文件为准。</summary>
        public static void SetOverride(string key, float value)
        {
            Reload();
            _values[key] = value;
        }

        public static int GetInt(string key, int fallback)
        {
            return (int)Get(key, fallback);
        }

        /// <summary>
        /// 让下一次 Get 重新读盘。只有一个用途：Release 首次运行时 mmxr-tuning.json 还不存在，
        /// 首次 Reload 会空手而归并就此记住「已读过」；等写模板的一方补出文件后调这里解开，
        /// 否则整个进程的 tuning 会一直停在内置默认值上。
        /// </summary>
        public static void Invalidate()
        {
#if DEBUG
            _nextCheck = -1f;
#else
            _loaded = false;
#endif
        }

        private static void Reload()
        {
#if DEBUG
            // Debug：每秒最多查一次 mtime，文件改了就整份重读
            float now = UnityEngine.Time.unscaledTime;
            if (now < _nextCheck)
            {
                return;
            }
            _nextCheck = now + 1f;
#else
            // Release：整个进程只读一次，之后不再碰磁盘（没有每秒的 mtime 查询，也没有热重载）
            if (_loaded)
            {
                return;
            }
            _loaded = true;
#endif
            try
            {
                string p = Path;
                if (!File.Exists(p))
                {
                    return;
                }
#if DEBUG
                DateTime st = File.GetLastWriteTimeUtc(p);
                if (st == _stamp)
                {
                    return;
                }
                _stamp = st;
#endif
                string text = File.ReadAllText(p);
                _values.Clear();
                foreach (Match m in Regex.Matches(text, "\"([A-Za-z0-9_]+)\"\\s*:\\s*(-?\\d+(?:\\.\\d+)?)"))
                {
                    float v;
                    if (float.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                    {
                        _values[m.Groups[1].Value] = v;
                    }
                }
            }
            catch (Exception e)
            {
                MxLog.W("参数读取失败: " + e.Message);
            }
        }
    }
}
