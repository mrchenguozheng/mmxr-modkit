using System;
using System.Collections.Generic;
using UnityEngine;

namespace MMXR.Shared
{
    /// <summary>宿主：每帧轮询所有登记键，另外负责画快捷键一览。</summary>
    internal sealed class MxHotkeyHost : MonoBehaviour
    {
        /// <summary>F1 一览离屏幕边缘的距离，由面板自己给（排版中心不再额外加边距）。</summary>
        private const float PanelInset = 8f;

        /// <summary>面板默认收起：它只是查询用的，不该一进游戏就压在左上角。</summary>
        private bool _visible = false;
        private GUIStyle _row;
        private GUIStyle _head;
        private GUIStyle _title;
        private GUIStyle _desc;

        // 分页：内容一次排好，按可视高度切成几页，F1 每按一次换下一页
        // 同一帧内同一键重复上报只认一次：PostMessage/队列里 down 可能被算两遍，一次按键翻两页
        private static int _lastFireFrame = -1;

        private int _page = 0;
        private int _pageCount = 1;
        private readonly List<int> _pageStarts = new List<int>();

        private void Start()
        {
            // 面板默认收起，这里同步它的开关色
            MxHotkey.SetState("center.panel", _visible);
            // 先把 MMXR 各插件的 BepInEx 日志灌进日志缓存（F6 回看里能直接看到全部，不用翻 .log）
            MxDiag.AttachLogListener();
            MxLog.I("调试历史 已接管 MMXR 日志（含 BepInEx 行，F6 可回看）");
            // 所有插件的 Awake 都已经跑完，这里统一核对依赖声明
            MxDeps.VerifyAll();
            // 所有消费者声明都到位了，这里统一算服务引用计数：谁在提供、谁在消费、启用还是跳过
            MxService.ResolveAll();
        }

        private void Update()
        {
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
                    if (Time.frameCount == _lastFireFrame)
                    {
                        continue;
                    }
                    _lastFireFrame = Time.frameCount;
                    if (e.Id == "center.panel")
                    {
                        e.HasState = true;
                        if (!_visible)
                        {
                            // 默认收起，第一次按 F1 展开到第一页
                            _visible = true;
                            _page = 0;

                        }
                        else if (_page + 1 < _pageCount)
                        {
                            _page++;
                            MxLog.I("面板翻页 " + (_page + 1) + "/" + _pageCount);
                        }
                        else
                        {
                            // 最后一页再按一次就收起
                            _visible = false;
                            _page = 0;

                        }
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
            public int Kind;      // 0 组名、1 用途、2 条目
        }

        // 布局缓存：条目内容、状态、分辨率都没变时，逐帧只画不量（原先每帧 100+ 次 CalcSize 与几十个临时对象）
        private static readonly List<PanelRow> _rows = new List<PanelRow>();
        private static int _builtVersion = int.MinValue;
        private static float _builtScreenW = -1f;
        private static float _builtScreenH = -1f;
        private static int _builtTheme;
        private static int _builtService = int.MinValue;
        private static float _builtW;
        private static float _builtLabelW;
        private static float _builtKeyW;
        private static string _builtTitle;

        private void DrawPanel()
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }
            if (!_visible || MxUiGate.Hidden)
            {
                // 收起后左上角一点东西都不留；Loading 期间同样整块收掉
                MxLayout.SetVisible("MMXR 插件中心", "panel", false);
                return;
            }
            EnsureStyles();

            if (_builtVersion != MxHotkey.Version || _builtScreenW != Screen.width || _builtScreenH != Screen.height || _builtTheme != MxTheme.Signature || _builtService != MxService.Signature)
            {
                BuildLayout();
            }

            float rowH = MxTheme.RowHeight;
            float padX = MxTheme.GroupX;
            GUI.depth = 0;
            float w = _builtW;
            float headerH = MxTheme.HeaderHeight;
            const float footPad = 8f;

            // 每一页的行数在 BuildLayout 里按可视高度均分，这里只画当前页那一段
            int from = _pageStarts[_page];
            int to = _page + 1 < _pageCount ? _pageStarts[_page + 1] : _rows.Count;
            int shown = Mathf.Max(0, to - from);
            float bodyH = shown * rowH;
            float h = headerH + bodyH + footPad;
            Rect box = MxLayout.Place("MMXR 插件中心", "panel", MxRegion.TopLeft, new Vector2(w, h),
                MxAnchor.TopLeft, new Vector2(PanelInset, PanelInset));
            GUI.color = MxTheme.Backdrop;
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = Color.white;

