using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using Mm24f.Battle;
using Mm24f.Core;
using MMXR.Shared;
using UnityEngine;

namespace MMXR.KeyHints
{
    [BepInPlugin(MxId.KeyHints, "MMXR 按键提示", "1.20.49")]
    public class KeyHintsPlugin : BaseUnityPlugin
    {
        private void Awake()
        {
            // 键位存进本插件自己的 BepInEx\config：改了 cfg 就是改了键
            MxHotkey.UseConfig("MMXR 按键提示", Config);
            MxDeps.RequireShared("MMXR 按键提示", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.KeyHints, "MMXR 按键提示", Info.Metadata.Version.ToString(), "键鼠可用按键提示面板");
            var go = new GameObject("MMXR.KeyHints");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<KeyHintsBehaviour>();
            Logger.LogInfo("KeyHud 已加载，开关见快捷键面板");
        }
    }

    /// <summary>
    /// F1 面板顶部的「原版按键」一块：按绑定数据现算，逐键画在规整网格上。
    ///
    /// 不贴原版「控制器導覽」那张烘焙图：那张图是固定 1768×648 的位图，键位写死在像素里，
    /// 改过绑定就对不上，黑条上的功能名也只能按量出来的槽位硬贴，同一动作占两颗键时还会重复写两遍。
    /// 这里每个动作只在它真实绑定的那颗键上标一次。
    ///
    /// 版式是**对齐网格**，不照真实键盘那套半格错开：每排都从 0 列起排、宽键占整数列，
    /// 上下排严格对列，按行扫下来不会左右飘。
    /// </summary>
    public class KeyHintsBehaviour : MonoBehaviour, IMxPanelBlock
    {
        // ---------- 尺寸（基准像素，绘制时整体乘 s） ----------

        private const float Unit = 46f;        // 一格键的边长
        private const float LabelBand = 20f;   // 每排上方留给功能名的一条
        private const float ColumnGap = Unit;   // 主区与小键盘之间只空一格
        private const float PanelPad = 12f;
        private const float PadSide = 50f;     // 小键盘中间一排把功能名写在键右侧，需要的位置
        private const float MainCols = 13f;    // 主区列数：数字排 13 颗键铺满
        private const float HeaderH = 36f;     // 标题 + 分隔线，与面板其它块一致
        private const float FootH = 22f;       // 块底那行 Shift 说明

        // ---------- 字体 ----------

        private Font _font;
        private GUIStyle _stTitle, _stState, _stKey, _stKeyTiny, _stKeyShift, _stLabel, _stFoot;
        private float _styleS = -1f;

        // ---------- 内容 ----------

        private class Cap
        {
            public string Key;
            public float X;
            public int Y;
            public float W;
            public int Region;      // 0 主区 1 方向键
            public bool Shifted;
            public string Label;
            public float LabelW;    // 功能名宽度（基准像素），只在 Measure 里量一次
            public string Text;     // 键面上那行字
        }

        private class Chunk
        {
            public int Region;
            public int MinY;
            public int MaxY;
            public List<Cap> Caps = new List<Cap>();
        }

        private class PadKey
        {
            public string Key;
            public string Label;
            public float LabelW;
            public string Text;
            public bool Shifted;
            public int Col;
            public int Row;
        }

        private struct Bind
        {
            public string Key;
            public string Pole;
            public string Mod;
        }

        private readonly List<Chunk> _chunks = new List<Chunk>();
        private readonly List<PadKey> _pad = new List<PadKey>();
        private Dictionary<string, List<Bind>> _binds;
        private static readonly Dictionary<string, Cap> Layout = BuildLayout();

        private float _naturalW;
        private float _naturalH;
        private float _scale = 1f;
        private int _minY = 99;
        private int _maxY = -1;
        private bool _needBottom = false;
        private bool _hasPad;
        private bool _anyShift;
        private bool _dirty = true;

        private bool _inVehicle;
        private bool _inWar;
        private int _sig = -1;

        // ---------- 键位网格 ----------

        private static void AddKey(Dictionary<string, Cap> map, string key, float x, int y, float w, int region = 0)
        {
            var c = new Cap();
            c.Key = key;
            c.X = x;
            c.Y = y;
            c.W = w;
            c.Region = region;
            map[key] = c;
        }

