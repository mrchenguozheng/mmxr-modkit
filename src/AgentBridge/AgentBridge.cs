using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using BepInEx;
using BepInEx.Logging;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MMXR.AgentBridge
{
    /// <summary>
    /// 进程内的"眼睛 + 手"。外部往 bridge\cmd.txt 写命令，插件执行后把结果追加到 bridge\out.txt，
    /// 截图落在 bridge\shots\。这样不需要往游戏进程注入真实键鼠（那条路被 UIPI 拦死），
    /// 直接在进程内用 EventSystem 派发点击、用反射调 MenuCursor。
    ///
    /// 命令（一行一条，# 开头为注释）：
    ///   shot &lt;name&gt;                 截图到 shots\&lt;name&gt;.png
    ///   click &lt;x&gt; &lt;y&gt;               屏幕坐标点击（左上原点）
    ///   cursor up|down|left|right|decide|cancel
    ///   state                        当前光标、四向目标、可见按钮提示文案
    ///   panels                       列出带 MenuCursorTarget 的可见面板
    ///   invoke &lt;Type&gt; &lt;Method&gt;      反射调无参方法
    ///   say &lt;text&gt;                   打标记
    /// </summary>
    [BepInPlugin("mmxr.agentbridge", "DEV_AgentBridge", "0.1.0")]
    public class Plugin : BaseUnityPlugin
    {
        private const string Root = @"C:\My\Modding Projects\Metal Max Xeno Reborn Modding\bridge";
        private const string CmdPath = Root + @"\cmd.txt";
        private const string OutPath = Root + @"\out.txt";
        private const string ShotDir = Root + @"\shots";
        private const string DumpDir = Root + @"\dumps";

        private DateTime _stamp;
        private float _pendingAt = -1f;
        private bool _busy;
        private bool _keysApplied;
        private float _keysNextAt;
        private static ManualLogSource _log;

        private void Awake()
        {
            _log = Logger;
            Directory.CreateDirectory(Root);
            Directory.CreateDirectory(ShotDir);
            Directory.CreateDirectory(DumpDir);
            _log.LogInfo("bridge watching " + CmdPath);
            StartServer();
        }

        private void Update()
        {
            // TCP 那边投递过来的命令优先处理，仍然走同一个 Run 协程
            if (!_busy)
            {
                string pending;
                lock (_lock) { pending = _inject; _inject = null; }
                if (pending != null) { _busy = true; StartCoroutine(Run(pending, true)); return; }
            }

            if (_busy) { return; }

            // 启动重放：等 Rewired 初始化完成后再套用 mmxr_keys.txt
            if (!_keysApplied && Time.unscaledTime >= _keysNextAt)
            {
                _keysNextAt = Time.unscaledTime + 0.5f;
                TryApplyKeyOverrides();
            }

            try
            {
                if (!File.Exists(CmdPath)) { return; }
                var st = File.GetLastWriteTimeUtc(CmdPath);

                // 外部写文件是流式的，写完之前读会只拿到前几行。发现改动先记时，
                // 等 150ms 不再变化再读。
                if (st != _stamp) { _stamp = st; _pendingAt = Time.unscaledTime; return; }
                if (_pendingAt < 0f) { return; }
                if (Time.unscaledTime - _pendingAt < 0.15f) { return; }
                _pendingAt = -1f;

                var text = File.ReadAllText(CmdPath);
                File.WriteAllText(CmdPath, "");
                if (string.IsNullOrWhiteSpace(text)) { return; }

                _busy = true;
                StartCoroutine(Run(text));
            }
            catch (Exception e)
            {
                _log.LogError("bridge poll: " + e.GetType().Name + ": " + e.Message);
                _busy = false;
            }
        }

        private IEnumerator Run(string text, bool socket = false)
        {
            lock (_lock) { _cap = socket ? new StringBuilder() : null; }
            _shotJpg = false;

            var trimmed = text.Trim();
            if (trimmed.Length > 0 && trimmed[0] == '{')
            {
                // JSON 模式，schema v1（见 docs/bridge-protocol.md）
                yield return RunJson(trimmed);
            }
            else
            {
                var lines = text.Replace("\r\n", "\n").Split('\n');
                Say("=== run " + DateTime.Now.ToString("HH:mm:ss") + " ===");

                foreach (var raw in lines)
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#') { continue; }
                    yield return Exec(line);
                }

                Say("=== done ===");
            }

            _busy = false;

            if (socket)
            {
                lock (_lock) { _lastResp = _cap == null ? "" : _cap.ToString(); _cap = null; }
                _doneEvt.Set();
            }
        }

        // ---------- JSON 模式（schema v1） ----------
        // 请求体首字符是 { 时按 JSON 解析，回包也是 JSON。完整约定见 docs/bridge-protocol.md。
        // 内部仍复用文本命令（LineOf 把 JSON 字段拼回命令行），文本模式的输出逐字进 result.text。

        [Serializable]
        public class BridgeCmdReq
        {
            public string cmd;
            public string name;
            public string dir;
            public string prefix;
            public string kw;
            public string type;
            public string method;
            public string text;
            public int x = int.MinValue;
            public int y = int.MinValue;
            public int max;
            public float sec;
            public bool b64;
            public bool jpg;
            public bool png;
        }

        [Serializable]
        public class BridgeBatchReq
        {
            public int v;
            public string id;
            public int timeout_ms;
            public List<BridgeCmdReq> commands;
        }

        private static string _failCode;
        private static string _failMsg;

        /// <summary>本次 shot 是否输出 jpg（JSON 的 jpg/b64 触发，文本模式恒为 png）。</summary>
        private static bool _shotJpg;

        // 极简 JSON 读取：schema 是固定的，不引外部库也不依赖 JsonUtility 的字段限制。
        // 只做"取顶层某个 key 的值 / 取对象数组里的每个对象 / 读对象里的标量"这三件事。

        private static BridgeBatchReq ParseReq(string body)
        {
            var r = new BridgeBatchReq();
            r.v = GetInt(body, "v", 1);
            r.id = GetStr(body, "id");
            r.timeout_ms = GetInt(body, "timeout_ms", 0);
            r.commands = new List<BridgeCmdReq>();

            var arr = ExtractArray(body, "commands");
            if (arr == null) { return r; }

            foreach (var o in SplitObjects(arr))
            {
                var c = new BridgeCmdReq();
                c.cmd = GetStr(o, "cmd");
                c.name = GetStr(o, "name");
                c.dir = GetStr(o, "dir");
                c.prefix = GetStr(o, "prefix");
                c.kw = GetStr(o, "kw");
                c.type = GetStr(o, "type");
                c.method = GetStr(o, "method");
                c.text = GetStr(o, "text");
                c.x = GetInt(o, "x", int.MinValue);
                c.y = GetInt(o, "y", int.MinValue);
                c.max = GetInt(o, "max", 0);
                c.sec = (float)GetNum(o, "sec", 0);
                c.b64 = GetBool(o, "b64");
                c.jpg = GetBool(o, "jpg");
                c.png = GetBool(o, "png");
                r.commands.Add(c);
            }

            return r;
        }

        /// <summary>i 指向引号，返回该字符串之后的位置。</summary>
        private static int SkipString(string s, int i)
        {
            i++;
            while (i < s.Length)
            {
                if (s[i] == '\\') { i += 2; continue; }
                if (s[i] == '"') { return i + 1; }
                i++;
            }
            return s.Length;
        }

        /// <summary>i 指向 [ 或 {，返回与之配对的闭括号下标；找不到 -1。</summary>
        private static int MatchBracket(string s, int i)
        {
            var open = s[i];
            var close = open == '[' ? ']' : '}';
            var depth = 0;
            while (i < s.Length)
            {
                var ch = s[i];
                if (ch == '"') { i = SkipString(s, i); continue; }
                if (ch == open) { depth++; }
                else if (ch == close) { depth--; if (depth == 0) { return i; } }
                i++;
            }
            return -1;
        }

        /// <summary>找到 "key": 之后第一个非空白字符的位置；找不到 -1。</summary>
        private static int FindKey(string s, string key)
        {
            var pat = "\"" + key + "\"";
            var p = s.IndexOf(pat, StringComparison.Ordinal);
            if (p < 0) { return -1; }
            var q = p + pat.Length;
            while (q < s.Length && char.IsWhiteSpace(s[q])) { q++; }
            if (q < s.Length && s[q] == ':') { q++; }
            while (q < s.Length && char.IsWhiteSpace(s[q])) { q++; }
            return q < s.Length ? q : -1;
        }

        private static string GetStr(string s, string key)
        {
            var i = FindKey(s, key);
            if (i < 0 || s[i] != '"') { return null; }

            var sb = new StringBuilder();
            i++;
            while (i < s.Length)
            {
                var ch = s[i];
                if (ch == '\\' && i + 1 < s.Length)
                {
                    var n = s[i + 1];
                    switch (n)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'u':
                            if (i + 5 < s.Length)
                            {
                                int code;
                                if (int.TryParse(s.Substring(i + 2, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                {
                                    sb.Append((char)code);
                                    i += 6;
                                    continue;
                                }
                            }
                            sb.Append(n);
                            break;
                        default: sb.Append(n); break;
                    }
                    i += 2;
                    continue;
                }
                if (ch == '"') { return sb.ToString(); }
                sb.Append(ch);
                i++;
            }
            return sb.ToString();
        }

        private static double GetNum(string s, string key, double def)
        {
            var i = FindKey(s, key);
            if (i < 0 || s[i] == '"') { return def; }

            var j = i;
            while (j < s.Length)
            {
                var ch = s[j];
                if (char.IsDigit(ch) || ch == '-' || ch == '+' || ch == '.' || ch == 'e' || ch == 'E') { j++; continue; }
                break;
            }
            if (j == i) { return def; }

            double v;
            return double.TryParse(s.Substring(i, j - i), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : def;
        }

        private static int GetInt(string s, string key, int def)
        {
            return (int)GetNum(s, key, def);
        }

        private static bool GetBool(string s, string key)
        {
            var i = FindKey(s, key);
            return i >= 0 && i + 4 <= s.Length && s.Substring(i, 4) == "true";
        }

        /// <summary>取 "key": [...] 的数组原文（含方括号）；找不到返回 null。</summary>
        private static string ExtractArray(string s, string key)
        {
            var i = FindKey(s, key);
            if (i < 0 || s[i] != '[') { return null; }
            var e = MatchBracket(s, i);
            return e < 0 ? null : s.Substring(i, e - i + 1);
        }

        /// <summary>把 "[{..},{..}]" 切成一个个 "{..}"。</summary>
        private static List<string> SplitObjects(string arr)
        {
            var list = new List<string>();
            var i = 0;
            while (i < arr.Length)
            {
                if (arr[i] == '{')
                {
                    var e = MatchBracket(arr, i);
                    if (e < 0) { break; }
                    list.Add(arr.Substring(i, e - i + 1));
                    i = e + 1;
                    continue;
                }
                i++;
            }
            return list;
        }

        private IEnumerator RunJson(string body)
        {
            var t0 = DateTime.Now;

            BridgeBatchReq req = null;
            try { req = ParseReq(body); }
            catch (Exception e) { _log.LogWarning("bridge json parse: " + e.GetType().Name + ": " + e.Message); }

            var streaming = _live != null;

            if (req == null || req.commands == null || req.commands.Count == 0)
            {
                var ms0 = (int)(DateTime.Now - t0).TotalMilliseconds;
                if (streaming)
                {
                    EmitEvent("{\"ev\":\"end\",\"ok\":false,\"elapsed_ms\":" + ms0 +
                              ",\"error\":{\"code\":\"BAD_REQUEST\",\"message\":\"invalid json or empty commands\"}}");
                }
                else
                {
                    JsonEmit(JsonError(req == null ? null : req.id, "BAD_REQUEST",
                                       "invalid json or empty commands", ms0));
                }
                yield break;
            }

            if (streaming)
            {
                EmitEvent("{\"ev\":\"begin\",\"v\":1,\"id\":" + Q(req.id) + ",\"count\":" + req.commands.Count + "}");
            }

            var results = new List<string>();
            var allOk = true;
            var aborted = false;
            var index = 0;

            foreach (var c in req.commands)
            {
                var name = (c == null || c.cmd == null) ? "" : c.cmd.Trim().ToLowerInvariant();
                string errCode = "UNKNOWN_CMD";
                string errMsg = "unknown cmd: " + name;
                var line = c == null ? null : LineOf(c, out errCode, out errMsg);

                if (line == null)
                {
                    allOk = false;
                    var j0 = JsonResult(name, false, errMsg, null, errCode, errMsg);
                    if (streaming)
                    {
                        if (!EmitEvent(AsEvent(index, j0))) { aborted = true; break; }
                    }
                    else { results.Add(j0); }
                    index++;
                    continue;
                }

                var before = _cap.Length;
                _shotJpg = c != null && (c.jpg || (c.b64 && !c.png));
                yield return Exec(line);
                var seg = _cap.ToString(before, _cap.Length - before).Trim();
                var ok = _failCode == null;
                if (!ok) { allOk = false; }

                string shotPath = null;
                var data = ok ? DataOf(name, seg, out shotPath) : null;
                if (ok && c != null && c.b64 && shotPath != null) { data = AddB64(data, shotPath); }

                var j = JsonResult(name, ok, seg, data, ok ? null : _failCode, ok ? null : _failMsg);

                if (streaming)
                {
                    if (!EmitEvent(AsEvent(index, j))) { aborted = true; break; }
                }
                else { results.Add(j); }
                index++;
            }

            var ms = (int)(DateTime.Now - t0).TotalMilliseconds;

            if (streaming)
            {
                EmitEvent("{\"ev\":\"end\",\"ok\":" + ((allOk && !aborted) ? "true" : "false")
                          + ",\"elapsed_ms\":" + ms
                          + ",\"count\":" + index
                          + (aborted ? ",\"aborted\":true" : "")
                          + "}");
                yield break;
            }

            var sb = new StringBuilder();
            sb.Append("{\"v\":1,\"id\":");
            JsonStr(sb, req.id);
            sb.Append(",\"ok\":").Append(allOk ? "true" : "false");
            sb.Append(",\"elapsed_ms\":").Append(ms);
            sb.Append(",\"results\":[").Append(string.Join(",", results.ToArray()));
            sb.Append("],\"error\":null}");
            JsonEmit(sb.ToString());
        }

        /// <summary>把一条 result 对象包成流式事件行（补 ev 和序号）。</summary>
        private static string AsEvent(int index, string resultJson)
        {
            return "{\"ev\":\"result\",\"i\":" + index + "," + resultJson.Substring(1);
        }

        /// <summary>往流式连接写一行事件；返回 false 表示对端已断开（调用方应中止本批）。</summary>
        private bool EmitEvent(string json)
        {
            NetworkStream ns;
            lock (_lock) { ns = _live; }
            if (ns == null) { return false; }

            try
            {
                // 对端已经关掉时，第一次写往往还能进内核缓冲，看起来"成功"。
                // 先用非阻塞 Poll 探一下：可读且没有数据，就是对端发了 FIN。
                var sock = _liveClient == null ? null : _liveClient.Client;
                if (sock != null && sock.Poll(0, SelectMode.SelectRead) && sock.Available == 0)
                {
                    lock (_lock) { _live = null; }
                    return false;
                }

                var bytes = Encoding.UTF8.GetBytes(json + "\n");
                ns.Write(bytes, 0, bytes.Length);
                ns.Flush();
                return true;
            }
            catch
            {
                lock (_lock) { _live = null; }
                return false;
            }
        }

        /// <summary>JSON 命令 → 等价的文本命令行；返回 null 时 errCode/errMsg 说明原因。</summary>
        private static string LineOf(BridgeCmdReq c, out string errCode, out string errMsg)
        {
            errCode = null;
            errMsg = null;
            var cmd = c.cmd.Trim().ToLowerInvariant();
            switch (cmd)
            {
                case "shot": return "shot " + (string.IsNullOrEmpty(c.name) ? "" : c.name);
                case "click":
                    if (c.x == int.MinValue || c.y == int.MinValue)
                    {
                        errCode = "BAD_ARGS";
                        errMsg = "click needs x and y";
                        return null;
                    }
                    return "click " + c.x + " " + c.y;
                case "cursor": return "cursor " + (string.IsNullOrEmpty(c.dir) ? "state" : c.dir);
                case "call": return "call " + (c.name ?? "");
                case "gfx": return "gfx " + (c.name ?? "");
                case "visual": return "visual " + (c.name ?? "");
                case "export": return "export " + (c.name ?? "");
                case "time": return "time " + (c.name ?? "");
                case "state":
                case "panels":
                case "rects":
                case "gbox":
                case "scene":
                    return cmd;
                case "tree":
                case "ui":
                case "sub":
                    {
                        var s = cmd + " " + (string.IsNullOrEmpty(c.name) ? cmd : c.name);
                        if (c.max > 0) { s += " " + c.max; }
                        if (!string.IsNullOrEmpty(c.prefix)) { s += " " + c.prefix; }
                        return s;
                    }
                case "texts":
                    {
                        var s = "texts " + (string.IsNullOrEmpty(c.name) ? "texts" : c.name);
                        if (!string.IsNullOrEmpty(c.prefix)) { s += " " + c.prefix; }
                        return s;
                    }
                case "find":
                    if (string.IsNullOrEmpty(c.kw))
                    {
                        errCode = "BAD_ARGS";
                        errMsg = "find needs kw";
                        return null;
                    }
                    return "find " + c.kw;
                case "invoke":
                    if (string.IsNullOrEmpty(c.type) || string.IsNullOrEmpty(c.method))
                    {
                        errCode = "BAD_ARGS";
                        errMsg = "invoke needs type and method";
                        return null;
                    }
                    return "invoke " + c.type + " " + c.method;
                case "wait":
                    return "wait " + (c.sec > 0 ? c.sec.ToString("0.###", CultureInfo.InvariantCulture) : "0.5");
                case "rebind":
                    if (string.IsNullOrEmpty(c.name) || string.IsNullOrEmpty(c.text))
                    {
                        errCode = "BAD_ARGS";
                        errMsg = "rebind needs name (action) and text (key)";
                        return null;
                    }
                    return "rebind " + c.name + " " + c.text;
                case "unbind":
                    if (string.IsNullOrEmpty(c.name) || string.IsNullOrEmpty(c.text))
                    {
                        errCode = "BAD_ARGS";
                        errMsg = "unbind needs name (action) and text (key)";
                        return null;
                    }
                    return "unbind " + c.name + " " + c.text;
                case "setkey":
                    if (string.IsNullOrEmpty(c.name) || string.IsNullOrEmpty(c.text))
                    {
                        errCode = "BAD_ARGS";
                        errMsg = "setkey needs name (action) and text (key)";
                        return null;
                    }
                    return "setkey " + c.name + " " + c.text;
                case "say":
                    return "say " + (c.text ?? "");
                default:
                    errCode = "UNKNOWN_CMD";
                    errMsg = "unknown cmd: " + cmd;
                    return null;
            }
        }

        /// <summary>从文本输出里抽出结构化 data，只有 shot / click 有；抽不出就返回 null。
        /// shotPath 顺带回传截图在磁盘上的真实路径（已反转义），给 b64 内嵌用。</summary>
        private static string DataOf(string cmd, string seg, out string shotPath)
        {
            shotPath = null;
            try
            {
                if (cmd == "shot")
                {
                    var m = Regex.Match(seg, @"shot (.+) \((\d+)x(\d+)\)");
                    if (!m.Success) { return null; }
                    shotPath = Unescape(m.Groups[1].Value);
                    return "{\"path\":" + Q(m.Groups[1].Value)
                         + ",\"width\":" + m.Groups[2].Value
                         + ",\"height\":" + m.Groups[3].Value + "}";
                }

                if (cmd == "click")
                {
                    var m = Regex.Match(seg, @"click (\d+),(\d+) -> (.+) \((\d+) hits\)");
                    if (!m.Success) { return null; }
                    return "{\"path\":" + Q(m.Groups[3].Value)
                         + ",\"hit_count\":" + m.Groups[4].Value + "}";
                }
            }
            catch { }
            return null;
        }

        /// <summary>把 data 对象补一个 img_b64 字段（截图不落盘也能直接拿图，仅客户端显式要求时）。</summary>
        private static string AddB64(string data, string path)
        {
            try
            {
                if (data == null || data.Length < 2) { return data; }
                var b64 = Convert.ToBase64String(File.ReadAllBytes(path));
                var mime = _shotJpg ? "image/jpeg" : "image/png";
                return data.Substring(0, data.Length - 1)
                     + ",\"img_b64\":\"" + b64 + "\""
                     + ",\"mime\":\"" + mime + "\"}";
            }
            catch { return data; }
        }

        /// <summary>JSON 字符串反转义（只要够处理路径和常规转义）。</summary>
        private static string Unescape(string s)
        {
            var sb = new StringBuilder(s.Length);
            for (var i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    var n = s[i + 1];
                    if (n == '\\' || n == '"' || n == '/') { sb.Append(n); i++; continue; }
                    if (n == 'n') { sb.Append('\n'); i++; continue; }
                    if (n == 'r') { sb.Append('\r'); i++; continue; }
                    if (n == 't') { sb.Append('\t'); i++; continue; }
                }
                sb.Append(s[i]);
            }
            return sb.ToString();
        }

        private static string Q(string s)
        {
            var sb = new StringBuilder();
            JsonStr(sb, s);
            return sb.ToString();
        }

        private static string JsonResult(string cmd, bool ok, string text, string data, string code, string msg)
        {
            var sb = new StringBuilder();
            sb.Append("{\"cmd\":");
            JsonStr(sb, cmd);
            sb.Append(",\"ok\":").Append(ok ? "true" : "false");
            sb.Append(",\"text\":");
            JsonStr(sb, text);
            sb.Append(",\"data\":").Append(data ?? "null");
            sb.Append(",\"error\":");
            if (ok) { sb.Append("null"); }
            else
            {
                sb.Append("{\"code\":");
                JsonStr(sb, code ?? "EXCEPTION");
                sb.Append(",\"message\":");
                JsonStr(sb, msg ?? "");
                sb.Append('}');
            }
            sb.Append('}');
            return sb.ToString();
        }

        private static string JsonError(string id, string code, string msg, int ms)
        {
            var sb = new StringBuilder();
            sb.Append("{\"v\":1,\"id\":");
            JsonStr(sb, id);
            sb.Append(",\"ok\":false,\"elapsed_ms\":").Append(ms);
            sb.Append(",\"results\":[],\"error\":{\"code\":");
            JsonStr(sb, code);
            sb.Append(",\"message\":");
            JsonStr(sb, msg);
            sb.Append("}}");
            return sb.ToString();
        }

        /// <summary>从原始请求里抠出 id，供整批级报错回传。</summary>
        private static string PeekId(string raw)
        {
            try
            {
                var m = Regex.Match(raw ?? "", "\"id\"\\s*:\\s*\"([^\"]*)\"");
                return m.Success ? m.Groups[1].Value : null;
            }
            catch { return null; }
        }

        private static void JsonStr(StringBuilder sb, string s)
        {
            if (s == null) { sb.Append("null"); return; }
            sb.Append('"');
            foreach (var ch in s)
            {
                switch (ch)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (ch < ' ') { sb.Append("\\u").Append(((int)ch).ToString("x4")); }
                        else { sb.Append(ch); }
                        break;
                }
            }
            sb.Append('"');
        }

        /// <summary>JSON 模式下把整批响应顶掉 _cap（socket 回包就取这个），文件模式直接打印。</summary>
        private void JsonEmit(string json)
        {
            if (_cap != null) { _cap.Length = 0; _cap.Append(json); }
            else { Say(json); }
        }

        /// <summary>命令失败：设错误码并照旧打印，好让文本模式与 JSON 模式共用一套判定。</summary>
        private static void Fail(string code, string msg)
        {
            _failCode = code;
            _failMsg = msg;
            Say(msg);
        }

        // ---------- TCP 通道（127.0.0.1:7391） ----------
        // 客户端把命令发过来，以 <<<END>>> 结尾；插件在主线程跑完这一批后，把整段输出原样回包。
        // 走 socket 是为了不再靠 out.txt 轮询拿结果，也避免多行命令被截断。

        private const int Port = 7391;
        /// <summary>同时在线的连接上限。工具和脚本都是「连上—发一条—读回包—断开」，两条足够，多一条防卡。</summary>
        private const int MaxConn = 2;
        private const string EndMark = "<<<END>>>";

        private static readonly object _lock = new object();
        private static string _inject;
        private static string _lastResp;
        private static StringBuilder _cap;
        private static readonly AutoResetEvent _doneEvt = new AutoResetEvent(false);
        private static TcpListener _listener;

        // 连接槽：accept 之后必须拿到一个才服务，拿不到就掐断，避免线程池被无上限的连接堆满
        private static readonly SemaphoreSlim _connSlots = new SemaphoreSlim(MaxConn, MaxConn);
        private static int _conns;
        // 同一时刻只允许一条请求在途；_inject 是单槽，两条同时投递会互相覆盖回包
        private static bool _inFlight;

        /// <summary>流式回包通道：非 null 时主线程逐条命令往这条连接写事件行。</summary>
        private static NetworkStream _live;
        private static TcpClient _liveClient;

        private void StartServer()
        {
            var t = new Thread(() =>
            {
                try
                {
                    var l = new TcpListener(IPAddress.Loopback, Port);
                    l.Start();
                    _listener = l;
                    _log.LogInfo("tcp bridge listening 127.0.0.1:" + Port);
                    while (true)
                    {
                        var client = l.AcceptTcpClient();
                        ThreadPool.QueueUserWorkItem(delegate { ServeOnce(client); });
                    }
                }
                catch (Exception e)
                {
                    _log.LogError("tcp bridge died: " + e.GetType().Name + ": " + e.Message);
                }
            });
            t.IsBackground = true;
            t.Name = "MMXR-Bridge-TCP";
            t.Start();
        }

        private void ServeOnce(TcpClient client)
        {
            NetworkStream ns = null;

            // 连接槽：等 2 秒还拿不到就拒收，客户端会读到 EOF，不会把线程池拖住
            if (!_connSlots.Wait(2000))
            {
                try { client.Close(); } catch { }
                _log.LogWarning("tcp: 连接已满 " + MaxConn + " 条，拒收一条");
                return;
            }
            var live = Interlocked.Increment(ref _conns);
            if (live > 1) { _log.LogInfo("tcp: 并发连接 " + live + "/" + MaxConn); }

            try
            {
                client.NoDelay = true;
                ns = client.GetStream();

                var sb = new StringBuilder();
                var buf = new byte[4096];
                while (true)
                {
                    var n = ns.Read(buf, 0, buf.Length);
                    if (n <= 0) { break; }
                    sb.Append(Encoding.UTF8.GetString(buf, 0, n));
                    if (sb.ToString().IndexOf(EndMark, StringComparison.Ordinal) >= 0) { break; }
                    if (sb.Length > (1 << 20)) { break; }
                }

                var all = sb.ToString();
                var idx = all.IndexOf(EndMark, StringComparison.Ordinal);
                var cmd = (idx >= 0 ? all.Substring(0, idx) : all).Trim();

                var isJson = cmd.Length > 0 && cmd[0] == '{';
                var reqId = isJson ? PeekId(cmd) : null;

                if (cmd.Length == 0)
                {
                    Reply(ns, isJson ? JsonError(reqId, "BAD_REQUEST", "empty request", 0) : "empty");
                    return;
                }

                // JSON 请求可以用 timeout_ms 覆盖默认的 120 秒
                var waitSec = 120;
                var streamReq = false;
                if (isJson)
                {
                    var tm = Regex.Match(cmd, "\"timeout_ms\"\\s*:\\s*(\\d+)");
                    if (tm.Success) { waitSec = Math.Max(1, int.Parse(tm.Groups[1].Value) / 1000); }
                    streamReq = Regex.IsMatch(cmd, "\"stream\"\\s*:\\s*true");
                }

                if (_busy)
                {
                    // 主线程正忙，等它空出来再投递，最多等 15 秒
                    var t0 = DateTime.Now;
                    while (_busy && (DateTime.Now - t0).TotalSeconds < 15) { Thread.Sleep(50); }
                    if (_busy)
                    {
                        Reply(ns, isJson ? JsonError(reqId, "BUSY", "previous batch still running", 0) : "busy");
                        return;
                    }
                }

                // 流式：把这条连接交给主线程，主线程每跑完一条命令就自己往流里写一行事件，
                // 本线程只负责等结束、然后关连接（不再整段回包）。
                // 投递槽只有一个（_inject / _live / _lastResp 都是单份），已有请求在途时直接回 busy，
                // 否则两条连接会互相覆盖，先到的那条拿到别人的回包。
                bool refused = false;
                lock (_lock)
                {
                    if (_inFlight) { refused = true; }
                    else
                    {
                        _inFlight = true;
                        _doneEvt.Reset();          // 清掉上一条超时请求可能留下的陈旧信号
                        _lastResp = null; _inject = cmd; _live = streamReq ? ns : null; _liveClient = streamReq ? client : null;
                    }
                }
                if (refused)
                {
                    Reply(ns, isJson ? JsonError(reqId, "BUSY", "another request in flight", 0) : "busy: another request in flight");
                    return;
                }

                try
                {
                    if (!_doneEvt.WaitOne(TimeSpan.FromSeconds(waitSec)))
                    {
                        lock (_lock) { _live = null; }
                        if (streamReq)
                        {
                            Reply(ns, "{\"ev\":\"end\",\"ok\":false,\"error\":{\"code\":\"TIMEOUT\",\"message\":\"batch exceeded " + waitSec + "s\"}}\n");
                            return;
                        }
                        Reply(ns, isJson ? JsonError(reqId, "TIMEOUT", "batch exceeded " + waitSec + "s", waitSec * 1000) : "timeout");
                        return;
                    }

                    string resp;
                    lock (_lock) { resp = _lastResp ?? ""; _live = null; }
                    if (!streamReq) { Reply(ns, resp); }
                }
                finally
                {
                    lock (_lock) { _inFlight = false; }
                }
            }
            catch (Exception e)
            {
                try { if (ns != null) { Reply(ns, "err " + e.GetType().Name + ": " + e.Message); } } catch { }
            }
            finally
            {
                try { client.Close(); } catch { }
                Interlocked.Decrement(ref _conns);
                _connSlots.Release();
            }
        }

        private static void Reply(NetworkStream ns, string text)
        {
            var bytes = Encoding.UTF8.GetBytes(text ?? "");
            ns.Write(bytes, 0, bytes.Length);
            ns.Flush();
        }

        private IEnumerator Exec(string line)
        {
            _failCode = null;
            _failMsg = null;

            var sp = line.IndexOf(' ');
            var cmd = (sp < 0 ? line : line.Substring(0, sp)).ToLowerInvariant();
            var rest = sp < 0 ? "" : line.Substring(sp + 1);
            var args = rest.Length == 0 ? new string[0] : rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            if (cmd.Length == 0) { yield break; }

            if (cmd == "wait")
            {
                var sec = 0.5f;
                if (args.Length > 0) { float.TryParse(args[0], NumberStyles.Float, CultureInfo.InvariantCulture, out sec); }
                yield return new WaitForSecondsRealtime(sec);
                Say("wait done");
                yield break;
            }

            if (cmd == "shot")
            {
                var name = args.Length > 0 ? args[0] : "s" + DateTime.Now.Ticks;
                var path = Path.Combine(ShotDir, name + (_shotJpg ? ".jpg" : ".png"));
                yield return null;
                yield return new WaitForEndOfFrame();
                try
                {
                    Shot(path, _shotJpg);
                    Say("shot " + path + " (" + Screen.width + "x" + Screen.height + ")");
                }
                catch (Exception e)
                {
                    Fail("EXCEPTION", "shot failed: " + e.GetType().Name + ": " + e.Message);
                }
                yield break;
            }

            try { Sync(cmd, args, rest); }
            catch (Exception e) { Fail("EXCEPTION", line + " -> ERR " + e.GetType().Name + ": " + e.Message); }
            yield break;
        }

        private void Sync(string cmd, string[] a, string rest)
        {
            switch (cmd)
            {
                case "click":
                    if (a.Length < 2) { Fail("BAD_ARGS", "click needs x y"); return; }
                    Click(int.Parse(a[0]), int.Parse(a[1]));
                    return;

                case "cursor":
                    Cursor(a.Length > 0 ? a[0].ToLowerInvariant() : "state");
                    return;

                case "state":
                    Cursor("state");
                    return;

                case "panels":
                    Panels();
                    return;

                case "rects":
                    Rects();
                    return;

                case "gbox":
                    GuideBox();
                    return;

                case "scene":
                    SceneInfo();
                    return;

                case "tree":
                case "ui":
                case "texts":
                case "sub":
                    {
                        var name = a.Length > 0 ? a[0] : cmd;
                        var max = 3000;
                        var prefix = "";
                        for (var i = 1; i < a.Length; i++)
                        {
                            if (int.TryParse(a[i], out var m)) { max = m; } else { prefix = a[i]; }
                        }

                        if (cmd == "texts") { DumpTexts(name, prefix); }
                        else if (cmd == "ui") { DumpUi(name, max, prefix); }
                        else { DumpTree(name, max, prefix); }
                    }
                    return;

                case "tex":
                    if (a.Length < 2) { Fail("BAD_ARGS", "tex needs <outName> <pathPrefix>"); return; }
                    DumpTextures(a[0], a[1]);
                    return;

                case "sprites":
                    DumpSprites(a.Length > 0 ? a[0] : "");
                    return;

                case "find":
                    if (a.Length < 1) { Fail("BAD_ARGS", "find needs a keyword"); return; }
                    FindKw(a[0]);
                    return;

                case "invoke":
                    if (a.Length < 2) { Fail("BAD_ARGS", "invoke needs Type Method"); return; }
                    Invoke(a[0], a[1]);
                    return;

                case "keys":
                    Keys();
                    return;

                case "debugmenu":
                    DebugMenu(rest);
                    return;

                case "debugpanels":
                    DebugPanels();
                    return;

                case "debugprobe":
                    CallLoader("Probe", null, "debugprobe");
                    return;

                case "debugrows":
                    CallLoader("Rows", rest, "debugrows");
                    return;

                // 游戏外"点"调试面板里的某一行：走该行自己的 OnDecide，等同选中后按确认
                case "debugact":
                    CallLoader("Act", rest, "debugact");
                    return;

                // 直接调面板里的功能方法，面板不显示、不导航
                case "call":
                    CallLoader("Call", rest, "call");
                    return;

                // 后处理开关直调，不经过 Graphic 面板
                case "gfx":
                    CallLoader("Gfx", rest, "gfx");
                    return;

                // 探测某个功能现在能不能直调（不出异常才点）
                case "caps":
                    CallLoader("Caps", rest, "caps");
                    return;

                // 立绘原版 / odanon 新绘 切换（绕过"通关才放出 Option 行"的门控）
                case "visual":
                    CallLoader("Visual", rest, "visual");
                    return;

                // 把两套立绘导成 PNG
                case "export":
                    CallLoader("Export", rest, "export");
                    return;

                // 游戏内时钟：读 / 跳到某时刻 / 加减分钟
                case "time":
                    CallLoader("Clock", rest, "time");
                    return;

                case "debugtabs":
                    CallLoader("TabInfo", null, "debugtabs");
                    return;

                case "debugbind":
                    CallLoader("Bind", rest, "debugbind");
                    return;

                case "debugtab":
                    CallLoader("Tab", rest, "debugtab");
                    return;

                // 游戏外操作光标：直接驱动 MenuCursor，不注入按键（注入会串到玩家菜单）
                case "nav":
                    CallLoader("Nav", rest, "nav");
                    return;

                case "bindings":
                    Bindings();
                    return;

                // 帧率与"后台是否被限"诊断：连续两次调用之差得实际 fps，
                // 同时吐出 targetFrameRate / vSync / runInBackground / isFocused，
                // 用来区分"游戏代码限帧"和"引擎/系统后台节流"
                // 临时限帧开关（vSync 必须一起关，否则 targetFrameRate 被忽略）
                case "throttle":
                    Throttle(rest);
                    return;

                case "frame":
                    FrameStats();
                    return;

                case "rkeys":
                    RKeys();
                    return;

                // Rewired 的「失焦时忽略输入」开关：读当前值；rewired 1 / rewired 0 直接改。
                // 用来判定"切到别的窗口后标题菜单还吃键"是不是这条路。
                case "rewired":
                    RewiredCfg(rest);
                    return;

                // 直接掐 Rewired 的键盘/鼠标控制器：rinput off / rinput on
                case "rinput":
                    RInput(rest);
                    return;

                case "jkeys":
                    JKeys();
                    return;

                case "jdev":
                    JDev();
                    return;

                case "jmaps":
                    JMaps();
                    return;

                case "cams":
                    Cams();
                    return;

                case "axes":
                    Axes(rest);
                    return;

                case "rebind":
                    Rebind(rest);
                    return;

                case "unbind":
                    Unbind(rest);
                    return;

                case "setkey":
                    SetKeyCommand(rest);
                    return;

                case "defaults":
                    Defaults();
                    return;

                case "resetkeys":
                    ResetKeys(rest);
                    return;

                case "resetkey":
                    ResetKeyCommand(rest);
                    return;

                case "savekeys":
                    SaveKeysToDisk();
                    return;

                case "clearkeys":
                    ClearKeysOnDisk();
                    return;

                case "say":
                    Say(rest);
                    return;

                default:
                    Fail("UNKNOWN_CMD", "unknown cmd: " + cmd);
                    return;
            }
        }

        // ---------- 调试菜单 ----------
        // 调 DebugMenuLoader 插件的静态入口 Loader.Toggle()，两个插件之间不建立编译期引用。

        private void DebugMenu(string name)
        {
            CallLoader("Toggle", name, "debugmenu");
        }

        private void DebugPanels()
        {
            CallLoader("ListPanels", null, "debugpanels");
        }

        private void CallLoader(string method, string arg, string tag)
        {
            Type t = null;
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try { t = asm.GetType("MMXR.DebugMenu.Loader", false); } catch { }
                if (t != null) { break; }
            }
            if (t == null) { Fail("NOT_FOUND", tag + " -> DebugMenuLoader 没加载"); return; }

            var m = arg == null
                ? t.GetMethod(method, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null)
                : t.GetMethod(method, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(string) }, null);
            if (m == null) { Fail("NOT_FOUND", tag + " -> Loader." + method + " 不存在"); return; }

            try
            {
                var s = (string)m.Invoke(null, arg == null ? null : new object[] { arg });
                Say(s ?? tag + " -> ok");
            }
            catch (TargetInvocationException e)
            {
                var inner = e.InnerException ?? e;
                Fail("INVOKE_FAIL", tag + " -> " + inner.GetType().Name + ": " + inner.Message);
            }
        }

        // ---------- 键盘探测 ----------
        // keys：当前帧哪些 KeyCode 处于按下/刚按下。
        // bindings：从 Rewired 的 InputManager 数据里 dump 键盘绑定表（action ↔ 键位）。

        private void Keys()
        {
            var down = new List<string>();
            var held = new List<string>();

            for (var i = 0; i < 512; i++)
            {
                var k = (KeyCode)i;
                if (Input.GetKeyDown(k)) { down.Add(k.ToString()); }
                else if (Input.GetKey(k)) { held.Add(k.ToString()); }
            }

            Say("keys anyKeyDown=" + Input.anyKeyDown + " anyKey=" + Input.anyKey
                + " down=[" + string.Join(",", down.ToArray()) + "]"
                + " held=[" + string.Join(",", held.ToArray()) + "]");
        }

        private static Type FindType(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType(fullName, false);
                if (t != null) { return t; }
            }
            return null;
        }

        /// <summary>连同基类一起取字段（Rewired 的 data 常挂在父类上）。</summary>
        private static List<FieldInfo> AllFields(Type t)
        {
            var list = new List<FieldInfo>();
            for (var bt = t; bt != null && bt != typeof(object); bt = bt.BaseType)
            {
                list.AddRange(bt.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));
            }
            return list;
        }

        private static string Prop(object o, string name)
        {
            try
            {
                var t = o.GetType();
                for (var bt = t; bt != null && bt != typeof(object); bt = bt.BaseType)
                {
                    var p = bt.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    if (p != null) { var v = p.GetValue(o, null); return v == null ? "null" : v.ToString(); }
                    var f = bt.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                         ?? bt.GetField("_" + name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    if (f != null) { var v = f.GetValue(o); return v == null ? "null" : v.ToString(); }
                }
            }
            catch { }
            return "?";
        }

        private int _fpsFrame = -1;
        private float _fpsTime;

        /// <summary>
        /// Rewired 的「失焦时忽略输入」。走反射拿 ReInput.configuration，
        /// 因为 AgentBridge 不引用 Rewired 的程序集。
        /// rewired / rewired 1 / rewired 0
        /// </summary>
        private void RewiredCfg(string arg)
        {
            var t = FindType("Rewired.ReInput");
            if (t == null) { Fail("NOT_FOUND", "Rewired.ReInput missing"); return; }
            var cfgProp = t.GetProperty("configuration", BindingFlags.Public | BindingFlags.Static);
            object cfg = cfgProp == null ? null : cfgProp.GetValue(null);
            if (cfg == null) { Fail("NOT_FOUND", "ReInput.configuration missing"); return; }
            var p = cfg.GetType().GetProperty("ignoreInputWhenAppNotInFocus", BindingFlags.Public | BindingFlags.Instance);
            if (p == null) { Fail("NOT_FOUND", "ignoreInputWhenAppNotInFocus missing"); return; }

            string a = (arg ?? "").Trim();
            if (a == "1" || a == "0")
            {
                p.SetValue(cfg, a == "1", null);
            }
            Say("rewired ignoreInputWhenAppNotInFocus=" + p.GetValue(cfg, null));
        }

        /// <summary>
        /// 直接开关 Rewired 的键盘/鼠标控制器：rinput / rinput off / rinput on。
        /// ignoreInputWhenAppNotInFocus 内部也是看 Application.isFocused，而它在本作恒为 true，
        /// 所以只能从 Controller.enabled 这一层掐。
        /// </summary>
        private void RInput(string arg)
        {
            var t = FindType("Rewired.ReInput");
            if (t == null) { Fail("NOT_FOUND", "Rewired.ReInput missing"); return; }
            var ctrlsProp = t.GetProperty("controllers", BindingFlags.Public | BindingFlags.Static);
            object ctrls = ctrlsProp == null ? null : ctrlsProp.GetValue(null);
            if (ctrls == null) { Fail("NOT_FOUND", "ReInput.controllers missing"); return; }
            object kb = GetPropValue(ctrls, "Keyboard");
            object mouse = GetPropValue(ctrls, "Mouse");

            string a = (arg ?? "").Trim().ToLowerInvariant();
            if (a == "off" || a == "on")
            {
                bool v = a == "on";
                SetEnabled(kb, v);
                SetEnabled(mouse, v);
            }
            Say("rinput keyboard.enabled=" + GetEnabled(kb) + " mouse.enabled=" + GetEnabled(mouse));
        }

        private static object GetPropValue(object o, string name)
        {
            if (o == null) { return null; }
            try
            {
                for (var t = o.GetType(); t != null && t != typeof(object); t = t.BaseType)
                {
                    var p = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);
                    if (p != null) { return p.GetValue(o, null); }
                }
            }
            catch { }
            return null;
        }

        private static string GetEnabled(object controller)
        {
            if (controller == null) { return "null"; }
            try
            {
                for (var t = controller.GetType(); t != null && t != typeof(object); t = t.BaseType)
                {
                    var p = t.GetProperty("enabled", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                    if (p != null) { return p.GetValue(controller, null).ToString(); }
                }
            }
            catch { }
            return "?";
        }

        private static void SetEnabled(object controller, bool value)
        {
            if (controller == null) { return; }
            try
            {
                for (var t = controller.GetType(); t != null && t != typeof(object); t = t.BaseType)
                {
                    var p = t.GetProperty("enabled", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                    if (p != null && p.CanWrite) { p.SetValue(controller, value, null); return; }
                }
            }
            catch { }
        }

        /// <summary>临时限帧：throttle 20 / throttle off。vSync 非 0 时 targetFrameRate 会被 Unity 忽略。</summary>
        private void Throttle(string arg)
        {
            string a = (arg ?? "").Trim().ToLowerInvariant();
            if (a.Length == 0 || a == "off" || a == "0")
            {
                QualitySettings.vSyncCount = 1;
                Application.targetFrameRate = -1;
                Say("throttle off  vSync=" + QualitySettings.vSyncCount + " targetFrameRate=" + Application.targetFrameRate);
                return;
            }
            int fps;
            if (!int.TryParse(a, out fps) || fps < 5 || fps > 240)
            {
                Fail("BAD_ARGS", "throttle <fps 5~240 | off>");
                return;
            }
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = fps;
            Say("throttle " + fps + "  vSync=" + QualitySettings.vSyncCount + " targetFrameRate=" + Application.targetFrameRate);
        }

        /// <summary>两次调用之差算实际 fps；其余字段回答"后台到底被谁限了"。</summary>
        private void FrameStats()
        {
            var sb = new StringBuilder();
            int fc = Time.frameCount;
            float rt = Time.realtimeSinceStartup;
            if (_fpsFrame >= 0)
            {
                int df = fc - _fpsFrame;
                float dt = rt - _fpsTime;
                if (dt > 0.2f)
                {
                    sb.Append("fps=").Append((df / dt).ToString("F1"))
                      .Append(" frames=").Append(df)
                      .Append(" dt=").Append(dt.ToString("F2"));
                }
                else
                {
                    sb.Append("fps=(间距太短，隔 1 秒再调一次)");
                }
            }
            else
            {
                sb.Append("fps=(首次采样)");
            }
            _fpsFrame = fc;
            _fpsTime = rt;
            sb.Append(" frameCount=").Append(fc);
            sb.Append(" targetFrameRate=").Append(Application.targetFrameRate);
            sb.Append(" vSync=").Append(QualitySettings.vSyncCount);
            sb.Append(" runInBackground=").Append(Application.runInBackground);
            sb.Append(" focused=").Append(Application.isFocused);
            sb.Append(" timeScale=").Append(Time.timeScale.ToString("F2"));
            sb.Append(" maxDelta=").Append(Time.maximumDeltaTime.ToString("F3"));
            Say(sb.ToString());
        }

        private void Bindings()
        {
            var sb = new StringBuilder();

            var t = FindType("Rewired.InputManager_Base");
            if (t == null) { Fail("NOT_FOUND", "bindings -> Rewired.InputManager_Base not found"); return; }

            var inst = UnityEngine.Object.FindObjectOfType(t);
            if (inst == null) { Fail("NOT_FOUND", "bindings -> no InputManager_Base in scene"); return; }

            object data = null;
            sb.AppendLine("InputManager_Base fields:");
            foreach (var f in AllFields(t))
            {
                sb.AppendLine("  " + f.Name + " : " + f.FieldType.Name);
                if (data != null) { continue; }
                var fn = f.FieldType.Name;
                if (fn.IndexOf("InputManager_Data", StringComparison.Ordinal) >= 0
                    || fn.IndexOf("UserData", StringComparison.Ordinal) >= 0)
                {
                    data = f.GetValue(inst);
                }
            }

            if (data == null) { Say(sb.ToString().TrimEnd()); Fail("NOT_FOUND", "bindings -> data field not found"); return; }

            var dt = data.GetType();
            object actions = null;
            object maps = null;
            sb.AppendLine("data: " + dt.FullName + " fields:");
            foreach (var f in AllFields(dt))
            {
                sb.AppendLine("  " + f.Name + " : " + f.FieldType.Name);
                var ln = f.Name.ToLowerInvariant();
                if (actions == null && ln.Contains("action") && !ln.Contains("category")) { actions = f.GetValue(data); }
                if (maps == null && ln == "keyboardmaps") { maps = f.GetValue(data); }
            }

            if (actions != null)
            {
                sb.AppendLine("actions:");
                var n = 0;
                foreach (var a in (IEnumerable)actions)
                {
                    if (a == null) { continue; }
                    sb.AppendLine("  #" + Prop(a, "id") + " " + Prop(a, "name") + " [" + Prop(a, "type") + "]");
                    if (++n > 300) { break; }
                }
            }

            if (maps != null) { DumpKeyMaps(maps, sb); }
            else { sb.AppendLine("keyboard maps: not found"); }

            Say(sb.ToString().TrimEnd());
        }

        private void DumpKeyMaps(object maps, StringBuilder sb)
        {
            var total = 0;
            var printed = 0;
            foreach (var map in (IEnumerable)maps)
            {
                if (map == null) { continue; }
                var mt = map.GetType();
                object elems = null;
                foreach (var f in AllFields(mt))
                {
                    if (f.Name.ToLowerInvariant().Contains("elementmap")) { elems = f.GetValue(map); }
                }
                if (elems == null) { continue; }
                if (elems.GetType() == typeof(string)) { continue; }

                foreach (var aem in (IEnumerable)elems)
                {
                    if (aem == null) { continue; }
                    total++;
                    if (printed > 3000) { continue; }
                    sb.AppendLine("  action=" + Prop(aem, "actionId")
                                + " key=" + Prop(aem, "keyboardKeyCode")
                                + " mod=" + Prop(aem, "modifierKeyFlags")
                                + " enabled=" + Prop(aem, "enabled"));
                    printed++;
                }
            }
            sb.AppendLine("keyboard map entries: " + total + " (printed " + printed + ")");
        }

        // ---------- Rewired 运行时改键 ----------
        // 链路：ReInput.players.GetPlayer(0).controllers.maps.GetAllMaps(Keyboard)
        //       → ControllerMap.GetElementMaps / CreateElementMap
        //       → ActionElementMap.keyCode = KeyCode.X（public setter，内部会刷新）

        private static object MemberValue(object o, string name)
        {
            if (o == null) { return null; }
            for (var bt = o.GetType(); bt != null && bt != typeof(object); bt = bt.BaseType)
            {
                var p = bt.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (p != null) { return p.GetValue(o, null); }
                var f = bt.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (f != null) { return f.GetValue(o); }
            }
            return null;
        }

        private static object PlayerMaps(int playerId)
        {
            try
            {
                var reInput = FindType("Rewired.ReInput");
                if (reInput == null) { return null; }

                var playersProp = reInput.GetProperty("players", BindingFlags.Static | BindingFlags.Public);
                if (playersProp == null) { return null; }

                var helper = playersProp.GetValue(null, null);
                if (helper == null) { return null; }

                var getPlayer = helper.GetType().GetMethod("GetPlayer", new[] { typeof(int) });
                if (getPlayer == null) { return null; }

                var p = getPlayer.Invoke(helper, new object[] { playerId });
                if (p == null) { return null; }

                return MemberValue(MemberValue(p, "controllers"), "maps");
            }
            catch
            {
                // Rewired 还没初始化时这里会抛 NRE，一律当成「尚未就绪」
                return null;
            }
        }

        private static IEnumerable AllKeyboardMaps(object maps)
        {
            var ctrlTypeEnum = FindType("Rewired.ControllerType");
            if (ctrlTypeEnum == null || maps == null) { return null; }

            var getAllMaps = maps.GetType().GetMethod("GetAllMaps", new[] { ctrlTypeEnum });
            if (getAllMaps == null) { return null; }

            var kb = Enum.Parse(ctrlTypeEnum, "Keyboard");
            return (IEnumerable)getAllMaps.Invoke(maps, new[] { kb });
        }

        private static object UserData()
        {
            var t = FindType("Rewired.InputManager_Base");
            if (t == null) { return null; }

            var inst = UnityEngine.Object.FindObjectOfType(t);
            if (inst == null) { return null; }

            foreach (var f in AllFields(t))
            {
                if (f.FieldType.Name.IndexOf("UserData", StringComparison.Ordinal) >= 0) { return f.GetValue(inst); }
            }
            return null;
        }

        private static int ActionIdOf(string actionName)
        {
            var data = UserData();
            if (data == null) { return -1; }

            foreach (var f in AllFields(data.GetType()))
            {
                if (f.Name.ToLowerInvariant() != "actions") { continue; }
                foreach (var a in (IEnumerable)f.GetValue(data))
                {
                    if (a == null) { continue; }
                    if (Prop(a, "name") == actionName)
                    {
                        int.TryParse(Prop(a, "id"), out var id);
                        return id;
                    }
                }
            }
            return -1;
        }

        private void RKeys()
        {
            var maps = PlayerMaps(0);
            if (maps == null) { Fail("NOT_FOUND", "rkeys -> player maps not available"); return; }

            var sb = new StringBuilder();
            var mi = 0;
            var total = 0;

            foreach (var map in AllKeyboardMaps(maps))
            {
                if (map == null) { continue; }
                mi++;
                sb.AppendLine("map#" + mi + " cat=" + Prop(map, "categoryId")
                            + " layout=" + Prop(map, "layoutId")
                            + " name=" + Prop(map, "name"));

                var get = map.GetType().GetMethod("GetElementMaps", Type.EmptyTypes);
                if (get == null) { continue; }
                var arr = (Array)get.Invoke(map, null);
                for (var i = 0; i < arr.Length; i++)
                {
                    var aem = arr.GetValue(i);
                    total++;
                    sb.AppendLine("   action=" + Prop(aem, "actionId")
                                + " key=" + Prop(aem, "keyCode")
                                + " pole=" + Prop(aem, "axisContribution")
                                + " mod=" + Prop(aem, "modifierKeyFlags")
                                + " enabled=" + Prop(aem, "enabled"));
                }
            }

            sb.AppendLine("runtime keyboard maps: " + mi + " entries: " + total);
            Say(sb.ToString().TrimEnd());
        }

        // ---------- Rewired 摇杆 map / 设备现状 ----------
        // jkeys：dump 玩家 0 的 Joystick（ControllerType=Joystick）全部 map + 元素
        // jdev ：当前连着的摇杆设备与实时轴/键值
        // axes ：读 legacy UnityEngine.Input 的轴值（SimpleFPSController 走这条）

        private static IEnumerable AllMapsOf(object maps, string ctrlName)
        {
            var ctrlTypeEnum = FindType("Rewired.ControllerType");
            if (ctrlTypeEnum == null || maps == null) { return null; }
            var getAllMaps = maps.GetType().GetMethod("GetAllMaps", new[] { ctrlTypeEnum });
            if (getAllMaps == null) { return null; }
            try { return (IEnumerable)getAllMaps.Invoke(maps, new[] { Enum.Parse(ctrlTypeEnum, ctrlName) }); }
            catch { return null; }
        }

        private void JKeys()
        {
            var maps = PlayerMaps(0);
            if (maps == null) { Fail("NOT_FOUND", "jkeys -> player maps not available"); return; }

            var names = ActionNameMap();
            var list = AllMapsOf(maps, "Joystick");
            if (list == null) { Fail("NOT_FOUND", "jkeys -> GetAllMaps(Joystick) missing"); return; }

            var sb = new StringBuilder();
            var mi = 0;
            var total = 0;

            foreach (var map in list)
            {
                if (map == null) { continue; }
                mi++;
                sb.AppendLine("jmap#" + mi + " cat=" + Prop(map, "categoryId")
                            + " layout=" + Prop(map, "layoutId")
                            + " name=" + Prop(map, "name"));

                var get = map.GetType().GetMethod("GetElementMaps", Type.EmptyTypes);
                if (get == null) { continue; }
                var arr = (Array)get.Invoke(map, null);
                for (var i = 0; i < arr.Length; i++)
                {
                    var aem = arr.GetValue(i);
                    total++;
                    int aid;
                    int.TryParse(Prop(aem, "actionId"), out aid);
                    sb.AppendLine("   action=" + aid + " (" + (names.ContainsKey(aid) ? names[aid] : "?") + ")"
                                + " elem=" + Prop(aem, "elementIdentifierId")
                                + " type=" + Prop(aem, "elementType")
                                + " axisType=" + Prop(aem, "axisType")
                                + " range=" + Prop(aem, "axisRange")
                                + " pole=" + Prop(aem, "axisContribution")
                                + " invert=" + Prop(aem, "invert")
                                + " enabled=" + Prop(aem, "enabled"));
                }
            }

            sb.AppendLine("runtime joystick maps: " + mi + " entries: " + total);
            Say(sb.ToString().TrimEnd());
        }

        private void JDev()
        {
            var reInput = FindType("Rewired.ReInput");
            if (reInput == null) { Fail("NOT_FOUND", "jdev -> Rewired.ReInput missing"); return; }

            var ctrlsProp = reInput.GetProperty("controllers", BindingFlags.Static | BindingFlags.Public);
            if (ctrlsProp == null) { Fail("NOT_FOUND", "jdev -> ReInput.controllers missing"); return; }
            var ctrls = ctrlsProp.GetValue(null, null);
            if (ctrls == null) { Fail("NOT_FOUND", "jdev -> controllers null（Rewired 未就绪）"); return; }

            var getJoy = ctrls.GetType().GetMethod("GetJoysticks", Type.EmptyTypes);
            var joyList = getJoy == null ? null : getJoy.Invoke(ctrls, null) as IList;
            var count = joyList == null ? 0 : joyList.Count;

            var sb = new StringBuilder("joysticks=" + count);
            for (var j = 0; j < count; j++)
            {
                var js = joyList[j];
                if (js == null) { continue; }
                int axes = 0, buttons = 0;
                int.TryParse(Prop(js, "axisCount"), out axes);
                int.TryParse(Prop(js, "buttonCount"), out buttons);
                sb.AppendLine();
                sb.Append("  #" + j + " id=" + Prop(js, "id") + " name=" + Prop(js, "name")
                        + " hw=" + Prop(js, "hardwareName") + " axes=" + axes + " buttons=" + buttons
                        + " connected=" + Prop(js, "isConnected"));

                for (var a = 0; a < axes; a++)
                {
                    string v = null;
                    try { var m = js.GetType().GetMethod("GetAxis", new[] { typeof(int) }); if (m != null) { v = m.Invoke(js, new object[] { a })?.ToString(); } }
                    catch { v = "err"; }
                    if (v == null) { continue; }
                    float f;
                    if (!float.TryParse(v, out f) || Math.Abs(f) < 0.001f) { continue; }
                    sb.Append("  axis[" + a + "]=" + v);
                }
                for (var b = 0; b < buttons; b++)
                {
                    try
                    {
                        var m = js.GetType().GetMethod("GetButton", new[] { typeof(int) });
                        if (m == null) { continue; }
                        if ((bool)m.Invoke(js, new object[] { b })) { sb.Append("  btn[" + b + "]=1"); }
                    }
                    catch { }
                }
            }
            Say(sb.ToString().TrimEnd());
        }

        private void Axes(string arg)
        {
            var list = string.IsNullOrEmpty(arg) || arg.Trim().Length == 0
                ? new[] { "Horizontal", "Vertical", "Mouse X", "Mouse Y", "Fire1", "Jump" }
                : arg.Trim().Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);

            var sb = new StringBuilder();
            foreach (var n in list)
            {
                string v;
                try { v = UnityEngine.Input.GetAxisRaw(n).ToString("0.###"); }
                catch (Exception e) { v = "err:" + e.GetType().Name; }
                sb.AppendLine("axis " + n + " = " + v);
            }
            Say(sb.ToString().TrimEnd());
        }

        /// <summary>jmaps：dump UserData 里玩家的摇杆 map 模板（配置文件层，不依赖设备连接）。</summary>
        private void JMaps()
        {
            var data = UserData();
            if (data == null) { Fail("NOT_FOUND", "jmaps -> userData not available"); return; }

            var names = ActionNameMap();
            var sb = new StringBuilder();
            var maps = 0;
            var entries = 0;

            foreach (var f in AllFields(data.GetType()))
            {
                if (f.Name.ToLowerInvariant() != "players") { continue; }
                var players = f.GetValue(data) as IEnumerable;
                if (players == null) { continue; }

                foreach (var pl in players)
                {
                    if (pl == null) { continue; }
                    foreach (var pf in AllFields(pl.GetType()))
                    {
                        if (pf.Name.ToLowerInvariant().IndexOf("joystickmap") < 0) { continue; }
                        var col = pf.GetValue(pl) as IEnumerable;
                        if (col == null) { continue; }

                        foreach (var m in col)
                        {
                            if (m == null) { continue; }
                            maps++;
                            sb.AppendLine("jmaps." + pf.Name + "#" + maps
                                        + " cat=" + Prop(m, "categoryId")
                                        + " layout=" + Prop(m, "layoutId")
                                        + " name=" + Prop(m, "name"));

                            var get = m.GetType().GetMethod("GetElementMaps", Type.EmptyTypes);
                            var arr = get == null ? null : get.Invoke(m, null) as Array;
                            if (arr == null || arr.Length == 0)
                            {
                                // 编辑态模板 map 的 GetElementMaps() 常为空，退回读 elementMaps 字段
                                var raw = MemberValue(m, "elementMaps") as IEnumerable;
                                if (raw != null)
                                {
                                    var buf = new List<object>();
                                    foreach (var it in raw) { if (it != null) { buf.Add(it); } }
                                    arr = buf.ToArray();
                                }
                            }
                            if (arr == null) { continue; }
                            for (var i = 0; i < arr.Length; i++)
                            {
                                var aem = arr.GetValue(i);
                                entries++;
                                int aid;
                                int.TryParse(Prop(aem, "actionId"), out aid);
                                sb.AppendLine("   action=" + aid + " (" + (names.ContainsKey(aid) ? names[aid] : "?") + ")"
                                            + " elem=" + Prop(aem, "elementIdentifierId")
                                            + " type=" + Prop(aem, "elementType")
                                            + " axisType=" + Prop(aem, "axisType")
                                            + " range=" + Prop(aem, "axisRange")
                                            + " pole=" + Prop(aem, "axisContribution")
                                            + " invert=" + Prop(aem, "invert"));
                            }
                        }
                    }
                }
            }

            sb.AppendLine("joystick map templates: " + maps + " entries: " + entries);
            Say(sb.ToString().TrimEnd());
        }

        /// <summary>cams：列出场上所有 Camera（名字/启用/depth/FOV/位置），用来找不激活的调试相机。</summary>
        private void Cams()
        {
            var all = UnityEngine.Object.FindObjectsOfType(typeof(UnityEngine.Camera));
            var sb = new StringBuilder("cameras=" + all.Length);
            foreach (var o in all)
            {
                var c = o as UnityEngine.Camera;
                if (c == null) { continue; }
                sb.AppendLine();
                sb.Append("  " + c.name
                        + " active=" + c.gameObject.activeInHierarchy
                        + " enabled=" + c.enabled
                        + " depth=" + c.depth
                        + " fov=" + c.fieldOfView.ToString("0.#")
                        + " pos=" + c.transform.position.ToString("0.#")
                        + (c == UnityEngine.Camera.main ? " [main]" : ""));
            }
            Say(sb.ToString().TrimEnd());
        }

        // ---------- 默认键位快照 / 重置 ----------
        // 游戏自带 map 在 Rewired 初始化后就是「默认」。第一次能读到 map 时把它整份存下来，
        // 以后 resetkeys 就照这份重建（含 Positive/Negative 方向），不用手抄键位表。

        private class KeyDef
        {
            public int Id;
            public string Name;
            public string Key;
            public string Pole;
            public string Mod = "None";
        }

        private static string DefaultsPath()
        {
            return Path.Combine(Paths.ConfigPath, "mmxr_keys_defaults.txt");
        }

        private static Dictionary<int, string> ActionNameMap()
        {
            var d = new Dictionary<int, string>();
            var data = UserData();
            if (data == null) { return d; }

            foreach (var f in AllFields(data.GetType()))
            {
                if (f.Name.ToLowerInvariant() != "actions") { continue; }
                var col = f.GetValue(data) as IEnumerable;
                if (col == null) { continue; }
                foreach (var a in col)
                {
                    if (a == null) { continue; }
                    int id;
                    if (!int.TryParse(Prop(a, "id"), out id)) { continue; }
                    var name = Prop(a, "name");
                    if (!string.IsNullOrEmpty(name)) { d[id] = name; }
                }
            }
            return d;
        }

        /// <summary>首次就绪、且尚未被本插件改动时抓一份快照 = 游戏默认键位。</summary>
        private void WriteDefaultsIfMissing()
        {
            try
            {
                if (File.Exists(DefaultsPath())) { return; }

                var maps = KeyboardMapList();
                if (maps == null || maps.Count == 0) { return; }   // 还没就绪，下次再来

                var names = ActionNameMap();
                var sb = new StringBuilder();
                sb.AppendLine("# 游戏默认键位快照 —— 首次运行自动生成，请勿手改");
                sb.AppendLine("# 每行一个绑定： action=<id> name=<Action> key=<KeyCode> pole=<Positive|Negative>");

                var count = 0;
                foreach (var map in maps)
                {
                    var get = map.GetType().GetMethod("GetElementMaps", Type.EmptyTypes);
                    if (get == null) { continue; }
                    var arr = (Array)get.Invoke(map, null);
                    for (var i = 0; i < arr.Length; i++)
                    {
                        var aem = arr.GetValue(i);
                        var idText = Prop(aem, "actionId");
                        int id;
                        if (!int.TryParse(idText, out id)) { continue; }
                        var key = Prop(aem, "keyCode");
                        if (string.IsNullOrEmpty(key)) { continue; }

                        var nm = names.ContainsKey(id) ? names[id] : "?";
                        sb.AppendLine("action=" + id + " name=" + nm + " key=" + key + " pole=" + Prop(aem, "axisContribution")
                                      + " mod=" + Prop(aem, "modifierKeyFlags"));
                        count++;
                    }
                }

                File.WriteAllText(DefaultsPath(), sb.ToString(), new UTF8Encoding(false));
                _log.LogInfo("defaults snapshot: " + count + " entries -> " + DefaultsPath());
            }
            catch (Exception e)
            {
                // 快照只是便利功能，失败不能影响启动
                _log.LogWarning("defaults snapshot failed: " + e.GetType().Name + ": " + e.Message);
            }
        }

        private static List<KeyDef> ReadDefaults()
        {
            var list = new List<KeyDef>();
            var path = DefaultsPath();
            if (!File.Exists(path)) { return list; }

            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') { continue; }

                var d = new KeyDef();
                foreach (var tok in line.Split(' '))
                {
                    var eq = tok.IndexOf('=');
                    if (eq <= 0) { continue; }
                    var k = tok.Substring(0, eq);
                    var v = tok.Substring(eq + 1);
                    if (k == "action") { int.TryParse(v, out d.Id); }
                    else if (k == "name") { d.Name = v; }
                    else if (k == "key") { d.Key = v; }
                    else if (k == "pole") { d.Pole = v; }
                }

                // mod 的值可能自带空格（"LeftShift, RightShift"），不能按空格切，取到行尾
                var mi = line.IndexOf(" mod=", StringComparison.Ordinal);
                if (mi > 0)
                {
                    var mt = line.Substring(mi + 5).Trim();
                    if (mt.Length > 0) { d.Mod = mt; }
                }

                if (d.Key == null) { continue; }
                if (d.Pole == null) { d.Pole = "Positive"; }
                list.Add(d);
            }
            return list;
        }

        private void Defaults()
        {
            var path = DefaultsPath();
            if (!File.Exists(path)) { Fail("NOT_FOUND", "defaults -> snapshot not written yet"); return; }
            Say(File.ReadAllText(path).TrimEnd());
        }

        /// <summary>resetkeys [Action]：全量（或单个 Action）恢复成游戏默认，可恢复轴的正负方向。</summary>
        private void ResetKeys(string rest)
        {
            var only = rest.Trim();

            var defs = ReadDefaults();
            if (defs.Count == 0)
            {
                Fail("NOT_FOUND", "resetkeys -> no defaults snapshot (run the game once with this plugin)");
                return;
            }

            var maps = KeyboardMapList();
            if (maps == null || maps.Count == 0) { Fail("NOT_FOUND", "resetkeys -> player maps not available"); return; }

            var poleEnum = FindType("Rewired.Pole");
            var modEnum = FindType("Rewired.ModifierKeyFlags");
            if (poleEnum == null || modEnum == null) { Fail("NOT_FOUND", "resetkeys -> Rewired enums missing"); return; }
            var mod = Enum.Parse(modEnum, "None");

            var targets = new List<int>();
            if (only.Length > 0)
            {
                var id = ActionIdOf(only);
                if (id < 0) { Fail("NOT_FOUND", "resetkeys -> action not found: " + only); return; }
                targets.Add(id);
            }
            else
            {
                foreach (var kv in ActionNameMap()) { targets.Add(kv.Key); }
                if (targets.Count == 0)
                {
                    foreach (var d in defs) { if (!targets.Contains(d.Id)) { targets.Add(d.Id); } }
                }
            }

            var deleted = 0;
            foreach (var map in maps)
            {
                var delAll = map.GetType().GetMethod("DeleteElementMapsWithAction", new[] { typeof(int) });
                if (delAll == null) { continue; }
                foreach (var id in targets) { delAll.Invoke(map, new object[] { id }); deleted++; }
            }

            var restored = 0;
            var failed = new StringBuilder();

            foreach (var d in defs)
            {
                if (!targets.Contains(d.Id)) { continue; }

                KeyCode key;
                try { key = (KeyCode)Enum.Parse(typeof(KeyCode), d.Key, true); }
                catch { failed.Append(" badkey:" + d.Key); continue; }

                var pole = Enum.Parse(poleEnum, d.Pole);
                object modVal;
                try { modVal = Enum.Parse(modEnum, d.Mod); }
                catch
                {
                    modVal = Enum.Parse(modEnum, "None");
                    failed.Append(" badmod:" + d.Mod + "@" + d.Id);
                }
                foreach (var map in maps)
                {
                    var create = map.GetType().GetMethod("CreateElementMap",
                        new[] { typeof(int), poleEnum, typeof(KeyCode), modEnum });
                    if (create == null) { continue; }
                    if ((bool)create.Invoke(map, new object[] { d.Id, pole, key, modVal })) { restored++; }
                }
            }

            Say("resetkeys: " + targets.Count + " action(s) cleared, " + restored + " key(s) restored"
                + (failed.Length > 0 ? " |" + failed : ""));

            if (only.Length > 0)
            {
                var sb = new StringBuilder();
                var id = targets[0];
                foreach (var map in maps)
                {
                    var g = map.GetType().GetMethod("GetElementMapsWithAction", new[] { typeof(int) });
                    if (g == null) { continue; }
                    var arr = (Array)g.Invoke(map, new object[] { id });
                    for (var i = 0; i < arr.Length; i++)
                    {
                        var aem = arr.GetValue(i);
                        sb.AppendLine("  now action=" + id + " key=" + Prop(aem, "keyCode") + " pole=" + Prop(aem, "axisContribution"));
                    }
                }
                if (sb.Length > 0) { Say(sb.ToString().TrimEnd()); }
            }
        }

        /// <summary>resetkey &lt;Key&gt;：只把这个键恢复成游戏默认绑定，其他键一律不动。</summary>
        private void ResetKeyCommand(string rest)
        {
            var keyName = rest.Trim();
            if (keyName.Length == 0) { Fail("BAD_ARGS", "resetkey needs <Key>"); return; }

            var defs = ReadDefaults();
            if (defs.Count == 0)
            {
                Fail("NOT_FOUND", "resetkey -> no defaults snapshot (run the game once with this plugin)");
                return;
            }

            var maps = KeyboardMapList();
            if (maps == null || maps.Count == 0) { Fail("NOT_FOUND", "resetkey -> player maps not available"); return; }

            var poleEnum = FindType("Rewired.Pole");
            var modEnum = FindType("Rewired.ModifierKeyFlags");
            if (poleEnum == null || modEnum == null) { Fail("NOT_FOUND", "resetkey -> Rewired enums missing"); return; }

            var allIds = new List<int>();
            foreach (var kv in ActionNameMap()) { if (!allIds.Contains(kv.Key)) { allIds.Add(kv.Key); } }

            var touched = 0;
            var restored = 0;

            foreach (var map in maps)
            {
                var get = map.GetType().GetMethod("GetElementMapsWithAction", new[] { typeof(int) });
                var delAll = map.GetType().GetMethod("DeleteElementMapsWithAction", new[] { typeof(int) });
                var create = map.GetType().GetMethod("CreateElementMap", new[] { typeof(int), poleEnum, typeof(KeyCode), modEnum });
                if (get == null || delAll == null || create == null) { continue; }

                foreach (var id in allIds)
                {
                    var arr = (Array)get.Invoke(map, new object[] { id });

                    var hasNow = false;
                    for (var i = 0; i < arr.Length; i++)
                    {
                        if (Prop(arr.GetValue(i), "keyCode") == keyName) { hasNow = true; break; }
                    }

                    var hasDefault = false;
                    foreach (var d in defs) { if (d.Id == id && d.Key == keyName) { hasDefault = true; break; } }

                    if (!hasNow && !hasDefault) { continue; }

                    var keys = new List<KeyCode>();
                    var poles = new List<object>();
                    var mods = new List<object>();

                    // 该 action 在本键之外的绑定：原样保留（含 modifierKeyFlags）
                    for (var i = 0; i < arr.Length; i++)
                    {
                        var aem = arr.GetValue(i);
                        var k = Prop(aem, "keyCode");
                        if (string.IsNullOrEmpty(k) || k == keyName) { continue; }

                        KeyCode kc;
                        try { kc = (KeyCode)Enum.Parse(typeof(KeyCode), k, true); }
                        catch { continue; }

                        var modText = Prop(aem, "modifierKeyFlags");
                        if (string.IsNullOrEmpty(modText) || modText == "0") { modText = "None"; }

                        keys.Add(kc);
                        poles.Add(Enum.Parse(poleEnum, Prop(aem, "axisContribution")));
                        mods.Add(Enum.Parse(modEnum, modText));
                    }

                    // 默认快照里该 action 在本键上的绑定：补回来
                    foreach (var d in defs)
                    {
                        if (d.Id != id || d.Key != keyName) { continue; }

                        KeyCode kc;
                        try { kc = (KeyCode)Enum.Parse(typeof(KeyCode), d.Key, true); }
                        catch { continue; }

                        object pv, mv;
                        try { pv = Enum.Parse(poleEnum, d.Pole); }
                        catch { pv = Enum.Parse(poleEnum, "Positive"); }
                        try { mv = Enum.Parse(modEnum, string.IsNullOrEmpty(d.Mod) ? "None" : d.Mod); }
                        catch { mv = Enum.Parse(modEnum, "None"); }

                        keys.Add(kc);
                        poles.Add(pv);
                        mods.Add(mv);
                    }

                    delAll.Invoke(map, new object[] { id });
                    for (var i = 0; i < keys.Count; i++)
                    {
                        if ((bool)create.Invoke(map, new object[] { id, poles[i], keys[i], mods[i] })) { restored++; }
                    }
                    touched++;
                }
            }

            Say("resetkey " + keyName + ": " + touched + " action(s) rebuilt, " + restored + " binding(s) on this key");
        }

        private void Rebind(string rest)
        {
            var s = rest.Trim();

            // 可选第三段：Positive / Negative。轴类功能（移动/镜头/瞄准）靠它决定上还是下、左还是右
            var poleName = "Positive";
            var lowTail = s.Length >= 9 ? s.Substring(s.Length - 9).ToLower() : "";
            if (lowTail == " negative") { poleName = "Negative"; s = s.Substring(0, s.Length - 9).Trim(); }
            else if (lowTail == " positive") { s = s.Substring(0, s.Length - 9).Trim(); }

            var sp = s.LastIndexOf(' ');
            if (sp < 0) { Fail("BAD_ARGS", "rebind needs \"<Action Name> <Key> [Positive|Negative]\""); return; }

            var actionName = s.Substring(0, sp).Trim();
            var keyName = s.Substring(sp + 1).Trim();

            var maps = PlayerMaps(0);
            if (maps == null) { Fail("NOT_FOUND", "rebind -> player maps not available"); return; }

            var actionId = ActionIdOf(actionName);
            if (actionId < 0) { Fail("NOT_FOUND", "rebind -> action not found: " + actionName); return; }

            KeyCode key;
            try { key = (KeyCode)Enum.Parse(typeof(KeyCode), keyName, true); }
            catch { Fail("BAD_ARGS", "rebind -> unknown KeyCode: " + keyName); return; }

            var ctrlTypeEnum = FindType("Rewired.ControllerType");
            var poleEnum = FindType("Rewired.Pole");
            var modEnum = FindType("Rewired.ModifierKeyFlags");
            if (poleEnum == null || modEnum == null) { Fail("NOT_FOUND", "rebind -> Rewired enums missing"); return; }

            var pole = Enum.Parse(poleEnum, poleName);
            var mod = Enum.Parse(modEnum, "None");

            // 同 action + 同键 + 同方向 已经存在就别再建一条（Rewired 自己不去重）
            var already = 0;
            foreach (var map in AllKeyboardMaps(maps))
            {
                var get0 = map.GetType().GetMethod("GetElementMapsWithAction", new[] { typeof(int) });
                if (get0 == null) { continue; }
                var arr0 = (Array)get0.Invoke(map, new object[] { actionId });
                for (var i = 0; i < arr0.Length; i++)
                {
                    var aem0 = arr0.GetValue(i);
                    if (Prop(aem0, "keyCode") != keyName) { continue; }
                    if (Prop(aem0, "axisContribution") == poleName) { already++; }
                }
            }
            if (already > 0)
            {
                Say("rebind " + actionName + " + " + keyName + " (" + poleName + ") already exists");
                return;
            }

            var applied = 0;
            foreach (var map in AllKeyboardMaps(maps))
            {
                if (map == null) { continue; }
                var create = map.GetType().GetMethod("CreateElementMap",
                    new[] { typeof(int), poleEnum, typeof(KeyCode), modEnum });
                if (create == null) { continue; }
                if ((bool)create.Invoke(map, new object[] { actionId, pole, key, mod })) { applied++; }
            }

            Say("rebind " + actionName + " + " + keyName + " (" + poleName + ") -> " + applied + " map(s), actionId=" + actionId);

            // 撞车提示：这个键是否已经挂在别的 action 上（Rewired 不会自动去冲突）
            var conflicts = new StringBuilder();
            foreach (var map in AllKeyboardMaps(maps))
            {
                var get = map.GetType().GetMethod("GetElementMaps", Type.EmptyTypes);
                if (get == null) { continue; }
                var arr = (Array)get.Invoke(map, null);
                for (var i = 0; i < arr.Length; i++)
                {
                    var aem = arr.GetValue(i);
                    if (Prop(aem, "keyCode") != keyName) { continue; }
                    var aid = Prop(aem, "actionId");
                    if (aid == actionId.ToString()) { continue; }
                    conflicts.Append(" action=" + aid);
                }
            }
            if (conflicts.Length > 0) { Say("rebind conflict: " + keyName + " also bound to" + conflicts); }

            var sb = new StringBuilder();
            foreach (var map in AllKeyboardMaps(maps))
            {
                var g = map.GetType().GetMethod("GetElementMapsWithAction", new[] { typeof(int) });
                if (g == null) { continue; }
                var arr = (Array)g.Invoke(map, new object[] { actionId });
                for (var i = 0; i < arr.Length; i++)
                {
                    var aem = arr.GetValue(i);
                    sb.AppendLine("  now action=" + Prop(aem, "actionId")
                                + " key=" + Prop(aem, "keyCode")
                                + " pole=" + Prop(aem, "axisContribution"));
                }
            }
            Say(sb.ToString().TrimEnd());
        }

        /// <summary>删掉某个 action 上的某个键（撤销 rebind 用）。</summary>
        private void Unbind(string rest)
        {
            var s = rest.Trim();

            // 可选第三段：Positive / Negative，只拆掉这一条，同键的另一方向留着
            var poleFilter = (string)null;
            var lowTail = s.Length >= 9 ? s.Substring(s.Length - 9).ToLower() : "";
            if (lowTail == " negative") { poleFilter = "Negative"; s = s.Substring(0, s.Length - 9).Trim(); }
            else if (lowTail == " positive") { poleFilter = "Positive"; s = s.Substring(0, s.Length - 9).Trim(); }

            var sp = s.LastIndexOf(' ');
            if (sp < 0) { Fail("BAD_ARGS", "unbind needs \"<Action Name> <Key> [Positive|Negative]\""); return; }

            var actionName = s.Substring(0, sp).Trim();
            var keyName = s.Substring(sp + 1).Trim();

            var maps = PlayerMaps(0);
            if (maps == null) { Fail("NOT_FOUND", "unbind -> player maps not available"); return; }

            var actionId = ActionIdOf(actionName);
            if (actionId < 0) { Fail("NOT_FOUND", "unbind -> action not found: " + actionName); return; }

            var poleEnum = FindType("Rewired.Pole");
            var modEnum = FindType("Rewired.ModifierKeyFlags");
            if (poleEnum == null || modEnum == null) { Fail("NOT_FOUND", "unbind -> Rewired enums missing"); return; }
            var mod = Enum.Parse(modEnum, "None");

            var removed = 0;
            foreach (var map in AllKeyboardMaps(maps))
            {
                if (map == null) { continue; }
                var get = map.GetType().GetMethod("GetElementMapsWithAction", new[] { typeof(int) });
                var delAll = map.GetType().GetMethod("DeleteElementMapsWithAction", new[] { typeof(int) });
                var create = map.GetType().GetMethod("CreateElementMap", new[] { typeof(int), poleEnum, typeof(KeyCode), modEnum });
                if (get == null || delAll == null || create == null) { continue; }

                // ActionElementMap 没有公开的 elementMapId，无法精确删单条：
                // 只能把该 action 的绑定整组删掉，再把其余键按原样重建。
                var arr = (Array)get.Invoke(map, new object[] { actionId });
                var keepKey = new List<KeyCode>();
                var keepPole = new List<object>();
                var keepMod = new List<object>();
                var hit = 0;

                for (var i = 0; i < arr.Length; i++)
                {
                    var aem = arr.GetValue(i);
                    if (Prop(aem, "enabled") != "True") { continue; }
                    var k = Prop(aem, "keyCode");
                    if (string.IsNullOrEmpty(k)) { continue; }
                    if (k == keyName)
                    {
                        if (poleFilter == null || Prop(aem, "axisContribution") == poleFilter) { hit++; continue; }
                    }
                    keepKey.Add((KeyCode)Enum.Parse(typeof(KeyCode), k, true));
                    keepPole.Add(Enum.Parse(poleEnum, Prop(aem, "axisContribution")));

                    // 重建必须带原修饰键，否则方向键的 Shift 变体被抹成 None
                    var modText = Prop(aem, "modifierKeyFlags");
                    if (string.IsNullOrEmpty(modText) || modText == "0") { modText = "None"; }
                    keepMod.Add(Enum.Parse(modEnum, modText));
                }

                if (hit == 0) { continue; }
                delAll.Invoke(map, new object[] { actionId });
                for (var i = 0; i < keepKey.Count; i++)
                {
                    create.Invoke(map, new object[] { actionId, keepPole[i], keepKey[i], keepMod[i] });
                }
                removed += hit;
            }

            Say("unbind " + actionName + " - " + keyName + " -> removed " + removed);

            var sb = new StringBuilder();
            foreach (var map in AllKeyboardMaps(maps))
            {
                var g = map.GetType().GetMethod("GetElementMapsWithAction", new[] { typeof(int) });
                if (g == null) { continue; }
                var arr = (Array)g.Invoke(map, new object[] { actionId });
                for (var i = 0; i < arr.Length; i++)
                {
                    var aem = arr.GetValue(i);
                    sb.AppendLine("  now action=" + actionId + " key=" + Prop(aem, "keyCode"));
                }
            }
            Say(sb.ToString().TrimEnd());
        }

        private static List<object> KeyboardMapList()
        {
            var maps = PlayerMaps(0);
            if (maps == null) { return null; }
            var src = AllKeyboardMaps(maps);
            if (src == null) { return null; }
            var list = new List<object>();
            foreach (var m in src) { if (m != null) { list.Add(m); } }
            return list;
        }

        private static int AddKeyToAllMaps(List<object> maps, int actionId, KeyCode key)
        {
            var poleEnum = FindType("Rewired.Pole");
            var modEnum = FindType("Rewired.ModifierKeyFlags");
            if (poleEnum == null || modEnum == null || maps == null) { return 0; }

            var pole = Enum.Parse(poleEnum, "Positive");
            var mod = Enum.Parse(modEnum, "None");
            var applied = 0;

            foreach (var map in maps)
            {
                var create = map.GetType().GetMethod("CreateElementMap",
                    new[] { typeof(int), poleEnum, typeof(KeyCode), modEnum });
                if (create == null) { continue; }
                if ((bool)create.Invoke(map, new object[] { actionId, pole, key, mod })) { applied++; }
            }
            return applied;
        }

        /// <summary>覆盖语义：先清空该 action 的所有键，再只挂这一个键。</summary>
        private static bool SetKey(string actionName, string keyName, out string msg)
        {
            return SetKeys(actionName, new List<string> { keyName }, out msg);
        }

        /// <summary>覆盖语义：清空该 action 的所有键，再按顺序挂上这组键。</summary>
        private static bool SetKeys(string actionName, List<string> keyNames, out string msg)
        {
            var specs = new List<KeySpec>();
            for (var i = 0; i < keyNames.Count; i++) { specs.Add(new KeySpec(keyNames[i])); }
            return SetKeySpecs(actionName, specs, out msg);
        }

        /// <summary>一个待建的绑定：键 + 方向 + 修饰键。持久化重放和 setkey 都走这里。</summary>
        private class KeySpec
        {
            public string KeyName;
            public string Pole = "Positive";
            public string Mod = "None";

            public KeySpec(string keyName) { KeyName = keyName; }
        }

        /// <summary>覆盖语义：清空该 action 的全部绑定，再按 (键, 方向, 修饰键) 逐条重建。</summary>
        private static bool SetKeySpecs(string actionName, List<KeySpec> specs, out string msg)
        {
            msg = null;

            var actionId = ActionIdOf(actionName);
            if (actionId < 0) { msg = "action not found"; return false; }

            var keys = new List<KeyCode>();
            foreach (var s in specs)
            {
                KeyCode key;
                try { key = (KeyCode)Enum.Parse(typeof(KeyCode), s.KeyName, true); }
                catch { msg = "unknown KeyCode: " + s.KeyName; return false; }
                keys.Add(key);
            }

            var maps = KeyboardMapList();
            if (maps == null) { msg = "maps unavailable"; return false; }

            var poleEnum = FindType("Rewired.Pole");
            var modEnum = FindType("Rewired.ModifierKeyFlags");
            if (poleEnum == null || modEnum == null) { msg = "Rewired enums missing"; return false; }

            foreach (var map in maps)
            {
                var delAll = map.GetType().GetMethod("DeleteElementMapsWithAction", new[] { typeof(int) });
                if (delAll != null) { delAll.Invoke(map, new object[] { actionId }); }
            }

            var applied = 0;
            for (var i = 0; i < specs.Count; i++)
            {
                object pole, mod;
                try { pole = Enum.Parse(poleEnum, specs[i].Pole); }
                catch { pole = Enum.Parse(poleEnum, "Positive"); }
                try { mod = Enum.Parse(modEnum, specs[i].Mod.Replace("+", ", ")); }
                catch { mod = Enum.Parse(modEnum, "None"); }

                foreach (var map in maps)
                {
                    var create = map.GetType().GetMethod("CreateElementMap",
                        new[] { typeof(int), poleEnum, typeof(KeyCode), modEnum });
                    if (create == null) { continue; }
                    if ((bool)create.Invoke(map, new object[] { actionId, pole, keys[i], mod })) { applied++; }
                }
            }

            var names = new StringBuilder();
            for (var i = 0; i < specs.Count; i++)
            {
                if (i > 0) { names.Append(" + "); }
                names.Append(specs[i].KeyName);
                if (specs[i].Pole == "Negative") { names.Append("(负)"); }
            }
            msg = "set " + actionName + " = " + names + " (" + applied + " map)";
            return applied > 0;
        }

        private static string KeysOverridePath()
        {
            return Path.Combine(Paths.ConfigPath, "mmxr_keys.txt");
        }

        /// <summary>把当前运行时键盘 map 全量写进 mmxr_keys.txt —— 重启游戏后照这份重建。</summary>
        private void SaveKeysToDisk()
        {
            var maps = KeyboardMapList();
            if (maps == null || maps.Count == 0) { Fail("NOT_FOUND", "savekeys -> player maps not available"); return; }

            var names = ActionNameMap();
            if (names.Count == 0) { Fail("NOT_FOUND", "savekeys -> action name table unavailable"); return; }

            var perAction = new Dictionary<int, List<string>>();
            var order = new List<int>();

            foreach (var map in maps)
            {
                var get = map.GetType().GetMethod("GetElementMaps", Type.EmptyTypes);
                if (get == null) { continue; }
                var arr = (Array)get.Invoke(map, null);
                for (var i = 0; i < arr.Length; i++)
                {
                    var aem = arr.GetValue(i);
                    var idText = Prop(aem, "actionId");
                    int id;
                    if (!int.TryParse(idText, out id)) { continue; }
                    var key = Prop(aem, "keyCode");
                    if (string.IsNullOrEmpty(key)) { continue; }

                    var mod = Prop(aem, "modifierKeyFlags");
                    if (string.IsNullOrEmpty(mod) || mod == "0") { mod = "None"; }

                    if (!perAction.ContainsKey(id))
                    {
                        perAction[id] = new List<string>();
                        order.Add(id);
                    }
                    perAction[id].Add(key + " " + Prop(aem, "axisContribution") + " " + mod.Replace(", ", "+"));
                }
                break;   // 本作只有 1 个键盘 map，多份也不会各自写得不一样
            }

            var sb = new StringBuilder();
            sb.AppendLine("# mmxr 自定义键位 —— 由键位面板保存，删掉本文件即回到游戏默认");
            sb.AppendLine("# 每行： <Action> = <KeyCode> <Positive|Negative> <修饰键，多个用 + 连>");
            sb.AppendLine("# 同一 Action 多行 = 该功能的整组键（会先清空再按这些行重建）");
            sb.AppendLine();

            var sorted = new List<int>();
            foreach (var kv in names) { sorted.Add(kv.Key); }
            sorted.Sort();

            var count = 0;
            foreach (var id in sorted)
            {
                List<string> rows;
                if (!perAction.TryGetValue(id, out rows)) { continue; }
                sb.AppendLine("# " + names[id]);
                for (var i = 0; i < rows.Count; i++) { sb.AppendLine(names[id] + " = " + rows[i]); count++; }
                sb.AppendLine();
            }

            try
            {
                File.WriteAllText(KeysOverridePath(), sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                Fail("IO_ERROR", "savekeys -> " + e.GetType().Name + ": " + e.Message);
                return;
            }

            // 写过就不用再等启动重放覆盖；本进程内的改动已经是这份文件的内容
            _keysApplied = true;
            Say("savekeys -> " + count + " binding(s) saved to " + KeysOverridePath());
        }

        /// <summary>删掉 mmxr_keys.txt：下次启动不再套用任何自定义键位。</summary>
        private void ClearKeysOnDisk()
        {
            var path = KeysOverridePath();
            if (!File.Exists(path)) { Say("clearkeys -> no override file, nothing to clear"); return; }
            try
            {
                File.Delete(path);
                Say("clearkeys -> removed " + path);
            }
            catch (Exception e)
            {
                Fail("IO_ERROR", "clearkeys -> " + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>Rewired 未初始化时重放会抛 NRE，所以整段包住，就绪后只跑一次。</summary>
        private void TryApplyKeyOverrides()
        {
            // 先抓默认快照：此刻 map 还没被本插件改过，读到什么就是游戏默认。
            // 抓不到（Rewired 未就绪）就先退出，不置 _keysApplied，下帧再试。
            if (!File.Exists(DefaultsPath()))
            {
                WriteDefaultsIfMissing();
                if (!File.Exists(DefaultsPath())) { return; }
            }

            var path = Path.Combine(Paths.ConfigPath, "mmxr_keys.txt");
            if (!File.Exists(path)) { _keysApplied = true; return; }

            List<object> maps;
            try { maps = KeyboardMapList(); }
            catch { return; }
            if (maps == null || maps.Count == 0) { return; }   // 还没就绪，下次再试

            _keysApplied = true;

            var applied = 0;
            var failed = new StringBuilder();

            try
            {
                // 同一 Action 出现多行 = 该 action 的一组键（覆盖语义，一起生效）
                // 新格式： <Action> = <Key> [<Pole> [<Mod，多个用 + 连>]]   例：Move Vertical = S Negative
                // 旧格式仍认： <Action> <Key>                               例：Decide F
                var byAction = new Dictionary<string, List<KeySpec>>(StringComparer.Ordinal);
                var order = new List<string>();

                foreach (var raw in File.ReadAllLines(path))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#') { continue; }

                    var eq = line.IndexOf(" = ", StringComparison.Ordinal);
                    if (eq > 0)
                    {
                        var act = line.Substring(0, eq).Trim();
                        var parts = line.Substring(eq + 3).Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length == 0) { failed.Append(" bad:[" + line + "]"); continue; }

                        var spec = new KeySpec(parts[0]);
                        if (parts.Length > 1) { spec.Pole = parts[1]; }
                        if (parts.Length > 2) { spec.Mod = parts[2]; }

                        if (!byAction.ContainsKey(act))
                        {
                            byAction[act] = new List<KeySpec>();
                            order.Add(act);
                        }
                        byAction[act].Add(spec);
                        continue;
                    }

                    var sp = line.IndexOf(' ');
                    if (sp < 0) { failed.Append(" bad:[" + line + "]"); continue; }

                    var legacyAct = line.Substring(0, sp).Trim();
                    var legacyKey = line.Substring(sp + 1).Trim();

                    if (!byAction.ContainsKey(legacyAct))
                    {
                        byAction[legacyAct] = new List<KeySpec>();
                        order.Add(legacyAct);
                    }
                    byAction[legacyAct].Add(new KeySpec(legacyKey));
                }

                foreach (var act in order)
                {
                    string msg;
                    if (SetKeySpecs(act, byAction[act], out msg)) { applied++; }
                    else { failed.Append(" [" + act + ": " + msg + "]"); }
                }
            }
            catch (Exception e)
            {
                _log.LogError("key overrides crashed: " + e.GetType().Name + ": " + e.Message);
                return;
            }

            _log.LogInfo("key overrides applied=" + applied + " failed=" + (failed.Length > 0 ? failed.ToString().Trim() : "none"));
        }

        private void SetKeyCommand(string rest)
        {
            var s = rest.Trim();
            var sp = s.LastIndexOf(' ');
            if (sp < 0) { Fail("BAD_ARGS", "setkey needs \"<Action Name> <Key>\""); return; }

            var actionName = s.Substring(0, sp).Trim();
            var keyName = s.Substring(sp + 1).Trim();

            string msg;
            if (!SetKey(actionName, keyName, out msg)) { Fail("BAD_ARGS", "setkey -> " + msg); return; }
            Say(msg);

            var actionId = ActionIdOf(actionName);
            foreach (var map in KeyboardMapList())
            {
                var g = map.GetType().GetMethod("GetElementMapsWithAction", new[] { typeof(int) });
                if (g == null) { continue; }
                var arr = (Array)g.Invoke(map, new object[] { actionId });
                for (var i = 0; i < arr.Length; i++)
                {
                    Say("  now action=" + actionId + " key=" + Prop(arr.GetValue(i), "keyCode"));
                }
            }
        }

        // ---------- 截图 ----------

        private void Shot(string path, bool jpg)
        {
            var w = Screen.width;
            var h = Screen.height;

            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            ScreenCapture.CaptureScreenshotIntoRenderTexture(rt);

            // CaptureScreenshotIntoRenderTexture 的像素相对 RT 坐标是上下颠倒的，
            // 用 Blit 的 scale/offset 翻一次，省掉逐行交换。
            var rt2 = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(rt, rt2, new Vector2(1f, -1f), new Vector2(0f, 1f));
            RenderTexture.ReleaseTemporary(rt);

            var prev = RenderTexture.active;
            RenderTexture.active = rt2;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply(false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt2);

            File.WriteAllBytes(path, jpg ? tex.EncodeToJPG(85) : tex.EncodeToPNG());
            Destroy(tex);
        }

        // ---------- 点击 ----------

        private void Click(int x, int y)
        {
            var es = EventSystem.current;
            if (es == null) { Fail("NOT_FOUND", "click -> no EventSystem"); return; }

            var ped = new PointerEventData(es);
            ped.position = new Vector2(x, Screen.height - y);
            ped.button = PointerEventData.InputButton.Left;
            ped.clickCount = 1;
            ped.pointerId = -1;

            var hits = new List<RaycastResult>();
            es.RaycastAll(ped, hits);
            if (hits.Count == 0) { Fail("NO_HIT", "click " + x + "," + y + " -> no raycast hit"); return; }

            var go = hits[0].gameObject;
            Say("click " + x + "," + y + " -> " + PathOf(go.transform) + " (" + hits.Count + " hits)");

            ExecuteEvents.ExecuteHierarchy(go, ped, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(go, ped, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(go, ped, ExecuteEvents.pointerClickHandler);
        }

        // ---------- 光标 ----------

        private static Mm24f.UI.MenuCursor FindMc()
        {
            return UnityEngine.Object.FindObjectOfType<Mm24f.UI.MenuCursor>();
        }

        private void Cursor(string dir)
        {
            var mc = FindMc();
            if (mc == null) { Fail("NOT_FOUND", "cursor -> no MenuCursor"); return; }

            var cur = mc.Current;
            if (cur == null) { Say("cursor -> no current target"); return; }

            switch (dir)
            {
                case "up":
                    Move(mc, cur, cur.Up);
                    return;
                case "down":
                    Move(mc, cur, cur.Down);
                    return;
                case "left":
                    Move(mc, cur, cur.Left);
                    return;
                case "right":
                    Move(mc, cur, cur.Right);
                    return;

                case "decide":
                    {
                        Say("cursor decide on " + PathOf(cur.transform));
                        var into = cur.Into;
                        cur.OnDecide.Invoke(cur);
                        if (into != null && into == cur.Into) { mc.MoveInto(into); }
                    }
                    return;

                case "cancel":
                    Say("cursor cancel on " + PathOf(cur.transform));
                    cur.OnCancel.Invoke(cur);
                    return;

                default:
                    State(mc, cur);
                    return;
            }
        }

        private void Move(Mm24f.UI.MenuCursor mc, Mm24f.UI.MenuCursorTarget cur, Mm24f.UI.MenuCursorTarget next)
        {
            if (next == null) { Say("cursor " + PathOf(cur.transform) + " has no such direction"); return; }
            mc.Move(next);
            Say("cursor move -> " + PathOf(next.transform));
        }

        private void State(Mm24f.UI.MenuCursor mc, Mm24f.UI.MenuCursorTarget cur)
        {
            Say("cursor current: " + PathOf(cur.transform) + " [" + LabelOf(cur) + "]");
            Say("  up=" + Dir(cur.Up) + " down=" + Dir(cur.Down) + " left=" + Dir(cur.Left) + " right=" + Dir(cur.Right) + " into=" + Dir(cur.Into));

            foreach (var o in Resources.FindObjectsOfTypeAll(typeof(TextMeshProUGUI)))
            {
                var tmp = o as TextMeshProUGUI;
                if (tmp == null || !tmp.gameObject.activeInHierarchy) { continue; }
                var p = PathOf(tmp.transform);
                if (p.IndexOf("ButtonGuide_Right", StringComparison.Ordinal) < 0) { continue; }
                var s = tmp.text == null ? "" : tmp.text.Trim();
                if (s.Length > 0) { Say("  guide: [" + s + "] @" + p); }
            }
        }

        private static string Dir(Mm24f.UI.MenuCursorTarget t)
        {
            return t == null ? "-" : PathOf(t.transform);
        }

        /// <summary>列出每个可见 MenuCursorTarget 的屏幕中心点（左上原点），避免靠猜坐标。</summary>
        private void Rects()
        {
            foreach (var o in Resources.FindObjectsOfTypeAll(typeof(Mm24f.UI.MenuCursorTarget)))
            {
                var t = o as Mm24f.UI.MenuCursorTarget;
                if (t == null || !t.gameObject.activeInHierarchy) { continue; }

                Transform probe = t.transform;
                foreach (var tmp in t.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    if (!string.IsNullOrEmpty(tmp.text)) { probe = tmp.transform; break; }
                }

                var rt = probe as RectTransform;
                if (rt == null) { continue; }

                var pos = rt.position;
                Say("rect [" + LabelOf(t) + "] center=" + (int)pos.x + "," + (int)(Screen.height - pos.y)
                    + " size=" + (int)rt.rect.width + "x" + (int)rt.rect.height
                    + " @" + PathOf(t.transform));
            }
        }

        private void GuideBox()
        {
            foreach (var o in Resources.FindObjectsOfTypeAll(typeof(RectTransform)))
            {
                var rt = o as RectTransform;
                if (rt == null || !rt.gameObject.activeInHierarchy) { continue; }
                var p = PathOf(rt.transform);
                if (p.IndexOf("ButtonGuide_Right/Layout/Button_", StringComparison.Ordinal) < 0) { continue; }
                if (p.IndexOf("/ButtonIcon") >= 0 || p.IndexOf("/Text_") >= 0) { continue; }

                var pos = rt.position;
                Say("gbox " + rt.name + " center=" + (int)pos.x + "," + (int)(Screen.height - pos.y)
                    + " size=" + (int)rt.rect.width + "x" + (int)rt.rect.height + " @" + p);
            }
        }

        // ---------- 场景与层级读取 ----------

        private void WriteDump(string name, System.Text.StringBuilder sb)
        {
            try
            {
                Directory.CreateDirectory(DumpDir);
                var path = Path.Combine(DumpDir, name + ".txt");
                File.WriteAllText(path, sb.ToString(), System.Text.Encoding.UTF8);
                Say("dump -> " + path + " (" + sb.Length + " chars)");
            }
            catch (Exception e)
            {
                Say("dump " + name + " failed: " + e.GetType().Name + ": " + e.Message);
            }
        }

        private void SceneInfo()
        {
            var n = UnityEngine.SceneManagement.SceneManager.sceneCount;
            Say("sceneCount=" + n);
            for (var i = 0; i < n; i++)
            {
                var s = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (!s.isLoaded) { Say("scene[" + i + "] " + s.name + " (not loaded)"); continue; }

                var roots = s.GetRootGameObjects();
                Say("scene[" + i + "] " + s.name + " roots=" + roots.Length);
                foreach (var r in roots) { Say("  - " + r.name); }
            }
        }

        private void DumpTree(string name, int max, string prefix)
        {
            var sb = new System.Text.StringBuilder();
            var count = 0;

            if (prefix.Length > 0)
            {
                Transform root = null;
                var bestLen = int.MaxValue;
                foreach (var o in Resources.FindObjectsOfTypeAll(typeof(Transform)))
                {
                    var t = o as Transform;
                    if (t == null) { continue; }
                    var p = PathOf(t);
                    if (!p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) { continue; }
                    if (p.Length < bestLen) { bestLen = p.Length; root = t; }
                }

                if (root == null) { Fail("NOT_FOUND", "tree: no node starts with " + prefix); return; }
                sb.Append("### root ").Append(PathOf(root)).Append('\n');
                Walk(root, 1, sb, ref count, max);
                WriteDump(name, sb);
                return;
            }

            var n = UnityEngine.SceneManagement.SceneManager.sceneCount;
            for (var i = 0; i < n; i++)
            {
                var s = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (!s.isLoaded) { continue; }
                sb.Append("### scene ").Append(s.name).Append('\n');
                foreach (var root in s.GetRootGameObjects())
                {
                    Walk(root.transform, 1, sb, ref count, max);
                }
                if (count >= max) { sb.Append("### truncated at ").Append(max).Append('\n'); break; }
            }

            WriteDump(name, sb);
        }

        private void DumpUi(string name, int max, string prefix)
        {
            if (prefix.Length > 0) { DumpTree(name, max, prefix); return; }

            var sb = new System.Text.StringBuilder();
            var count = 0;
            foreach (var o in Resources.FindObjectsOfTypeAll(typeof(Canvas)))
            {
                var c = o as Canvas;
                if (c == null || !c.gameObject.activeInHierarchy) { continue; }
                sb.Append("### canvas ").Append(PathOf(c.transform)).Append(" mode=").Append(c.renderMode).Append('\n');
                Walk(c.transform, 1, sb, ref count, max);
                if (count >= max) { sb.Append("### truncated at ").Append(max).Append('\n'); break; }
            }
            WriteDump(name, sb);
        }

        /// <summary>把某个 UI 子树里所有 Image 的 sprite 贴图落成 PNG（走 RenderTexture，贴图不可读也能拿）。</summary>
        private void DumpTextures(string name, string prefix)
        {
            Transform root = null;
            var bestLen = int.MaxValue;
            foreach (var o in Resources.FindObjectsOfTypeAll(typeof(Transform)))
            {
                var t = o as Transform;
                if (t == null) { continue; }
                var p = PathOf(t);
                if (!p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) { continue; }
                if (p.Length < bestLen) { bestLen = p.Length; root = t; }
            }

            if (root == null) { Fail("NOT_FOUND", "tex: no node starts with " + prefix); return; }

            var dir = Path.Combine(DumpDir, name);
            Directory.CreateDirectory(dir);
            Say("tex root " + PathOf(root) + " -> " + dir);

            var imgs = root.GetComponentsInChildren<Image>(true);
            var n = 0;
            foreach (var img in imgs)
            {
                var sp = img.sprite;
                if (sp == null) { continue; }
                var tex = sp.texture;
                if (tex == null) { continue; }

                var file = Path.Combine(dir, n.ToString("00") + "_" + Sanitize(img.name) + ".png");
                var ok = SaveTexture(tex, file);
                var r = sp.rect;
                Say(string.Format("  [{0}] {1} text={2} {3}x{4} sprite={5} rect=({6},{7},{8},{9}) piv=({10},{11}) ppu={12} -> {13}",
                    n, (ok ? "ok" : "fail"), tex.name, tex.width, tex.height, sp.name,
                    (int)r.x, (int)r.y, (int)r.width, (int)r.height, sp.pivot.x, sp.pivot.y, sp.pixelsPerUnit,
                    ok ? Path.GetFileName(file) : "-"));
                n++;
            }

            if (n == 0) { Say("(no sprite image under this node)"); }
        }

        /// <summary>枚举内存里已加载的 Sprite（名字 / rect 尺寸 / ppu / 贴图名），写 sprites.txt。
        /// 用来补"游戏运行时拼的图集"那部分尺寸规格（包里没有独立 Sprite 的那些）。</summary>
        private void DumpSprites(string kw)
        {
            var seen = new HashSet<string>();
            var rows = new List<string>();
            foreach (var o in Resources.FindObjectsOfTypeAll(typeof(Sprite)))
            {
                var sp = o as Sprite;
                if (sp == null) { continue; }
                var name = sp.name ?? "";
                if (name.EndsWith("(Clone)", StringComparison.Ordinal))
                {
                    name = name.Substring(0, name.Length - 7);
                }
                if (name.Length == 0) { continue; }
                if (!string.IsNullOrEmpty(kw) && name.IndexOf(kw, StringComparison.OrdinalIgnoreCase) < 0) { continue; }
                var r = sp.rect;
                var key = name + "\t" + (int)r.width + "x" + (int)r.height;
                if (!seen.Add(key)) { continue; }
                var tex = sp.texture;
                rows.Add(name + "\t" + (int)r.width + "\t" + (int)r.height + "\t" + sp.pixelsPerUnit.ToString("0.#") + "\t" + (tex != null ? tex.name : "-"));
            }
            rows.Sort(StringComparer.OrdinalIgnoreCase);
            var dir = Path.Combine(DumpDir, "sprites");
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, "sprites-" + (string.IsNullOrEmpty(kw) ? "all" : Sanitize(kw)) + ".txt");
            File.WriteAllLines(file, rows);
            Say("sprites kw=" + (kw ?? "") + " -> " + file + "（" + rows.Count + " 条）");
            var show = rows.Count > 25 ? 25 : rows.Count;
            for (var i = 0; i < show; i++) { Say("  " + rows[i]); }
        }

        private static string Sanitize(string s)        {
            var sb = new System.Text.StringBuilder();
            foreach (var ch in s)
            {
                sb.Append(char.IsLetterOrDigit(ch) || ch == '_' || ch == '-' ? ch : '_');
            }
            return sb.Length == 0 ? "img" : sb.ToString();
        }

        private static bool SaveTexture(Texture tex, string file)
        {
            RenderTexture rt = null;
            var prev = RenderTexture.active;
            Texture2D copy = null;
            try
            {
                rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
                copy.Apply();
                File.WriteAllBytes(file, copy.EncodeToPNG());
                return true;
            }
            catch (Exception e)
            {
                Say("  save texture failed: " + e.GetType().Name + ": " + e.Message);
                return false;
            }
            finally
            {
                RenderTexture.active = prev;
                if (rt != null) { RenderTexture.ReleaseTemporary(rt); }
                if (copy != null) { UnityEngine.Object.Destroy(copy); }
            }
        }

        private void Walk(Transform t, int depth, System.Text.StringBuilder sb, ref int count, int max)
        {
            if (count >= max) { return; }
            count++;

            sb.Append(new string(' ', depth * 2)).Append(t.name);
            if (!t.gameObject.activeSelf) { sb.Append(" [inactive]"); }

            var rt = t as RectTransform;
            if (rt != null)
            {
                var p = rt.position;
                sb.Append(" @").Append((int)p.x).Append(',').Append((int)(Screen.height - p.y))
                    .Append(' ').Append((int)rt.rect.width).Append('x').Append((int)rt.rect.height);
            }

            var comps = t.GetComponents<Component>();
            if (comps.Length > 1)
            {
                var sbC = new System.Text.StringBuilder();
                foreach (var c in comps)
                {
                    if (c == null) { continue; }
                    var tn = c.GetType().Name;
                    if (tn == "Transform" || tn == "RectTransform") { continue; }
                    if (sbC.Length > 0) { sbC.Append(", "); }
                    sbC.Append(tn);
                }
                if (sbC.Length > 0) { sb.Append(" {").Append(sbC).Append('}'); }
            }

            var tmp = t.GetComponent<TextMeshProUGUI>();
            if (tmp != null && !string.IsNullOrEmpty(tmp.text))
            {
                sb.Append(" text=[").Append(tmp.text.Replace("\n", " ").Trim()).Append(']');
            }

            sb.Append('\n');
            for (var i = 0; i < t.childCount; i++) { Walk(t.GetChild(i), depth + 1, sb, ref count, max); }
        }

        private void DumpTexts(string name, string prefix)
        {
            var sb = new System.Text.StringBuilder();
            var hit = 0;
            foreach (var o in Resources.FindObjectsOfTypeAll(typeof(TextMeshProUGUI)))
            {
                var tmp = o as TextMeshProUGUI;
                if (tmp == null || string.IsNullOrEmpty(tmp.text)) { continue; }

                var path = PathOf(tmp.transform);
                if (prefix.Length > 0 && path.IndexOf(prefix, StringComparison.OrdinalIgnoreCase) < 0) { continue; }
                hit++;

                var p = tmp.transform.position;
                sb.Append(tmp.gameObject.activeInHierarchy ? "A " : "- ")
                    .Append((int)p.x).Append(',').Append((int)(Screen.height - p.y)).Append(' ')
                    .Append('[').Append(tmp.text.Replace("\n", " ").Trim()).Append("] ")
                    .Append(path).Append('\n');
            }
            sb.Append("### ").Append(hit).Append(" texts\n");
            WriteDump(name, sb);
        }

        private void FindKw(string kw)
        {
            var sb = new System.Text.StringBuilder();
            var hit = 0;
            foreach (var o in Resources.FindObjectsOfTypeAll(typeof(Transform)))
            {
                var t = o as Transform;
                if (t == null) { continue; }
                var p = PathOf(t);
                if (p.IndexOf(kw, StringComparison.OrdinalIgnoreCase) < 0) { continue; }
                hit++;
                sb.Append(t.gameObject.activeInHierarchy ? "A " : "- ").Append(p).Append('\n');
                if (hit >= 800) { break; }
            }
            sb.Append("### ").Append(hit).Append(" matches for ").Append(kw).Append('\n');
            WriteDump("find", sb);
        }

        private void Panels()
        {
            var seen = new Dictionary<string, int>();
            foreach (var o in Resources.FindObjectsOfTypeAll(typeof(Mm24f.UI.MenuCursorTarget)))
            {
                var t = o as Mm24f.UI.MenuCursorTarget;
                if (t == null || !t.gameObject.activeInHierarchy) { continue; }
                var top = t.transform;
                while (top.parent != null && top.parent.name != "TitleMain" && top.parent.name != "Canvas")
                {
                    top = top.parent;
                }
                var key = PathOf(top);
                seen[key] = seen.TryGetValue(key, out var n) ? n + 1 : 1;
            }

            foreach (var kv in seen) { Say("panel " + kv.Key + " targets=" + kv.Value); }
        }

        // ---------- 反射 ----------

        private void Invoke(string typeName, string method)
        {
            Type t = null;
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try { t = asm.GetType(typeName, false); } catch { }
                if (t != null) { break; }
            }
            if (t == null) { Fail("NOT_FOUND", "invoke -> type not found: " + typeName); return; }

            var m = t.GetMethod(method, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (m == null) { Fail("NOT_FOUND", "invoke -> method not found: " + typeName + "." + method); return; }

            var inst = m.IsStatic ? null : (UnityEngine.Object)UnityEngine.Object.FindObjectOfType(t);
            if (!m.IsStatic && inst == null) { Fail("NOT_FOUND", "invoke -> no instance of " + typeName); return; }

            // 带可选参数的方法（比如 GameManager.BackToTitle(UnityAction callback = null)）要按默认值补参，
            // 直接传 null 数组会抛 TargetParameterCountException。
            var ps = m.GetParameters();
            object[] args = null;
            if (ps.Length > 0)
            {
                args = new object[ps.Length];
                for (var i = 0; i < ps.Length; i++)
                {
                    if (!ps[i].IsOptional) { Say("invoke -> required param not supported: " + ps[i].Name); return; }
                    args[i] = ps[i].DefaultValue;
                }
            }

            m.Invoke(inst, args);
            Say("invoke " + typeName + "." + method + " ok");
        }

        // ---------- 输出 ----------

        private static void Say(string text)
        {
            _log.LogInfo(text);
            lock (_lock) { if (_cap != null) { _cap.AppendLine(text); } }
            try { File.AppendAllText(OutPath, text + Environment.NewLine); } catch { }
        }

        private static string LabelOf(Mm24f.UI.MenuCursorTarget t)
        {
            foreach (var tmp in t.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (!string.IsNullOrEmpty(tmp.text)) { return tmp.text.Replace("\n", " ").Trim(); }
            }
            return "";
        }

        private static string PathOf(Transform t)
        {
            var sb = new System.Text.StringBuilder(t.name);
            for (var p = t.parent; p != null; p = p.parent) { sb.Insert(0, p.name + "/"); }
            return sb.ToString();
        }
    }
}
