using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;

namespace MMXR.Shared
{
    /// <summary>一条一次性日志：文本 + 推荐显示整数秒 + 收到这条消息的时间 + 已经过了多久 + 自增序号。</summary>
    public struct MxLogLine
    {
        public string Text;
        /// <summary>推荐显示秒数，已经是 1..8 的整数。</summary>
        public int Seconds;
        /// <summary>收到这条消息的时刻（Time.unscaledTime）。</summary>
        public float Received;
        /// <summary>快照时刻 − Received。</summary>
        public float Age;
        /// <summary>序号：本进程内第几条日志，从 1 开始自增，只增不改（不随时间变化，适合当稳定标记）。</summary>
        public int Seq;
    }

    /// <summary>一条常驻行：key + 文本 + 推荐显示整数秒 + 最后一次写入的时刻 + 已经过了多久。</summary>
    public struct MxPinLine
    {
        public string Key;
        public string Text;
        public int Seconds;
        public float Received;
        public float Age;
    }

    /// <summary>
    /// 插件中心提供的日志接口：任何插件往这里写，不需要引用显示端的 dll。
    ///
    /// 数据层只做三件事：固定容量的循环覆盖缓存、记录每条自己的推荐显示秒数（整数、1..8 夹紧）、
    /// 记录收到时刻。什么时候隐藏、显示几行、怎么排版，全部由显示端（日志回看）自己按 Seconds/Age 决定；
    /// 数据层不按时间删条目，只在容量满了挤掉最旧的，所以显示端关着的时候历史也不会丢。
    ///
    /// 约定：只在 Unity 主线程调用（Update / OnGUI / 协程里）。
    /// </summary>
    public static class MxDiag
    {
        /// <summary>推荐显示秒数的硬上限（整数秒）。</summary>
        public const int SecondsHardMax = 8;

        /// <summary>推荐显示秒数的下限（整数秒），低于它一律按 1 秒处理。</summary>
        public const int SecondsMin = 1;

        /// <summary>一次性日志的固定容量：满了循环覆盖最旧的一条。</summary>
        public const int LogCapacity = 32;

        /// <summary>常驻行的固定容量：满了挤掉最早登记的 key。</summary>
        public const int PinCapacity = 16;

        /// <summary>单条日志的文本长度上限：超出截断并补省略号，进缓存前就截，缓存里不会出现超长字符串。</summary>
        public const int TextLimit = 200;

        private sealed class Entry
        {
            internal string Key;
            internal string Text;
            internal int Seconds;
            internal float Received;
            internal int Stamp;
        }

        private static readonly List<Entry> _logs = new List<Entry>(LogCapacity);
        private static readonly Dictionary<string, Entry> _pins = new Dictionary<string, Entry>(PinCapacity);
        private static readonly object _sync = new object();
        private static int _stamp;

        /// <summary>最近一次写入的文本与时刻，用来掐掉「MxLog 转发 + 调用点自己又写一遍」的重复行。</summary>
        private static string _lastText;
        private static float _lastAt = -100f;
        private static bool _sinkOn;
        private static bool _sinkBusy;

        /// <summary>
        /// 把 BepInEx 日志里所有 MMXR 来源的行也灌进日志缓存，Ctrl+F8 回看就能看到全部，
        /// 不用再去翻 Player.log。重复的（调用点已显式 MxDiag.Log 过同一句）按 0.6 秒窗口去重。
        /// </summary>
        internal static void AttachLogListener()
        {
            if (_sinkOn)
            {
                return;
            }
            _sinkOn = true;
            try
            {
                BepInEx.Logging.Logger.Listeners.Add(new MxLogSink());
            }
            catch (System.Exception)
            {
                _sinkOn = false;
            }
        }

        internal static void Ingest(string level, string text)
        {
            if (string.IsNullOrEmpty(text) || _sinkBusy)
            {
                return;
            }
            _sinkBusy = true;
            try
            {
                Log("[" + level + "] " + text, 4f);
            }
            finally
            {
                _sinkBusy = false;
            }
        }

        /// <summary>BepInEx 日志监听：只收源名以 MMXR 开头的行，别的插件/引擎日志不掺进来。</summary>
        private sealed class MxLogSink : ILogListener
        {
            public void LogEvent(object sender, LogEventArgs e)
            {
                if (e == null)
                {
                    return;
                }
                string src = e.Source == null ? null : e.Source.SourceName;
                if (string.IsNullOrEmpty(src) || !src.StartsWith("MMXR"))
                {
                    return;
                }
                string level = Level(e.Level);
                string text = e.Data == null ? null : e.Data.ToString();
                Ingest(level, text);
            }

            public void Dispose()
            {
            }

            private static string Level(LogLevel l)
            {
                if (l == LogLevel.Error || l == LogLevel.Fatal)
                {
                    return "E";
                }
                if (l == LogLevel.Warning)
                {
                    return "W";
                }
                if (l == LogLevel.Debug)
                {
                    return "D";
                }
                return "I";
            }
        }

