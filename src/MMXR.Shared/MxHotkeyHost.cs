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

        // 滚轮：只有鼠标停在面板上、且内容确实超出可视高度时才生效
        private float _scroll;
        private float _maxScroll;
        private Rect _panelRect;

        private static readonly Color InkOn = new Color(0.55f, 0.94f, 0.62f);
        private static readonly Color InkOff = new Color(0.58f, 0.59f, 0.62f);
        private static readonly Color InkNeutral = new Color(0.9f, 0.91f, 0.94f);

        private void Start()
        {
            // 面板默认收起，这里同步它的开关色
            MxHotkey.SetState("center.panel", _visible);
            // 先把 MMXR 各插件的 BepInEx 日志灌进日志缓存（F6 回看里能直接看到全部，不用翻 .log）
            MxDiag.AttachLogListener();
            MxLog.I("调试历史 已接管 MMXR 日志（含 BepInEx 行，F6 可回看）");
            // 所有插件的 Awake 都已经跑完，这里统一核对依赖声明
            MxDeps.VerifyAll();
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
                    if (e.Id == "center.panel")
                    {
                        _visible = !_visible;
                        e.HasState = true;
                        e.State = _visible;
                        // 每次重新展开都从顶部看起，不保留上次的滚动位置
                        _scroll = 0f;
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
            HandleWheel();
        }

        /// <summary>
        /// 滚轮只做两件事：鼠标必须停在面板矩形内、并且内容确实超出可视高度。
        /// IMGUI 不能独占输入，游戏本身仍会收到同一个滚轮，所以作用域要尽量小。
        /// </summary>
        private void HandleWheel()
        {
            if (!_visible || _maxScroll <= 0f || MxUiGate.Hidden)
            {
                return;
            }
            try
            {
                Vector3 mp = Input.mousePosition;
                Vector2 gui = new Vector2(mp.x, Screen.height - mp.y);
                if (!_panelRect.Contains(gui))
                {
                    return;
                }
                float d = Input.GetAxis("Mouse ScrollWheel");
                if (Mathf.Abs(d) > 0.001f)
                {
                    _scroll = Mathf.Clamp(_scroll - d * 54f, 0f, _maxScroll);
                    MxLog.I("面板滚动 " + Mathf.RoundToInt(_scroll) + "/" + Mathf.RoundToInt(_maxScroll));
                }
            }
            catch (Exception)
            {
                // 输入轴被改过名就静默跳过，不影响面板本身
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

            if (_builtVersion != MxHotkey.Version || _builtScreenW != Screen.width || _builtScreenH != Screen.height)
            {
                BuildLayout();
            }

            const float rowH = 18f;
            const float padX = 8f;
            GUI.depth = 0;
            float w = _builtW;
            float contentH = _rows.Count * rowH;
            const float headerH = 28f;
            const float footPad = 8f;
            float availBody = Screen.height - PanelInset - 8f - headerH - footPad;
            float bodyH = Mathf.Min(contentH, availBody);
            _maxScroll = Mathf.Max(0f, contentH - bodyH);
            _scroll = Mathf.Clamp(_scroll, 0f, _maxScroll);
            float h = headerH + bodyH + footPad;
            Rect box = MxLayout.Place("MMXR 插件中心", "panel", MxRegion.TopLeft, new Vector2(w, h),
                MxAnchor.TopLeft, new Vector2(PanelInset, PanelInset));
            _panelRect = box;
            GUI.color = new Color(0f, 0f, 0f, 0.95f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = Color.white;

            string title = _maxScroll > 0f ? _builtTitle + "　滚轮 ↓" : _builtTitle;
            GUI.Label(new Rect(box.x + 8f, box.y + 4f, w - 16f, 20f), title, _title);

            // 内容放进 BeginGroup：超出可视高度的部分被裁掉，靠 _scroll 上下平移
            GUI.BeginGroup(new Rect(box.x, box.y + headerH, w, bodyH));
            float y = -_scroll;
            for (int i = 0; i < _rows.Count; i++)
            {
                PanelRow r = _rows[i];
                GUI.color = r.Ink;
                if (r.Kind == 0)
                {
                    GUI.Label(new Rect(padX, y, w - padX * 2f, rowH), r.Text, _head);
                }
                else if (r.Kind == 1)
                {
                    GUI.Label(new Rect(padX + 8f, y, w - padX * 2f - 8f, rowH), r.Text, _desc);
                }
                else
                {
                    GUI.Label(new Rect(padX + 14f, y, _builtLabelW + 2f, rowH), r.Text, _row);
                    GUI.Label(new Rect(padX + 14f + _builtLabelW + 14f, y, _builtKeyW + 4f, rowH), r.Key, _row);
                }
                y += rowH;
            }
            GUI.EndGroup();

            // 滚动条：右边一条细线，橙色滑块表示当前位置
            if (_maxScroll > 0f && bodyH > 20f)
            {
                float trackY = box.y + headerH + 4f;
                float trackH = bodyH - 8f;
                GUI.color = new Color(1f, 1f, 1f, 0.18f);
                GUI.DrawTexture(new Rect(box.x + w - 3f, trackY, 2f, trackH), Texture2D.whiteTexture);
                float thumbH = Mathf.Max(16f, trackH * bodyH / contentH);
                float thumbY = trackY + (trackH - thumbH) * (_scroll / _maxScroll);
                GUI.color = new Color(1f, 190f / 255f, 0f, 0.85f);
                GUI.DrawTexture(new Rect(box.x + w - 3f, thumbY, 2f, thumbH), Texture2D.whiteTexture);
            }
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
                    float lw = _row.CalcSize(new GUIContent(RowText(g[j]))).x;
                    if (lw > labelW)
                    {
                        labelW = lw;
                    }
                    float kw = _row.CalcSize(new GUIContent(MxHotkey.KeyText(g[j]))).x;
                    if (kw > keyW)
                    {
                        keyW = kw;
                    }
                }
            }

            // 单列：宽度按内容算（最长条目 + 键位列），装不下就靠滚轮上下看
            float rightPad = 16f;   // 给右侧滚动条留出位置
            const float minLabel = 300f;   // 单列不缺宽度，给足一行的余地，减少省略号
            if (labelW < minLabel)
            {
                labelW = minLabel;
            }
            float maxLabel = Screen.width - PanelInset * 2f - 22f - 14f - keyW - rightPad;
            if (labelW > maxLabel)
            {
                labelW = Mathf.Max(40f, maxLabel);
            }
            float w = Mathf.Min(Screen.width - PanelInset * 2f, 22f + labelW + 14f + keyW + rightPad);

            _builtW = w;
            _builtLabelW = labelW;
            _builtKeyW = keyW;
            _builtTitle = Fit("快捷键　" + MxHotkey.Describe("center.panel") + " 收起", _title, w - 16f);

            for (int gi = 0; gi < names.Count; gi++)
            {
                string nm = names[gi];
                _rows.Add(new PanelRow
                {
                    Text = Fit(nm, _head, w - 16f),
                    Ink = new Color(1f, 190f / 255f, 0f, 1f),
                    Kind = 0
                });
                string purpose = Fit(MxDeps.PurposeOf(nm), _desc, w - 24f);
                if (!string.IsNullOrEmpty(purpose))
                {
                    _rows.Add(new PanelRow
                    {
                        Text = purpose,
                        Ink = new Color(0.62f, 0.66f, 0.72f, 1f),
                        Kind = 1
                    });
                }
                List<MxHotkeyEntry> g = groups[nm];
                for (int j = 0; j < g.Count; j++)
                {
                    MxHotkeyEntry e = g[j];
                    Color ink = e.Passive
                        ? InkNeutral
                        : (e.States != null
                            ? (e.StateIndex == 0 ? InkOff : InkOn)
                            : (e.HasState ? (e.State ? InkOn : InkOff) : InkNeutral));
                    _rows.Add(new PanelRow
                    {
                        Text = Fit(RowText(e), _row, labelW + 2f),
                        Key = MxHotkey.KeyText(e),
                        Ink = ink,
                        Kind = 2
                    });
                }
            }

            _builtVersion = MxHotkey.Version;
            _builtScreenW = Screen.width;
            _builtScreenH = Screen.height;
        }
        private static string Fit(string text, GUIStyle style, float maxW)
        {
            if (string.IsNullOrEmpty(text) || style == null)
            {
                return text;
            }
            if (style.CalcSize(new GUIContent(text)).x <= maxW)
            {
                return text;
            }
            int n = text.Length;
            while (n > 1 && style.CalcSize(new GUIContent(text.Substring(0, n) + "…")).x > maxW)
            {
                n--;
            }
            return text.Substring(0, n) + "…";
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
            _row.fontSize = 12;
            _row.fontStyle = FontStyle.Normal;
            _row.wordWrap = false;
            _row.richText = false;
            _row.normal.textColor = new Color(0.9f, 0.91f, 0.94f);

            // 组名：橙色，顶格
            _head = new GUIStyle(_row);
            _head.normal.textColor = new Color(1f, 190f / 255f, 0f);

            // 标题行：白色，行高稍高
            _title = new GUIStyle(_row);
            _title.normal.textColor = Color.white;

            // 用途说明：灰蓝，缩进一级
            _desc = new GUIStyle(_row);
            _desc.normal.textColor = new Color(0.62f, 0.66f, 0.72f);
        }
    }
}
