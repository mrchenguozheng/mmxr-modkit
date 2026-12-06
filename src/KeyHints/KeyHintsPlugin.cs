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
    [BepInPlugin(MxId.KeyHints, "MMXR 按键提示", MxVersion.Value)]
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
        private const float LabelBand = 0f;    // 行间距靠键帽内缩统一控制，这里不额外留白
        private const float ColumnGap = Unit;   // 主区与小键盘之间只空一格
        private const float PanelPad = 8f;
        private const float CapGap = 5f;       // 键帽四周内缩，行列间距都靠它，横竖一样宽
        private const float MainCols = 8f;     // 主区右边界列数：P 落在第 7 列
        private const float HeaderH = 32f;     // 组名行：与表格里的组名同号同高，不另画分隔线
        
        private const int DirRowTop = 4;       // 方向键那块的上沿行（Up 在 row 4，←↓→ 在 row 5）

        // ---------- 字体 ----------

        private Font _font;
        private GUIStyle _stTitle, _stState, _stStateSub, _stHint, _stKey, _stKeyShift, _stPadLabel;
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
        private bool _hasPad;
        private bool _dirty = true;
        private bool _loggedMeasure;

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
        /// 只用得着的键进来（W A S D / J K L / Shift / C V / 空格 / 方向键），
        /// 中间那些永远不用的空档（T Y、F G H、B N M）不占列，键才排得大。
        /// W 压在 S 正上方、E 压在 D 正上方 —— 这是量键盘时唯一不能挪的关系。
        /// </summary>
        private static Dictionary<string, Cap> BuildLayout()
        {
            var m = new Dictionary<string, Cap>(StringComparer.Ordinal);

            // 第 2 排：W E R 连排，U I O P 接在后面
            AddKey(m, "W", 1f, 2, 1f);
            AddKey(m, "E", 2f, 2, 1f);
            AddKey(m, "R", 3f, 2, 1f);
            AddKey(m, "U", 4f, 2, 1f);
            AddKey(m, "I", 5f, 2, 1f);
            AddKey(m, "O", 6f, 2, 1f);
            AddKey(m, "P", 7f, 2, 1f);

            // 第 3 排：A S D 与上文同列，J K L 紧跟其后
            AddKey(m, "A", 0f, 3, 1f);
            AddKey(m, "S", 1f, 3, 1f);
            AddKey(m, "D", 2f, 3, 1f);
            AddKey(m, "J", 3f, 3, 1f);
            AddKey(m, "K", 4f, 3, 1f);
            AddKey(m, "L", 5f, 3, 1f);

            // 第 4 排：Z X C V
            AddKey(m, "Z", 0f, 4, 1f);
            AddKey(m, "X", 1f, 4, 1f);
            AddKey(m, "C", 2f, 4, 1f);
            AddKey(m, "V", 3f, 4, 1f);

            // 第 5 排：空格
            AddKey(m, "Space", 0f, 5, 4f);

            // 方向键：塞进空格右侧那块空位（第 4 排列 5 + 第 5 排列 4–6），不额外占行
            AddKey(m, "UpArrow", 5f, 4, 1f, 1);
            AddKey(m, "LeftArrow", 4f, 5, 1f, 1);
            AddKey(m, "DownArrow", 5f, 5, 1f, 1);
            AddKey(m, "RightArrow", 6f, 5, 1f, 1);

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
            // 方向键四颗并成一块，Up 好压在 ←↓→ 上沿，标签才不会落到 Down 键面上
            var c = GetChunk(region, region == 1 ? DirRowTop : pos.Y);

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
            if (pos.Y < c.MinY) { c.MinY = pos.Y; }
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

        /// <summary>
        /// 只摊出指定的那几颗键。战车态要单独拿 W/S 标「前进/后退」，
        /// 但同一个动作还挂在 ↑↓ 上，那两颗得留给 Shift+↑↓ 的镜头说明。
        /// </summary>
        private void AddActionKeys(string action, string posLabel, string negLabel, string[] only)
        {
            List<Bind> list;
            if (_binds == null || !_binds.TryGetValue(action, out list)) { return; }

            for (var i = 0; i < list.Count; i++)
            {
                var b = list[i];
                if (string.IsNullOrEmpty(b.Key)) { continue; }
                var hit = false;
                for (var j = 0; j < only.Length; j++)
                {
                    if (only[j] == b.Key) { hit = true; break; }
                }
                if (!hit) { continue; }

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
                AddActionKeys("Move Vertical", "前进", "后退", new[] { "W", "S" });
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
                // 按最大用到的字号建字体：建成 16 再往 22/36 渲染，动态字体的字形宽度会跟图集对不上，
                // 「需要按住 Shift」那行就是这么糊成一团的
                _font = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Noto Sans CJK SC", "Arial" }, 36);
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

        /// <summary>
        /// 全页只有一档正文字号（MxHotkey.PanelFont = 16）：组名、「琥珀色键需按住 Shift」、
        /// 键面功能名，与插件键表同号。唯一例外是键帽上的键名，它随键帽缩放。
        /// </summary>
        private void EnsureStyles(float s)
        {
            EnsureFont();

            if (_stTitle == null)
            {
                // 组名用表格里的金色，跟「MMXR 快捷键」那些组名同一视觉，整页看起来是一份东西
                _stTitle = Make(MxHotkey.PanelFont, TextAnchor.MiddleLeft, MxHotkey.GroupInk);
                // 情境大字比正文大一档（30 号），落在 P 下方那个空格里不挤
                _stState = Make(30f, TextAnchor.MiddleCenter, Color.white);
                _stStateSub = Make(18f, TextAnchor.MiddleCenter, new Color(0.62f, 0.66f, 0.72f, 1f));
                _stHint = Make(MxHotkey.PanelFont, TextAnchor.MiddleLeft, new Color(0.62f, 0.66f, 0.72f, 1f));
            }

            if (Mathf.Abs(_styleS - s) < 0.01f && _stKey != null) { return; }
            _styleS = s;

            // 键名一种字号，多字符的（「空格」）也用它，不再单独降一号。
            // 比正文字号更小：18*s 在 94px 的键帽里行高超过半格，「空格」二字下缘会被削掉。
            _stKey = Make(14f * s, TextAnchor.MiddleCenter, new Color(1f, 0.94f, 0.74f, 1f));
            _stKeyShift = new GUIStyle(_stKey);
            _stKeyShift.normal.textColor = new Color(1f, 0.78f, 0.45f, 1f);
            _stPadLabel = Make(16f, TextAnchor.MiddleCenter, new Color(0.90f, 0.92f, 0.95f, 1f));
        }

        // ---------- 版面测量 ----------

        /// <summary>状态变化后量一次：行范围、块的自然尺寸。之后每帧绘制直接复用。</summary>
        private void Measure()
        {
            _minY = 99;
            _maxY = -1;

            for (var i = 0; i < _chunks.Count; i++)
            {
                var c = _chunks[i];
                for (var j = 0; j < c.Caps.Count; j++)
                {
                    var cap = c.Caps[j];
                    if (cap.Y < _minY) { _minY = cap.Y; }
                    if (cap.Y > _maxY) { _maxY = cap.Y; }
                }
            }

            var padW = 0f;
            var padRows = 0;
            _hasPad = _pad.Count > 0;
            if (_hasPad)
            {
                for (var i = 0; i < _pad.Count; i++)
                {
                    var k = _pad[i];
                    if (k.Row + 1 > padRows) { padRows = k.Row + 1; }
                }
                padW = 3f * Unit + 8f;
            }

            if (_maxY < _minY)
            {
                _naturalW = PanelPad * 2f + MainCols * Unit;
                _naturalH = HeaderH + Unit + LabelBand;
                _dirty = false;
                return;
            }

            var rows = _maxY - _minY + 1;
            var gridH = rows * (Unit + LabelBand);

            var padH = _hasPad ? (padRows * (Unit + LabelBand)) : 0f;
            var bodyH = Mathf.Max(gridH, padH);

            _naturalW = PanelPad * 2f + MainCols * Unit + (_hasPad ? ColumnGap + padW : 0f);
            _naturalH = HeaderH + bodyH + 6f;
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
            // 面板里这块排在插件键表上方，最多占屏高一半，剩下留给键表
            var fitH = Screen.height * 0.5f / Mathf.Max(1f, _naturalH);
            // 按宽度铺满：键帽图与下面的键表同宽，整页看起来是一块，不是上下两截
            var s = Mathf.Min(fitW, fitH);
            if (s > 2.2f) { s = 2.2f; }
            if (s < 0.55f) { s = 0.55f; }
            _scale = s;
            EnsureStyles(s);

            if (!_loggedMeasure)
            {
                _loggedMeasure = true;
                MxLog.I("按键块测高：收到宽 " + width.ToString("0.#") + "，屏幕 " + Screen.width + "x" + Screen.height
                    + "，自然 " + _naturalW.ToString("0.#") + "x" + _naturalH.ToString("0.#")
                    + "，fitW " + fitW.ToString("0.##") + "，fitH " + fitH.ToString("0.##")
                    + "，s " + s.ToString("0.##"));
            }

            return _naturalH * s + 4f;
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

            // 组名行：跟下面键表的组名同色同号，「琥珀色键需按住 Shift」跟在组名后面说明，
            // 不再另起一行脚注（那一行以前被块底切掉下半）。
            // 两块分开画：富文本会让首字往右偏几像素，跟面板标题的左边界对不齐。
            var nameW = _stTitle.CalcSize(new GUIContent("原版按键")).x;
            GUI.Label(new Rect(area.x + PanelPad, area.y, nameW + 2f, MxHotkey.PanelFont + 10f), "原版按键", _stTitle);
            GUI.Label(new Rect(area.x + PanelPad + nameW + 14f, area.y, area.width - PanelPad * 2f - nameW - 24f,
                MxHotkey.PanelFont + 10f), "琥珀色键需按住 Shift", _stHint);

            var unit = Unit * s;
            var band = LabelBand * s;
            var rowH = unit + band;
            var blockW = (_naturalW - PanelPad * 2f) * s;
            var x0 = area.x + PanelPad + Mathf.Max(0f, (area.width - PanelPad * 2f - blockW) * 0.5f);
            var y0 = area.y + HeaderH;   // 第一排键帽的顶边

            // 战车 / 步行 写在 P 正下方那一格（L 与小键盘 4 之间）：那格本来没绑键，
            // 宽度和键帽一致，大字放得下，也不会跟标题行或方向键抢位置。
            _stState.normal.textColor = _inVehicle
                ? new Color(0.96f, 0.72f, 0.36f, 1f)
                : new Color(0.50f, 0.88f, 0.64f, 1f);
            var tagX = x0 + (MainCols - 1f) * unit;
            var tagY = y0 + rowH;
            var tagW = unit;
            var tagH = unit;
            for (var i = 0; i < _chunks.Count; i++)
            {
                var c = _chunks[i];
                if (c.Region != 0) { continue; }
                var top = y0 + (c.MinY - _minY) * rowH;
                for (var j = 0; j < c.Caps.Count; j++)
                {
                    var cap = c.Caps[j];
                    if (cap.Key != "P") { continue; }
                    tagW = cap.W * unit;
                    tagX = x0 + cap.X * unit;
                    tagY = top + (cap.Y - c.MinY + 1) * rowH;   // P 的下一排
                }
            }
            var lineH = _stState.fontSize * 1.35f;
            var subH = _stStateSub.fontSize * 1.35f;
            var stack = _inWar ? lineH + subH : lineH;
            // 30 号实测：字形底比框底低约 4px，压一点点让「战车」跟右侧小键盘数字同一条中线
            var top0 = tagY + (tagH - stack) * 0.5f - _stState.fontSize * 0.13f;
            GUI.Label(Snap(new Rect(tagX, top0, tagW, lineH)), _inVehicle ? "战车" : "步行", _stState);
            if (_inWar)
            {
                GUI.Label(Snap(new Rect(tagX, top0 + lineH, tagW, subH)), "战斗中", _stStateSub);
            }

            // 只画真正用到的那几颗键，没绑定的键不占版面
            for (var i = 0; i < _chunks.Count; i++)
            {
                var c = _chunks[i];
                var capTop = y0 + (c.MinY - _minY) * rowH;
                for (var j = 0; j < c.Caps.Count; j++)
                {
                    var cap = c.Caps[j];
                    var r = Snap(new Rect(x0 + cap.X * unit, capTop + (cap.Y - c.MinY) * rowH,
                        cap.W * unit - CapGap * s, unit - CapGap * s));
                    GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f,
                        cap.Shifted ? new Color(0.86f, 0.62f, 0.24f, 0.30f) : new Color(1f, 1f, 1f, 0.15f), 0f, 0f);
                    DrawCapFace(r, cap.Text, cap.Label, cap.Key, cap.Shifted, s, unit);
                }
            }

            if (_hasPad)
            {
                DrawPad(x0 + MainCols * unit + ColumnGap * s, y0, s, unit, band);
            }
        }

        /// <summary>
        /// 键面文字：键名一行，功能名一行小字，都写在键帽里 —— 主区和小键盘同一个画法，
        /// 不留任何文字悬在键外面。两行各按自己的字号留框高（字号 × 1.35 才是 Unity 的实际行高，
        /// 按比例切块会把「空格」这种字的下面削掉）。
        /// </summary>
        private void DrawCapFace(Rect r, string rawText, string label, string key, bool shifted, float s, float unit)
        {
            var text = rawText != null ? rawText : ShortKey(key);
            var st = shifted ? _stKeyShift : _stKey;

            if (string.IsNullOrEmpty(label))
            {
                GUI.Label(r, text, st);
                return;
            }

            var keyH = Mathf.Min(r.height * 0.58f, _stKey.fontSize * 1.35f);
            var topH = Mathf.Round(keyH);
            GUI.Label(Snap(new Rect(r.x, r.y + 2f, r.width, topH)), text, st);
            GUI.Label(Snap(new Rect(r.x, r.y + topH, r.width, r.height - topH - 2f)), label, _stPadLabel);
        }

        /// <summary>把绘制矩形吸附到整像素，避免半像素边缘、键帽宽窄差 1px、文字发虚。</summary>
        private static Rect Snap(Rect r)
        {
            return new Rect(Mathf.Round(r.x), Mathf.Round(r.y), Mathf.Round(r.width), Mathf.Round(r.height));
        }

        /// <summary>
        /// 小键盘区（挂在主键区右侧，按真实小键盘的 3×3 摆）：
        /// 键名和功能名都写在键面内（上行数字、下行功能名），不往键右边的空白里伸。
        /// </summary>
        private void DrawPad(float left, float top, float s, float unit, float band)
        {
            var gap = CapGap * s;
            var rowH = unit + band;

            for (var i = 0; i < _pad.Count; i++)
            {
                var k = _pad[i];
                var r = Snap(new Rect(left + k.Col * unit, top + k.Row * rowH, unit - gap, unit - gap));
                GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f,
                    k.Shifted ? new Color(0.86f, 0.62f, 0.24f, 0.30f) : new Color(1f, 1f, 1f, 0.15f), 0f, 0f);
                DrawCapFace(r, k.Text, k.Label, k.Key, k.Shifted, s, unit);
            }
        }
    }
}