        /// <summary>追加一条一次性日志；seconds 是推荐显示秒数，小数向上取整后夹到 [1, 8]。</summary>
        public static void Log(string text, float seconds = SecondsHardMax)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            lock (_sync)
            {
                // 同一句话短时间重复（日志转发和调用点显式写入撞车）只留一条
                if (text == _lastText && Time.unscaledTime - _lastAt < 0.6f)
                {
                    return;
                }
                _lastText = text;
                _lastAt = Time.unscaledTime;
                _logs.Add(NewEntry(null, text, seconds));
                // 固定容量：超了就挤掉最旧的，等于循环覆盖
                while (_logs.Count > LogCapacity)
                {
                    _logs.RemoveAt(0);
                }
            }
        }

        /// <summary>按 key 覆盖式写常驻行，同一个 key 不会堆出多行。</summary>
        public static void Set(string key, string text, float seconds = 5f)
        {
            if (string.IsNullOrEmpty(key))
            {
                Log(text, seconds);
                return;
            }
            lock (_sync)
            {
                Entry e = _pins.ContainsKey(key) ? _pins[key] : null;
                if (e == null)
                {
                    e = NewEntry(key, text, seconds);
                    _pins[key] = e;
                    TrimPins();
                }
                else
                {
                    e.Text = Trim(text);
                    e.Seconds = NormalizeSeconds(seconds, key);
                    e.Received = Time.unscaledTime;
                }
            }
        }

        public static void Clear(string key)
        {
            lock (_sync)
            {
                _pins.Remove(key);
            }
        }

        public static void ClearAll()
        {
            lock (_sync)
            {
                _logs.Clear();
                _pins.Clear();
            }
        }

        /// <summary>按登记顺序返回全部常驻行；是否还该显示由显示端按 Age 与 Seconds 判断。</summary>
        public static List<MxPinLine> SnapshotPins(float now)
        {
            List<MxPinLine> result = new List<MxPinLine>();
            lock (_sync)
            {
                List<Entry> alive = new List<Entry>(_pins.Values);
                alive.Sort(delegate (Entry a, Entry b) { return a.Stamp - b.Stamp; });
                for (int i = 0; i < alive.Count; i++)
                {
                    Entry src = alive[i];
                    result.Add(new MxPinLine
                    {
                        Key = src.Key,
                        Text = src.Text,
                        Seconds = src.Seconds,
                        Received = src.Received,
                        Age = now - src.Received
                    });
                }
            }
            return result;
        }

        /// <summary>返回全部一次性日志（最旧在前）；过期与否由显示端判断。</summary>
        public static List<MxLogLine> SnapshotLogs(float now)
        {
            List<MxLogLine> result = new List<MxLogLine>();
            lock (_sync)
            {
                for (int i = 0; i < _logs.Count; i++)
                {
                    Entry src = _logs[i];
                    result.Add(new MxLogLine
                    {
                        Text = src.Text,
                        Seconds = src.Seconds,
                        Received = src.Received,
                        Age = now - src.Received,
                        Seq = src.Stamp
                    });
                }
            }
            return result;
        }

        /// <summary>当前缓存里的行数（不代表都还没过期），显示端可用来决定要不要露头。</summary>
        public static int Count
        {
            get
            {
                lock (_sync)
                {
                    return _logs.Count + _pins.Count;
                }
            }
        }

        private static Entry NewEntry(string key, string text, float seconds)
        {
            _stamp++;
            Entry e = new Entry();
            e.Key = key;
            e.Text = Trim(text);
            e.Seconds = NormalizeSeconds(seconds, key);
            e.Received = Time.unscaledTime;
            e.Stamp = _stamp;
            return e;
        }

        /// <summary>文本长度规整：超过 TextLimit 截到 TextLimit - 1 个字，末尾补一个省略号。</summary>
        private static string Trim(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= TextLimit)
            {
                return text;
            }
            return text.Substring(0, TextLimit - 1) + "…";
        }

        /// <summary>
        /// 秒数规整：小数向上取整，再夹到 [1, 8]。
        /// 负数/0 也被夹成 1；同时写一条警告，方便回头改调用点。
        /// </summary>
        private static int NormalizeSeconds(float seconds, string key)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds))
            {
                MxLog.W("MxDiag 秒数非法（" + seconds + "），按 " + SecondsMin + " 秒处理：" + key);
                return SecondsMin;
            }
            int rounded = Mathf.CeilToInt(seconds);
            if (seconds < SecondsMin && key != null)
            {
                MxLog.W("MxDiag 推荐秒数 " + seconds + " 低于下限，按 " + SecondsMin + " 秒处理：" + key);
            }
            if (rounded < SecondsMin)
            {
                rounded = SecondsMin;
            }
            if (rounded > SecondsHardMax)
            {
                rounded = SecondsHardMax;
            }
            return rounded;
        }

        /// <summary>常驻行按固定容量淘汰最早登记的那个 key。</summary>
        private static void TrimPins()
        {
            while (_pins.Count > PinCapacity)
            {
                string oldest = null;
                int oldestStamp = int.MaxValue;
                foreach (KeyValuePair<string, Entry> kv in _pins)
                {
                    if (kv.Value.Stamp < oldestStamp)
                    {
                        oldestStamp = kv.Value.Stamp;
                        oldest = kv.Key;
                    }
                }
                if (oldest == null)
                {
                    return;
                }
                _pins.Remove(oldest);
            }
        }
    }
}
