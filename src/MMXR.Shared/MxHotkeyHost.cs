using System;
using System.Collections.Generic;
using UnityEngine;

namespace MMXR.Shared
{
    /// <summary>
    /// 宿主：每帧轮询所有登记键，另外自己拿 IMGUI 画一张快捷键速查表。
    ///
    /// 为什么是 IMGUI 自绘而不是 uGUI/TMP：面板只需要「几行字 + 一块底色」，
    /// 用 IMGUI 直接画不依赖游戏任何资产——字体走 Unity 内置字体的系统回退，中文（含简体）正常出字，
    /// 场景切换也不会掉字，不用管 Canvas 排序、不用等别人递字体。
    /// </summary>
    internal sealed class MxHotkeyHost : MonoBehaviour
    {
        /// <summary>F1 一览离屏幕边缘的距离，由面板自己给（排版中心不再额外加边距）。</summary>
        private const float PanelInset = 8f;

        /// <summary>面板默认收起：它只是查询用的，不该一进游戏就压在左上角。</summary>
        private bool _visible = false;
        private GUIStyle _row;
        private GUIStyle _head;
        private GUIStyle _title;

        // 同一帧内同一键重复上报只认一次：PostMessage/队列里 down 可能被算两遍，一次按键翻两下
        private static int _lastFireFrame = -1;

        private void Start()
        {
            // 面板默认收起，这里同步它的开关色
            MxHotkey.SetState("center.panel", _visible);
            // 先把 MMXR 各插件的 BepInEx 日志灌进日志缓存（Ctrl+F8 回看里能直接看到全部，不用翻 .log）
            MxDiag.AttachLogListener();
            MxLog.I("调试历史 已接管 MMXR 日志（含 BepInEx 行，Ctrl+F8 可回看）");
            // 所有插件的 Awake 都已经跑完，这里统一核对依赖声明
            MxDeps.VerifyAll();
            // 所有消费者声明都到位了，这里统一算服务引用计数：谁在提供、谁在消费、启用还是跳过
            MxService.ResolveAll();
            // 启动期补丁账本：条数与耗时，加了插件之后一眼看得见代价
            MxLog.I("补丁账本 启动期 " + MxPatches.BootOk + " 条 " + MxPatches.BootMs
                + " ms；等进图再挂 " + MxPatches.Queued + " 个插件");
        }

