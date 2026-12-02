// MMXR 键位面板 —— 左侧功能分组列表 + 右侧仿物理键盘
// 交互：左侧点一个 Action（或点组标题下的条目），右侧键盘上点一下键 → 立刻下发；右键解除。
// 键帽按「功能组」染色：同一功能同一色相，不同功能不同色相；一个键被多组共用时，键帽底部画分段色条。
// 数据只在「连接成功 / 手动刷新 / 每次写入后」各读一次，不做定时轮询。
//
// 编译（C# 5 编译器，勿用插值字符串 / out var / 本地函数 / 元组 / 表达式体成员）：
//   csc /target:winexe /codepage:65001 /optimize
//       /win32manifest:"tools\KeyPanel.exe.manifest"
//       /out:"tools\KeyPanel.exe" "src\KeyPanel\KeyPanel.cs"

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace MmxrKeyPanel
{
    // ---------------- 全局字号 ----------------

    /// <summary>面板所有文字的唯一字号来源：改这里（或点顶栏 A- / A+）全界面一起变。</summary>
    internal static class Ui
    {
        public const string IniPath = @"C:\My\Modding Projects\Metal Max Xeno Reborn Modding\bridge\panel.ini";
        public const int MinScale = 80;
        public const int MaxScale = 220;
        public const int StepSize = 10;

        // 语义档位（像素，未缩放）
        public const float HeadPx = 19f;      // 顶栏标题
        public const float BodyPx = 16f;      // 状态行 / 列表 / 按钮
        public const float SmallPx = 13f;     // 说明行 / 连接状态
        public const float DialogTitlePx = 19f;

        private static int _scale = 140;

        public static int Scale { get { return _scale; } }
        public static float K { get { return _scale / 100f; } }

        public static float S(float px) { return px * K; }
        public static int P(int px) { return (int)Math.Round(px * K); }

        public static Font F(float px, FontStyle st)
        {
            return new Font("Microsoft YaHei UI", S(px), st, GraphicsUnit.Pixel);
        }

        public static Font Body() { return F(BodyPx, FontStyle.Regular); }
        public static Font Small() { return F(SmallPx, FontStyle.Regular); }
        public static Font Head() { return F(HeadPx, FontStyle.Bold); }

        public static void Load()
        {
            try
            {
                if (!File.Exists(IniPath)) { return; }
                foreach (var raw in File.ReadAllLines(IniPath))
                {
                    var line = raw.Trim();
                    if (!line.StartsWith("scale=")) { continue; }
                    var v = int.Parse(line.Substring(6).Trim());
                    if (v >= MinScale && v <= MaxScale) { _scale = v; }
                }
            }
            catch { }
        }

        public static void Save()
        {
            try
            {
                var dir = Path.GetDirectoryName(IniPath);
                if (dir != null && !Directory.Exists(dir)) { Directory.CreateDirectory(dir); }
                File.WriteAllText(IniPath, "scale=" + _scale + "\r\n", new UTF8Encoding(false));
            }
            catch { }
        }

        /// <summary>返回 false 表示已到上下限。</summary>
        public static bool Nudge(bool bigger)
        {
            var v = _scale + (bigger ? StepSize : -StepSize);
            if (v < MinScale || v > MaxScale) { return false; }
            _scale = v;
            Save();
            return true;
        }
    }

    // ---------------- 传输 ----------------

    internal static class Core
    {
        public const int Port = 7391;
        public const string EndMark = "<<<END>>>";

        public static string Send(string text, int timeoutMs) { return SendPort(text, Port, timeoutMs); }

        public static string Send(string text) { return Send(text, 12000); }

        // 独立端口：按键快照走这里，和命令通道分开，不干扰改键
        public static string SendPort(string text, int port, int timeoutMs)
        {
            using (var c = new TcpClient())
            {
                c.NoDelay = true;
                if (!c.ConnectAsync("127.0.0.1", port).Wait(timeoutMs)) { throw new Exception("连接超时"); }
                using (var ns = c.GetStream())
                {
                    ns.ReadTimeout = timeoutMs;
                    ns.WriteTimeout = timeoutMs;
                    var bytes = Encoding.UTF8.GetBytes(text + "\n" + EndMark);
                    ns.Write(bytes, 0, bytes.Length);
                    ns.Flush();

                    var sb = new StringBuilder();
                    var buf = new byte[65536];
                    while (true)
                    {
                        var n = ns.Read(buf, 0, buf.Length);
                        if (n <= 0) { break; }
                        sb.Append(Encoding.UTF8.GetString(buf, 0, n));
                        if (sb.ToString().IndexOf(EndMark, StringComparison.Ordinal) >= 0) { break; }
                    }
                    var all = sb.ToString();
                    var i = all.IndexOf(EndMark, StringComparison.Ordinal);
                    return i >= 0 ? all.Substring(0, i) : all;
                }
            }
        }
    }

    // ---------------- 数据 ----------------

    internal class ActionInfo
    {
        public int Id;
        public string Name;
        public string Kind;
        public List<string> Keys = new List<string>();

        public bool HasKey(string key)
        {
            foreach (var k in Keys) { if (k == key) { return true; } }
            return false;
        }
    }

    internal class KeyCap
    {
        public string Name;    // Unity KeyCode 名
        public string Label;   // 键帽上显示的字
        public int Row;
        public double Col;
        public double W;       // 原始单位宽（物理键盘基准）
        public bool Used;      // 有没有 action 挂在这键上
        public Rectangle Box;
        public List<string> Slots;     // 这个键的 3 个功能槽（空槽为 null，最多 3 项）
    }

    // ---------------- 功能分组 / 配色 ----------------

    internal static class Palette
    {
        public static readonly string[] Names =
        {
            "移动", "光标", "镜头 / 瞄准", "确认 / 取消", "菜单", "载具", "战斗", "调试", "其他"
        };

        public static readonly Color[] Colors =
        {
            Color.FromArgb( 58, 152, 108),   // 0 移动      - 绿
            Color.FromArgb( 52, 136, 158),   // 1 光标      - 青
            Color.FromArgb( 66, 110, 180),   // 2 镜头/瞄准 - 蓝
            Color.FromArgb(190, 124,  48),   // 3 确认/取消 - 橙
            Color.FromArgb(128,  90, 182),   // 4 菜单      - 紫
            Color.FromArgb(184,  74,  88),   // 5 载具      - 红
            Color.FromArgb(172, 148,  54),   // 6 战斗      - 金
            Color.FromArgb( 98, 122,  78),   // 7 调试      - 橄榄
            Color.FromArgb( 98,  98, 108)    // 8 其他      - 灰
        };

        private static readonly Dictionary<string, int> Map = BuildMap();

        private static void Add(Dictionary<string, int> d, int g, string a)
        {
            d[a] = g;
        }

        private static Dictionary<string, int> BuildMap()
        {
            var d = new Dictionary<string, int>(StringComparer.Ordinal);

            Add(d, 0, "Move Horizontal");
            Add(d, 0, "Move Vertical");

            Add(d, 1, "Cursor Up");
            Add(d, 1, "Cursor Down");
            Add(d, 1, "Cursor Left");
            Add(d, 1, "Cursor Right");

            Add(d, 2, "Camera Horizontal");
            Add(d, 2, "Camera Vertical");
            Add(d, 2, "Aim Horizontal");
            Add(d, 2, "Aim Vertical");
            Add(d, 2, "Aim ZoomIn");
            Add(d, 2, "Aim ZoomOut");
            Add(d, 2, "Camera Recenter");
            Add(d, 2, "CameraReCenter");

            Add(d, 3, "Decide");
            Add(d, 3, "Cancel");
            Add(d, 3, "Keyboard Decide");
            Add(d, 3, "Keyboard Cancel");
            Add(d, 3, "Interact");

            Add(d, 4, "Menu");
            Add(d, 4, "MainTab Prev");
            Add(d, 4, "MainTab Next");
            Add(d, 4, "Function1");
            Add(d, 4, "Function2");
            Add(d, 4, "ActionMenu");
            Add(d, 4, "ActionMenuInformation");
            Add(d, 4, "OpenMainMenu");
            Add(d, 4, "OpenSystemMenu");
            Add(d, 4, "CharaChange");

            Add(d, 5, "Walk");
            Add(d, 5, "Vehicle Accel");
            Add(d, 5, "Vehicle Brake");
            Add(d, 5, "RideMenu");

            Add(d, 6, "Turret Rotate R");
            Add(d, 6, "Turret Rotate L");

            Add(d, 7, "DebugMenu");
            Add(d, 7, "DebugLog");
            Add(d, 7, "DEBUG_HIGH_SPEED");
            Add(d, 7, "OnDebug");

            Add(d, 8, "Crouch");
            Add(d, 8, "Runaway");

            return d;
        }

        public static int Of(string action)
        {
            int g;
            return Map.TryGetValue(action, out g) ? g : 8;
        }

        // 组标记，左栏组标题前那个小符号
        public static readonly string[] Icons =
        {
            "▲", "✚", "◎", "✔", "☰", "▶", "★", "⌗", "·"
        };

        // 键帽上那行短名：每组同一功能共用同一个词，避免键帽被长名字撑爆
        private static readonly Dictionary<string, string> ShortMap = BuildShortMap();

        private static void AddS(Dictionary<string, string> d, string a, string s) { d[a] = s; }

        private static Dictionary<string, string> BuildShortMap()
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);

            // 带方向/正反的字写全，免得「移动」「光标」「镜头」几个键看着一模一样
            AddS(d, "Move Horizontal", "左右移动");
            AddS(d, "Move Vertical", "上下移动");

            AddS(d, "Cursor Up", "光标↑");
            AddS(d, "Cursor Down", "光标↓");
            AddS(d, "Cursor Left", "光标←");
            AddS(d, "Cursor Right", "光标→");

            AddS(d, "Camera Horizontal", "镜头左右");
            AddS(d, "Camera Vertical", "镜头上下");
            AddS(d, "Aim Horizontal", "瞄准左右");
            AddS(d, "Aim Vertical", "瞄准上下");
            AddS(d, "Aim ZoomIn", "镜头拉近");
            AddS(d, "Aim ZoomOut", "镜头拉远");
            AddS(d, "Camera Recenter", "镜头回中");
            AddS(d, "CameraReCenter", "镜头回中(旧)");

            AddS(d, "Decide", "确认");
            AddS(d, "Keyboard Decide", "确认(键盘)");
            AddS(d, "Cancel", "取消");
            AddS(d, "Keyboard Cancel", "取消(键盘)");
            AddS(d, "Interact", "交互");

            AddS(d, "Menu", "菜单");
            AddS(d, "MainTab Prev", "上一页");
            AddS(d, "MainTab Next", "下一页");
            AddS(d, "Function1", "功能1");
            AddS(d, "Function2", "功能2");
            AddS(d, "ActionMenu", "行动菜单");
            AddS(d, "ActionMenuInformation", "行动信息");
            AddS(d, "OpenMainMenu", "主菜单");
            AddS(d, "OpenSystemMenu", "系统菜单");
            AddS(d, "CharaChange", "换人");

            AddS(d, "Walk", "步行");
            AddS(d, "Vehicle Accel", "载具加速");
            AddS(d, "Vehicle Brake", "载具刹车");
            AddS(d, "RideMenu", "乘降菜单");

            AddS(d, "Turret Rotate R", "炮塔右转");
            AddS(d, "Turret Rotate L", "炮塔左转");

            AddS(d, "DebugMenu", "调试菜单");
            AddS(d, "DebugLog", "调试日志");
            AddS(d, "DEBUG_HIGH_SPEED", "高速移动");
            AddS(d, "OnDebug", "调试开关");

            AddS(d, "Crouch", "蹲下");
            AddS(d, "Runaway", "逃跑");

            return d;
        }

        public static string Short(string action)
        {
            string s;
            return ShortMap.TryGetValue(action, out s) ? s : action;
        }

        // ---------- 轴类动作按正负方向分名（Positive / Negative 对应哪个方向因动作而异）----------

        private static readonly Dictionary<string, string[]> DirWords = BuildDirWords();

        private static void AddD(Dictionary<string, string[]> d, string a, string pos, string neg)
        {
            d[a] = new[] { pos, neg };
        }

        private static Dictionary<string, string[]> BuildDirWords()
        {
            var d = new Dictionary<string, string[]>(StringComparer.Ordinal);

            // 移动水平：D=Positive 向右，A=Negative 向左
            AddD(d, "Move Vertical", "上移", "下移");
            AddD(d, "Move Horizontal", "右移", "左移");

            // 镜头/瞄准水平：←=Positive 向左转，→=Negative 向右转（和移动的方向定义正好相反）
            AddD(d, "Camera Vertical", "镜头上", "镜头下");
            AddD(d, "Camera Horizontal", "镜头左", "镜头右");
            AddD(d, "Aim Vertical", "瞄准上", "瞄准下");
            AddD(d, "Aim Horizontal", "瞄准左", "瞄准右");

            return d;
        }

        /// <summary>键帽上的功能名：轴类动作连方向一起写（上移 / 下移、镜头左 / 镜头右）。</summary>
        public static string Short(string action, string pole)
        {
            string[] w;
            if (action != null && DirWords.TryGetValue(action, out w))
            {
                var neg = pole != null && pole.StartsWith("Neg", StringComparison.OrdinalIgnoreCase);
                return neg ? w[1] : w[0];
            }
            return Short(action);
        }

        // ---------- 方向相反的动作，不许绑在同一个键上 ----------

        private static readonly Dictionary<string, List<string>> OppMap = BuildOppMap();

        private static void AddO(Dictionary<string, List<string>> d, string a, string b)
        {
            List<string> l;
            if (!d.TryGetValue(a, out l)) { l = new List<string>(); d[a] = l; }
            if (!l.Contains(b)) { l.Add(b); }

            if (!d.TryGetValue(b, out l)) { l = new List<string>(); d[b] = l; }
            if (!l.Contains(a)) { l.Add(a); }
        }

        private static Dictionary<string, List<string>> BuildOppMap()
        {
            var d = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            AddO(d, "Cursor Up", "Cursor Down");
            AddO(d, "Cursor Left", "Cursor Right");
            AddO(d, "Aim ZoomIn", "Aim ZoomOut");
            AddO(d, "Turret Rotate R", "Turret Rotate L");
            AddO(d, "MainTab Next", "MainTab Prev");
            AddO(d, "Vehicle Accel", "Vehicle Brake");

            // 确认 vs 取消：键盘确认也算确认，所以确认组和取消组两两互斥
            AddO(d, "Decide", "Cancel");
            AddO(d, "Decide", "Keyboard Cancel");
            AddO(d, "Keyboard Decide", "Cancel");
            AddO(d, "Keyboard Decide", "Keyboard Cancel");

            return d;
        }

        /// <summary>两个动作互斥吗（上下、左右、放大缩小、左右转、前后页、加速刹车、确认取消）。</summary>
        public static bool Opposite(string a, string b)
        {
            List<string> l;
            return a != null && b != null && OppMap.TryGetValue(a, out l) && l.Contains(b);
        }

        /// <summary>和它互斥的动作（可能不止一个，确认/取消就有两个），没有就返回空表。</summary>
        public static List<string> OppositesOf(string a)
        {
            List<string> l;
            if (a != null && OppMap.TryGetValue(a, out l)) { return l; }
            return new List<string>();
        }

        /// <summary>这个动作是哪一类轴（Positive/Negative 分方向），没有就 null。</summary>
        public static string AxisOf(string action)
        {
            return action != null && DirWords.ContainsKey(action) ? action : null;
        }

        /// <summary>选择器里用的名字：轴类写「上移 / 下移」，其余用短名。</summary>
        public static string PickName(string action)
        {
            // 列表里按「左 / 右」「上 / 下」的自然顺序写，和按键的 Positive 方向无关
            if (action == "Move Horizontal") { return "左移 / 右移"; }
            string[] w;
            if (action != null && DirWords.TryGetValue(action, out w)) { return w[0] + " / " + w[1]; }
            return Short(action);
        }

        // ---------- 每个动作一句话说明（选择器列表用）----------

        private static readonly Dictionary<string, string> Explain = BuildExplain();

        private static void AddE(Dictionary<string, string> d, string a, string x) { d[a] = x; }

        private static Dictionary<string, string> BuildExplain()
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);

            AddE(d, "Move Vertical", "角色前后移动的轴");
            AddE(d, "Move Horizontal", "角色左右平移的轴");
            AddE(d, "Camera Vertical", "镜头俯仰的轴");
            AddE(d, "Camera Horizontal", "镜头左右转的轴");
            AddE(d, "Aim Vertical", "瞄准点上下移的轴");
            AddE(d, "Aim Horizontal", "瞄准点左右移的轴");

            AddE(d, "Cursor Up", "菜单里往上移一格");
            AddE(d, "Cursor Down", "菜单里往下移一格");
            AddE(d, "Cursor Left", "菜单里往左移一格");
            AddE(d, "Cursor Right", "菜单里往右移一格");

            AddE(d, "MainTab Prev", "主菜单上一页（切页）");
            AddE(d, "MainTab Next", "主菜单下一页（切页）");
            AddE(d, "Aim ZoomIn", "瞄准时把镜头推近");
            AddE(d, "Aim ZoomOut", "瞄准时把镜头拉远");
            AddE(d, "Camera Recenter", "镜头回到背后正中");
            AddE(d, "CameraReCenter", "镜头归位（旧名，同样动作）");
            AddE(d, "Turret Rotate L", "开战车时炮塔往左转");
            AddE(d, "Turret Rotate R", "开战车时炮塔往右转");

            AddE(d, "Decide", "确认（默认/手柄）");
            AddE(d, "Keyboard Decide", "确认（键盘）");
            AddE(d, "Cancel", "取消（默认/手柄）");
            AddE(d, "Keyboard Cancel", "取消（键盘，Esc）");
            AddE(d, "Interact", "场景交互：开门、拾取、对话");
            AddE(d, "Menu", "呼出菜单");
            AddE(d, "ActionMenu", "行动菜单");
            AddE(d, "ActionMenuInformation", "行动菜单·信息页");
            AddE(d, "Function1", "功能键 1（游戏内自定义）");
            AddE(d, "Function2", "功能键 2（游戏内自定义）");
            AddE(d, "OpenMainMenu", "打开主菜单");
            AddE(d, "OpenSystemMenu", "打开系统菜单");
            AddE(d, "CharaChange", "切换角色");
            AddE(d, "RideMenu", "乘降菜单：上车 / 下车");

            AddE(d, "Vehicle Accel", "开车时加速前进");
            AddE(d, "Vehicle Brake", "开车时刹车 / 倒车");
            AddE(d, "Walk", "降速走路（不开车时）");
            AddE(d, "Runaway", "逃跑 / 脱离战斗");
            AddE(d, "Crouch", "蹲下");

            AddE(d, "DebugMenu", "游戏自带调试菜单");
            AddE(d, "DebugLog", "调试信息写进日志");
            AddE(d, "DEBUG_HIGH_SPEED", "高速移动（调试）");
            AddE(d, "OnDebug", "开启调试模式");

            return d;
        }

        public static string ExplainOf(string action)
        {
            string s;
            return action != null && Explain.TryGetValue(action, out s) ? s : "";
        }

        // ---------- 这个动作是给谁用的：人 / 战车 / 菜单 / 系统 / 摄像机 ----------

        private static readonly Dictionary<string, string> ActorMap = BuildActorMap();

        private static void AddA(Dictionary<string, string> d, string actor, params string[] actions)
        {
            for (var i = 0; i < actions.Length; i++) { d[actions[i]] = actor; }
        }

        private static Dictionary<string, string> BuildActorMap()
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);

            AddA(d, "人", "Move Vertical", "Move Horizontal", "Walk", "Crouch", "Interact", "Runaway");
            AddA(d, "人 · 菜单", "Decide", "Keyboard Decide", "Cancel", "Keyboard Cancel");
            AddA(d, "人 · 战车", "RideMenu");

            AddA(d, "战车", "Vehicle Accel", "Vehicle Brake", "Turret Rotate L", "Turret Rotate R");

            AddA(d, "菜单", "Cursor Up", "Cursor Down", "Cursor Left", "Cursor Right",
                     "MainTab Prev", "MainTab Next", "Menu", "ActionMenu", "ActionMenuInformation",
                     "Function1", "Function2", "CharaChange");

            AddA(d, "系统", "OpenMainMenu", "OpenSystemMenu", "DebugMenu", "DebugLog",
                     "DEBUG_HIGH_SPEED", "OnDebug");

            AddA(d, "摄像机", "Camera Vertical", "Camera Horizontal", "Camera Recenter", "CameraReCenter",
                       "Aim Vertical", "Aim Horizontal", "Aim ZoomIn", "Aim ZoomOut");

            return d;
        }

        public static string ActorOf(string action)
        {
            string s;
            return action != null && ActorMap.TryGetValue(action, out s) ? s : "其他";
        }

        // ---------- 槽位固定次序：同一键上多块的位置永远一样，不随 rkeys 顺序变 ----------

        private static readonly Dictionary<string, int> SlotRanks = BuildSlotRanks();

        private static void AddR(Dictionary<string, int> d, int rank, params string[] actions)
        {
            for (var i = 0; i < actions.Length; i++) { d[actions[i]] = rank + i; }
        }

        private static Dictionary<string, int> BuildSlotRanks()
        {
            var d = new Dictionary<string, int>(StringComparer.Ordinal);

            // 移动 → 摄像机 → 瞄准：带方向的轴排最前，方向一眼能看到
            AddR(d, 0, "Move Vertical", "Move Horizontal");
            AddR(d, 4, "Camera Vertical", "Camera Horizontal");
            AddR(d, 8, "Aim Vertical", "Aim Horizontal");

            AddR(d, 12, "Cursor Up", "Cursor Down", "Cursor Left", "Cursor Right");
            AddR(d, 20, "Decide", "Keyboard Decide");
            AddR(d, 24, "Cancel", "Keyboard Cancel");
            AddR(d, 28, "Interact");

            AddR(d, 34, "MainTab Prev", "MainTab Next");
            AddR(d, 40, "Aim ZoomIn", "Aim ZoomOut");
            AddR(d, 44, "Turret Rotate L", "Turret Rotate R");
            AddR(d, 48, "Vehicle Accel", "Vehicle Brake");
            AddR(d, 52, "Walk", "RideMenu");

            AddR(d, 60, "Function1", "Function2");
            AddR(d, 64, "ActionMenu", "ActionMenuInformation");
            AddR(d, 68, "Menu", "OpenMainMenu", "OpenSystemMenu");
            AddR(d, 72, "CharaChange", "Crouch", "Runaway");

            AddR(d, 80, "Camera Recenter", "CameraReCenter");
            AddR(d, 90, "DebugMenu", "DebugLog", "DEBUG_HIGH_SPEED", "OnDebug");

            return d;
        }

        /// <summary>没列进表的动作一律排在最后，按名字序保持确定。</summary>
        public static int SlotRankOf(string action)
        {
            int r;
            if (action != null && SlotRanks.TryGetValue(action, out r)) { return r; }
            return 200;
        }

        public static Color Dim(Color c, double k)
        {
            var r = (int)Math.Round(c.R * k);
            var g = (int)Math.Round(c.G * k);
            var b = (int)Math.Round(c.B * k);
            return Color.FromArgb(Clamp(r), Clamp(g), Clamp(b));
        }

        public static Color Mix(Color a, Color b, double k)
        {
            return Color.FromArgb(
                Clamp((int)Math.Round(a.R + (b.R - a.R) * k)),
                Clamp((int)Math.Round(a.G + (b.G - a.G) * k)),
                Clamp((int)Math.Round(a.B + (b.B - a.B) * k)));
        }

        private static int Clamp(int v) { return v < 0 ? 0 : (v > 255 ? 255 : v); }
    }

    // ---------------- 键盘布局 ----------------

    internal static class KbLayout
    {
        private static void Add(List<KeyCap> l, string name, string label, int row, double col, double w)
        {
            var k = new KeyCap();
            k.Name = name;
            k.Label = label;
            k.Row = row;
            k.Col = col;
            k.W = w;
            l.Add(k);
        }

        public static List<KeyCap> Build()
        {
            var l = new List<KeyCap>();

            // 行 0：Esc + F1..F12 + 空
            Add(l, "Escape", "Esc", 0, 0, 1);
            for (var i = 1; i <= 13; i++) { Add(l, "F" + i, "F" + i, 0, 1.0 + (i - 1) * 1.0, 1); }
            Add(l, "PrintScreen", "PrtSc", 0, 14.25, 1);
            Add(l, "ScrollLock", "ScrLk", 0, 15.25, 1);
            Add(l, "Pause", "Pause", 0, 16.25, 1.75);

            // 行 1：数字行 + 退格；右侧小键盘 7/8/9
            Add(l, "BackQuote", "`", 1, 0, 1);
            for (var i = 0; i < 10; i++)
            {
                var name = i == 9 ? "Alpha0" : "Alpha" + (i + 1);
                var label = i == 9 ? "0" : (i + 1).ToString();
                Add(l, name, label, 1, 1 + i, 1);
            }
            Add(l, "Minus", "-", 1, 11, 1);
            Add(l, "Equals", "=", 1, 12, 1);
            Add(l, "Backspace", "退格", 1, 13, 2);
            Add(l, "Keypad7", "7", 1, 15, 1);
            Add(l, "Keypad8", "8", 1, 16, 1);
            Add(l, "Keypad9", "9", 1, 17, 1);

            // 行 2：Tab + QWERTY + 符号；右侧 4/5/6
            Add(l, "Tab", "Tab", 2, 0, 1.5);
            var qrow = new[] { "Q", "W", "E", "R", "T", "Y", "U", "I", "O", "P" };
            for (var i = 0; i < qrow.Length; i++) { Add(l, qrow[i], qrow[i], 2, 1.5 + i, 1); }
            Add(l, "LeftBracket", "[", 2, 11.5, 1);
            Add(l, "RightBracket", "]", 2, 12.5, 1);
            Add(l, "Backslash", "\\", 2, 13.5, 1.5);
            Add(l, "Keypad4", "4", 2, 15, 1);
            Add(l, "Keypad5", "5", 2, 16, 1);
            Add(l, "Keypad6", "6", 2, 17, 1);

            // 行 3：Caps + ASDFGHJKL + 符号 + 回车；右侧 1/2/3
            Add(l, "CapsLock", "Caps", 3, 0, 1.75);
            var arow = new[] { "A", "S", "D", "F", "G", "H", "J", "K", "L" };
            for (var i = 0; i < arow.Length; i++) { Add(l, arow[i], arow[i], 3, 1.75 + i, 1); }
            Add(l, "Semicolon", ";", 3, 10.75, 1);
            Add(l, "Quote", "'", 3, 11.75, 1);
            Add(l, "Return", "回车", 3, 12.75, 2.25);
            Add(l, "Keypad1", "1", 3, 15, 1);
            Add(l, "Keypad2", "2", 3, 16, 1);
            Add(l, "Keypad3", "3", 3, 17, 1);

            // 行 4：Shift + ZXCVBNM + 符号；右侧 0（宽 3）
            Add(l, "LeftShift", "Shift", 4, 0, 2.25);
            var zrow = new[] { "Z", "X", "C", "V", "B", "N", "M" };
            for (var i = 0; i < zrow.Length; i++) { Add(l, zrow[i], zrow[i], 4, 2.25 + i, 1); }
            Add(l, "Comma", ",", 4, 9.25, 1);
            Add(l, "Period", ".", 4, 10.25, 1);
            Add(l, "Slash", "/", 4, 11.25, 1);
            Add(l, "RightShift", "Shift", 4, 12.25, 1.75);
            Add(l, "Keypad0", "0", 4, 15, 3);

            // 行 5：修饰键 + 空格
            Add(l, "LeftControl", "Ctrl", 5, 0, 1.5);
            Add(l, "LeftAlt", "Alt", 5, 1.5, 1.25);
            Add(l, "Space", "空格", 5, 2.75, 6.5);
            Add(l, "RightAlt", "Alt", 5, 9.25, 1.25);
            Add(l, "RightControl", "Ctrl", 5, 10.5, 1.5);
            Add(l, "Menu", "Menu", 5, 12, 1.5);

            // 行 6：方向键 + 编辑键
            Add(l, "LeftArrow", "←", 6, 1, 1);
            Add(l, "UpArrow", "↑", 6, 2, 1);
            Add(l, "DownArrow", "↓", 6, 3, 1);
            Add(l, "RightArrow", "→", 6, 4, 1);
            Add(l, "Home", "Home", 6, 6, 1.5);
            Add(l, "End", "End", 6, 7.5, 1.5);
            Add(l, "PageUp", "PgUp", 6, 9, 1.5);
            Add(l, "PageDown", "PgDn", 6, 10.5, 1.5);
            Add(l, "Insert", "Ins", 6, 12, 1.5);
            Add(l, "Delete", "Del", 6, 13.5, 1.5);

            return l;
        }
    }

    // ---------------- 键盘视图 ----------------

    internal class KeyboardView : Control
    {
        private readonly List<KeyCap> _caps = KbLayout.Build();
        private readonly HashSet<string> _boundCurrent = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<string>> _keyToActions = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        // key|action -> pole（Positive / Negative），用来把「上下移动」拆成上移 / 下移
        private readonly Dictionary<string, string> _poles = new Dictionary<string, string>(StringComparer.Ordinal);

        private const int PadX = 14;
        private const int PadY = 12;
        private const int Gap = 4;
        private const double Units = 18.0;

        private int _keyH = 64;
        private int _topY = 12;

        public event Action<string> KeyClicked;
        public event Action<string> KeyRightClicked;
        public event Action<string> KeyHovered;
        public event Action<string, int> SlotClicked;        // key, slot(0..2)
        public event Action<string, int> SlotRightClicked;   // key, slot(0..2)

        private string _hover;
        private string _hoverAction;   // 鼠标停的那块对应的 action，用来点亮其它同功能的键
        private string _hoverPole;     // 连同方向一起比：上移只点亮别的上移，不点亮下移
        private int _hoverSlot = -1;
        private int _currentGroup = 8;

        private Font _subFont = new Font("Microsoft YaHei UI", 12F, FontStyle.Regular, GraphicsUnit.Pixel);
        private Font _nameFont = new Font("Microsoft YaHei UI", 10F, FontStyle.Regular, GraphicsUnit.Pixel);
        private Font _minFont = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Pixel);
        private Font _titleFont = new Font("Microsoft YaHei UI", 13F, FontStyle.Bold, GraphicsUnit.Pixel);
        private int _fontFor = -1;

        // key → 需要按住 Shift 的 action 名（游戏默认里 方向键 的镜头/瞄准 都是 Shift 修饰）
        private readonly Dictionary<string, HashSet<string>> _shiftNeeded = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        public KeyboardView()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Font = Ui.F(18f, FontStyle.Regular);
            BackColor = Color.FromArgb(22, 22, 24);
        }

        /// <summary>只读数据：每个键上挂了哪些 action、哪些 action 要按 Shift、以及每条的 pole。</summary>
        public void SetBinds(Dictionary<string, List<string>> keyToActions, Dictionary<string, HashSet<string>> shiftNeeded,
                             Dictionary<string, string> poles)
        {
            _keyToActions.Clear();
            if (keyToActions != null) { foreach (var kv in keyToActions) { _keyToActions[kv.Key] = kv.Value; } }

            _shiftNeeded.Clear();
            if (shiftNeeded != null) { foreach (var kv in shiftNeeded) { _shiftNeeded[kv.Key] = kv.Value; } }

            _poles.Clear();
            if (poles != null) { foreach (var kv in poles) { _poles[kv.Key] = kv.Value; } }

            _boundCurrent.Clear();
            _currentGroup = 8;
            Recalc();
            Invalidate();
        }

        private string PoleOf(string key, string action)
        {
            string p;
            return key != null && action != null && _poles.TryGetValue(key + "|" + action, out p) ? p : null;
        }

        public void SetState(HashSet<string> boundToCurrent, Dictionary<string, List<string>> keyToActions, int currentGroup)
        {
            _boundCurrent.Clear();
            if (boundToCurrent != null) { foreach (var k in boundToCurrent) { _boundCurrent.Add(k); } }

            _keyToActions.Clear();
            if (keyToActions != null) { foreach (var kv in keyToActions) { _keyToActions[kv.Key] = kv.Value; } }

            _currentGroup = currentGroup;
            Recalc();
            Invalidate();
        }

        private void Recalc()
        {
            var avail = Width - 2 * PadX;
            if (avail < 200) { avail = 200; }
            var uw = (double)avail / Units;

            var available = Height - 2 * PadY - 6 * Gap;
            var byWidth = uw * 1.15;
            var h = available / 7.0;
            _keyH = (int)Math.Round(Math.Min(h, byWidth));
            if (_keyH < 18) { _keyH = 18; }

            var totalH = 7 * _keyH + 6 * Gap;
            _topY = Math.Max(PadY, (Height - totalH) / 2);

            SyncFonts();

            // 键帽一律按物理键盘的单位宽绘制，不因「没绑功能」而缩小：
            // 同一排的 1 单位键自然等大，整块键盘行高一致，看着整齐。
            for (var r = 0; r < 7; r++)
            {
                var row = new List<KeyCap>();
                foreach (var c in _caps) { if (c.Row == r) { row.Add(c); } }
                row.Sort(delegate(KeyCap a, KeyCap b) { return a.Col.CompareTo(b.Col); });

                for (var i = 0; i < row.Count; i++)
                {
                    var c = row[i];
                    c.Slots = SlotsOf(c.Name);
                    c.Used = c.Slots.Count > 0;

                    var cellX = PadX + c.Col * uw;
                    var cellW = c.W * uw;
                    var y = _topY + r * (_keyH + Gap);

                    c.Box = new Rectangle((int)Math.Round(cellX), y, Math.Max(6, (int)Math.Round(cellW) - Gap), _keyH);
                }
            }
        }

        // 这个键的功能槽：最多 3 个（前 3 个 action，顺序跟 rkeys 一致）
        private List<string> SlotsOf(string key)
        {
            var res = new List<string>();
            List<string> acts;
            if (!_keyToActions.TryGetValue(key, out acts) || acts.Count == 0) { return res; }

            for (var i = 0; i < acts.Count && i < 3; i++) { res.Add(acts[i]); }
            return res;
        }

        // 槽的几何：键名区 + 3 条等高的槽带
        private void SlotRects(KeyCap c, out Rectangle title, out Rectangle[] slots)
        {
            var box = c.Box;
            var titleH = c.Slots.Count > 0 ? Math.Max(18, (int)(box.Height * 0.20)) : 0;
            title = new Rectangle(box.X, box.Y, box.Width, titleH);

            var bodyTop = box.Y + titleH;
            var bodyH = box.Height - titleH - 4;
            var each = Math.Max(8, bodyH / 3);
            slots = new Rectangle[3];
            for (var i = 0; i < 3; i++)
            {
                slots[i] = new Rectangle(box.X + 3, bodyTop + i * each, box.Width - 6, each - 2);
            }
        }

        // 键帽变大时字号跟着长，再乘全局面板字号（顶栏 A- / A+ 改的就是它）
        private void SyncFonts()
        {
            if (_keyH == _fontFor) { return; }
            _fontFor = _keyH;

            var main = Math.Max(17f, Math.Min(34f, _keyH * 0.235f)) * Ui.K;
            var sub = Math.Max(12f, Math.Min(19f, _keyH * 0.130f)) * Ui.K;

            // 字号放大也不能撑破键帽：一条槽大约 keyH×0.19 高
            if (sub > _keyH * 0.19f) { sub = _keyH * 0.19f; }
            if (main > _keyH * 0.30f) { main = _keyH * 0.30f; }

            var old = Font;
            Font = new Font("Microsoft YaHei UI", main, FontStyle.Regular, GraphicsUnit.Pixel);
            if (old != null) { old.Dispose(); }

            var oldSub = _subFont;
            _subFont = new Font("Microsoft YaHei UI", sub, FontStyle.Regular, GraphicsUnit.Pixel);
            if (oldSub != null) { oldSub.Dispose(); }

            var oldTitle = _titleFont;
            _titleFont = new Font("Microsoft YaHei UI", sub + Ui.S(1f), FontStyle.Bold, GraphicsUnit.Pixel);
            if (oldTitle != null) { oldTitle.Dispose(); }

            // 未用键整块居中显示键名，名字长（Shift/PageDown）时退档，免得被省略号切掉
            var oldName = _nameFont;
            _nameFont = new Font("Microsoft YaHei UI", Math.Max(11f, sub * 0.78f), FontStyle.Regular, GraphicsUnit.Pixel);
            if (oldName != null) { oldName.Dispose(); }

            var oldMin = _minFont;
            _minFont = new Font("Microsoft YaHei UI", Math.Max(10f, sub * 0.62f), FontStyle.Regular, GraphicsUnit.Pixel);
            if (oldMin != null) { oldMin.Dispose(); }
        }

        /// <summary>字号改了之后强制重算字（keyH 没变时 SyncFonts 会早退）。</summary>
        public void ForceFonts()
        {
            _fontFor = -1;
            SyncFonts();
            Recalc();
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Recalc();
        }

        private static GraphicsPath Rounded(Rectangle r, int rad)
        {
            var p = new GraphicsPath();
            var d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private List<int> GroupsOf(string key)
        {
            var res = new List<int>();
            List<string> acts;
            if (_keyToActions.TryGetValue(key, out acts))
            {
                foreach (var a in acts)
                {
                    var g = Palette.Of(a);
                    if (!res.Contains(g)) { res.Add(g); }
                }
            }
            return res;
        }

        // 一个键上的功能短名（同词去重，比如 Space 同时是「确认」和「交互」就各算一个）
        private List<string> ShortsOf(string key)
        {
            var res = new List<string>();
            List<string> acts;
            if (!_keyToActions.TryGetValue(key, out acts)) { return res; }

            HashSet<string> shifty;
            _shiftNeeded.TryGetValue(key, out shifty);

            var plain = new List<string>();
            foreach (var a in acts)
            {
                var s = Palette.Short(a, PoleOf(key, a));
                if (shifty != null && shifty.Contains(a))
                {
                    if (!res.Contains("⇧" + s)) { res.Add("⇧" + s); }
                }
                else if (!plain.Contains(s)) { plain.Add(s); }
            }
            res.AddRange(plain.ToArray());
            return res;
        }

        private int Measure(string text)
        {
            if (string.IsNullOrEmpty(text)) { return 0; }
            return TextRenderer.MeasureText(text, _subFont).Width;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);

            foreach (var c in _caps)
            {
                var on = _boundCurrent.Contains(c.Name);
                var groups = GroupsOf(c.Name);
                var hover = _hover == c.Name;

                Color fill, border, text;

                if (on)
                {
                    var baseColor = Palette.Colors[_currentGroup];
                    fill = Palette.Dim(baseColor, 0.62);
                    border = Color.FromArgb(245, 245, 250);
                    text = Color.White;
                }
                else if (groups.Count > 0)
                {
                    var baseColor = Palette.Colors[groups[0]];
                    fill = Palette.Dim(baseColor, 0.34);
                    border = Palette.Dim(baseColor, 0.62);
                    text = Color.FromArgb(226, 226, 234);
                }
                else
                {
                    fill = Color.FromArgb(32, 32, 36);
                    border = Color.FromArgb(48, 48, 56);
                    text = Color.FromArgb(104, 104, 116);
                }

                if (hover)
                {
                    border = Color.FromArgb(214, 176, 60);
                    fill = Palette.Mix(fill, Color.FromArgb(255, 255, 255), 0.10);
                }

                var weight = on ? 2f : 1f;

                // 这个键也挂了鼠标所指的那个功能，但那块排不进 3 个槽（比如方向键的第 4 个）：
                // 整块键帽描金边，表示「同功能的键」
                var peerKey = _hoverAction != null && !hover && HasSameDirOutOfSlots(c, _hoverAction, _hoverPole ?? "");
                if (peerKey)
                {
                    border = Color.FromArgb(232, 196, 80);
                    fill = Palette.Mix(fill, Color.FromArgb(255, 240, 190), 0.10);
                    weight = Math.Max(weight, 2.4f);
                }

                var box = c.Box;

                var path = Rounded(box, 6);
                using (var b = new SolidBrush(fill)) { g.FillPath(b, path); }
                using (var pen = new Pen(border, weight)) { g.DrawPath(pen, path); }

                if (c.Label.Length > 0 && box.Width > 14)
                {
                    var sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    sf.Trimming = StringTrimming.EllipsisCharacter;
                    sf.FormatFlags = StringFormatFlags.NoWrap;

                    Rectangle titleRect;
                    Rectangle[] slotRects;
                    SlotRects(c, out titleRect, out slotRects);

                    // 键名（小方块只画这一个）
                    if (titleRect.Height > 0)
                    {
                        var nameColor = Palette.Mix(text, Color.White, 0.45);
                        using (var b = new SolidBrush(nameColor))
                        {
                            g.DrawString(c.Label, _titleFont, b, titleRect, sf);
                        }
                    }
                    else
                    {
                        using (var b = new SolidBrush(text))
                        {
                            var nf = _subFont;
                            if (!c.Used)
                            {
                                var need = g.MeasureString(c.Label, _subFont).Width;
                                if (need > box.Width - Ui.P(8))
                                {
                                    nf = _nameFont;
                                    if (g.MeasureString(c.Label, _nameFont).Width > box.Width - Ui.P(8)) { nf = _minFont; }
                                }
                            }
                            g.DrawString(c.Label, nf, b, box, sf);
                        }
                    }

                    // 3 个功能槽：一条一个，互不相干，可单独点、单独恢复默认
                    if (c.Used)
                    {
                        HashSet<string> shifty;
                        _shiftNeeded.TryGetValue(c.Name, out shifty);

                        for (var i = 0; i < 3; i++)
                        {
                            var r = slotRects[i];
                            if (r.Width < 8) { continue; }

                            var act = i < c.Slots.Count ? c.Slots[i] : null;
                            var isHover = _hover == c.Name && _hoverSlot == i;
                            // 同一个功能、同一个方向挂在别的键上时，那些键的对应块一起亮
                            var isPeer = !isHover && SameFnDir(c, act);

                            Color slotFill, slotBorder, slotText;
                            if (act != null)
                            {
                                var grp = Palette.Of(act);
                                var c0 = Palette.Colors[grp];
                                slotFill = Palette.Dim(c0, 0.24);
                                slotBorder = Palette.Dim(c0, 0.55);
                                slotText = Color.FromArgb(234, 234, 240);
                            }
                            else
                            {
                                slotFill = Color.FromArgb(38, 38, 43);
                                slotBorder = Color.FromArgb(56, 56, 64);
                                slotText = Color.FromArgb(134, 134, 148);
                            }

                            if (isHover)
                            {
                                slotFill = Palette.Mix(slotFill, Color.FromArgb(255, 255, 255), 0.30);
                                slotBorder = Color.FromArgb(226, 188, 70);
                                slotText = Color.White;
                            }
                            else if (isPeer)
                            {
                                slotFill = Palette.Mix(slotFill, Color.FromArgb(255, 255, 255), 0.18);
                                slotBorder = Color.FromArgb(196, 162, 58);
                                slotText = Color.White;
                            }

                            using (var b = new SolidBrush(slotFill)) { g.FillRectangle(b, r); }
                            using (var pen = new Pen(slotBorder, isHover ? 2f : 1f)) { g.DrawRectangle(pen, r); }

                            var label = "＋";
                            if (act != null)
                            {
                                label = Palette.Short(act, PoleOf(c.Name, act));
                                if (shifty != null && shifty.Contains(act)) { label = "⇧" + label; }
                            }
                            using (var b = new SolidBrush(slotText))
                            {
                                // 名字长了就退一档字号，别让键帽里的字被省略号切掉
                                var f = _subFont;
                                if (g.MeasureString(label, f).Width > r.Width - Ui.P(6))
                                {
                                    f = _nameFont;
                                    if (g.MeasureString(label, f).Width > r.Width - Ui.P(6)) { f = _minFont; }
                                }
                                g.DrawString(label, f, b, r, sf);
                            }
                        }
                    }
                    sf.Dispose();
                }

                path.Dispose();
            }
        }

        private KeyCap Hit(Point p)
        {
            foreach (var c in _caps) { if (c.Box.Contains(p)) { return c; } }
            return null;
        }

        // 点在第几槽：-1 表示点在键名区（不触发改键）
        private int SlotAt(KeyCap c, Point p)
        {
            if (c == null) { return -1; }
            if (!c.Used) { return 0; }   // 空格子也能一路点开设置

            Rectangle titleRect;
            Rectangle[] slotRects;
            SlotRects(c, out titleRect, out slotRects);

            if (!c.Box.Contains(p)) { return -1; }
            if (titleRect.Height > 0 && p.Y < titleRect.Bottom) { return -1; }

            for (var i = 0; i < 3; i++)
            {
                if (slotRects[i].Contains(p)) { return i; }
            }
            if (p.Y < slotRects[0].Y) { return 0; }
            return 2;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var c = Hit(e.Location);
            var name = c == null ? null : c.Name;
            var slot = c == null ? -1 : SlotAt(c, e.Location);

            if (name != _hover || slot != _hoverSlot)
            {
                _hover = name;
                _hoverSlot = slot;
                _hoverAction = slot >= 0 ? ActionAt(name, slot) : null;
                _hoverPole = _hoverAction != null ? PeerPole(name, _hoverAction) : null;
                Invalidate();
                if (KeyHovered != null) { KeyHovered(name); }
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = null;
            _hoverAction = null;
            _hoverPole = null;
            _hoverSlot = -1;
            Invalidate();
            if (KeyHovered != null) { KeyHovered(null); }
        }

        /// <summary>该键是否也挂了这个方向的功能，但没被排进前 3 个槽。</summary>
        private bool HasSameDirOutOfSlots(KeyCap c, string action, string pole)
        {
            List<string> acts;
            if (action == null || c == null || !_keyToActions.TryGetValue(c.Name, out acts)) { return false; }

            for (var i = 0; i < acts.Count; i++)
            {
                if (acts[i] != action) { continue; }
                if (PeerPole(c.Name, action) != pole) { continue; }
                if (i >= 3) { return true; }
            }
            return false;
        }

        private string PeerPole(string key, string action)
        {
            var p = PoleOf(key, action);
            return p == null ? "" : p;
        }

        // 这块是不是和鼠标所指的块「同一个功能、同一个方向」
        private bool SameFnDir(KeyCap c, string action)
        {
            return action != null && _hoverAction != null && action == _hoverAction
                   && PeerPole(c.Name, action) == (_hoverPole ?? "");
        }

        // 第 slot 块上挂的是哪个 action（没有就 null）
        private string ActionAt(string key, int slot)
        {
            List<string> acts;
            if (key == null || !_keyToActions.TryGetValue(key, out acts)) { return null; }
            if (slot < 0 || slot >= 3 || slot >= acts.Count) { return null; }
            return acts[slot];
        }

        /// <summary>强制指定某块为 hover 状态（截图核对用，不依赖真实鼠标）。</summary>
        public void HoverSlot(string key, int slot)
        {
            _hover = key;
            _hoverSlot = slot;
            _hoverAction = slot >= 0 ? ActionAt(key, slot) : null;
            _hoverPole = _hoverAction != null ? PeerPole(key, _hoverAction) : null;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            var c = Hit(e.Location);
            if (c == null) { return; }

            var slot = SlotAt(c, e.Location);
            if (slot < 0) { return; }   // 点在键名区，不触发

            if (e.Button == MouseButtons.Left && SlotClicked != null) { SlotClicked(c.Name, slot); }
            if (e.Button == MouseButtons.Right && SlotRightClicked != null) { SlotRightClicked(c.Name, slot); }

            if (KeyClicked != null) { KeyClicked(c.Name); }
            if (e.Button == MouseButtons.Right && KeyRightClicked != null) { KeyRightClicked(c.Name); }
        }
    }

    // ---------------- 左侧功能列表 ----------------

    internal class RowItem
    {
        public bool IsHead;
        public string Title;
        public int Group;
        public ActionInfo Act;
    }

    internal class ActionList : Control
    {
        private const int RowH = 44;
        private const int HeadH = 40;

        private readonly List<RowItem> _rows = new List<RowItem>();
        private readonly List<ActionInfo> _acts = new List<ActionInfo>();
        private int _offset;
        private int _hoverRow = -1;

        public string Selected;
        public event Action<string> SelectedChanged;
        public event Action<string> ItemRightClicked;

        public ActionList()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Font = new Font("Microsoft YaHei UI", 14F, FontStyle.Regular, GraphicsUnit.Pixel);
            BackColor = Color.FromArgb(26, 26, 29);
        }

        public void SelectItem(string name)
        {
            Selected = name;
            AutoScrollToSelected();
            Invalidate();
        }

        private void AutoScrollToSelected()
        {
            if (Selected == null) { return; }
            var y = 0;
            foreach (var r in _rows)
            {
                var h = r.IsHead ? HeadH : RowH;
                if (!r.IsHead && r.Act.Name == Selected)
                {
                    if (y < _offset) { _offset = Math.Max(0, y - HeadH - 2); }
                    else if (y + h > _offset + Height) { _offset = y + h - Height + 8; }
                    ClampOffset();
                    return;
                }
                y += h;
            }
        }

        public void SetActions(List<ActionInfo> acts)
        {
            _acts.Clear();
            foreach (var a in acts) { _acts.Add(a); }

            _rows.Clear();
            for (var g = 0; g < Palette.Names.Length; g++)
            {
                var members = new List<ActionInfo>();
                foreach (var a in _acts) { if (Palette.Of(a.Name) == g) { members.Add(a); } }
                if (members.Count == 0) { continue; }

                var head = new RowItem();
                head.IsHead = true;
                head.Group = g;
                head.Title = Palette.Icons[g] + " " + Palette.Names[g] + "  ·  " + members.Count;
                _rows.Add(head);

                foreach (var a in members)
                {
                    var r = new RowItem();
                    r.IsHead = false;
                    r.Group = g;
                    r.Act = a;
                    _rows.Add(r);
                }
            }

            ClampOffset();
            AutoScrollToSelected();
            Invalidate();
        }

        private int ContentHeight()
        {
            var h = 0;
            foreach (var r in _rows) { h += r.IsHead ? HeadH : RowH; }
            return h;
        }

        private void ClampOffset()
        {
            var max = ContentHeight() - Height;
            if (max < 0) { max = 0; }
            if (_offset > max) { _offset = max; }
            if (_offset < 0) { _offset = 0; }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ClampOffset();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            _offset -= (e.Delta / 120) * RowH * 2;
            ClampOffset();
            Invalidate();
        }

        private int RowAt(int y)
        {
            var cur = -_offset;
            for (var i = 0; i < _rows.Count; i++)
            {
                var h = _rows[i].IsHead ? HeadH : RowH;
                if (y >= cur && y < cur + h) { return i; }
                cur += h;
            }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var r = RowAt(e.Y);
            if (r != _hoverRow) { _hoverRow = r; Invalidate(); }
            Cursor = (r >= 0 && !_rows[r].IsHead) ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hoverRow = -1;
            Cursor = Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            var r = RowAt(e.Y);
            if (r < 0 || _rows[r].IsHead) { return; }
            var name = _rows[r].Act.Name;

            if (e.Button == MouseButtons.Right)
            {
                if (ItemRightClicked != null) { ItemRightClicked(name); }
                return;
            }

            if (name == Selected) { return; }
            Selected = name;
            Invalidate();
            if (SelectedChanged != null) { SelectedChanged(name); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);

            var sb = new StringBuilder();
            var y = -_offset;
            var idx = 0;
            foreach (var r in _rows)
            {
                var h = r.IsHead ? HeadH : RowH;
                if (y + h < 0) { y += h; idx++; continue; }
                if (y > Height) { break; }

                var gc = Palette.Colors[r.Group];

                if (r.IsHead)
                {
                    using (var b = new SolidBrush(Palette.Dim(gc, 0.58)))
                    {
                        g.FillRectangle(b, 0, y + 10, 4, h - 16);
                    }
                    var f = new Font("Microsoft YaHei UI", 13F, FontStyle.Bold, GraphicsUnit.Pixel);
                    using (var b = new SolidBrush(Palette.Dim(gc, 1.15)))
                    {
                        g.DrawString(r.Title, f, b, 16, y + 10);
                    }
                    f.Dispose();

                    using (var pen = new Pen(Color.FromArgb(40, 40, 46)))
                    {
                        g.DrawLine(pen, 12, y + h - 6, Width - 12, y + h - 6);
                    }
                }
                else
                {
                    var act = r.Act;
                    var sel = act.Name == Selected;
                    var hov = idx == _hoverRow;

                    if (sel)
                    {
                        using (var b = new SolidBrush(Palette.Dim(gc, 0.30)))
                        {
                            g.FillRectangle(b, 0, y + 2, Width, h - 4);
                        }
                        using (var b = new SolidBrush(gc))
                        {
                            g.FillRectangle(b, 0, y + 2, 5, h - 4);
                        }
                    }
                    else if (hov)
                    {
                        using (var b = new SolidBrush(Color.FromArgb(40, 40, 46)))
                        {
                            g.FillRectangle(b, 0, y + 2, Width, h - 4);
                        }
                        using (var b = new SolidBrush(Palette.Dim(gc, 0.72)))
                        {
                            g.FillRectangle(b, 0, y + 2, 5, h - 4);
                        }
                    }
                    else
                    {
                        using (var b = new SolidBrush(Palette.Dim(gc, 0.62)))
                        {
                            g.FillRectangle(b, 0, y + 6, 4, h - 12);
                        }
                    }

                    sb.Length = 0;
                    sb.Append('#').Append(act.Id).Append("  ").Append(act.Name);
                    var nameFont = new Font("Microsoft YaHei UI", 16F, FontStyle.Regular, GraphicsUnit.Pixel);
                    var keyFont = new Font("Microsoft YaHei UI", 13F, FontStyle.Regular, GraphicsUnit.Pixel);
                    var tc = sel ? Color.White : Color.FromArgb(206, 206, 214);
                    using (var b = new SolidBrush(tc))
                    {
                        g.DrawString(sb.ToString(), nameFont, b, 16, y + 4);
                    }
                    var keys = act.Keys.Count == 0 ? "— 无键 —" : string.Join(" / ", act.Keys.ToArray());
                    using (var b = new SolidBrush(sel ? Color.FromArgb(230, 230, 236) : Color.FromArgb(132, 132, 144)))
                    {
                        g.DrawString(keys, keyFont, b, 16, y + 25);
                    }
                    nameFont.Dispose();
                    keyFont.Dispose();
                }

                y += h;
                idx++;
            }

            // 滚动条
            var content = ContentHeight();
            if (content > Height)
            {
                var track = new Rectangle(Width - 6, 2, 4, Height - 4);
                using (var b = new SolidBrush(Color.FromArgb(34, 34, 38))) { g.FillRectangle(b, track); }
                var ratio = (double)Height / content;
                var barH = Math.Max(20, (int)(Height * ratio));
                var maxOff = Math.Max(1, content - Height);
                var barY = 2 + (int)((Height - 4 - barH) * ((double)_offset / maxOff));
                using (var b = new SolidBrush(Color.FromArgb(86, 86, 98)))
                {
                    g.FillRectangle(b, track.X, barY, track.Width, barH);
                }
            }
        }
    }

    // ---------------- 主窗体 ----------------

    public class KeyPanelForm : Form
    {
        private const string LogPath = @"C:\My\Modding Projects\Metal Max Xeno Reborn Modding\bridge\panel.log";

        internal static void Log(string s)
        {
            try { File.AppendAllText(LogPath, DateTime.Now.ToString("HH:mm:ss") + "  " + s + "\r\n", new UTF8Encoding(false)); }
            catch { }
        }

        private readonly KeyboardView _kb = new KeyboardView();
        private readonly Label _head = new Label();
        private readonly Label _status = new Label();
        private readonly Label _hint = new Label();
        private readonly Label _conn = new Label();
        private readonly Label _fsPct = new Label();
        private Button _bRefresh;
        private Button _bGame;
        private Button _bPreset;
        private Button _bUnbound;
        private Button _bDebugNav;
        private Button _fsDown;
        private Button _fsUp;
        private readonly Timer _retry = new Timer();

        private readonly List<ActionInfo> _actions = new List<ActionInfo>();
        private readonly Dictionary<string, List<string>> _keyToActions = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        private readonly Dictionary<string, HashSet<string>> _shiftNeeded = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        private int _boundTotal;

        // key|action -> pole（Positive / Negative）
        private readonly Dictionary<string, string> _poles = new Dictionary<string, string>(StringComparer.Ordinal);

        private int HeadH { get { return Ui.P(58); } }
        private int FootH { get { return Ui.P(78); } }

        public KeyPanelForm()
        {
            Text = "MMXR 键位一览  —  点键帽改键，右键把这个键还原成预设";
            BackColor = Color.FromArgb(22, 22, 24);
            ForeColor = Color.Gainsboro;
            Font = Ui.Body();
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;

            var wa = Screen.PrimaryScreen.WorkingArea;
            var w = Native.ScreenWidth();

            ClientSize = new Size(w, NeedHeight(w));
            Location = new Point(wa.Left, wa.Top);
            Log("layout: w=" + w + " need=" + ClientSize.Height + " wa=" + wa.Width + "x" + wa.Height
                + " bounds=" + Screen.PrimaryScreen.Bounds.Width + "x" + Screen.PrimaryScreen.Bounds.Height
                + " sys=" + Native.ScreenWidth() + "x" + Native.ScreenHeight()
                + " scale=" + Ui.Scale);

            _head.Text = "MMXR 键位一览";
            _head.ForeColor = Color.White;
            Controls.Add(_head);

            _kb.KeyHovered += OnKeyHovered;
            _kb.SlotClicked += OnSlotClicked;
            _kb.SlotRightClicked += OnSlotRightClicked;
            Controls.Add(_kb);

            _bRefresh = MakeButton("刷新", delegate { Reload(); });
            _bGame = MakeButton("切回游戏", delegate { BackToGame(); });
            _bPreset = MakeButton("恢复预设", delegate { ResetAllToPreset(); });
            _bUnbound = MakeButton("未绑定 0", delegate { ShowUnbound(); });
            _bDebugNav = MakeButton("调试导航", delegate { ShowDebugNav(); });
            _fsDown = MakeButton("A-", delegate { NudgeFont(false); });
            _fsUp = MakeButton("A+", delegate { NudgeFont(true); });
            Controls.Add(_bRefresh);
            Controls.Add(_bGame);
            Controls.Add(_bPreset);
            Controls.Add(_bUnbound);
            Controls.Add(_bDebugNav);
            Controls.Add(_fsDown);
            Controls.Add(_fsUp);

            _fsPct.TextAlign = ContentAlignment.MiddleCenter;
            _fsPct.ForeColor = Color.FromArgb(150, 150, 162);
            Controls.Add(_fsPct);

            _conn.TextAlign = ContentAlignment.MiddleRight;
            _conn.ForeColor = Color.Gray;
            Controls.Add(_conn);

            _status.ForeColor = Color.FromArgb(150, 150, 162);
            Controls.Add(_status);

            _hint.ForeColor = Color.FromArgb(122, 122, 134);
            _hint.Text = "键帽颜色 = 所属功能组　·　＋ = 空槽，可点开加功能　·　⇧ = 要按住 Shift　·　左键点槽改功能（改完自动存盘，重启游戏仍在）　·　右键把该键恢复默认　·　右上「恢复预设」= 全部还原";
            Controls.Add(_hint);

            ApplyFonts();
            _fsPct.Text = Ui.Scale + "%";
            LayoutAll();

            _retry.Interval = 4000;
            _retry.Tick += delegate { if (_conn.Tag == null) { Reload(true); } };
            _retry.Start();

            Shown += delegate
            {
                Native.DarkTitle(Handle);
                Log("shown hwnd=" + Handle.ToInt64() + " client=" + ClientSize.Width + "x" + ClientSize.Height
                    + " rect=" + Location.X + "," + Location.Y);
                Reload();
            };
        }

        private Button MakeButton(string text, EventHandler h)
        {
            var b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = Color.FromArgb(48, 48, 54);
            b.ForeColor = Color.Gainsboro;
            b.FlatAppearance.BorderColor = Color.FromArgb(74, 74, 84);
            b.Click += h;
            return b;
        }

        // 全界面字体只从这里派生，改字号就调 ApplyFonts
        private void ApplyFonts()
        {
            _head.Font = Ui.Head();
            _status.Font = Ui.Body();
            _conn.Font = Ui.Small();
            _hint.Font = Ui.Small();
            _fsPct.Font = Ui.Small();
            if (_bRefresh != null) { _bRefresh.Font = Ui.Body(); }
            if (_bGame != null) { _bGame.Font = Ui.Body(); }
            if (_bPreset != null) { _bPreset.Font = Ui.Body(); }
            if (_bDebugNav != null) { _bDebugNav.Font = Ui.Body(); }
            if (_fsDown != null) { _fsDown.Font = Ui.Body(); }
            if (_fsUp != null) { _fsUp.Font = Ui.Body(); }
        }

        private int NeedHeight(int w)
        {
            var uw = (w - 28) / 18.0;
            var need = (int)Math.Round(7 * uw * 1.15 + 24 + HeadH + FootH);
            var maxH = Math.Min(Screen.PrimaryScreen.WorkingArea.Height, Native.ScreenHeight() - 60);
            if (maxH < 500) { maxH = 700; }
            return need > maxH ? maxH : need;
        }

        private void NudgeFont(bool bigger)
        {
            if (!Ui.Nudge(bigger))
            {
                SetStatus("字号已经到" + (bigger ? "上限" : "下限") + "了", true);
                return;
            }
            ApplyFonts();
            var w = ClientSize.Width;
            ClientSize = new Size(w, NeedHeight(w));
            LayoutAll();
            _kb.ForceFonts();
            _fsPct.Text = Ui.Scale + "%";
            SetStatus("字号 " + Ui.Scale + "%　（存到 bridge\\panel.ini，下次启动沿用）", false);
            Log("font " + Ui.Scale + "% client=" + ClientSize.Width + "x" + ClientSize.Height);
        }

        /// <summary>截图核对用：把某键第 slot 块置为 hover，看同功能的键有没有一起亮。</summary>
        public void ForceHover(string key, int slot)
        {
            _kb.HoverSlot(key, slot);
        }

        /// <summary>截图核对用：直接按「点这个键的这块」走一遍，会弹出选择器；filter 预填搜索框。</summary>
        public void ForcePick(string key, int slot, string filter)
        {
            _shotPickFilter = filter;
            OnSlotClicked(key, slot);
            _shotPickFilter = null;
        }

        /// <summary>截图核对用：选择器开着的时候替用户点「确定」。</summary>
        public void ForceAcceptPick()
        {
            if (_dlg != null) { _dlg.ForceAccept(); }
        }

        private ActionPickerForm _dlg;
        private string _shotPickFilter;

        private void SetStatus(string text, bool error)
        {
            _status.Text = text;            _status.ForeColor = error ? Color.Salmon : Color.FromArgb(150, 150, 162);
        }

        // 窗口缩放时整块重排：键盘铺满剩余空间，按钮贴着右上角
        private void LayoutAll()
        {
            if (_bRefresh == null || _bGame == null || _bPreset == null || _bUnbound == null || _fsDown == null || _fsUp == null || _bDebugNav == null) { return; }

            var w = ClientSize.Width;
            var h = ClientSize.Height;
            if (w < 400) { w = 400; }
            if (h < 260) { h = 260; }

            var btnH = Ui.P(30);
            var btnY = Ui.P(14);
            var gap = Ui.P(10);

            var headW = Math.Min(Ui.P(760), Math.Max(Ui.P(160), w - Ui.P(540)));
            _head.SetBounds(Ui.P(16), Ui.P(14), headW, Ui.P(30));

            var xGame = w - Ui.P(16) - Ui.P(124);
            var xPreset = xGame - gap - Ui.P(104);
            var xRefresh = xPreset - gap - Ui.P(96);
            var xUnbound = xRefresh - gap - Ui.P(112);
            var xUp = xUnbound - gap - Ui.P(44);
            var xPct = xUp - Ui.P(56);
            var xDown = xPct - Ui.P(44);

            _bGame.SetBounds(xGame, btnY, Ui.P(124), btnH);
            _bPreset.SetBounds(xPreset, btnY, Ui.P(104), btnH);
            _bRefresh.SetBounds(xRefresh, btnY, Ui.P(96), btnH);
            _bUnbound.SetBounds(xUnbound, btnY, Ui.P(112), btnH);
            _fsUp.SetBounds(xUp, btnY, Ui.P(44), btnH);
            _fsDown.SetBounds(xDown, btnY, Ui.P(44), btnH);
            _fsPct.SetBounds(xPct, btnY, Ui.P(56), btnH);

            var connRight = xDown - gap;
            var connW = Math.Min(Ui.P(420), Math.Max(Ui.P(180), connRight - Ui.P(300)));
            _conn.SetBounds(Math.Max(Ui.P(300), connRight - connW), btnY, connW, btnH);

            _kb.SetBounds(Ui.P(12), HeadH, w - Ui.P(24), Math.Max(60, h - HeadH - FootH));

            _status.SetBounds(Ui.P(16), h - FootH + Ui.P(6), w - Ui.P(32), Ui.P(26));
            _hint.SetBounds(Ui.P(16), h - Ui.P(38), Math.Max(Ui.P(120), w - Ui.P(32) - Ui.P(170)), Ui.P(24));
            _bDebugNav.SetBounds(w - Ui.P(16) - Ui.P(150), h - Ui.P(44), Ui.P(150), Ui.P(32));
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutAll();
        }

        // ---------- 读数据 ----------

        private void Reload() { Reload(false); }

        private void Reload(bool quietTry)
        {
            string bindText, keyText;
            try
            {
                bindText = Core.Send("bindings");
                keyText = Core.Send("rkeys");
            }
            catch
            {
                _conn.Tag = null;
                _conn.Text = "连不上游戏（127.0.0.1:7391）";
                _conn.ForeColor = Color.Salmon;
                return;
            }

            var acts = ParseActions(bindText);
            _actions.Clear();
            foreach (var a in acts) { _actions.Add(a); }

            _keyToActions.Clear();
            _shiftNeeded.Clear();
            _poles.Clear();
            _boundTotal = ParseKeys(keyText, _actions, _keyToActions, _shiftNeeded, _poles);
            OrderSlots();

            _kb.SetBinds(_keyToActions, _shiftNeeded, _poles);

            _conn.Tag = "ok";
            _conn.Text = _actions.Count + " 个 Action · " + _boundTotal + " 个键位绑定";
            _conn.ForeColor = Color.Gray;

            UpdateUnboundBadge();

            if (!quietTry)
            {
                _head.Text = "MMXR 键位一览   ·   " + _actions.Count + " 个 Action / " + _boundTotal + " 个键";
                var n = UnboundCount();
                if (n > 0)
                {
                    SetStatus("读完了 · 有 " + n + " 个功能还没绑键，右上「未绑定 " + n + "」点开看清单", false);
                }
                else
                {
                    SetStatus("读完了 · 点键帽可改键，右键把这个键还原成预设", false);
                }
            }
        }

        /// <summary>一个键都没有的功能（默认就有几个：高速移动、蹲下、菜单）。</summary>
        private int UnboundCount()
        {
            var n = 0;
            for (var i = 0; i < _actions.Count; i++)
            {
                if (_actions[i].Keys.Count == 0) { n++; }
            }
            return n;
        }

        private void UpdateUnboundBadge()
        {
            if (_bUnbound == null) { return; }
            var n = UnboundCount();
            _bUnbound.Text = "未绑定 " + n;
            // 有未绑定就亮橙色提醒，0 个时灰掉不给点
            _bUnbound.ForeColor = n > 0 ? Color.FromArgb(255, 176, 96) : Color.FromArgb(120, 120, 130);
            _bUnbound.Enabled = n > 0;
        }

        private void ShowUnbound()
        {
            var rows = new List<ActionInfo>();
            for (var i = 0; i < _actions.Count; i++)
            {
                if (_actions[i].Keys.Count == 0) { rows.Add(_actions[i]); }
            }
            if (rows.Count == 0)
            {
                SetStatus("每个功能都至少有一个键", false);
                return;
            }

            using (var dlg = new UnboundForm(rows))
            {
                dlg.ShowDialog(this);
            }
        }

        /// <summary>游戏外点按钮开面板 / 走光标，全程走 bridge 的 debugmenu 与 nav，不往游戏里注入按键。</summary>
        private void ShowDebugNav()
        {
            using (var dlg = new DebugNavForm())
            {
                dlg.ShowDialog(this);
            }
        }

        /// <summary>截图核对用：直接打开未绑定清单（非模态，好让截图进程抓得到）。</summary>
        public void ForceUnbound()
        {
            var rows = new List<ActionInfo>();
            for (var i = 0; i < _actions.Count; i++)
            {
                if (_actions[i].Keys.Count == 0) { rows.Add(_actions[i]); }
            }
            if (rows.Count == 0) { return; }
            var dlg = new UnboundForm(rows);
            dlg.TopMost = true;
            dlg.StartPosition = FormStartPosition.Manual;
            dlg.Location = new Point(
                Left + (ClientSize.Width - dlg.ClientSize.Width) / 2,
                Top + (ClientSize.Height - dlg.ClientSize.Height) / 2);
            dlg.Show(this);
        }

        /// <summary>截图核对用：直接打开调试导航窗（非模态），可顺带模拟点某个面板按钮。</summary>
        public void ForceDebugNav(string pickPanel)
        {
            var dlg = new DebugNavForm();
            dlg.TopMost = true;
            dlg.StartPosition = FormStartPosition.Manual;
            dlg.Location = new Point(Left + Ui.P(24), Top + Ui.P(120));
            dlg.Show(this);
            if (!string.IsNullOrEmpty(pickPanel)) { dlg.SimClickPanel(pickPanel); }
        }

        /// <summary>槽位排序：按固定优先级表，和 rkeys 的返回顺序无关（resetkeys 后也不会变）。</summary>
        private void OrderSlots()
        {
            foreach (var kv in _keyToActions)
            {
                var l = kv.Value;
                if (l.Count < 2) { continue; }

                // List.Sort 不稳定，所以二级比较用动作名，结果完全确定
                l.Sort(delegate(string x, string y)
                {
                    var rx = Palette.SlotRankOf(x);
                    var ry = Palette.SlotRankOf(y);
                    if (rx != ry) { return rx < ry ? -1 : 1; }
                    return string.Compare(x, y, StringComparison.Ordinal);
                });
            }
        }

        private static List<ActionInfo> ParseActions(string text)
        {
            var list = new List<ActionInfo>();
            foreach (var line in text.Split('\n'))
            {
                var m = Regex.Match(line, @"^\s*#(\d+)\s+(.+?)\s+\[(\w+)\]\s*$");
                if (!m.Success) { continue; }
                var a = new ActionInfo();
                a.Id = int.Parse(m.Groups[1].Value);
                a.Name = m.Groups[2].Value.Trim();
                a.Kind = m.Groups[3].Value;
                list.Add(a);
            }
            return list;
        }

        private static int ParseKeys(string text, List<ActionInfo> actions,
                                     Dictionary<string, List<string>> keyToActions,
                                     Dictionary<string, HashSet<string>> shiftNeeded,
                                     Dictionary<string, string> poles)
        {
            var byId = new Dictionary<int, ActionInfo>();
            foreach (var a in actions) { byId[a.Id] = a; }

            var total = 0;
            foreach (var line in text.Split('\n'))
            {
                var m = Regex.Match(line, @"action=(\d+)\s+key=(\S+)\s+pole=(\S+)\s+mod=(.*?)\s+enabled=(\w+)");
                if (!m.Success) { continue; }
                if (m.Groups[5].Value != "True") { continue; }

                var id = int.Parse(m.Groups[1].Value);
                ActionInfo a;
                if (!byId.TryGetValue(id, out a)) { continue; }

                var key = m.Groups[2].Value;
                var pole = m.Groups[3].Value;
                var modText = m.Groups[4].Value.Trim();
                var needsShift = modText.Length > 0 && modText != "None";

                if (poles != null) { poles[key + "|" + a.Name] = pole; }

                if (!a.HasKey(key)) { a.Keys.Add(key); }

                List<string> list;
                if (!keyToActions.TryGetValue(key, out list)) { list = new List<string>(); keyToActions[key] = list; }
                if (!list.Contains(a.Name)) { list.Add(a.Name); }

                HashSet<string> sh;
                if (!shiftNeeded.TryGetValue(key, out sh))
                {
                    sh = new HashSet<string>(StringComparer.Ordinal);
                    shiftNeeded[key] = sh;
                }
                if (needsShift) { sh.Add(a.Name); } else { sh.Remove(a.Name); }

                total++;
            }
            return total;
        }

        // ---------- 悬停 / 其他 ----------

        private string PoleOnKey(string key, string action)
        {
            string p;
            return _poles.TryGetValue(key + "|" + action, out p) ? p : null;
        }

        private void OnKeyHovered(string keyName)
        {
            if (keyName == null) { return; }

            List<string> acts;
            if (_keyToActions.TryGetValue(keyName, out acts) && acts.Count > 0)
            {
                HashSet<string> sh;
                _shiftNeeded.TryGetValue(keyName, out sh);

                var sb = new StringBuilder();
                sb.Append(keyName).Append("  →  ");
                for (var i = 0; i < acts.Count; i++)
                {
                    if (i > 0) { sb.Append("  ·  "); }
                    sb.Append(i < 3 ? ("[" + (i + 1) + "] ") : "（第 " + (i + 1) + " 个，不在槽里）");
                    if (sh != null && sh.Contains(acts[i])) { sb.Append("Shift + "); }
                    sb.Append(acts[i]).Append("（").Append(Palette.Names[Palette.Of(acts[i])]).Append("）");
                    if (Palette.AxisOf(acts[i]) != null)
                    {
                        sb.Append("〔").Append(Palette.Short(acts[i], PoleOnKey(keyName, acts[i]))).Append("〕");
                    }
                }
                if (acts.Count > 3)
                {
                    sb.Append("　—— 3 块只收了前 3 个，多出的 " + (acts.Count - 3) + " 个仍可在游戏内改");
                }
                sb.Append("　｜　左键点某块改功能，右键恢复该块默认");
                SetStatus(sb.ToString(), false);
                _status.ForeColor = Color.FromArgb(206, 206, 216);
            }
            else
            {
                SetStatus(keyName + "  →  没有绑定动作", false);
                _status.ForeColor = Color.FromArgb(136, 136, 148);
            }
        }

        private void BackToGame()
        {
            foreach (var p in System.Diagnostics.Process.GetProcessesByName("METAL MAX Xeno Reborn"))
            {
                if (p.MainWindowHandle == IntPtr.Zero) { continue; }
                Native.SetForegroundWindow(p.MainWindowHandle);
                SetStatus("已切回游戏窗口", false);
                return;
            }
            SetStatus("没找到游戏窗口", true);
        }

        // ---------- 槽位改键 ----------

        private List<string> ActionsOnKey(string key)
        {
            List<string> acts;
            if (_keyToActions.TryGetValue(key, out acts)) { return acts; }
            return new List<string>();
        }

        /// <summary>某键上某个动作的方向；没记录时按 Positive 算。</summary>
        private string PoleOn(string key, string action)
        {
            var p = PoleOnKey(key, action);
            return string.IsNullOrEmpty(p) ? "Positive" : p;
        }

        private void OnSlotClicked(string key, int slot)
        {
            var acts = ActionsOnKey(key);
            var cur = slot < acts.Count ? acts[slot] : null;
            var curPole = cur != null ? PoleOn(key, cur) : "Positive";

            // 这个键上其它块的相反功能，选择器里直接灰掉（键是「动作|方向」）
            var forbid = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var i = 0; i < acts.Count; i++)
            {
                if (i == slot) { continue; }
                var pole = PoleOn(key, acts[i]);

                // 同一个轴动作的另一头（上 ↔ 下、左 ↔ 右）
                if (Palette.AxisOf(acts[i]) != null)
                {
                    var other = pole == "Negative" ? "Positive" : "Negative";
                    if (!forbid.ContainsKey(acts[i] + "|" + other)) { forbid[acts[i] + "|" + other] = i + 1; }
                }

                // 成对的按钮动作（拉近↔拉远、确认↔取消…）
                var opps = Palette.OppositesOf(acts[i]);
                for (var j = 0; j < opps.Count; j++)
                {
                    if (!forbid.ContainsKey(opps[j] + "|Positive")) { forbid[opps[j] + "|Positive"] = i + 1; }
                }
            }

            var label = key + " · 第 " + (slot + 1) + " 块";
            string pickedPole;
            var picked = PickAction(label, cur, curPole, true, forbid, out pickedPole);
            if (picked == null && !_pickerCleared) { return; }   // 取消

            if (picked == null && _pickerCleared)
            {
                if (cur == null) { SetStatus("这块本来就是空的", false); return; }
                var cmd = "unbind " + cur + " " + key + " " + curPole;
                if (!RunCommand(cmd, "清空 " + label + "（原 " + cur + "/" + curPole + "）"))
                {
                    // 旧插件不认方向参数，退回整条删除
                    RunCommand("unbind " + cur + " " + key, "清空 " + label + "（原 " + cur + "）");
                }
                SaveNow();
                return;
            }

            var sameFn = cur == picked && curPole == pickedPole;
            if (sameFn) { SetStatus("没变，这块已经是 " + picked + "/" + pickedPole, false); return; }

            // 同一功能同一方向已经在别的块上
            for (var i = 0; i < acts.Count; i++)
            {
                if (i == slot) { continue; }
                if (acts[i] != picked) { continue; }
                if (PoleOn(key, acts[i]) != pickedPole) { continue; }
                SetStatus("这个键上已经有 " + picked + "/" + pickedPole + " 了（在第 " + (i + 1) + " 块）", true);
                return;
            }

            // 互斥功能不准挤在同一个键上：上/下、左/右、拉近/拉远、左转/右转、上一页/下一页、加速/刹车、确认/取消
            for (var i = 0; i < acts.Count; i++)
            {
                if (i == slot) { continue; }        // 这一块自己会被换掉
                var a = acts[i];
                var apole = PoleOn(key, a);

                var clash = (a == picked) ? (apole != pickedPole) : Palette.Opposite(a, picked);
                if (!clash) { continue; }

                SetStatus("不行：这块要放的「" + Palette.Short(picked, pickedPole) + "」和这个键上第 "
                          + (i + 1) + " 块的「" + Palette.Short(a, apole) + "」是互斥的。"
                          + "方向相反或一确认一取消的功能不能放在同一个键上，先把那一块清掉或换成别的。", true);
                return;
            }

            if (cur != null)
            {
                var del = "unbind " + cur + " " + key + " " + curPole;
                if (!RunCommand(del, "已清掉 " + key + " 上的 " + cur + "/" + curPole))
                {
                    if (!RunCommand("unbind " + cur + " " + key, "已清掉 " + key + " 上的 " + cur))
                    {
                        SetStatus("旧功能没清掉，先不改了：" + cur, true);
                        return;
                    }
                }
            }

            var needPole = Palette.AxisOf(picked) != null;
            var add = "rebind " + picked + " " + key + (needPole ? " " + pickedPole : "");
            if (!RunCommand(add, label + " → " + picked + (needPole ? "/" + pickedPole : "") + "（原 " + (cur ?? "空") + "）"))
            {
                if (needPole && pickedPole == "Negative")
                {
                    SetStatus("游戏里的插件还是旧版（只认正向）。重启游戏后再设置负向功能。", true);
                }
                return;
            }
            SaveNow();
        }

        private void OnSlotRightClicked(string key, int slot)
        {
            var acts = ActionsOnKey(key);

            var msg = "把「" + key + "」恢复成游戏默认键位？\n\n只动这个键，其它键的绑定保持不变。";
            if (slot < acts.Count) { msg += "\n当前这一块是「" + acts[slot] + "」。"; }

            var r = MessageBox.Show(this, msg, "恢复默认", MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
            if (r != DialogResult.OK) { return; }

            // 新插件有 resetkey（只动这一个键）；旧插件退化成 resetkeys <Action>（会重排该功能的所有键）
            if (!RunCommand("resetkey " + key, key + " 已恢复成默认"))
            {
                if (slot < acts.Count)
                {
                    RunCommand("resetkeys " + acts[slot], "「" + acts[slot] + "」已按旧插件恢复（该功能的所有键一起重排）");
                }
            }
            SaveNow();
        }

        /// <summary>把所有键位按默认快照重建，并删掉面板保存的自定义键位文件。</summary>
        private void ResetAllToPreset()
        {
            var r = MessageBox.Show(this,
                "把所有键位恢复成游戏预设？\n\n"
                + "会按游戏默认快照重建全部功能，并删掉面板保存的自定义键位文件（mmxr_keys.txt），\n"
                + "重启游戏后也还是预设键位。",
                "恢复预设", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning);
            if (r != DialogResult.OK) { return; }

            if (!RunCommand("resetkeys", "全部功能已恢复成游戏预设")) { return; }
            RunCommand("clearkeys", "自定义键位文件已删除，重启后仍是预设键位");
        }

        /// <summary>改完键就把当前 map 全量写盘，重启游戏后照这份重建。</summary>
        private bool SaveNow()
        {
            string res;
            try { res = Core.Send("savekeys"); }
            catch { return false; }

            Log("cmd: savekeys -> " + res.Replace("\r", "").Replace("\n", " | "));

            if (res.IndexOf("UNKNOWN_CMD", StringComparison.Ordinal) >= 0)
            {
                SetStatus("这版插件还没有 savekeys，重启游戏后自定义键位才能长期保存。", true);
                return false;
            }
            if (res.IndexOf("IO_ERROR", StringComparison.Ordinal) >= 0
                || res.IndexOf("NOT_FOUND", StringComparison.Ordinal) >= 0)
            {
                SetStatus("键位保存失败：" + FirstLine(res), true);
                return false;
            }
            return true;
        }

        private bool _pickerCleared;

        // 弹选择器，返回 action 名；pole 是这一行要绑的方向；返回 null 且 _pickerCleared=true 表示要清空该槽
        private string PickAction(string headline, string current, string currentPole, bool allowClear,
                                  Dictionary<string, int> forbid, out string pole)
        {
            _pickerCleared = false;
            pole = "Positive";
            using (var dlg = new ActionPickerForm(_actions, headline, current, currentPole, allowClear, forbid, _shotPickFilter))
            {
                _dlg = dlg;
                if (dlg.ShowDialog(this) != DialogResult.OK) { _dlg = null; return null; }
                _dlg = null;
                _pickerCleared = dlg.ClearRequested;
                if (!dlg.ClearRequested) { pole = dlg.SelectedPole ?? "Positive"; }
                return dlg.SelectedAction;
            }
        }

        private bool RunCommand(string cmd, string okText)
        {
            string res;
            try
            {
                res = Core.Send(cmd);
            }
            catch (Exception ex)
            {
                SetStatus("命令失败：" + ex.Message, true);
                return false;
            }

            Log("cmd: " + cmd + " -> " + res.Replace("\r", "").Replace("\n", " | "));

            var bad = res.IndexOf("UNKNOWN_CMD", StringComparison.Ordinal) >= 0
                      || res.IndexOf("NOT_FOUND", StringComparison.Ordinal) >= 0
                      || res.IndexOf("BAD_ARGS", StringComparison.Ordinal) >= 0;

            Reload(true);

            if (bad)
            {
                SetStatus("插件还没升级，重启游戏后这条命令才可用：" + FirstLine(res), true);
                return false;
            }

            SetStatus(okText + " · " + FirstLine(res), false);
            return true;
        }

        private static string FirstLine(string s)
        {
            if (string.IsNullOrEmpty(s)) { return ""; }
            var i = s.IndexOf('\n');
            var line = i < 0 ? s : s.Substring(0, i);
            return line.Trim();
        }
    }

    // ---------------- 功能选择弹窗 ----------------

    internal class ActionPickerForm : Form
    {
        private readonly TextBox _filter;
        private readonly ListBox _list;
        private readonly List<ActionInfo> _all = new List<ActionInfo>();
        private readonly List<ActionInfo> _shown = new List<ActionInfo>();
        // 与 _shown 平行：这一行要绑的方向（轴类拆成 Positive / Negative 两行）
        private readonly List<string> _shownPole = new List<string>();
        private readonly string _current;
        private string _currentPole;
        // 互斥的、这个键上已经占了的「动作|方向」-> 它所在块的序号（1 起），列表里灰掉不让选
        private readonly Dictionary<string, int> _forbid;
        private readonly Font _small = Ui.Small();   // 说明 / 类型两列用小字

        public string SelectedAction;
        public string SelectedPole;
        public bool ClearRequested;

        // 自绘标题条：系统 caption 用固定小字，和面板字号统一不了，干脆不用系统边框
        private int TitleH { get { return Ui.P(46); } }

        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern int ReleaseCapture();
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, int msg, int wp, int lp);

        public ActionPickerForm(List<ActionInfo> actions, string headline, string current, string currentPole,
                                bool allowClear, Dictionary<string, int> forbid, string preFilter)
        {
            _current = current;
            _currentPole = currentPole;
            _forbid = forbid;

            Text = "选择功能";
            ClientSize = new Size(Ui.P(640), Ui.P(760));
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(24, 24, 28);
            ForeColor = Color.Gainsboro;
            Font = Ui.Body();
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            KeyPreview = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);

            var th = TitleH;

            foreach (var a in actions) { _all.Add(a); }
            _all.Sort(delegate(ActionInfo a, ActionInfo b)
            {
                var ga = Palette.Of(a.Name);
                var gb = Palette.Of(b.Name);
                if (ga != gb) { return ga.CompareTo(gb); }
                return string.Compare(a.Name, b.Name, StringComparison.Ordinal);
            });

            var lab = new Label();
            lab.Text = headline + (current == null
                ? "　（这块是空的）"
                : "　现在：" + Palette.Short(current, Palette.AxisOf(current) != null ? currentPole : null));
            lab.SetBounds(Ui.P(18), th + Ui.P(12), Ui.P(604), Ui.P(28));
            lab.Font = Ui.F(Ui.DialogTitlePx, FontStyle.Bold);
            lab.ForeColor = Color.White;
            Controls.Add(lab);

            _filter = new TextBox();
            _filter.SetBounds(Ui.P(18), th + Ui.P(46), Ui.P(604), Ui.P(32));
            _filter.BackColor = Color.FromArgb(36, 36, 42);
            _filter.ForeColor = Color.Gainsboro;
            _filter.BorderStyle = BorderStyle.FixedSingle;
            _filter.Font = Ui.Body();
            Controls.Add(_filter);

            _list = new ListBox();
            _list.SetBounds(Ui.P(18), th + Ui.P(86), Ui.P(604), Ui.P(760) - th - Ui.P(86) - Ui.P(70));
            _list.BackColor = Color.FromArgb(18, 18, 22);
            _list.ForeColor = Color.Gainsboro;
            _list.BorderStyle = BorderStyle.FixedSingle;
            _list.DrawMode = DrawMode.OwnerDrawFixed;
            _list.ItemHeight = Ui.P(34);
            _list.Font = Ui.Body();
            _list.DrawItem += OnDrawItem;
            _list.DoubleClick += delegate { Accept(); };
            Controls.Add(_list);

            var ok = MkButton("确定", Ui.P(18), Ui.P(690), Ui.P(130), Color.FromArgb(40, 82, 58));
            ok.Click += delegate { Accept(); };
            Controls.Add(ok);

            var clr = MkButton("清空这块", Ui.P(160), Ui.P(690), Ui.P(150), Color.FromArgb(44, 44, 52));
            clr.Enabled = allowClear;
            clr.Click += delegate
            {
                ClearRequested = true;
                SelectedAction = null;
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(clr);

            var cancel = MkButton("取消", Ui.P(492), Ui.P(690), Ui.P(130), Color.FromArgb(44, 44, 52));
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancel);

            var close = new Button();
            close.Text = "×";
            close.SetBounds(ClientSize.Width - Ui.P(46), Ui.P(5), Ui.P(40), Ui.P(36));
            close.FlatStyle = FlatStyle.Flat;
            close.FlatAppearance.BorderSize = 0;
            close.BackColor = Color.FromArgb(34, 34, 38);
            close.ForeColor = Color.FromArgb(196, 196, 206);
            close.Font = Ui.F(Ui.BodyPx + 4f, FontStyle.Regular);
            close.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(close);

            // 无边框窗口：标题条上按住左键即可拖动
            MouseDown += delegate(object s, MouseEventArgs e3)
            {
                if (e3.Button == MouseButtons.Left && e3.Y < TitleH)
                {
                    ReleaseCapture();
                    SendMessage(Handle, 0xA1, 2, 0);
                }
            };

            _filter.TextChanged += delegate { Rebuild(); };
            KeyDown += delegate(object s, KeyEventArgs e2)
            {
                if (e2.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
            };

            Rebuild();
            if (!string.IsNullOrEmpty(preFilter)) { _filter.Text = preFilter; }
            Shown += delegate
            {
                _filter.Focus();
            };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var w = ClientSize.Width;
            var hh = TitleH;

            using (var b = new SolidBrush(Color.FromArgb(34, 34, 38))) { g.FillRectangle(b, 0, 0, w, hh); }
            using (var p = new Pen(Color.FromArgb(72, 72, 80))) { g.DrawLine(p, 0, hh - 1, w, hh - 1); }
            using (var p = new Pen(Color.FromArgb(58, 58, 66)))
            {
                g.DrawRectangle(p, 0, 0, w - 1, ClientSize.Height - 1);
            }

            var sf = new StringFormat();
            sf.LineAlignment = StringAlignment.Center;
            sf.FormatFlags = StringFormatFlags.NoWrap;
            sf.Trimming = StringTrimming.EllipsisCharacter;
            using (var b = new SolidBrush(Color.FromArgb(238, 238, 246)))
            {
                var tr = new Rectangle(Ui.P(18), 0, w - Ui.P(70), hh);
                g.DrawString("选择功能", Ui.Head(), b, tr, sf);
            }
            sf.Dispose();
        }

        private Button MkButton(string text, int x, int y, int w, Color back)
        {
            var b = new Button();
            b.Text = text;
            b.SetBounds(x, y, w, Ui.P(34));
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = back;
            b.ForeColor = Color.Gainsboro;
            b.FlatAppearance.BorderColor = Color.FromArgb(74, 74, 84);
            b.Font = Ui.Body();
            return b;
        }

        // 类型栏：把 Rewired 的 Axis/Button 翻成中文；轴类按行标出这一行是正向还是负向
        private static string KindText(ActionInfo a, string pole)
        {
            var word = a.Kind == "Axis" ? "轴" : (a.Kind == "Button" ? "按钮" : a.Kind);
            if (Palette.AxisOf(a.Name) == null) { return word; }
            var neg = pole == "Negative";
            return word + (neg ? " · 负向" : " · 正向");
        }

        private void AddRow(ActionInfo a, string pole)
        {
            var q = _filter.Text.Trim().ToLower();
            var axis = Palette.AxisOf(a.Name) != null;
            var name = axis ? Palette.Short(a.Name, pole) : Palette.Short(a.Name);
            var desc = Palette.ExplainOf(a.Name);
            var actor = Palette.ActorOf(a.Name);

            var hay = Palette.Names[Palette.Of(a.Name)] + " " + name + " " + desc + " " + actor + " " + a.Name + " "
                      + KindText(a, pole) + (pole == "Negative" ? " Negative 负向" : " Positive 正向");
            if (q.Length > 0 && hay.ToLower().IndexOf(q) < 0) { return; }

            _shown.Add(a);
            _shownPole.Add(pole);
            _list.Items.Add(name);
        }

        private void Rebuild()
        {
            _shown.Clear();
            _shownPole.Clear();
            _list.Items.Clear();

            foreach (var a in _all)
            {
                if (Palette.AxisOf(a.Name) != null)
                {
                    AddRow(a, "Positive");
                    AddRow(a, "Negative");
                }
                else
                {
                    AddRow(a, "Positive");
                }
            }

            if (_current != null)
            {
                for (var i = 0; i < _shown.Count; i++)
                {
                    if (_shown[i].Name == _current && _shownPole[i] == (_currentPole ?? "Positive"))
                    {
                        _list.SelectedIndex = i;
                        break;
                    }
                }
            }
            if (_list.SelectedIndex < 0 && _list.Items.Count > 0) { _list.SelectedIndex = 0; }
        }

        private void DrawCell(Graphics g, string text, Font f, Color c, Rectangle rc, bool right)
        {
            if (string.IsNullOrEmpty(text)) { return; }
            var sf = new StringFormat();
            sf.LineAlignment = StringAlignment.Center;
            sf.Alignment = right ? StringAlignment.Far : StringAlignment.Near;
            sf.FormatFlags = StringFormatFlags.NoWrap;
            sf.Trimming = StringTrimming.EllipsisCharacter;
            using (var b = new SolidBrush(c)) { g.DrawString(text, f, b, rc, sf); }
            sf.Dispose();
        }

        private void OnDrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _shown.Count) { return; }
            var a = _shown[e.Index];
            var pole = _shownPole[e.Index];
            var axis = Palette.AxisOf(a.Name) != null;
            var grp = Palette.Of(a.Name);
            var selected = (e.State & DrawItemState.Selected) != 0;
            var isNow = a.Name == _current && !axis || (a.Name == _current && pole == (_currentPole ?? "Positive"));

            var back = selected ? Color.FromArgb(58, 58, 70) : Color.FromArgb(18, 18, 22);
            using (var b = new SolidBrush(back)) { e.Graphics.FillRectangle(b, e.Bounds); }

            var bar = new Rectangle(e.Bounds.X + Ui.P(2), e.Bounds.Y + Ui.P(4), Ui.P(4), e.Bounds.Height - Ui.P(8));
            using (var b = new SolidBrush(Palette.Colors[grp])) { e.Graphics.FillRectangle(b, bar); }

            var ban = 0;
            var banned = _forbid != null && _forbid.TryGetValue(a.Name + "|" + pole, out ban);

            var main = axis ? Palette.Short(a.Name, pole) : Palette.Short(a.Name);
            var desc = Palette.ExplainOf(a.Name);
            var actor = Palette.ActorOf(a.Name);
            var kind = banned ? ("⛔ 与第 " + ban + " 块冲突") : KindText(a, pole);

            var mainC = isNow ? Color.White : Color.FromArgb(226, 226, 234);
            var descC = Color.FromArgb(152, 152, 164);
            var kindC = Color.FromArgb(118, 118, 130);
            if (banned)
            {
                mainC = Color.FromArgb(150, 120, 120);
                descC = Color.FromArgb(104, 88, 88);
                kindC = Color.FromArgb(206, 118, 118);
            }

            // 四列对齐：功能名 / 一句话说明 / 适用对象（人·战车·菜单·系统·摄像机） / 类型（互斥时换成提示）
            var x0 = e.Bounds.X + Ui.P(14);
            var rMain = new Rectangle(x0, e.Bounds.Y, Ui.P(122), e.Bounds.Height);
            var rKind = new Rectangle(e.Bounds.Right - Ui.P(150), e.Bounds.Y, Ui.P(146), e.Bounds.Height);
            var rActor = new Rectangle(rKind.X - Ui.P(90), e.Bounds.Y, Ui.P(86), e.Bounds.Height);
            var rDescW = Math.Max(0, (rActor.X - Ui.P(8)) - (x0 + Ui.P(126)));
            var rDesc = new Rectangle(x0 + Ui.P(126), e.Bounds.Y, rDescW, e.Bounds.Height);

            DrawCell(e.Graphics, main, e.Font, mainC, rMain, false);
            DrawCell(e.Graphics, desc, _small, descC, rDesc, false);
            DrawCell(e.Graphics, actor, _small, banned ? descC : Color.FromArgb(134, 164, 196), rActor, false);
            DrawCell(e.Graphics, kind, _small, kindC, rKind, false);

            if (isNow)
            {
                // 「现在」两字改成行首的绿边 + 白字，四列宽度留给功能名/说明/对象/类型
                using (var b = new SolidBrush(Color.FromArgb(140, 200, 160)))
                {
                    e.Graphics.FillRectangle(b, e.Bounds.X + Ui.P(2), e.Bounds.Y + Ui.P(4),
                        Ui.P(4), e.Bounds.Height - Ui.P(8));
                }
            }
        }

        /// <summary>给 --pick --accept 用，等同于按下「确定」。</summary>
        public void ForceAccept() { Accept(); }

        private void Accept()
        {
            var i = _list.SelectedIndex;
            if (i < 0 || i >= _shown.Count) { return; }
            var name = _shown[i].Name;
            var pole = _shownPole[i];

            var ban = 0;
            if (_forbid != null && _forbid.TryGetValue(name + "|" + pole, out ban))
            {
                MessageBox.Show(this,
                    "「" + Palette.Short(name) + "」和这个键上第 " + ban + " 块是互斥的（方向相反，或一确认一取消），\n"
                    + "不能放在同一个键上。\n\n要放它，先把第 " + ban + " 块清空或换成别的功能。",
                    "功能互斥", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            SelectedAction = name;
            SelectedPole = pole;
            ClearRequested = false;
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    // ---------------- 未绑定功能清单 ----------------

    internal class UnboundForm : Form
    {
        private readonly List<ActionInfo> _rows = new List<ActionInfo>();
        private readonly ListBox _list;
        private readonly Font _small = Ui.Small();

        private int TitleH { get { return Ui.P(46); } }

        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern int ReleaseCapture();
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, int msg, int wp, int lp);

        /// <summary>审计结论：这几个功能在游戏代码里根本没有消费方，绑了也不会生效。</summary>
        private static string NoteFor(string name)
        {
            if (name == "DEBUG_HIGH_SPEED") { return "　⛔ 游戏代码里没有消费方，绑了也不生效"; }
            return "";
        }

        public UnboundForm(List<ActionInfo> rows)
        {
            foreach (var a in rows) { _rows.Add(a); }

            Text = "未绑定功能";
            var n = _rows.Count;
            var listRows = Math.Min(n, 8);
            ClientSize = new Size(Ui.P(760), TitleH + Ui.P(58) + listRows * Ui.P(56) + Ui.P(96));
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(24, 24, 28);
            ForeColor = Color.Gainsboro;
            Font = Ui.Body();
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            KeyPreview = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);

            var th = TitleH;
            var listH = ClientSize.Height - th - Ui.P(92);

            _list = new ListBox();
            _list.SetBounds(Ui.P(18), th + Ui.P(58), ClientSize.Width - Ui.P(36), listH);
            _list.BackColor = Color.FromArgb(18, 18, 22);
            _list.ForeColor = Color.Gainsboro;
            _list.BorderStyle = BorderStyle.FixedSingle;
            _list.DrawMode = DrawMode.OwnerDrawFixed;
            _list.ItemHeight = Ui.P(56);
            _list.Font = Ui.Body();
            _list.DrawItem += OnDrawItem;
            Controls.Add(_list);
            foreach (var a in _rows) { _list.Items.Add(Palette.Short(a.Name)); }

            var tip = new Label();
            tip.Text = "给它们分配键：在键盘上点某个键的「＋」空槽，再在功能列表里挑这些功能。键盘上没有的键（比如这台机器没有 Home/End 那一排）等于按不到。";
            tip.SetBounds(Ui.P(18), th + Ui.P(10), ClientSize.Width - Ui.P(36), Ui.P(38));
            tip.ForeColor = Color.FromArgb(150, 150, 162);
            tip.Font = _small;
            Controls.Add(tip);

            var ok = new Button();
            ok.Text = "知道了";
            ok.SetBounds(ClientSize.Width - Ui.P(148), ClientSize.Height - Ui.P(50), Ui.P(130), Ui.P(34));
            ok.FlatStyle = FlatStyle.Flat;
            ok.BackColor = Color.FromArgb(44, 44, 52);
            ok.ForeColor = Color.Gainsboro;
            ok.FlatAppearance.BorderColor = Color.FromArgb(74, 74, 84);
            ok.Font = Ui.Body();
            ok.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(ok);

            var close = new Button();
            close.Text = "×";
            close.SetBounds(ClientSize.Width - Ui.P(46), Ui.P(5), Ui.P(40), Ui.P(36));
            close.FlatStyle = FlatStyle.Flat;
            close.FlatAppearance.BorderSize = 0;
            close.BackColor = Color.FromArgb(34, 34, 38);
            close.ForeColor = Color.FromArgb(196, 196, 206);
            close.Font = Ui.F(Ui.BodyPx + 4f, FontStyle.Regular);
            close.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(close);

            MouseDown += delegate(object s, MouseEventArgs e3)
            {
                if (e3.Button == MouseButtons.Left && e3.Y < TitleH)
                {
                    ReleaseCapture();
                    SendMessage(Handle, 0xA1, 2, 0);
                }
            };

            KeyDown += delegate(object s, KeyEventArgs e2)
            {
                if (e2.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
            };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var w = ClientSize.Width;

            using (var b = new SolidBrush(Color.FromArgb(34, 34, 38))) { g.FillRectangle(b, 0, 0, w, TitleH); }
            using (var p = new Pen(Color.FromArgb(72, 72, 80))) { g.DrawLine(p, 0, TitleH - 1, w, TitleH - 1); }
            using (var p = new Pen(Color.FromArgb(58, 58, 66)))
            {
                g.DrawRectangle(p, 0, 0, w - 1, ClientSize.Height - 1);
            }

            using (var b = new SolidBrush(Color.FromArgb(238, 238, 246)))
            {
                var tr = new Rectangle(Ui.P(18), 0, w - Ui.P(70), TitleH);
                var sf = new StringFormat();
                sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString("有 " + _rows.Count + " 个功能还没有键", Ui.Head(), b, tr, sf);
                sf.Dispose();
            }
        }

        private void OnDrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _rows.Count) { return; }
            var a = _rows[e.Index];
            var g = e.Graphics;

            var sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            using (var b = new SolidBrush(sel ? Color.FromArgb(40, 46, 58) : Color.FromArgb(18, 18, 22)))
            {
                g.FillRectangle(b, e.Bounds);
            }

            var x = e.Bounds.X + Ui.P(10);
            var w = e.Bounds.Width - Ui.P(20);

            var sf = new StringFormat();
            sf.LineAlignment = StringAlignment.Center;
            sf.FormatFlags = StringFormatFlags.NoWrap;
            sf.Trimming = StringTrimming.EllipsisCharacter;

            using (var b = new SolidBrush(Color.FromArgb(226, 226, 236)))
            {
                var r1 = new Rectangle(x, e.Bounds.Y + Ui.P(4), w, Ui.P(26));
                g.DrawString(Palette.Short(a.Name) + "　·　" + Palette.ActorOf(a.Name), Ui.Body(), b, r1, sf);
            }

            var note = NoteFor(a.Name);
            using (var b = new SolidBrush(note.Length > 0 ? Color.FromArgb(240, 130, 120) : Color.FromArgb(140, 140, 152)))
            {
                var r2 = new Rectangle(x, e.Bounds.Y + Ui.P(28), w, Ui.P(22));
                g.DrawString(Palette.ExplainOf(a.Name) + note, _small, b, r2, sf);
            }
            sf.Dispose();
        }
    }

    // ---------------- 调试导航（游戏外操作） ----------------

    /// <summary>不开游戏键盘就能用的调试菜单面板：左边点面板名直接开/换，右边点方向键走光标。
    /// 全部走 bridge（<c>debugmenu &lt;名&gt;</c> / <c>debugtab</c> / <c>nav</c>），
    /// 由插件直接调 <c>MenuCursor</c>，不注入任何按键，所以不会串到玩家自己的菜单。</summary>
    internal class DebugNavForm : Form
    {
        internal static readonly string[][] Panels =
        {
            new string[] { "#index", "调试总索引" },
            new string[] { "Chara", "キャラ作成" },
            new string[] { "Party", "パーティ編成" },
            new string[] { "Item", "アイテム入手" },
            new string[] { "HumanWeapon", "人間武器装備" },
            new string[] { "HumanProtector", "人間防具装備" },
            new string[] { "Vehicle", "クルマ入手" },
            new string[] { "VehicleRemodel", "クルマ改造" },
            new string[] { "VehicleWeapon", "クルマ装備" },
            new string[] { "CharaFunc", "キャラ関連機能" },
            new string[] { "Skill", "キャラスキル" },
            new string[] { "Flag", "フラグ操作" },
            new string[] { "Scene", "マップジャンプ" },
            new string[] { "Graphic", "グラフィック" },
            new string[] { "Camera", "カメラ" },
            new string[] { "Viewer", "ビューアー" },
            new string[] { "TestRun", "テストラン" },
            new string[] { "Time", "時間変更" },
            new string[] { "SystemMenu", "システムメニュー" },
            new string[] { "BrokenVehicleCheck", "車破損確認" }
        };
        private readonly Label _state = new Label();
        private readonly Label _tip = new Label();

        private int TitleH { get { return Ui.P(50); } }
        private int RowH { get { return Ui.P(30); } }

        public DebugNavForm()
        {
            Text = "MMXR 调试导航 — 点按钮开面板、走光标，不往游戏里注入按键";
            BackColor = Color.FromArgb(22, 22, 24);
            ForeColor = Color.Gainsboro;
            Font = Ui.Body();
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterParent;

            var items = Panels.Length;
            var rows = (items + 1) / 2;
            ClientSize = new Size(Ui.P(720), TitleH + rows * RowH + Ui.P(104));

            var head = new Label();
            head.Text = "调试导航";
            head.ForeColor = Color.White;
            head.Font = Ui.Head();
            head.SetBounds(Ui.P(18), Ui.P(10), Ui.P(104), Ui.P(30));
            Controls.Add(head);

            var hint = new Label();
            hint.Text = "点面板名＝直接打开　·　方向/确认＝走光标";
            hint.ForeColor = Color.FromArgb(122, 122, 134);
            hint.Font = Ui.Small();
            hint.SetBounds(Ui.P(126), Ui.P(14), Ui.P(300), Ui.P(24));
            Controls.Add(hint);

            // 左：20 项面板（两列十行），点一下就是 debugmenu <面板>
            for (var i = 0; i < items; i++)
            {
                var panel = Panels[i][0];
                var col = i / rows;
                var row = i % rows;
                var x = Ui.P(18) + col * (Ui.P(184) + Ui.P(6));
                var y = TitleH + row * RowH;
                var b = MakeBtn(Panels[i][1], "debugmenu " + panel, x, y, Ui.P(184), RowH - Ui.P(2));
                b.Tag = panel;
            }

            // 右：方向键 + 确认/取消 + 进入/返回 + 索引/tab
            var x0 = Ui.P(18) + 2 * (Ui.P(184) + Ui.P(6)) + Ui.P(14);
            var bw = Ui.P(64);
            var bh = Ui.P(38);
            var gap = Ui.P(4);
            var wide = 3 * bw + 2 * gap;

            MakeBtn("↑", "nav up", x0, TitleH, wide, bh);
            MakeBtn("←", "nav left", x0, TitleH + bh + gap, bw, bh);
            MakeBtn("↓", "nav down", x0 + bw + gap, TitleH + bh + gap, bw, bh);
            MakeBtn("→", "nav right", x0 + (bw + gap) * 2, TitleH + bh + gap, bw, bh);

            var row2 = TitleH + (bh + gap) * 2;
            MakeBtn("确认", "nav decide", x0, row2, wide / 2 - gap, bh);
            MakeBtn("取消", "nav cancel", x0 + wide / 2 + gap, row2, wide / 2 - gap, bh);

            var row3 = row2 + bh + gap;
            MakeBtn("进入", "nav into", x0, row3, bw, bh);
            MakeBtn("返回", "nav back", x0 + bw + gap, row3, bw, bh);
            MakeBtn("索引", "debugmenu index", x0 + (bw + gap) * 2, row3, bw, bh);

            var row4 = row3 + bh + gap;
            MakeBtn("tab◀", "debugtab prev", x0, row4, wide / 2 - gap, bh);
            MakeBtn("tab▶", "debugtab next", x0 + wide / 2 + gap, row4, wide / 2 - gap, bh);

            var bottomY = ClientSize.Height - Ui.P(78);

            _state.SetBounds(Ui.P(18), bottomY, ClientSize.Width - Ui.P(300), Ui.P(30));
            _state.ForeColor = Color.FromArgb(200, 200, 214);
            Controls.Add(_state);

            _tip.SetBounds(Ui.P(18), bottomY + Ui.P(32), ClientSize.Width - Ui.P(36), Ui.P(26));
            _tip.ForeColor = Color.FromArgb(122, 122, 134);
            _tip.Font = Ui.Small();
            _tip.Text = "点一下按钮就发命令；「刷新」重读当前光标位置，关掉的用「全部关闭」";
            Controls.Add(_tip);

            MakeBtn("刷新", "nav state", ClientSize.Width - Ui.P(18) - Ui.P(96), bottomY, Ui.P(96), Ui.P(30));
            MakeBtn("全部关闭", "debugmenu", ClientSize.Width - Ui.P(18) - Ui.P(96) - Ui.P(6) - Ui.P(112), bottomY, Ui.P(112), Ui.P(30));

            Reload();
        }

        private Button MakeBtn(string text, string cmd, int x, int y, int w, int h)
        {
            var b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = Color.FromArgb(48, 48, 54);
            b.ForeColor = Color.Gainsboro;
            b.FlatAppearance.BorderColor = Color.FromArgb(74, 74, 84);
            b.Font = Ui.Body();
            b.SetBounds(x, y, w, h);
            b.Click += delegate
            {
                SendLine(cmd);
                Reload();
            };
            Controls.Add(b);
            return b;
        }

        /// <summary>截图核对用：模拟点某个面板按钮（走的是真实 Click 处理）。</summary>
        public void SimClickPanel(string panel)
        {
            foreach (var c in Controls)
            {
                var b = c as Button;
                if (b == null) { continue; }
                if (!string.Equals(b.Tag as string, panel, StringComparison.Ordinal)) { continue; }
                b.PerformClick();
                return;
            }
        }

        private string SendLine(string cmd)
        {
            try { return Core.Send(cmd); }
            catch (Exception ex)
            {
                _state.Text = "连不上游戏（127.0.0.1:7391）";
                _state.ForeColor = Color.FromArgb(255, 176, 96);
                KeyPanelForm.Log("nav cmd failed: " + cmd + " -> " + ex.Message);
                return null;
            }
        }

        private void Reload()
        {
            var text = SendLine("nav state");
            if (text == null) { return; }
            var i = text.IndexOf("nav: ", StringComparison.Ordinal);
            var body = i >= 0 ? text.Substring(i + 5).Trim() : text.Trim();
            var nl = body.IndexOfAny(new[] { '\r', '\n' });
            if (nl >= 0) { body = body.Substring(0, nl).Trim(); }

            // 路径只留末两段，够认出停在哪一项
            var parts = body.Split('/');
            var tail = parts.Length > 2 ? "…/" + parts[parts.Length - 2] + "/" + parts[parts.Length - 1] : body;
            _state.Text = "光标：" + tail;
            _state.ForeColor = body.IndexOf("没目标", StringComparison.Ordinal) >= 0
                ? Color.FromArgb(255, 176, 96)
                : Color.FromArgb(200, 200, 214);
        }
    }

    internal static class Native
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr h);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern int GetSystemMetrics(int index);

        [System.Runtime.InteropServices.DllImport("dwmapi.dll", PreserveSig = true)]
        public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);

        /// <summary>标题栏走暗色，跟面板主体一致（Win10 1809+ / DWMWA_USE_IMMERSIVE_DARK_MODE）。</summary>
        public static void DarkTitle(IntPtr h)
        {
            int on = 1;
            try { DwmSetWindowAttribute(h, 20, ref on, 4); }
            catch { }
            try { DwmSetWindowAttribute(h, 19, ref on, 4); }
            catch { }
        }

        /// <summary>物理屏幕宽：Screen.Bounds 在缩放屏上未必给物理值，两者取大。</summary>
        public static int ScreenWidth()
        {
            var a = 0;
            try { a = Screen.PrimaryScreen.Bounds.Width; }
            catch { }
            var b = 0;
            try { b = GetSystemMetrics(0); }
            catch { }
            return Math.Max(a, b);
        }

        public static int ScreenHeight()
        {
            var a = 0;
            try { a = Screen.PrimaryScreen.Bounds.Height; }
            catch { }
            var b = 0;
            try { b = GetSystemMetrics(1); }
            catch { }
            return Math.Max(a, b);
        }
    }

    internal static class Program
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetCursorPos(int x, int y);

        [STAThread]
        private static void Main(string[] args)
        {
            // -4 = PER_MONITOR_AWARE_V2：拿物理像素，面板才能真正铺满屏幕
            try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { }
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Ui.Load();
            var form = new KeyPanelForm();
            // --shot <png>：自动截整屏后退出，方便核对（本进程 DPI 感知，坐标即物理像素）
            if (args != null && args.Length >= 2 && args[0] == "--shot")
            {
                var shot = args[1];
                // 可选：--shot out.png <x> <y> 把鼠标停在某个键块上；
                //       --shot out.png Key:slot 直接指定某块 hover（不依赖鼠标，坐标换算更省事）
                var hoverX = -1;
                var hoverY = -1;
                var hoverKey = (string)null;
                var hoverSlot = -1;
                if (args.Length >= 4)
                {
                    var ax = 0;
                    var ay = 0;
                    if (int.TryParse(args[2], out ax) && int.TryParse(args[3], out ay)) { hoverX = ax; hoverY = ay; }
                }
                if (hoverX < 0 && args.Length >= 3)
                {
                    var parts = args[2].Split(':');
                    var sl = 0;
                    if (parts.Length == 2 && int.TryParse(parts[1], out sl)) { hoverKey = parts[0]; hoverSlot = sl; }
                }
                var tick = 0;
                // --shot out.png --pick K:1：自动点开某块的选择器，方便核对反向禁用
                var pickKey = (string)null;
                var pickSlot = -1;
                var pickFilter = (string)null;
                var pickAccept = false;
                for (var i = 2; i + 1 < args.Length; i++)
                {
                    if (args[i] != "--pick") { continue; }
                    var pp = args[i + 1].Split(':');
                    var ps = 0;
                    if (pp.Length >= 2 && int.TryParse(pp[1], out ps))
                    {
                        pickKey = pp[0];
                        pickSlot = ps;
                        if (pp.Length >= 3) { pickFilter = pp[2]; }
                    }
                }
                for (var i = 2; i < args.Length; i++) { if (args[i] == "--accept") { pickAccept = true; } }
                var showUnbound = false;
                for (var i = 2; i < args.Length; i++) { if (args[i] == "--unbound") { showUnbound = true; } }
                var showDebugNav = false;
                for (var i = 2; i < args.Length; i++) { if (args[i] == "--debugnav") { showDebugNav = true; } }
                var navPick = (string)null;
                for (var i = 2; i + 1 < args.Length; i++) { if (args[i] == "--navpick") { navPick = args[i + 1]; } }
                var t = new Timer();
                t.Interval = 300;
                // 仅截图进程临时置顶，截完即退出
                form.TopMost = true;
                t.Tick += delegate
                {
                    tick++;
                    if (tick <= 2) { form.Activate(); }
                    else if (tick == 6)
                    {
                        // 先把鼠标挪开，免得真实的 MouseMove 把 hover 顶掉
                        if (hoverX >= 0 && hoverY >= 0) { SetCursorPos(hoverX, hoverY); }
                        else { SetCursorPos(Screen.PrimaryScreen.Bounds.Width - 40, Screen.PrimaryScreen.Bounds.Height - 8); }
                    }
                    else if (tick == 8 && pickKey != null)
                    {
                        var pk = pickKey;
                        var psl = pickSlot;
                        var pf = pickFilter;
                        form.BeginInvoke((MethodInvoker)delegate { form.ForcePick(pk, psl, pf); });
                    }
                    else if (tick == 9 && pickKey != null && pickAccept)
                    {
                        form.BeginInvoke((MethodInvoker)delegate { form.ForceAcceptPick(); });
                    }
                    else if (tick == 9 && showUnbound)
                    {
                        form.BeginInvoke((MethodInvoker)delegate { form.ForceUnbound(); });
                    }
                    else if (tick == 9 && showDebugNav)
                    {
                        var np = navPick;
                        form.BeginInvoke((MethodInvoker)delegate { form.ForceDebugNav(np); });
                    }
                    else if (tick == 10 && hoverKey != null)
                    {
                        form.ForceHover(hoverKey, hoverSlot);
                    }
                    if (tick < 12) { return; }
                    t.Stop();
                    try
                    {
                        var b = Screen.PrimaryScreen.Bounds;
                        var bmp = new Bitmap(b.Width, b.Height);
                        using (var g = Graphics.FromImage(bmp)) { g.CopyFromScreen(b.X, b.Y, 0, 0, b.Size); }
                        bmp.Save(shot, System.Drawing.Imaging.ImageFormat.Png);
                        bmp.Dispose();
                        System.IO.File.AppendAllText(@"C:\My\Modding Projects\Metal Max Xeno Reborn Modding\bridge\panel.log",
                            DateTime.Now.ToString("HH:mm:ss") + "  shot ok " + b.Width + "x" + b.Height + " -> " + shot + "\r\n");
                    }
                    catch (Exception ex)
                    {
                        try
                        {
                            System.IO.File.AppendAllText(@"C:\My\Modding Projects\Metal Max Xeno Reborn Modding\bridge\panel.log",
                                DateTime.Now.ToString("HH:mm:ss") + "  shot failed: " + ex.GetType().Name + " " + ex.Message + "\r\n");
                        }
                        catch { }
                    }
                    form.Close();
                };
                t.Start();
                form.Tag = t;   // 保住引用，否则 Timer 会被 GC 掉，Tick 不再触发
            }
            Application.Run(form);
        }
    }
}