            string title = _pageCount > 1 ? _builtTitle + "　" + (_page + 1) + "/" + _pageCount : _builtTitle;
            GUI.Label(new Rect(box.x + 8f, box.y + 4f, w - 16f, 20f), title, _title);

            GUI.BeginGroup(new Rect(box.x, box.y + headerH, w, bodyH));
            float y = 0f;
            for (int i = from; i < to; i++)
            {
                PanelRow r = _rows[i];
                GUI.color = r.Ink;
                if (r.Kind == 0)
                {
                    GUI.Label(new Rect(padX, y, w - padX * 2f, rowH), r.Text, _head);
                }
                else if (r.Kind == 1)
                {
                    GUI.Label(new Rect(MxTheme.PurposeX, y, w - MxTheme.PurposeX - padX, rowH), r.Text, _desc);
                }
                else
                {
                    GUI.Label(new Rect(MxTheme.EntryX, y, _builtLabelW + 2f, rowH), r.Text, _row);
                    GUI.Label(new Rect(MxTheme.EntryX + _builtLabelW + 14f, y, _builtKeyW + 4f, rowH), r.Key, _row);
                }
                y += rowH;
            }
            GUI.EndGroup();
            GUI.color = Color.white;
        }

        /// <summary>
        /// 重建整份布局：分组、列宽、每行最终文本与颜色都在这里定下，之后逐帧只画。
        /// 只在登记内容/状态变化或分辨率变化时调用，因此这里多点分配不要紧。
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
                if (e.Key == KeyCode.None && !e.Passive)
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

            if (MxService.Count > 0)
            {
                List<MxService.Svc> svcs0 = MxService.List();
                for (int i = 0; i < svcs0.Count; i++)
                {
                    float lw = MxText.Width(_row, ServiceText(svcs0[i]));
                    if (lw > labelW)
                    {
                        labelW = lw;
                    }
                }
                float kw = MxText.Width(_row, "启用");
                if (kw > keyW)
                {
                    keyW = kw;
                }
            }

            // 单列：宽度按内容算（最长条目 + 键位列），装不下就靠滚轮上下看
            float rightPad = MxTheme.RightPad;   // 给右侧滚动条留出位置
            float minLabel = MxTheme.MinLabel;   // 单列不缺宽度，给足一行的余地，减少省略号
            if (labelW < minLabel)
            {
                labelW = minLabel;
            }
            float maxLabel = Screen.width - PanelInset * 2f - MxTheme.EntryX - 14f - keyW - rightPad;
            if (labelW > maxLabel)
            {
                labelW = Mathf.Max(40f, maxLabel);
            }
            float w = Mathf.Min(Screen.width - PanelInset * 2f, MxTheme.EntryX + labelW + 14f + keyW + rightPad);

            _builtW = w;
            _builtLabelW = labelW;
            _builtKeyW = keyW;

            for (int gi = 0; gi < names.Count; gi++)
            {
                string nm = names[gi];
                _rows.Add(new PanelRow
                {
                    Text = MxText.Fit(_head, nm, w - 16f),
                    Ink = MxTheme.Group,
                    Kind = 0
                });
                string purpose = MxText.Fit(_desc, MxDeps.PurposeOf(nm), w - 24f);
                if (!string.IsNullOrEmpty(purpose))
                {
                    _rows.Add(new PanelRow
                    {
                        Text = purpose,
                        Ink = MxTheme.Purpose,
                        Kind = 1
                    });
                }
                List<MxHotkeyEntry> g = groups[nm];
                for (int j = 0; j < g.Count; j++)
                {
                    MxHotkeyEntry e = g[j];
                    Color ink = e.Passive
                        ? MxTheme.InkNeutral
                        : (e.States != null
                            ? (e.StateIndex == 0 ? MxTheme.InkOff : MxTheme.InkOn)
                            : (e.HasState ? (e.State ? MxTheme.InkOn : MxTheme.InkOff) : MxTheme.InkNeutral));
                    _rows.Add(new PanelRow
                    {
                        Text = MxText.Fit(_row, RowText(e), labelW + 2f),
                        Key = MxHotkey.KeyText(e),
                        Ink = ink,
                        Kind = 2
                    });
                }
            }

