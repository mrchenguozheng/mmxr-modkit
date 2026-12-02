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
    [BepInPlugin(MxId.KeyHints, "MMXR 按键提示", "1.19.5")]
    public class KeyHintsPlugin : BaseUnityPlugin
    {
        private void Awake()
        {
            MxDeps.RequireShared("MMXR 按键提示", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.KeyHints, "MMXR 按键提示", Info.Metadata.Version.ToString(), "键鼠可用按键提示面板");
            var go = new GameObject("MMXR.KeyHints");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<KeyHintsBehaviour>();
            Logger.LogInfo("KeyHud 已加载，开关见快捷键面板");
        }
    }

    public class KeyHintsBehaviour : MonoBehaviour
    {
        // ---------- 尺寸 ----------

        private const float BaseHeight = 1080f;
        private const float Unit = 46f;        // 一个键的边长
        private const float LabelBand = 20f;   // 功能名那一条（含与键帽的间隙）
        private const float ColumnGap = 18f;   // 主键区与小键盘之间的空隙
        private const float PanelPad = 12f;
        private const float PadSide = 50f;     // 小键盘中间一排把功能名写在键右侧，需要的位置
        private const float KeyOrigin = 1.25f; // A 键的左边界（固定的横向原点）
        private const float KeySpan = 10.25f;  // A 左边界 → P 右边界（固定的主键区宽度，不随状态变化）

        private bool _visible;
        private Font _font;
        private GUIStyle _stTitle, _stState, _stKey, _stKeyTiny, _stKeyShift, _stLabel, _stFoot;
        private Texture2D _white;

        private class Cap
        {
            public string Key;
            public float X;
            public int Y;
            public float W;
            public int Region;      // 0 主键区 1 方向键
            public bool Shifted;
            public string Label;
            public float LabelW;    // 功能名宽度，只在 Measure 里量一次，绘制时直接用
            public string Text;     // 键面上那行字（也只在建块时算一次，避免每帧拼字符串）
            public float BaseX;     // 面板内的绝对横向位置（所有主键区行共用同一原点，才能保持 WASD 相对关系）
        }

        private class Chunk
        {
            public int Region;
            public int MinY;
            public int MaxY;
            public float Left;
            public float Right;
            public List<Cap> Caps = new List<Cap>();
            public string Extra;    // 整块下面再挂一行小字（方向键那块用来写 Shift+方向键）
            public float ExtraW;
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

        private readonly List<Chunk> _chunks = new List<Chunk>();
        private readonly List<PadKey> _pad = new List<PadKey>();
        private float _mainSpan;
        private float _panelW;
        private float _panelH;
        private float _mainColW;
        private bool _hasPad;
        private bool _anyShift;
        private bool _dirty = true;
        private int _sig = -1;
        private bool _inVehicle;
        private bool _inWar;
        private KeyCode _key = KeyCode.F2;
        private readonly List<string> _mmxrLines = new List<string>();

        // ---------- 键位 ----------

        private struct Bind
        {
            public string Key;
            public string Pole;
            public string Mod;
        }

        private Dictionary<string, List<Bind>> _binds;
        private static readonly Dictionary<string, Cap> Layout = BuildLayout();

        private static void AddKey(Dictionary<string, Cap> map, string key, float x, int y, float w)
        {
            var c = new Cap();
            c.Key = key;
            c.X = x;
            c.Y = y;
            c.W = w;
            map[key] = c;
        }

        /// <summary>ANSI 键盘的相对坐标系（只用来算位置，界面上不画键盘本身）。</summary>
        private static Dictionary<string, Cap> BuildLayout()
        {
            var m = new Dictionary<string, Cap>(StringComparer.Ordinal);

            AddKey(m, "Escape", 0f, 0, 1.2f);
            for (var i = 1; i <= 12; i++)
            {
                AddKey(m, "F" + i, 0.4f + i * 1.05f, 0, 1f);
            }

            string[] digits = { "`", "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=" };
            for (var i = 0; i < digits.Length; i++)
            {
                AddKey(m, digits[i], i, 1, 1f);
            }

            string[] qwerty = { "Q", "W", "E", "R", "T", "Y", "U", "I", "O", "P" };
            AddKey(m, "Tab", 0f, 2, 1.5f);
            for (var i = 0; i < qwerty.Length; i++)
            {
                AddKey(m, qwerty[i], 1.5f + i, 2, 1f);
            }

            string[] home = { "A", "S", "D", "F", "G", "H", "J", "K", "L" };
            for (var i = 0; i < home.Length; i++)
            {
                AddKey(m, home[i], 1.25f + i, 3, 1f);
            }

            string[] bottom = { "Z", "X", "C", "V", "B", "N", "M" };
            AddKey(m, "LeftShift", 0f, 4, 2f);
            AddKey(m, "RightShift", 10f, 4, 2f);
            for (var i = 0; i < bottom.Length; i++)
            {
                AddKey(m, bottom[i], 1.75f + i, 4, 1f);
            }

            AddKey(m, "LeftControl", 0f, 5, 1.4f);
            AddKey(m, "LeftAlt", 1.6f, 5, 1.4f);
            AddKey(m, "Space", 3.6f, 5, 4f);
            AddKey(m, "RightAlt", 9.8f, 5, 1.4f);
            AddKey(m, "Return", 12f, 3, 1.5f);

            AddKey(m, "UpArrow", 14f, 4, 1f);
            AddKey(m, "LeftArrow", 13f, 5, 1f);
            AddKey(m, "DownArrow", 14f, 5, 1f);
            AddKey(m, "RightArrow", 15f, 5, 1f);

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

        private void Start()
        {
            _key = MxHotkey.Register("MMXR 按键提示", "keypanel.panel", "按键提示面板", KeyCode.F2, false, "按住显示当前状态可用的按键提示");
            MxHotkey.SetState("keypanel.panel", false);
            LoadBinds();
        }

        private void Update()
        {
            // 按住显示：按下才画，松开即收
            _visible = _key != KeyCode.None && Input.GetKey(_key);
            if (!_visible) { return; }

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
                _chunks.Clear();
                _pad.Clear();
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

        // ---------- 内容 ----------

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
                if (t.Region != region) { continue; }
                if (region == 0 && t.MinY != y) { continue; }
                return t;
            }
            var c = new Chunk();
            c.Region = region;
            c.MinY = y;
            c.MaxY = y;
            c.Left = 9999f;
            c.Right = -9999f;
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

            var region = pos.X < 13f ? 0 : (pos.X < 17f ? 1 : 2);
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

            if (pos.Y < c.MinY) { c.MinY = pos.Y; }
            if (pos.Y > c.MaxY) { c.MaxY = pos.Y; }
            if (pos.X < c.Left) { c.Left = pos.X; }
            if (pos.X + pos.W > c.Right) { c.Right = pos.X + pos.W; }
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

            _mmxrLines.Clear();
            _mmxrLines.Add("F1　插件一览　MMXR 核心");
            _mmxrLines.Add("F3　单位信息　MMXR.Hud");
            _mmxrLines.Add("F5　小地图实心　MMXR.Hud");
            _mmxrLines.Add("F6　日志回看　LogView");
            if (_inVehicle) { _mmxrLines.Add("F9 / F10　跟随诊断与遥测　MMXR.VehicleFollow"); }
            _mmxrLines.Add("F8　冻结警戒　MMXR.AggroRange");

            _chunks.Sort(delegate(Chunk a, Chunk b)
            {
                if (a.Region != b.Region) { return a.Region.CompareTo(b.Region); }
                return a.MinY.CompareTo(b.MinY);
            });

            for (var i = 0; i < _chunks.Count; i++)
            {
                _chunks[i].Caps.Sort(delegate(Cap a, Cap b) { return a.X.CompareTo(b.X); });
            }

            for (var i = 0; i < _chunks.Count; i++)
            {
                if (_chunks[i].Region == 1) { _chunks[i].Extra = "Shift + 方向键　镜头上下左右"; }
            }

            // 主键区所有行共用同一个横向原点：W 才会落在 A 和 D 之间靠右、E 才会正好在 D 的右上方。
            // 原点和宽度都用固定值（A 的左边界 → P 的右边界），不随“战车/步行”用到了哪些键而变，
            // 这样方向键簇和小键盘在两套状态下的位置完全一致。
            var gl = KeyOrigin;
            var gr = gl + KeySpan;
            for (var i = 0; i < _chunks.Count; i++)
            {
                var c = _chunks[i];
                if (c.Region != 0) { continue; }
                for (var j = 0; j < c.Caps.Count; j++)
                {
                    var cap = c.Caps[j];
                    if (cap.X < gl) { gl = cap.X; }
                    if (cap.X + cap.W > gr) { gr = cap.X + cap.W; }
                }
            }

            _mainSpan = (gr - gl) * Unit;

            for (var i = 0; i < _chunks.Count; i++)
            {
                var c = _chunks[i];
                var span = (c.Right - c.Left) * Unit;
                var offset = c.Region == 0 ? 0f : Mathf.Max(0f, KeySpan * Unit - span);
                for (var j = 0; j < c.Caps.Count; j++)
                {
                    var cap = c.Caps[j];
                    cap.BaseX = c.Region == 0
                        ? (cap.X - gl) * Unit
                        : offset + (cap.X - c.Left) * Unit;
                }
            }

            _dirty = true;
        }

        // ---------- 绘制 ----------

        private void EnsureGui()
        {
            if (_white == null) { _white = Texture2D.whiteTexture; }

            if (_font == null)
            {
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

            if (_stTitle != null) { return; }

            var baseFont = _font != null ? _font : GUI.skin.font;

            _stTitle = new GUIStyle(GUI.skin.label);
            _stTitle.font = baseFont;
            _stTitle.fontSize = 15;
            _stTitle.wordWrap = false;
            _stTitle.normal.textColor = new Color(0.96f, 0.96f, 0.96f, 1f);

            _stState = new GUIStyle(_stTitle);
            _stState.alignment = TextAnchor.MiddleRight;

            _stKey = new GUIStyle(GUI.skin.label);
            _stKey.font = baseFont;
            _stKey.fontSize = 16;
            _stKey.wordWrap = false;
            _stKey.alignment = TextAnchor.MiddleCenter;
            _stKey.normal.textColor = new Color(1f, 0.94f, 0.74f, 1f);

            _stKeyTiny = new GUIStyle(_stKey);
            _stKeyTiny.fontSize = 10;

            _stKeyShift = new GUIStyle(_stKey);
            _stKeyShift.normal.textColor = new Color(1f, 0.78f, 0.45f, 1f);

            _stLabel = new GUIStyle(GUI.skin.label);
            _stLabel.font = baseFont;
            _stLabel.fontSize = 10;
            _stLabel.wordWrap = false;
            _stLabel.alignment = TextAnchor.MiddleCenter;
            _stLabel.normal.textColor = new Color(0.90f, 0.92f, 0.95f, 1f);

            _stFoot = new GUIStyle(_stLabel);
            _stFoot.fontSize = 11;
            _stFoot.alignment = TextAnchor.MiddleRight;
            _stFoot.normal.textColor = new Color(0.70f, 0.70f, 0.70f, 1f);
        }

        /// <summary>单行用「名在上」；多行用「最上一行在上、最下一行在下」，中间行写右侧。</summary>
        private static int LabelSide(Chunk c, Cap cap)
        {
            if (cap.Y == c.MinY) { return 0; }
            if (cap.Y == c.MaxY) { return 1; }
            return 2;
        }

        private static float ChunkHeight(Chunk c)
        {
            var rows = c.MaxY - c.MinY + 1;
            var above = false;
            var below = false;
            for (var i = 0; i < c.Caps.Count; i++)
            {
                var side = LabelSide(c, c.Caps[i]);
                if (side == 0) { above = true; }
                else if (side == 1) { below = true; }
            }
            var extra = string.IsNullOrEmpty(c.Extra) ? 0f : LabelBand;
            return (above ? LabelBand : 0f) + rows * Unit + (below ? LabelBand : 0f) + extra;
        }

        /// <summary>状态变化后量一次：功能名宽度、面板尺寸。之后每帧绘制直接复用，不再做文本测量。</summary>
        private void Measure()
        {
            var minL = 0f;
            var maxR = _mainSpan;
            var mainH = 0f;
            _anyShift = false;

            for (var i = 0; i < _chunks.Count; i++)
            {
                var c = _chunks[i];
                mainH += ChunkHeight(c);
                if (!string.IsNullOrEmpty(c.Extra))
                {
                    c.ExtraW = _stLabel.CalcSize(new GUIContent(c.Extra)).x;
                }
                for (var j = 0; j < c.Caps.Count; j++)
                {
                    var cap = c.Caps[j];
                    if (cap.Shifted) { _anyShift = true; }
                    cap.LabelW = _stLabel.CalcSize(new GUIContent(cap.Label)).x;
                    var kw = cap.W * Unit - 2f;
                    var cx = cap.BaseX + kw * 0.5f;
                    if (LabelSide(c, cap) == 2)
                    {
                        var rr = cx + kw * 0.5f + 4f + cap.LabelW;
                        if (rr > maxR) { maxR = rr; }
                    }
                    else
                    {
                        if (cx - cap.LabelW * 0.5f < minL) { minL = cx - cap.LabelW * 0.5f; }
                        if (cx + cap.LabelW * 0.5f > maxR) { maxR = cx + cap.LabelW * 0.5f; }
                    }
                }
            }

            var mainW = maxR - minL;
            for (var i = 0; i < _mmxrLines.Count; i++)
            {
                var lw = _stFoot.CalcSize(new GUIContent(_mmxrLines[i])).x;
                if (lw > mainW) { mainW = lw; }
            }

            var padW = 0f;
            var padH = 0f;
            _hasPad = _pad.Count > 0;
            if (_hasPad)
            {
                var rows = 1;
                var side = false;
                for (var i = 0; i < _pad.Count; i++)
                {
                    var k = _pad[i];
                    if (k.Row + 1 > rows) { rows = k.Row + 1; }
                    if (k.Row == 1) { side = true; }
                    if (k.Shifted) { _anyShift = true; }
                    k.LabelW = _stLabel.CalcSize(new GUIContent(k.Label)).x;
                }
                padW = 3f * Unit + (side ? PadSide : 0f) + 8f;
                padH = LabelBand + rows * Unit + LabelBand;
            }

            _mainColW = Mathf.Max(mainW, _mainSpan + 8f);
            var w = PanelPad * 2f + _mainColW + (_hasPad ? ColumnGap + padW : 0f);
            if (w < 160f) { w = 160f; }
            _panelW = Mathf.Round(w);
            _panelH = Mathf.Round(36f + Mathf.Max(mainH, padH) + _mmxrLines.Count * 15f + 8f + 30f);
            _dirty = false;
        }

        private void OnGUI()
        {
            if (!_visible || _sig < 0)
            {
                MxLayout.SetVisible("MMXR 按键提示", "panel", false);
                return;
            }
            if (MxUiGate.Hidden)
            {
                // Loading / 场景切换期间整块收掉
                MxLayout.SetVisible("MMXR 按键提示", "panel", false);
                return;
            }

            // HUD 是纯展示，不响应 Layout / 鼠标事件：只画 Repaint 这一遍。
            // 原来 Layout + Repaint + 鼠标移动会各画一遍，等于每帧算 2~3 次。
            if (Event.current.type != EventType.Repaint) { return; }

            EnsureGui();

            // 文字宽度与面板尺寸只在状态变化后算一次（Measure）；每帧只负责画
            if (_dirty) { Measure(); }

            var panelW = _panelW;
            var panelH = _panelH;
            var hasPad = _hasPad;
            var mainColW = _mainColW;
            var anyShift = _anyShift;

            var s = Screen.height / BaseHeight;
            if (s < 0.82f) { s = 0.82f; }
            var fitX = (Screen.width - 40f) / panelW;
            var fitY = (Screen.height - 40f) / panelH;
            if (s > fitX) { s = fitX; }
            if (s > fitY) { s = fitY; }
            if (s < 0.45f) { s = 0.45f; }

            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));

            // 本面板是被动提示，跟快捷键一览同处左上角：不推开，后登记者直接叠在 F1 面板上面
            var slot = MxLayout.Place("MMXR 按键提示", "panel", MxRegion.TopLeft,
                new Vector2(panelW * s, panelH * s), MxAnchor.TopLeft, new Vector2(8f * s, 8f * s));
            var p = new Rect(slot.x / s, slot.y / s, panelW, panelH);

            GUI.DrawTexture(Snap(p), _white, ScaleMode.StretchToFill, false, 0f, new Color(0.04f, 0.05f, 0.06f, 0.80f), 0f, 0f);
            GUI.DrawTexture(Snap(new Rect(p.x, p.y, 3f, p.height)), _white, ScaleMode.StretchToFill, false, 0f,
                _inVehicle ? new Color(0.86f, 0.62f, 0.28f, 0.95f) : new Color(0.42f, 0.78f, 0.55f, 0.95f), 0f, 0f);

            GUI.Label(Snap(new Rect(p.x + PanelPad, p.y + 6f, 160f, 22f)), "按键提示面板", _stTitle);

            _stState.normal.textColor = _inVehicle
                ? new Color(0.96f, 0.72f, 0.36f, 1f)
                : new Color(0.50f, 0.88f, 0.64f, 1f);
            GUI.Label(Snap(new Rect(p.x + panelW - 170f, p.y + 6f, 158f, 22f)),
                _inVehicle ? (_inWar ? "战车 · 战斗中" : "战车") : (_inWar ? "步行 · 战斗中" : "步行"), _stState);

            GUI.DrawTexture(Snap(new Rect(p.x + PanelPad, p.y + 31f, panelW - PanelPad * 2f, 1f)), _white,
                ScaleMode.StretchToFill, false, 0f, new Color(1f, 1f, 1f, 0.18f), 0f, 0f);

            var top = p.y + 36f;
            var areaX = p.x + PanelPad;
            var y = top;
            for (var i = 0; i < _chunks.Count; i++)
            {
                var c = _chunks[i];
                DrawChunk(c, areaX, y);
                y += ChunkHeight(c);
            }

            if (hasPad)
            {
                DrawPad(p.x + PanelPad + mainColW + ColumnGap, top);
            }

            var plugTop = p.y + panelH - 26f - _mmxrLines.Count * 15f - 12f;
            for (var i = 0; i < _mmxrLines.Count; i++)
            {
                GUI.Label(Snap(new Rect(p.x + PanelPad, plugTop + 10f + i * 15f, panelW - PanelPad * 2f, 15f)), _mmxrLines[i], _stFoot);
            }
            GUI.DrawTexture(Snap(new Rect(p.x + PanelPad, p.y + panelH - 26f, panelW - PanelPad * 2f, 1f)), _white,
                ScaleMode.StretchToFill, false, 0f, new Color(1f, 1f, 1f, 0.12f), 0f, 0f);
            GUI.Label(Snap(new Rect(p.x + PanelPad, p.y + panelH - 23f, panelW - PanelPad * 2f, 20f)),
                anyShift ? "琥珀色键需要按住 Shift　　按住 " + MxHotkey.Describe("keypanel.panel") + " 显示，松开即收"
                         : "按住 " + MxHotkey.Describe("keypanel.panel") + " 显示，松开即收", _stFoot);

            GUI.matrix = old;
        }

        /// <summary>把绘制矩形吸附到整像素，避免半像素边缘、键帽宽窄差 1px、文字发虚。</summary>
        private static Rect Snap(Rect r)
        {
            return new Rect(Mathf.Round(r.x), Mathf.Round(r.y), Mathf.Round(r.width), Mathf.Round(r.height));
        }

        private void DrawChunk(Chunk c, float originX, float top)
        {
            var capTop = top + LabelBand;

            for (var i = 0; i < c.Caps.Count; i++)
            {
                var cap = c.Caps[i];
                var r = Snap(new Rect(originX + cap.BaseX, capTop + (cap.Y - c.MinY) * Unit, cap.W * Unit - 2f, Unit - 2f));
                GUI.DrawTexture(r, _white, ScaleMode.StretchToFill, false, 0f,
                    cap.Shifted ? new Color(0.86f, 0.62f, 0.24f, 0.30f) : new Color(1f, 1f, 1f, 0.15f), 0f, 0f);

                var text = cap.Text != null ? cap.Text : ShortKey(cap.Key);
                var st = cap.Shifted ? _stKeyShift : _stKey;
                if (text.Length > 1) { st = _stKeyTiny; }
                GUI.Label(r, text, st);

                var lw = cap.LabelW;
                var side = LabelSide(c, cap);
                if (side == 0)
                {
                    GUI.Label(Snap(new Rect(r.x + r.width * 0.5f - lw * 0.5f, r.y - LabelBand, lw, LabelBand - 2f)), cap.Label, _stLabel);
                }
                else if (side == 1)
                {
                    GUI.Label(Snap(new Rect(r.x + r.width * 0.5f - lw * 0.5f, r.y + r.height + 2f, lw, LabelBand - 2f)), cap.Label, _stLabel);
                }
                else
                {
                    GUI.Label(Snap(new Rect(r.x + r.width + 4f, r.y, lw, r.height)), cap.Label, _stLabel);
                }
            }

            if (!string.IsNullOrEmpty(c.Extra))
            {
                var ey = capTop + (c.MaxY - c.MinY + 1) * Unit;
                var ew = c.ExtraW;
                GUI.Label(Snap(new Rect(originX, ey, ew, LabelBand - 2f)), c.Extra, _stLabel);
            }
        }

        /// <summary>
        /// 小键盘区（挂在主键区右侧，按真实小键盘的 3×3 摆）：
        /// 第一排功能名写上方，中间一排写右侧，最后一排写下方。
        /// </summary>
        private void DrawPad(float left, float top)
        {
            var gridTop = top + LabelBand;

            for (var i = 0; i < _pad.Count; i++)
            {
                var k = _pad[i];
                var r = Snap(new Rect(left + k.Col * Unit, gridTop + k.Row * Unit, Unit - 2f, Unit - 2f));
                GUI.DrawTexture(r, _white, ScaleMode.StretchToFill, false, 0f,
                    k.Shifted ? new Color(0.86f, 0.62f, 0.24f, 0.30f) : new Color(1f, 1f, 1f, 0.15f), 0f, 0f);
                GUI.Label(r, k.Text != null ? k.Text : ShortKey(k.Key), k.Shifted ? _stKeyShift : _stKey);
            }

            for (var i = 0; i < _pad.Count; i++)
            {
                var k = _pad[i];
                var r = Snap(new Rect(left + k.Col * Unit, gridTop + k.Row * Unit, Unit - 2f, Unit - 2f));
                var lw = k.LabelW;
                if (k.Row == 0)
                {
                    GUI.Label(Snap(new Rect(r.x + r.width * 0.5f - lw * 0.5f, r.y - LabelBand, lw, LabelBand - 2f)), k.Label, _stLabel);
                }
                else if (k.Row >= 2)
                {
                    GUI.Label(Snap(new Rect(r.x + r.width * 0.5f - lw * 0.5f, r.y + r.height + 2f, lw, LabelBand - 2f)), k.Label, _stLabel);
                }
                else
                {
                    GUI.Label(Snap(new Rect(r.x + r.width + 4f, r.y, lw, r.height)), k.Label, _stLabel);
                }
            }
        }
    }
}
