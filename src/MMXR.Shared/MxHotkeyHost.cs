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

        private bool _visible = true;
        private GUIStyle _row;
        private GUIStyle _head;
        private GUIStyle _title;
        private GUIStyle _desc;

        private static readonly Color InkOn = new Color(0.55f, 0.94f, 0.62f);
        private static readonly Color InkOff = new Color(0.58f, 0.59f, 0.62f);
        private static readonly Color InkNeutral = new Color(0.9f, 0.91f, 0.94f);

        private void Start()
        {
            // 自己这一条也要有开关色：面板默认展开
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

            // 一列固定占屏宽 1/4；装不下就往右再加一列，最多自身 + 向右扩展 3 次
            float colW = Mathf.Floor((Screen.width - PanelInset) / 4f);
            float padX = 8f;
            int capRows = Mathf.FloorToInt((Screen.height - PanelInset - 8f - 32f - rowH) / rowH);
            if (capRows < 4)
            {
                capRows = 4;
            }
            float maxLabel = colW - padX - 22f - 14f - keyW - padX;
            if (labelW > maxLabel)
            {
                labelW = Mathf.Max(40f, maxLabel);
            }

            List<List<string>> cols = new List<List<string>>();
            List<int> colRows = new List<int>();
            List<string> cur = new List<string>();
            int used = 0;
            int hidden = 0;
            for (int i = 0; i < names.Count; i++)
            {
                string nm = names[i];
                string purpose = MxDeps.PurposeOf(nm);
                int rowsN = 1 + (string.IsNullOrEmpty(purpose) ? 0 : 1) + groups[nm].Count;
                if (used > 0 && used + rowsN > capRows)
                {
                    cols.Add(cur);
                    colRows.Add(used);
                    cur = new List<string>();
                    used = 0;
                    if (cols.Count >= 4)
                    {
                        // 已经有 4 列，后面的组只留页脚计数，不再往右扩
                        hidden += names.Count - i;
                        break;
                    }
                }
                cur.Add(nm);
                used += rowsN;
            }
            if (cur.Count > 0)
            {
                cols.Add(cur);
                colRows.Add(used);
            }

            int maxColRows = 0;
            for (int i = 0; i < colRows.Count; i++)
            {
                if (colRows[i] > maxColRows)
                {
                    maxColRows = colRows[i];
                }
            }
            float w = cols.Count * colW;
            float h = Mathf.Min(Screen.height - PanelInset - 8f, 32f + maxColRows * rowH + 8f);
            Rect box = MxLayout.Place("MMXR 插件中心", "panel", MxRegion.TopLeft, new Vector2(w, h),
                MxAnchor.TopLeft, new Vector2(PanelInset, PanelInset));
            GUI.color = new Color(0f, 0f, 0f, 0.95f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUI.Label(new Rect(box.x + 8f, box.y + 4f, w - 16f, 20f),
                Fit("快捷键　" + MxHotkey.Describe("center.panel") + " 收起", _title, w - 16f), _title);

            for (int c = 0; c < cols.Count; c++)
            {
                float x = box.x + c * colW;
                float y = box.y + 28f;
                List<string> col = cols[c];
                for (int gi = 0; gi < col.Count; gi++)
                {
                    string nm = col[gi];
                    GUI.color = new Color(1f, 190f / 255f, 0f, 1f);
                    GUI.Label(new Rect(x + 8f, y, colW - 16f, rowH), nm, _head);
                    y += rowH;
                    // 插件自己声明的用途，灰字打一行，让玩家知道这组是干什么的
                    // 列宽固定为屏宽 1/4，长用途必须自己截断，否则会顶到下一列的地盘
                    string purpose = Fit(MxDeps.PurposeOf(nm), _desc, colW - 24f);
                    if (!string.IsNullOrEmpty(purpose))
                    {
                        GUI.color = new Color(0.62f, 0.66f, 0.72f, 1f);
                        GUI.Label(new Rect(x + 16f, y, colW - 24f, rowH), purpose, _desc);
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
                        GUI.Label(new Rect(x + 22f, y, labelW + 2f, rowH), Fit(RowText(e), _row, labelW + 2f), _row);
                        GUI.Label(new Rect(x + 22f + labelW + 14f, y, keyW + 4f, rowH), MxHotkey.KeyText(e), _row);
                        y += rowH;
                    }
                }
            }
            if (hidden > 0)
            {
                float x = box.x + (cols.Count - 1) * colW;
                GUI.color = new Color(0.62f, 0.66f, 0.72f, 1f);
                GUI.Label(new Rect(x + 8f, box.y + h - rowH - 2f, colW - 16f, rowH),
                    "…另有 " + hidden + " 组（已满 4 列）", _desc);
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
