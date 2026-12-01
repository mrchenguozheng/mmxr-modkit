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
            List<MxHotkeyEntry> list = MxHotkey.Entries();
            GUI.depth = 0;
            float rowH = 18f;

            // 先按插件分组：一组 = 组名 + 灰字用途 + 若干条目，整组不跨列拆开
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

            // 单列：宽度按内容算（最长条目 + 键位列），不再按屏宽分列；装不下就靠滚轮上下看
            float padX = 8f;
            float rightPad = 16f;   // 给右侧滚动条留出位置
            float minLabel = 300f;   // 单列不缺宽度，给足一行的余地，减少省略号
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

            int rows = 0;
            for (int i = 0; i < names.Count; i++)
            {
                string nm = names[i];
                rows += 1 + (string.IsNullOrEmpty(MxDeps.PurposeOf(nm)) ? 0 : 1) + groups[nm].Count;
            }

            const float headerH = 28f;
            const float footPad = 8f;
            float contentH = rows * rowH;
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

            string title = "快捷键　" + MxHotkey.Describe("center.panel") + " 收起";
            if (_maxScroll > 0f)
            {
                title += "　滚轮 ↓";
            }
            GUI.Label(new Rect(box.x + 8f, box.y + 4f, w - 16f, 20f), Fit(title, _title, w - 16f), _title);

            // 内容放进 BeginGroup：超出可视高度的部分被裁掉，靠 _scroll 上下平移
            GUI.BeginGroup(new Rect(box.x, box.y + headerH, w, bodyH));
            float y = -_scroll;
            for (int gi = 0; gi < names.Count; gi++)
            {
                string nm = names[gi];
                GUI.color = new Color(1f, 190f / 255f, 0f, 1f);
                GUI.Label(new Rect(padX, y, w - padX * 2f, rowH), Fit(nm, _head, w - padX * 2f), _head);
                y += rowH;
                // 插件自己声明的用途，灰字打一行，让玩家知道这组是干什么的
                string purpose = Fit(MxDeps.PurposeOf(nm), _desc, w - padX * 2f - 8f);
                if (!string.IsNullOrEmpty(purpose))
                {
                    GUI.color = new Color(0.62f, 0.66f, 0.72f, 1f);
                    GUI.Label(new Rect(padX + 8f, y, w - padX * 2f - 8f, rowH), purpose, _desc);
                    y += rowH;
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
                    GUI.color = ink;
                    GUI.Label(new Rect(padX + 14f, y, labelW + 2f, rowH), Fit(RowText(e), _row, labelW + 2f), _row);
                    GUI.Label(new Rect(padX + 14f + labelW + 14f, y, keyW + 4f, rowH), MxHotkey.KeyText(e), _row);
                    y += rowH;
                }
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
        /// 像素级裁字：列宽是按屏宽算死的，DEMO 里能自动换行，游戏里 GUI.Label 只会硬切，
        /// 所以这里自己按实测宽度从尾部逐字砍，砍到塞得下再补一个省略号。
        /// </summary>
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
