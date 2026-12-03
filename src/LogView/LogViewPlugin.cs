using System.Collections.Generic;
using BepInEx;
using MMXR.Shared;
using UnityEngine;

namespace MMXR.LogView
{
    /// <summary>
    /// 日志回看面板：一个 IMGUI 覆盖层，画在屏幕左下角，只有按 F6 才出现。
    ///
    /// 原来还有一个 F7「实时面板」（按每条日志声明的秒数淡出），和这块内容重复，
    /// 已整体删掉：屏幕上平时不留任何日志，想看就按 F6 把缓存倒出来，再按一次收起。
    /// 数据仍然由 MMXR.Shared 的 MxDiag 收集，这里只画。
    /// </summary>
    [BepInPlugin(MxId.LogView, "MMXR 日志回看", "1.20.27")]
    public class LogViewPlugin : BaseUnityPlugin
    {
        private const float Left = 14f;
        /// <summary>底边最小留白，低于底部系统按键提示时以按键提示高度为准。</summary>
        private const float Bottom = 14f;
        /// <summary>底部系统按键提示占屏幕高度的比例，面板底边抬到它上面，免得挡住 Main Menu / System Menu。</summary>
        private const float BottomHintRatio = 0.075f;
        private const float PadX = 5f;
        private const float BaseSize = 13f;
        /// <summary>单条日志的硬字数上限由日志层统一规定（MxDiag.TextLimit），显示端只再按屏幕宽度截。</summary>
        private const int MaxLogChars = MxDiag.TextLimit;

        private GUIStyle _text;
        private GUIStyle _log;
        private Font _font;
        private bool _fontTried;
        private bool _styled;
        private bool _reported;
        private int _lastHeight = -1;
        /// <summary>回看模式：把缓存里还没被覆盖的旧日志都画出来。</summary>
        private bool _history;

        private void Awake()
        {
            // 键位存进本插件自己的 BepInEx\config：改了 cfg 就是改了键
            MxHotkey.UseConfig("MMXR 日志回看", Config);
            MxDeps.RequireShared("MMXR 日志回看", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.LogView, "MMXR 日志回看", Info.Metadata.Version.ToString(), "只收 MMXR 自己的日志（缓存 32 条硬上限），F6 回看，F7 导出文本");
            MxHotkey.Register("MMXR 日志回看", "logview.history", "调试历史", KeyCode.F6, false, "回看最近日志（不受显示秒数限制）");
            // 排错键：F1 收起时也要能直接按开日志，否则出问题时没入口
            MxHotkey.SetAlways("logview.history", true);
            MxHotkey.SetState("logview.history", _history);
            MxHotkey.Register("MMXR 日志回看", "logview.export", "导出日志", KeyCode.F7, false, "把当前缓存的 MMXR 日志写成文本");
        }

        private void Update()
        {
            if (MxHotkey.Pressed("logview.export"))
            {
                ExportLogs();
            }
            if (!MxHotkey.Pressed("logview.history"))
            {
                return;
            }

            _history = !_history;
            MxHotkey.SetState("logview.history", _history);
            // 日志面板是整屏长的列表，跟 F1 一览叠在一起两边都读不了：开回看时让 F1 让位，关掉还回去
            MxHotkey.SuppressPanel("logview", _history);
            MxHotkey.Register("MMXR 日志回看", "logview.export", "导出日志", KeyCode.F7, false, "把当前缓存的 MMXR 日志写成文本");
            Logger.LogInfo("调试历史" + (_history ? "打开（回看模式）" : "关闭"));
        }

        /// <summary>把当前缓存倒成文本：只含 MMXR 自己的日志，不带 BepInEx / Unity 的全局输出。</summary>
        private void ExportLogs()
        {
            try
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                sb.AppendLine("# MMXR 日志导出 " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                List<MxLogLine> all = MxDiag.SnapshotLogs(Time.unscaledTime);
                sb.AppendLine("# 共 " + all.Count + " 条（缓存上限 " + MxDiag.LogCapacity + "）");
                for (int i = 0; i < all.Count; i++)
                {
                    sb.AppendLine("#" + all[i].Seq + "  " + all[i].Text);
                }
                string path = System.IO.Path.Combine(Paths.ConfigPath, "MMXR-logs.txt");
                System.IO.File.WriteAllText(path, sb.ToString());
                Logger.LogInfo("日志已导出：" + path);
            }
            catch (System.Exception e)
            {
                Logger.LogWarning("日志导出失败：" + e.Message);
            }
        }

