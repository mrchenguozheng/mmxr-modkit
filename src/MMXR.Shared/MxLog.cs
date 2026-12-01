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
            try { Log.LogInfo(msg); } catch (Exception) { }
        }

        public static void W(string msg)
        {
            try { Log.LogWarning(msg); } catch (Exception) { }
        }

        public static void E(string msg)
        {
            try { Log.LogError(msg); } catch (Exception) { }
        }
    }

    /// <summary>
    /// mmxr-tuning.json 的共享热读器：各插件自带静态字段做缓存，每秒查一次文件 mtime，
    /// 变了就重新解析。键名与旧版一致，所以老的配置文件不用改。
    /// </summary>
    public static class MxTuning
    {
        private static readonly Dictionary<string, float> _values = new Dictionary<string, float>();
        private static DateTime _stamp = DateTime.MinValue;
        private static float _nextCheck = -1f;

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

        /// <summary>运行时覆盖某个键（例如 F6 切换小地图实心），不落盘，下次改文件仍以文件为准。</summary>
        public static void SetOverride(string key, float value)
        {
            Reload();
            _values[key] = value;
        }

        public static int GetInt(string key, int fallback)
        {
            return (int)Get(key, fallback);
        }

        private static void Reload()
        {
            float now = UnityEngine.Time.unscaledTime;
            if (now < _nextCheck)
            {
                return;
            }
            _nextCheck = now + 1f;
            try
            {
                string p = Path;
                if (!File.Exists(p))
                {
                    return;
                }
                DateTime st = File.GetLastWriteTimeUtc(p);
                if (st == _stamp)
                {
                    return;
                }
                _stamp = st;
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