        /// <summary>
        /// 规整网格：每排都从 0 列起排、宽键占整数列，上下排严格对列。
        /// 不照真实键盘那种半格错开 —— 少一格看着像错位，对齐之后顺着列就能读下来。
        /// </summary>
        private static Dictionary<string, Cap> BuildLayout()
        {
            var m = new Dictionary<string, Cap>(StringComparer.Ordinal);

            // 第 0 排：Esc + F1…F12，每颗 1 列
            AddKey(m, "Escape", 0f, 0, 1f);
            for (var i = 1; i <= 12; i++)
            {
                AddKey(m, "F" + i, i, 0, 1f);
            }

            // 第 1 排：13 颗字符键，正好对上 F 排的列
            string[] digits = { "`", "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=" };
            for (var i = 0; i < digits.Length; i++)
            {
                AddKey(m, digits[i], i, 1, 1f);
            }

            // 第 2 排：Tab 占 2 列，Q…P 从第 2 列起
            string[] qwerty = { "Q", "W", "E", "R", "T", "Y", "U", "I", "O", "P" };
            AddKey(m, "Tab", 0f, 2, 2f);
            for (var i = 0; i < qwerty.Length; i++)
            {
                AddKey(m, qwerty[i], 2f + i, 2, 1f);
            }

            // 第 3 排：A…L 从 0 列起，与上一排的 Tab 左对齐
            string[] home = { "A", "S", "D", "F", "G", "H", "J", "K", "L" };
            for (var i = 0; i < home.Length; i++)
            {
                AddKey(m, home[i], i, 3, 1f);
            }

            // 第 4 排：左右 Shift 各占 2 列，Z…M 从第 2 列起
            string[] bottom = { "Z", "X", "C", "V", "B", "N", "M" };
            AddKey(m, "LeftShift", 0f, 4, 2f);
            AddKey(m, "RightShift", 9f, 4, 2f);
            for (var i = 0; i < bottom.Length; i++)
            {
                AddKey(m, bottom[i], 2f + i, 4, 1f);
            }

            // 第 5 排：修饰键与空格，宽度也取整列
            AddKey(m, "LeftControl", 0f, 5, 1f);
            AddKey(m, "LeftAlt", 1f, 5, 1f);
            AddKey(m, "Space", 2f, 5, 4f);
            AddKey(m, "RightAlt", 6f, 5, 1f);
            AddKey(m, "RightControl", 7f, 5, 1f);
            AddKey(m, "Return", 8f, 5, 2f);

            // 方向键：塞进主区右下角那块空位（第 3 排右侧到回车键之前），不额外占行
            AddKey(m, "UpArrow", 11f, 4, 1f, 1);
            AddKey(m, "LeftArrow", 10f, 5, 1f, 1);
            AddKey(m, "DownArrow", 11f, 5, 1f, 1);
            AddKey(m, "RightArrow", 12f, 5, 1f, 1);

            return m;
        }

        private static bool PadCell(string key, out int col, out int row)
        {
            col = 0;
            row = 0;
            if (key == null || !key.StartsWith("Keypad")) { return false; }
            var n = key.Length > 6 ? key.Substring(6) : "";
            switch (n)
            {
                case "7": col = 0; row = 0; break;
                case "8": col = 1; row = 0; break;
                case "9": col = 2; row = 0; break;
                case "4": col = 0; row = 1; break;
                case "5": col = 1; row = 1; break;
                case "6": col = 2; row = 1; break;
                case "1": col = 0; row = 2; break;
                case "2": col = 1; row = 2; break;
                case "3": col = 2; row = 2; break;
                case "0": col = 1; row = 3; break;
                default: return false;
            }
            return true;
        }

        // ---------- 生命周期 ----------

        private void Start()
        {
            // 这一段不占键位：跟着 F1 面板一起出现
            MxHotkey.RegisterPassive("MMXR 按键提示", "keypanel.panel", "原版按键图", "并进 F1 面板顶部，随 F1 一起显示");
            MxHotkey.AddPanelBlock(this);
            LoadBinds();
        }