        private void OnGUI()
        {
            if (!_history || Event.current == null || Event.current.type != EventType.Repaint)
            {
                if (!_history)
                {
                    MxLayout.SetVisible("MMXR 日志回看", "panel", false);
                }
                return;
            }
            if (MxUiGate.Hidden)
            {
                MxLayout.SetVisible("MMXR 日志回看", "panel", false);
                return;
            }

            EnsureStyle();
            float line = _text.fontSize + 5f;
            float now = Time.unscaledTime;

            List<string> rows = new List<string>();
            List<bool> isLog = new List<bool>();

            // 回看：缓存里还有的日志全部画出来，不截条数；单条按 200 字上限 + 可用宽度截断（末尾省略号）。
            // 行首用日志层的自增序号（#1、#2…），不用"多少秒前"——秒数每帧都在涨，看着一直在刷新。
            float outerMax = Screen.width - 2f * Left;
            float labelMax = outerMax - 2f * PadX;
            List<MxLogLine> all = MxDiag.SnapshotLogs(now);
            rows.Add("调试历史 · 缓存 " + all.Count + " 条"
                + (all.Count > 0 ? "，最近序号 #" + all[all.Count - 1].Seq : string.Empty)
                + "（F6 关闭 / 新日志仍照常记）");
            isLog.Add(false);
            for (int i = 0; i < all.Count; i++)
            {
                string prefix = "#" + all[i].Seq + "  ";
                float room = labelMax - _text.CalcSize(new GUIContent(prefix)).x;
                rows.Add(prefix + Clip(all[i].Text, room, MaxLogChars));
                isLog.Add(true);
            }

            // 宽度按最长一行的实测长度算，最长不超过可用宽度
            float widest = 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                float w = _text.CalcSize(new GUIContent(rows[i])).x;
                if (w > widest)
                {
                    widest = w;
                }
            }
            float width = Mathf.Min(outerMax, widest + 2f * PadX + 6f);

            Color old = GUI.color;
            // 抬起：让出原版底部那条系统按键提示（随分辨率缩放），再从占位框底边往上叠加
            float lift = Mathf.Max(Bottom, Screen.height * BottomHintRatio);
            Rect slot = MxLayout.Place("MMXR 日志回看", "panel", MxRegion.BottomLeft,
                new Vector2(width, rows.Count * line), MxAnchor.BottomLeft, new Vector2(Left, lift));
            // 从上往下排：标题在最上，序号递增往下，最新一条贴面板底边（新日志从下方进来）。
            for (int i = 0; i < rows.Count; i++)
            {
                float y = slot.y + i * line;
                Rect rect = new Rect(slot.x, y, width, line);

                GUI.color = new Color(0f, 0f, 0f, 0.66f);
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = old;

                GUI.Label(new Rect(slot.x + PadX, y, width - 2f * PadX, line),
                    rows[i], isLog[i] ? _log : _text);
            }
        }

        private void EnsureStyle()
        {
            if (_styled && _lastHeight == Screen.height)
            {
                return;
            }
            _lastHeight = Screen.height;

            int size = Mathf.RoundToInt(BaseSize * Mathf.Clamp(Screen.height / 1080f, 1f, 2f));

            // 动态字体只建一次（基准 16 号），之后只改 fontSize 缩放。
            // 每次切分辨率都重建 Font 会留下一堆不再引用的动态字体 atlas，
            // 全屏/窗口反复拉伸几十次就是几十 MB —— 这是唯一会随操作变大的东西。
            if (!_fontTried)
            {
                _fontTried = true;
                try
                {
                    _font = Font.CreateDynamicFontFromOSFont(
                        new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial" }, 16);
                }
                catch (System.Exception)
                {
                }
                if (_font == null && GUI.skin != null && GUI.skin.label != null)
                {
                    _font = GUI.skin.label.font;
                }
            }

            _text = MakeStyle(_font, size, new Color(0.94f, 0.97f, 1f, 1f));
            _log = MakeStyle(_font, size, new Color(1f, 0.86f, 0.55f, 1f));

            if (!_reported)
            {
                _reported = true;
                Logger.LogInfo(string.Format(
                    "面板样式：字号 {0}，字体 {1}，屏幕 {2}x{3}",
                    size,
                    _text.font != null ? _text.font.name : "null",
                    Screen.width, Screen.height));
            }

            _styled = true;
        }

        /// <summary>
        /// 超长日志按像素宽度截：在 room 宽度内取尽量多的字，末尾换成一个省略号；
        /// 同时受 maxChars 硬上限约束（极窄字符时也不会无限长）。
        /// </summary>
        private string Clip(string text, float room, int maxChars)
        {
            if (text == null)
            {
                return string.Empty;
            }
            if (text.Length > maxChars)
            {
                text = text.Substring(0, maxChars);
            }
            if (room <= 0f || _text == null)
            {
                return text;
            }
            if (_text.CalcSize(new GUIContent(text)).x <= room)
            {
                return text;
            }

            int low = 1;
            int high = text.Length;
            while (low < high)
            {
                int mid = (low + high + 1) / 2;
                string probe = text.Substring(0, mid) + "…";
                if (_text.CalcSize(new GUIContent(probe)).x <= room)
                {
                    low = mid;
                }
                else
                {
                    high = mid - 1;
                }
            }
            return text.Substring(0, low) + "…";
        }

        /// <summary>
        /// 显式构造样式，不从 GUI.skin.label 拷贝 —— 皮肤里的 wordWrap / fixedHeight
        /// 之类会带进来，超长行被折行后几条挤在同一行高度里，看着就是一团糊的乱码。
        /// </summary>
        private static GUIStyle MakeStyle(Font font, int size, Color color)
        {
            GUIStyle s = new GUIStyle();
            s.font = font;
            s.fontSize = size;
            s.alignment = TextAnchor.MiddleLeft;
            s.clipping = TextClipping.Clip;
            s.wordWrap = false;
            s.richText = false;
            s.stretchWidth = false;
            s.stretchHeight = false;
            s.normal.textColor = color;
            s.hover.textColor = color;
            s.active.textColor = color;
            s.focused.textColor = color;
            return s;
        }
    }
}