            // 服务区块：共享库登记的服务单列一屏，谁提供、谁在要、现在启用还是跳过
            if (MxService.Count > 0)
            {
                _rows.Add(new PanelRow
                {
                    Text = MxText.Fit(_head, "MMXR 服务", w - 16f),
                    Ink = MxTheme.Group,
                    Kind = 0
                });
                _rows.Add(new PanelRow
                {
                    Text = MxText.Fit(_desc, "能被多个插件共用的数据；没有消费者时整块不启动", w - 24f),
                    Ink = MxTheme.Purpose,
                    Kind = 1
                });
                List<MxService.Svc> svcs = MxService.List();
                for (int i = 0; i < svcs.Count; i++)
                {
                    MxService.Svc s = svcs[i];
                    bool on = MxService.Active(s.Id);
                    _rows.Add(new PanelRow
                    {
                        Text = MxText.Fit(_row, ServiceText(s), labelW + 2f),
                        Key = on ? "启用" : "跳过",
                        Ink = on ? MxTheme.InkOn : MxTheme.InkOff,
                        Kind = 2
                    });
                }
            }

            _builtVersion = MxHotkey.Version;
            _builtScreenW = Screen.width;
            // 按可视高度切页：优先在组名那一行断开，尽量不让同一个插件的条目跨两页
            float availBody = Screen.height - PanelInset - 8f - MxTheme.HeaderHeight - 8f;
            int maxRows = Mathf.Max(1, (int)(availBody / MxTheme.RowHeight));
            int pages = Mathf.Max(1, Mathf.CeilToInt(_rows.Count / (float)maxRows));
            _pageStarts.Clear();
            _pageStarts.Add(0);
            int prev = 0;
            for (int pIndex = 1; pIndex < pages; pIndex++)
            {
                // 按等分位置找最近的组名，让各页行数接近，又不把同一个插件劈开
                int target = Mathf.RoundToInt(_rows.Count * pIndex / (float)pages);
                int cand = -1;
                for (int d = 0; d < _rows.Count; d++)
                {
                    int a = target - d;
                    if (a > prev + 1 && a < _rows.Count && _rows[a].Kind == 0)
                    {
                        cand = a;
                        break;
                    }
                    int b = target + d;
                    if (b > prev + 1 && b < _rows.Count && _rows[b].Kind == 0)
                    {
                        cand = b;
                        break;
                    }
                }
                if (cand < 0)
                {
                    cand = target;
                }
                if (cand <= prev + 1 || cand >= _rows.Count)
                {
                    continue;
                }
                _pageStarts.Add(cand);
                prev = cand;
            }
            _pageCount = _pageStarts.Count;
            if (_page >= _pageCount)
            {
                _page = 0;
            }
            _builtTitle = MxText.Fit(_title, "快捷键　" + MxHotkey.Describe("center.panel") + (_pageCount > 1 ? " 翻页" : " 收起"), w - 16f);
            _builtScreenH = Screen.height;
            _builtTheme = MxTheme.Signature;
            _builtService = MxService.Signature;
        }
        private static string ServiceText(MxService.Svc s)
        {
            return s.Name + " ← " + MxService.ConsumersText(s);
        }

        private static string RowText(MxHotkeyEntry e)
        {
            if (e.Passive)
            {
                return "[被动] " + e.Label;
            }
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

            // 统一用 Unity 内置字体、统一 12px，四个样式只靠颜色和缩进区分。
            // 不用 Font.CreateDynamicFontFromOSFont：动态字体按 font.fontSize 栅格化，字号一变就要重建图集，
            // 启动那几秒会在两个尺寸之间跳（实测组名 66px → 62px）；内置字体不存在这个问题。
            _row = new GUIStyle(GUI.skin.label);
            _row.fontSize = MxTheme.FontSize;
            _row.fontStyle = FontStyle.Normal;
            _row.wordWrap = false;
            _row.richText = false;
            _row.normal.textColor = MxTheme.Text;

            // 组名：橙色，顶格
            _head = new GUIStyle(_row);
            _head.normal.textColor = MxTheme.Group;

            // 标题行：白色，行高稍高
            _title = new GUIStyle(_row);
            _title.normal.textColor = MxTheme.Title;

            // 用途说明：灰蓝，缩进一级
            _desc = new GUIStyle(_row);
            _desc.normal.textColor = MxTheme.Purpose;
        }
    }
}