        private void Update()
        {
            // 进图后才该挂的补丁：条件一到就挂，挂完打一行账本
            MxPatches.Tick();

            MxHotkey.PanelOpen = _visible;
            // 拍照模式会把键全部冻住（它自己直接读 Input）；日志回看只压面板，键照常轮询，否则 Ctrl+F8 关不掉自己
            if (MxHotkey.KeysFrozen)
            {
                return;
            }

            try
            {
                List<MxHotkeyEntry> list = MxHotkey.Entries();
                for (int i = 0; i < list.Count; i++)
                {
                    MxHotkeyEntry e = list[i];
                    if (e.Key == KeyCode.None)
                    {
                        continue;
                    }
                    // 自动重复保护：键没抬起来就不算新的按下。松开后 Released 置回 true，
                    // 下一次真正的按下才会再次触发（按住不放不会连环开/关）。
                    if (!Input.GetKey(e.Key))
                    {
                        e.Released = true;
                        continue;
                    }
                    if (!e.Released || !Input.GetKeyDown(e.Key))
                    {
                        continue;
                    }
                    e.Released = false;
                    bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                    bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                    bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
                    if (ctrl != e.Ctrl || shift != e.Shift || alt != e.Alt)
                    {
                        continue;
                    }
                    // 分层权限：介入层（车灯/信息显示/小地图/警戒/拍照）随时能按，标了 Always；
                    // 维护层（日志回看与导出，dev 构建另有跟随诊断与 CSV 遥测）只在 F1 面板开着时响应；
                    // F1 自己是开关，不受这条约束。
                    if (!_visible && e.Id != "center.panel" && !e.Always)
                    {
                        continue;
                    }
                    if (Time.frameCount == _lastFireFrame)
                    {
                        continue;
                    }
                    _lastFireFrame = Time.frameCount;
                    if (e.Id == "center.panel")
                    {
                        // 面板让位期间（日志回看/拍照）F1 不抢回画面，免得两层叠在一起
                        if (MxHotkey.PanelSuppressed)
                        {
                            continue;
                        }
                        e.HasState = true;
                        _visible = !_visible;
                        e.State = _visible;
                    }
                    else
                    {
                        e.Fired = true;
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        private void OnGUI()
        {
            // 别的 OnGUI（游戏的加载画面等）会改全局 GUI.matrix 且不一定还原；
            // 面板继承到那个缩放，就会出现启动几秒后字忽然变小（实测组名 66px → 62px）。
            // 这里强制按 1:1 像素画，画完再把矩阵还回去。
            Matrix4x4 saved = GUI.matrix;
            try
            {
                GUI.matrix = Matrix4x4.identity;
                DrawPanel();
            }
            finally
            {
                GUI.matrix = saved;
            }
        }

        private struct PanelRow
        {
            public string Text;   // 已按列宽裁好的文本
            public string Key;    // 键位列（只有条目行有）
            public Color Ink;     // 颜色在重建时算好，逐帧只赋值
            public int Kind;      // 0 组名、2 条目
            public int Col;       // 0 左列、1 右列
        }

        // 布局缓存：条目内容、状态、分辨率都没变时，逐帧只画不量
        private static readonly List<PanelRow> _rows = new List<PanelRow>();
        private static int _builtVersion = int.MinValue;
        private static float _builtScreenW = -1f;
        private static float _builtScreenH = -1f;
        private static int _builtTheme;
        private static float _builtW;
        private static float _builtLabelW;
        private static float _builtKeyW;
        private static int _builtColRows;
        private static string _builtTitle;
        private static bool _loggedGeometry;
        private static bool _blockErrorLogged;

        // 挂在面板上的区块：每次画时按面板宽度现量高度（内容会随玩家状态变）
        private static readonly List<float> _blockHs = new List<float>();

        /// <summary>区块左右内边距、区块之间以及与表格之间的空隙。</summary>
        private const float BlockPad = 8f;
        private const float BlockGap = 2f;

        /// <summary>两列之间的空隙。</summary>
        private const float ColGap = 24f;
        /// <summary>面板最大宽度。原版按键图按面板内宽等比缩放，780 只能缩到 0.42 倍、字读不清，
        /// 所以按原图 1768 宽取 1180（约 0.64 倍）；速查表两列另有列宽封顶，不会跟着摊开。</summary>
        private const float MaxPanelW = 1180f;
        /// <summary>速查表单列最大宽度，面板再宽也只到这里，整体居中。</summary>
        private const float MaxColW = 700f;

        // 底色：自己造一张 1×1 的实色纹理。直接拿 Texture2D.whiteTexture 乘 GUI.color 在这版 Unity 上不显色，
        // 把颜色直接烘进纹理最稳，也不受 GUI.color 的乘算影响。
        private static Texture2D _plate;

        private static Texture2D Plate
        {
            get
            {
                if (_plate == null)
                {
                    _plate = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                    _plate.SetPixel(0, 0, MxTheme.Backdrop);
                    _plate.Apply();
                    _plate.hideFlags = HideFlags.HideAndDontSave;
                }
                return _plate;
            }
        }

        private void DrawPanel()
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }
            if (!_visible || MxUiGate.Hidden || MxHotkey.PanelSuppressed)
            {
                // 收起后左上角一点东西都不留；Loading 期间同样整块收掉
                return;
            }
            EnsureStyles();

            if (_builtVersion != MxHotkey.Version || _builtScreenW != Screen.width
                || _builtScreenH != Screen.height || _builtTheme != MxTheme.Signature)
            {
                BuildLayout();
            }
            if (_rows.Count == 0)
            {
                return;
            }

            GUI.depth = 0;
            float w = Mathf.Min(Screen.width - PanelInset * 2f, MaxPanelW);
            float colW = Mathf.Min((w - ColGap) * 0.5f, MaxColW);
            float headerH = MxTheme.HeaderHeight;
            const float footPad = 8f;
            // 脚注与标题的框跟着字号走，否则 19px 的字塞进 20px 的框会削掉下缘
            float footNoteH = MxTheme.FontSize + 6f;
            int colRows = _builtColRows;
            // 区块高度每帧现量：区块的内容（原版按键图的情境、键位）会随玩家状态变，
            // 而面板宽高不变时 BuildLayout 不会重跑，缓存的旧高度会把新内容压扁。
            float blockW = w - BlockPad * 2f;
            float blocksH = MeasureBlocks(blockW);
            float avail = Screen.height - PanelInset * 2f - headerH - blocksH - footPad - footNoteH;
            float rowH = colRows > 0
                ? Mathf.Min(MxTheme.RowHeight, Mathf.Max(12f, avail / colRows))
                : MxTheme.RowHeight;
            float bodyH = colRows * rowH;
            float h = headerH + blocksH + bodyH + footPad + footNoteH;

            if (!_loggedGeometry)
            {
                _loggedGeometry = true;
                MxLog.I("面板几何：屏幕 " + Screen.width + "x" + Screen.height + "，块 " + (int)w + "x" + (int)h
                    + "，区块 " + (int)blocksH + "，每列 " + colRows + " 行，行高 " + rowH.ToString("0.#"));
            }

            GUI.color = Color.white;
            // 面板贴右上角：左上角是敌人信息卡（uGUI Canvas 画在 IMGUI 之上，压不住，叠着就没法读），右上基本是空的
            float panelX = Screen.width - w - PanelInset;
            // 表格两列整体在面板内居中（列宽已封顶，宽面板下不会贴到两侧）
            float tableX = panelX + BlockPad;
            GUI.DrawTexture(new Rect(panelX, PanelInset, w, h), Plate, ScaleMode.StretchToFill, true);

            GUI.Label(new Rect(panelX + BlockPad + MxTheme.GroupX, PanelInset + 2f, w - BlockPad * 2f, MxTheme.FontSize + 10f), _builtTitle, _title);

            // 先画挂在面板上的自定义区块（原版按键图排 0，插件自己的往后）
            float by = PanelInset + headerH;
            List<IMxPanelBlock> blocks = MxHotkey.PanelBlocks;
            for (int i = 0; i < blocks.Count && i < _blockHs.Count; i++)
            {
                float bh = _blockHs[i];
                if (bh <= 0f)
                {
                    continue;
                }
                try
                {
                    blocks[i].Draw(new Rect(panelX + BlockPad, by, blockW, bh));
                }
                catch (Exception ex)
                {
                    if (!_blockErrorLogged)
                    {
                        _blockErrorLogged = true;
                        MxLog.E("面板区块绘制失败（已跳过）：" + ex.Message);
                    }
                }
                by += bh + BlockGap;
            }

            float tableTop = by;
            for (int i = 0; i < _rows.Count; i++)
            {
                PanelRow r = _rows[i];
                float x0 = tableX + r.Col * (colW + ColGap);
                float y = tableTop + _rowIndexInCol(i) * rowH;
                GUI.color = r.Ink;
                if (r.Kind == 0)
                {
                    GUI.Label(new Rect(x0 + MxTheme.GroupX, y, colW - MxTheme.GroupX * 2f, rowH), r.Text, _head);
                }
                else
                {
                    GUI.Label(new Rect(x0 + MxTheme.EntryX, y, _builtLabelW + 2f, rowH), r.Text, _row);
                    GUI.Label(new Rect(x0 + MxTheme.EntryX + _builtLabelW + 14f, y, _builtKeyW + 4f, rowH), r.Key, _row);
                }
            }
            GUI.color = Color.white;
            // 分层脚注：维护键要面板开着才响应，收起来按下去是没动静的，先在这里写明
            GUI.color = MxTheme.Purpose;
            GUI.Label(new Rect(panelX + BlockPad, PanelInset + h - footNoteH, w - BlockPad * 2f, footNoteH),
                "Ctrl 组合的维护键：需面板开着才响应；其余随时可按", _row);
            GUI.color = Color.white;
        }

        /// <summary>这一行在它所在列里的序号（同列按出现顺序排）。</summary>
        private static int _rowIndexInCol(int index)
        {
            int n = 0;
            int col = _rows[index].Col;
            for (int i = 0; i < index; i++)
            {
                if (_rows[i].Col == col)
                {
                    n++;
                }
            }
            return n;
        }

        /// <summary>逐块问高度：宽定高，区块内容变了高度也跟着变，所以每次画时现量。</summary>
        private float MeasureBlocks(float blockW)
        {
            _blockHs.Clear();
            float total = 0f;
            List<IMxPanelBlock> blocks = MxHotkey.PanelBlocks;
            for (int i = 0; i < blocks.Count; i++)
            {
                float bh = 0f;
                try
                {
                    bh = Mathf.Max(0f, blocks[i].MeasureWidth(blockW));
                }
                catch (Exception ex)
                {
                    if (!_blockErrorLogged)
                    {
                        _blockErrorLogged = true;
                        MxLog.E("面板区块测高失败（已跳过）：" + ex.Message);
                    }
                }
                _blockHs.Add(bh);
                if (bh > 0f)
                {
                    total += bh + BlockGap;
                }
            }
            return total;
        }

        /// <summary>
        /// 重建整份列表：只有「用户能按的键」进表，被动插件、服务表都不占地方——
        /// 这张表是查按键用的，不是插件目录。分成左右两列，按整组切，不把一组拆到两列。
        /// </summary>
        private void BuildLayout()
        {
            _rows.Clear();
            List<MxHotkeyEntry> list = MxHotkey.Entries();
            List<string> names = new List<string>();
            Dictionary<string, List<MxHotkeyEntry>> groups = new Dictionary<string, List<MxHotkeyEntry>>();
            for (int i = 0; i < list.Count; i++)
            {
                MxHotkeyEntry e = list[i];
                if (e.Passive || e.Key == KeyCode.None || e.Always)
                {
                    continue;
                }
                List<MxHotkeyEntry> g;
                if (!groups.TryGetValue(e.Plugin, out g))
                {
                    g = new List<MxHotkeyEntry>();
                    groups[e.Plugin] = g;
                    names.Add(e.Plugin);
                }
                g.Add(e);
            }

            // 组按功能位次排（信息显示 → 画面 → 日志 → 战斗 → 开发）；位次相同的保持登记顺序，
            // 所以这里是插入排序，不是 List.Sort —— 后者会把同组并列的插件次序打乱。
            for (int i = 1; i < names.Count; i++)
            {
                string cur = names[i];
                int curOrder = groups[cur][0].Order;
                int j = i - 1;
                while (j >= 0 && groups[names[j]][0].Order > curOrder)
                {
                    names[j + 1] = names[j];
                    j--;
                }
                names[j + 1] = cur;
            }

            float labelW = 0f;
            float keyW = 0f;
            for (int i = 0; i < names.Count; i++)
            {
                List<MxHotkeyEntry> g = groups[names[i]];
                for (int j = 0; j < g.Count; j++)
                {
                    float lw = MxText.Width(_row, RowText(g[j]));
                    if (lw > labelW)
                    {
                        labelW = lw;
                    }
                    float kw = MxText.Width(_row, MxHotkey.KeyText(g[j]));
                    if (kw > keyW)
                    {
                        keyW = kw;
                    }
                }
            }

            float w = Mathf.Min(Screen.width - PanelInset * 2f, MaxPanelW);
            float colW = Mathf.Min((w - ColGap) * 0.5f, MaxColW);
            if (labelW < MxTheme.MinLabel)
            {
                labelW = MxTheme.MinLabel;
            }
            float maxLabel = colW - MxTheme.EntryX - 14f - keyW - MxTheme.RightPad;
            if (labelW > maxLabel)
            {
                labelW = Mathf.Max(40f, maxLabel);
            }

            _builtW = w;
            _builtLabelW = labelW;
            _builtKeyW = keyW;

            // 先算总行数，好找一个离中点最近的「组边界」把两列分开
            int totalRows = 0;
            for (int i = 0; i < names.Count; i++)
            {
                totalRows += 1 + groups[names[i]].Count;
            }
            int half = totalRows / 2;
            int acc = 0;
            int split = 0;
            for (int i = 0; i < names.Count; i++)
            {
                acc += 1 + groups[names[i]].Count;
                if (acc >= half)
                {
                    split = i + 1;
                    break;
                }
            }

            int col = 0;
            int rowsInCol0 = 0;
            int rowsInCol1 = 0;
            for (int gi = 0; gi < names.Count; gi++)
            {
                if (gi == split)
                {
                    col = 1;
                }
                string nm = names[gi];
                List<MxHotkeyEntry> g = groups[nm];
                _rows.Add(new PanelRow
                {
                    Text = MxText.Fit(_head, nm, colW - 16f),
                    Ink = MxTheme.Group,
                    Kind = 0,
                    Col = col
                });
                if (col == 0) { rowsInCol0++; } else { rowsInCol1++; }
                for (int j = 0; j < g.Count; j++)
                {
                    MxHotkeyEntry e = g[j];
                    Color ink = e.States != null
                        ? (e.StateIndex == 0 ? MxTheme.InkOff : MxTheme.InkOn)
                        : (e.HasState ? (e.State ? MxTheme.InkOn : MxTheme.InkOff) : MxTheme.InkNeutral);
                    _rows.Add(new PanelRow
                    {
                        Text = MxText.Fit(_row, RowText(e), labelW + 2f),
                        Key = MxHotkey.KeyText(e),
                        Ink = ink,
                        Kind = 2,
                        Col = col
                    });
                    if (col == 0) { rowsInCol0++; } else { rowsInCol1++; }
                }
            }
            _builtColRows = Mathf.Max(1, Mathf.Max(rowsInCol0, rowsInCol1));

            _builtVersion = MxHotkey.Version;
            _builtScreenW = Screen.width;
            _builtScreenH = Screen.height;
            _builtTheme = MxTheme.Signature;
            _builtTitle = MxText.Fit(_title, "快捷键　" + MxHotkey.Describe("center.panel") + " 收起", w - 16f);
        }

        private static string RowText(MxHotkeyEntry e)
        {
            if (e.States != null && e.States.Length > 0)
            {
                int i = Mathf.Clamp(e.StateIndex, 0, e.States.Length - 1);
                return "[" + e.States[i] + "] " + e.Label;
            }
            return (e.HasState ? (e.State ? "[开] " : "[关] ") : "") + e.Label;
        }

        private void EnsureStyles()
        {
            if (_row != null)
            {
                return;
            }

            // 统一字号，四个样式只靠颜色和缩进区分。字体不指定，走 Unity 内置字体的系统回退：
            // 中文能出字，且不会像 CreateDynamicFontFromOSFont 那样随字号重建图集、启动时字体忽大忽小。
            _row = new GUIStyle(GUI.skin.label);
            _row.fontSize = MxTheme.FontSize;
            _row.fontStyle = FontStyle.Normal;
            _row.wordWrap = false;
            _row.richText = false;
            _row.normal.textColor = MxTheme.Text;

            _head = new GUIStyle(_row);
            _head.normal.textColor = MxTheme.Group;

            _title = new GUIStyle(_row);
            _title.normal.textColor = MxTheme.Title;
        }
    }
}