        private void Update()
        {
            // 只在 F1 面板展开时维护内容：收起时不查 GameManager
            if (!MxHotkey.PanelOpen) { return; }

            var veh = false;
            var war = false;
            var alive = false;
            try
            {
                var leader = Singleton<GameManager>.Instance.GetLeaderHumanEntity();
                if (leader != null)
                {
                    alive = true;
                    veh = leader.IsRiding;
                    war = BattleManager.IsInWar;
                }
            }
            catch
            {
                alive = false;
            }

            if (!alive)
            {
                _sig = -1;
                return;
            }

            var sig = (veh ? 1 : 0) + (war ? 2 : 0) + 4;
            if (sig != _sig)
            {
                _sig = sig;
                _inVehicle = veh;
                _inWar = war;
                if (_binds == null) { LoadBinds(); }
                BuildChunks();
            }
        }

        // ---------- 键位解析 ----------

        /// <summary>只认原版键位（mmxr_keys_defaults.txt 快照），不读玩家改过的 mmxr_keys.txt。</summary>
        private void LoadBinds()
        {
            _binds = new Dictionary<string, List<Bind>>(StringComparer.Ordinal);

            var def = Path.Combine(Paths.ConfigPath, "mmxr_keys_defaults.txt");
            if (File.Exists(def)) { ParseDefaults(def); }

            if (_binds.Count == 0)
            {
                var user = Path.Combine(Paths.ConfigPath, "mmxr_keys.txt");
                if (File.Exists(user)) { ParseUser(user); }
            }
        }

        private void ParseUser(string path)
        {
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') { continue; }
                var eq = line.IndexOf('=');
                if (eq <= 0) { continue; }
                var action = line.Substring(0, eq).Trim();
                var parts = line.Substring(eq + 1).Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2) { continue; }
                var b = new Bind();
                b.Key = parts[0];
                b.Pole = parts[1];
                b.Mod = parts.Length > 2 ? parts[2] : "None";
                AddBind(action, b);
            }
        }

        private void ParseDefaults(string path)
        {
            var re = new System.Text.RegularExpressions.Regex(
                "name=(?<name>.+?)\\s+key=(?<key>[^\\s]+)\\s+pole=(?<pole>[^\\s]+)(?:\\s+mod=(?<mod>.+))?");

            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') { continue; }
                var m = re.Match(line);
                if (!m.Success) { continue; }
                var b = new Bind();
                b.Key = m.Groups["key"].Value;
                b.Pole = m.Groups["pole"].Value;
                b.Mod = m.Groups["mod"].Success ? m.Groups["mod"].Value.Replace(" ", "") : "None";
                AddBind(m.Groups["name"].Value.Trim(), b);
            }
        }

        private void AddBind(string action, Bind b)
        {
            List<Bind> list;
            if (!_binds.TryGetValue(action, out list))
            {
                list = new List<Bind>();
                _binds[action] = list;
            }
            list.Add(b);
        }

        private static string ShortKey(string key)
        {
            switch (key)
            {
                case "UpArrow": return "↑";
                case "DownArrow": return "↓";
                case "LeftArrow": return "←";
                case "RightArrow": return "→";
                case "Space": return "空格";
                case "Escape": return "Esc";
                case "LeftShift":
                case "RightShift": return "⇧";
                case "LeftControl":
                case "RightControl": return "Ctrl";
                case "LeftAlt":
                case "RightAlt": return "Alt";
                case "Return": return "回车";
                case "Tab": return "Tab";
                default: break;
            }
            if (key != null && key.StartsWith("Keypad")) { return key.Substring(6); }
            if (key != null && key.StartsWith("Alpha") && key.Length == 6) { return key.Substring(5); }
            return key;
        }

        // ---------- 内容构建 ----------

        private static Cap FindCap(List<Cap> caps, string key)
        {
            for (var i = 0; i < caps.Count; i++)
            {
                if (caps[i].Key == key) { return caps[i]; }
            }
            return null;
        }

        private Chunk GetChunk(int region, int y)
        {
            for (var i = 0; i < _chunks.Count; i++)
            {
                var t = _chunks[i];
                if (t.Region == region && t.MinY == y) { return t; }
            }
            var c = new Chunk();
            c.Region = region;
            c.MinY = y;
            c.MaxY = y;
            _chunks.Add(c);
            return c;
        }

        /// <summary>登记一颗键；同一颗键被两个动作共用时只画一次，功能名优先用不带 Shift 的那个。</summary>
        private void PutCap(string key, string label, bool shifted, bool prefer)
        {
            int col, row;
            if (PadCell(key, out col, out row))
            {
                PadKey hit = null;
                for (var i = 0; i < _pad.Count; i++)
                {
                    if (_pad[i].Key == key) { hit = _pad[i]; break; }
                }
                if (hit == null)
                {
                    hit = new PadKey();
                    hit.Key = key;
                    hit.Label = label;
                    hit.Text = ShortKey(key);
                    hit.Shifted = shifted;
                    hit.Col = col;
                    hit.Row = row;
                    _pad.Add(hit);
                }
                else if (prefer && hit.Shifted && !shifted)
                {
                    hit.Label = label;
                    hit.Shifted = false;
                }
                return;
            }

            Cap pos;
            if (!Layout.TryGetValue(key, out pos)) { return; }

            var region = pos.Region;
            var c = GetChunk(region, pos.Y);

            var exist = FindCap(c.Caps, key);
            if (exist != null)
            {
                if (prefer && exist.Shifted && !shifted)
                {
                    exist.Label = label;
                    exist.Shifted = false;
                }
                return;
            }

            var cap = new Cap();
            cap.Key = key;
            cap.Text = ShortKey(key);
            cap.X = pos.X;
            cap.Y = pos.Y;
            cap.W = pos.W;
            cap.Region = region;
            cap.Shifted = shifted;
            cap.Label = label;
            c.Caps.Add(cap);

            if (pos.Y > c.MaxY) { c.MaxY = pos.Y; }
        }

        /// <summary>把一个动作的原版键全部摊出；prefer=true 表示这条是不带 Shift 的基准绑定。</summary>
        private void AddAction(string action, string label)
        {
            AddAction(action, label, null);
        }

        /// <summary>正/负两个方向分开命名（前进/后退、左转/右转），标签才够短，不会互相压住。</summary>
        private void AddAction(string action, string posLabel, string negLabel)
        {
            List<Bind> list;
            if (_binds == null || !_binds.TryGetValue(action, out list)) { return; }

            for (var i = 0; i < list.Count; i++)
            {
                var b = list[i];
                if (string.IsNullOrEmpty(b.Key)) { continue; }
                var shifted = b.Mod != null && b.Mod != "None" && b.Mod.Length > 0;
                var lab = posLabel;
                if (negLabel != null && b.Pole == "Negative") { lab = negLabel; }
                PutCap(b.Key, lab, shifted, !shifted);
            }
        }

        private void BuildChunks()
        {
            _chunks.Clear();
            _pad.Clear();

            if (_inVehicle)
            {
                AddAction("Vehicle Accel", "加速");
                AddAction("Vehicle Brake", "刹车");
                AddAction("Move Horizontal", "右转", "左转");
                AddAction("Turret Rotate L", "炮塔左转");
                AddAction("Turret Rotate R", "炮塔右转");
                AddAction("Camera Horizontal", "镜头左", "镜头右");
                AddAction("Camera Vertical", "镜头上", "镜头下");
                AddAction("Camera Recenter", "镜头回中");
                AddAction("Interact", "交互");
                AddAction("RideMenu", "乘降菜单");
                AddAction("ActionMenu", "行动菜单");
                AddAction("OpenMainMenu", "主菜单");
                AddAction("OpenSystemMenu", "系统菜单");
                AddAction("CharaChange", "换人");
                if (_inWar) { AddAction("Runaway", "逃跑开关"); }
            }
            else
            {
                AddAction("Move Vertical", "前进", "后退");
                AddAction("Move Horizontal", "右移", "左移");
                AddAction("Camera Horizontal", "镜头左", "镜头右");
                AddAction("Camera Vertical", "镜头上", "镜头下");
                AddAction("Camera Recenter", "镜头回中");
                AddAction("Interact", "交互");
                AddAction("RideMenu", "乘降菜单");
                AddAction("ActionMenu", "行动菜单");
                AddAction("OpenMainMenu", "主菜单");
                AddAction("OpenSystemMenu", "系统菜单");
                AddAction("CharaChange", "换人");
                if (_inWar) { AddAction("Runaway", "逃跑开关"); }
            }

            _chunks.Sort(delegate(Chunk a, Chunk b)
            {
                if (a.Region != b.Region) { return a.Region.CompareTo(b.Region); }
                return a.MinY.CompareTo(b.MinY);
            });

            for (var i = 0; i < _chunks.Count; i++)
            {
                _chunks[i].Caps.Sort(delegate(Cap a, Cap b) { return a.X.CompareTo(b.X); });
            }

            _dirty = true;
        }

        // ---------- 字体与样式 ----------

        private void EnsureFont()
        {
            if (_font != null) { return; }
            try
            {
                _font = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Noto Sans CJK SC", "Arial" }, 16);
            }
            catch
            {
                _font = null;
            }
        }

        private GUIStyle Make(float size, TextAnchor anchor, Color ink)
        {
            var st = new GUIStyle(GUI.skin.label);
            st.font = _font != null ? _font : GUI.skin.font;
            st.fontSize = Mathf.Max(8, Mathf.RoundToInt(size));
            st.wordWrap = false;
            st.alignment = anchor;
            st.normal.textColor = ink;
            return st;
        }

        /// <summary>标题行字号固定（与面板其它块一致）；键盘区字号随 s 走，s 变了才重建样式。</summary>
        private void EnsureStyles(float s)
        {
            EnsureFont();

            if (_stTitle == null)
            {
                _stTitle = Make(15f, TextAnchor.MiddleLeft, new Color(0.96f, 0.96f, 0.96f, 1f));
                _stState = Make(15f, TextAnchor.MiddleRight, Color.white);
            }

            if (Mathf.Abs(_styleS - s) < 0.01f && _stKey != null) { return; }
            _styleS = s;

            _stKey = Make(18f * s, TextAnchor.MiddleCenter, new Color(1f, 0.94f, 0.74f, 1f));
            _stKeyTiny = new GUIStyle(_stKey);
            _stKeyTiny.fontSize = Mathf.Max(8, Mathf.RoundToInt(11f * s));
            _stKeyShift = new GUIStyle(_stKey);
            _stKeyShift.normal.textColor = new Color(1f, 0.78f, 0.45f, 1f);
            _stLabel = Make(11f * s, TextAnchor.MiddleCenter, new Color(0.90f, 0.92f, 0.95f, 1f));
            _stFoot = Make(11f * s, TextAnchor.MiddleRight, new Color(0.70f, 0.70f, 0.70f, 1f));
        }

        /// <summary>量宽用基准字号（s=1），绘制时整体乘 s，比例一致。</summary>
        private GUIStyle MeasureStyle()
        {
            var st = new GUIStyle(GUI.skin.label);
            st.font = _font != null ? _font : GUI.skin.font;
            st.fontSize = 10;
            st.wordWrap = false;
            return st;
        }

        // ---------- 版面测量 ----------

        private static int LabelSide(Chunk c, Cap cap)
        {
            if (cap.Y == c.MinY) { return 0; }
            if (cap.Y == c.MaxY) { return 1; }
            return 2;
        }

        /// <summary>状态变化后量一次：行范围、功能名宽度、块的自然尺寸。之后每帧绘制直接复用。</summary>
        private void Measure()
        {
            var st = MeasureStyle();

            _minY = 99;
            _maxY = -1;
            _needBottom = false;
            _anyShift = false;

            for (var i = 0; i < _chunks.Count; i++)
            {
                var c = _chunks[i];
                for (var j = 0; j < c.Caps.Count; j++)
                {
                    var cap = c.Caps[j];
                    if (cap.Y < _minY) { _minY = cap.Y; }
                    if (cap.Y > _maxY) { _maxY = cap.Y; }
                    if (cap.Shifted) { _anyShift = true; }
                    cap.LabelW = st.CalcSize(new GUIContent(cap.Label)).x;
                    if (LabelSide(c, cap) == 1) { _needBottom = true; }
                }
            }

            var padW = 0f;
            var padRows = 0;
            _hasPad = _pad.Count > 0;
            if (_hasPad)
            {
                var side = false;
                for (var i = 0; i < _pad.Count; i++)
                {
                    var k = _pad[i];
                    if (k.Row + 1 > padRows) { padRows = k.Row + 1; }
                    if (k.Row == 1) { side = true; }
                    if (k.Shifted) { _anyShift = true; }
                    k.LabelW = st.CalcSize(new GUIContent(k.Label)).x;
                }
                padW = 3f * Unit + (side ? PadSide : 0f) + 8f;
            }

            if (_maxY < _minY)
            {
                _naturalW = PanelPad * 2f + MainCols * Unit;
                _naturalH = HeaderH + Unit + LabelBand;
                _dirty = false;
                return;
            }

            var rows = _maxY - _minY + 1;
            var gridH = rows * (Unit + LabelBand) + (_needBottom ? LabelBand : 0f);

            var padH = _hasPad ? (padRows * (Unit + LabelBand)) : 0f;
            var bodyH = Mathf.Max(gridH, padH);

            _naturalW = PanelPad * 2f + MainCols * Unit + (_hasPad ? ColumnGap + padW : 0f);
            _naturalH = HeaderH + bodyH + (_anyShift ? FootH : 0f) + 6f;
            _dirty = false;
        }

        // ---------- 作为 F1 面板的一块 ----------

        /// <summary>排最前：按键布局是底子，插件的键位表接在下面。</summary>
        public int Order { get { return 0; } }

        public float MeasureWidth(float width)
        {
            EnsureFont();
            EnsureBinds();
            if (_dirty) { Measure(); }

            var inner = width - PanelPad * 2f;
            var fitW = inner / Mathf.Max(160f, _naturalW - PanelPad * 2f);
            // 面板里这块排在插件键表上方，最多占屏高 45%，剩下留给键表
            var fitH = Screen.height * 0.45f / Mathf.Max(1f, _naturalH);
            var s = Mathf.Min(fitW, fitH);
            if (s > 1.6f) { s = 1.6f; }
            if (s < 0.55f) { s = 0.55f; }
            _scale = s;
            EnsureStyles(s);

            return _naturalH * s + 8f;
        }

        private void EnsureBinds()
        {
            if (_binds == null) { LoadBinds(); }
            if (_chunks.Count == 0 && !_dirty)
            {
                BuildChunks();
            }
        }

        public void Draw(Rect area)
        {
            if (_scale <= 0f || _maxY < _minY) { return; }
            var s = _scale;

            // 左侧情境色条：战车橙 / 步行绿，与 F1 面板里其他区块同一套语义
            GUI.DrawTexture(new Rect(area.x, area.y, 3f, area.height), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, false, 0f,
                _inVehicle ? new Color(0.86f, 0.62f, 0.28f, 0.95f) : new Color(0.42f, 0.78f, 0.55f, 0.95f), 0f, 0f);

            GUI.Label(new Rect(area.x + PanelPad, area.y + 6f, 220f, 22f), "原版按键", _stTitle);

            _stState.normal.textColor = _inVehicle
                ? new Color(0.96f, 0.72f, 0.36f, 1f)
                : new Color(0.50f, 0.88f, 0.64f, 1f);
            GUI.Label(new Rect(area.x + area.width - 190f, area.y + 6f, 178f, 22f),
                _inVehicle ? (_inWar ? "战车 · 战斗中" : "战车") : (_inWar ? "步行 · 战斗中" : "步行"), _stState);

            GUI.DrawTexture(new Rect(area.x + PanelPad, area.y + 31f, area.width - PanelPad * 2f, 1f),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, new Color(1f, 1f, 1f, 0.18f), 0f, 0f);

            var unit = Unit * s;
            var band = LabelBand * s;
            var rowH = unit + band;
            var blockW = _naturalW * s;
            var x0 = area.x + PanelPad + Mathf.Max(0f, (area.width - PanelPad * 2f - blockW) * 0.5f);
            var y0 = area.y + HeaderH + band;   // 第一排键帽的顶边

            // 先铺一层完整键盘网格（未绑定的键也画出来，行列才看得出来是齐的）
            DrawGrid(x0, y0, s, unit, rowH);

            // 再画绑定层：可用的键亮起来，并标功能名
            for (var i = 0; i < _chunks.Count; i++)
            {
                var c = _chunks[i];
                var capTop = y0 + (c.MinY - _minY) * rowH;
                for (var j = 0; j < c.Caps.Count; j++)
                {
                    var cap = c.Caps[j];
                    var r = Snap(new Rect(x0 + cap.X * unit, capTop + (cap.Y - c.MinY) * rowH,
                        cap.W * unit - 2f * s, unit - 2f * s));
                    GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f,
                        cap.Shifted ? new Color(0.86f, 0.62f, 0.24f, 0.30f) : new Color(1f, 1f, 1f, 0.15f), 0f, 0f);

                    var text = cap.Text != null ? cap.Text : ShortKey(cap.Key);
                    var st = cap.Shifted ? _stKeyShift : _stKey;
                    if (text.Length > 1) { st = _stKeyTiny; }
                    GUI.Label(r, text, st);

                    var lw = cap.LabelW * s;
                    var side = LabelSide(c, cap);
                    if (side == 0)
                    {
                        GUI.Label(Snap(new Rect(r.x + r.width * 0.5f - lw * 0.5f, r.y - band, lw, band - 2f * s)),
                            cap.Label, _stLabel);
                    }
                    else if (side == 1)
                    {
                        GUI.Label(Snap(new Rect(r.x + r.width * 0.5f - lw * 0.5f, r.y + r.height + 2f * s, lw, band - 2f * s)),
                            cap.Label, _stLabel);
                    }
                    else
                    {
                        GUI.Label(Snap(new Rect(r.x + r.width + 4f * s, r.y, lw, r.height)), cap.Label, _stLabel);
                    }
                }
            }

            if (_hasPad)
            {
                DrawPad(x0 + MainCols * unit + ColumnGap * s, y0, s, unit, band);
            }

            if (_anyShift)
            {
                GUI.Label(new Rect(area.x + PanelPad, area.y + area.height - FootH, area.width - PanelPad * 2f, FootH - 2f),
                    "琥珀色键需要按住 Shift", _stFoot);
            }
        }

        /// <summary>整张键盘的底：每颗键一个极淡的格子，让行列对齐看得出来，又不抢绑定键的视线。</summary>
        private void DrawGrid(float x0, float y0, float s, float unit, float rowH)
        {
            var gap = 2f * s;
            var plate = new Color(1f, 1f, 1f, 0.055f);
            foreach (var kv in Layout)
            {
                var p = kv.Value;
                if (p.Y < _minY || p.Y > _maxY) { continue; }
                var r = Snap(new Rect(x0 + p.X * unit, y0 + (p.Y - _minY) * rowH, p.W * unit - gap, unit - gap));
                GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, plate, 0f, 0f);
            }

            GUI.color = new Color(1f, 1f, 1f, 0.22f);
            foreach (var kv in Layout)
            {
                var p = kv.Value;
                if (p.Y < _minY || p.Y > _maxY) { continue; }
                var r = Snap(new Rect(x0 + p.X * unit, y0 + (p.Y - _minY) * rowH, p.W * unit - gap, unit - gap));
                var text = ShortKey(p.Key);
                GUI.Label(r, text, text.Length > 1 ? _stKeyTiny : _stKey);
            }
            GUI.color = Color.white;
        }

        /// <summary>把绘制矩形吸附到整像素，避免半像素边缘、键帽宽窄差 1px、文字发虚。</summary>
        private static Rect Snap(Rect r)
        {
            return new Rect(Mathf.Round(r.x), Mathf.Round(r.y), Mathf.Round(r.width), Mathf.Round(r.height));
        }

        /// <summary>
        /// 小键盘区（挂在主键区右侧，按真实小键盘的 3×3 摆）：
        /// 第一排功能名写上方，中间一排写右侧，最后一排写下方。
        /// </summary>
        private void DrawPad(float left, float top, float s, float unit, float band)
        {
            var gap = 2f * s;
            var rowH = unit + band;

            for (var i = 0; i < _pad.Count; i++)
            {
                var k = _pad[i];
                var r = Snap(new Rect(left + k.Col * unit, top + k.Row * rowH, unit - gap, unit - gap));
                GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f,
                    k.Shifted ? new Color(0.86f, 0.62f, 0.24f, 0.30f) : new Color(1f, 1f, 1f, 0.15f), 0f, 0f);
                GUI.Label(r, k.Text != null ? k.Text : ShortKey(k.Key), k.Shifted ? _stKeyShift : _stKey);
            }

            for (var i = 0; i < _pad.Count; i++)
            {
                var k = _pad[i];
                var r = Snap(new Rect(left + k.Col * unit, top + k.Row * rowH, unit - gap, unit - gap));
                var lw = k.LabelW * s;
                if (k.Row == 0)
                {
                    GUI.Label(Snap(new Rect(r.x + r.width * 0.5f - lw * 0.5f, r.y - band, lw, band - gap)), k.Label, _stLabel);
                }
                else if (k.Row >= 2)
                {
                    GUI.Label(Snap(new Rect(r.x + r.width * 0.5f - lw * 0.5f, r.y + r.height + gap, lw, band - gap)), k.Label, _stLabel);
                }
                else
                {
                    GUI.Label(Snap(new Rect(r.x + r.width + 4f * s, r.y, lw, r.height)), k.Label, _stLabel);
                }
            }
        }
    }
}
