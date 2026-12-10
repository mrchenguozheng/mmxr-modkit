using System;
using Mm24f.Core;
using UnityEngine;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 屏幕正下方居中的昼夜进度条。
    ///
    /// 时间口径：<see cref="GameManager.CurrentTimeOfDay"/>（0~1 覆盖一天），
    /// 一天 = systemConst 的 SECONDS_IN_DAY = 900 现实秒 = 15 分钟。
    /// 太阳几何日出 06:00、日落 18:00（DayNightController 的 t*360-90），
    /// 光照强度渐变是 05:31~06:00 与 17:31~18:00，条上也按这两段画过渡色。
    ///
    /// 位置与宽度完全独立于小地图：条宽 350、底部留 40、字号 26，均按 1080 屏高缩放。
    /// 游标连续走，数字按 10 分钟取整（1 游戏分钟 = 0.625 现实秒，10 分钟 = 6.25 秒一次）。
    ///
    /// 显隐跟原版 HUD 同一套判据：控制锁 / 游戏时间停 / 读图 / 拍照模式。
    /// </summary>
    internal static class DayNightClock
    {
        /// <summary>条宽（1080 设计像素）。</summary>
        private const float BarWidth = 350f;
        /// <summary>条高（1080 设计像素）。</summary>
        private const float BarHeight = 12f;
        /// <summary>条底到屏幕底的距离（1080 设计像素）。</summary>
        private const float BottomMargin = 40f;
        /// <summary>渐变色段数：同色段在绘制时合并。</summary>
        private const int Segments = 64;

        private static Texture2D _white;
        private static GUIStyle _time;
        private static float _builtFontSize;
        private static string _timeText;
        private static int _timeSlot = int.MinValue;

        // 一天的颜色（sRGB）：0 夜 → 0.25 日出 → 0.70 全昼 → 0.75 日落 → 夜
        private static readonly Color Night = new Color(0.165f, 0.227f, 0.341f, 0.95f);
        private static readonly Color Dawn = new Color(0.750f, 0.500f, 0.250f, 0.95f);
        private static readonly Color Noon = new Color(0.900f, 0.740f, 0.447f, 0.95f);
        private static readonly Color Dusk = new Color(0.750f, 0.520f, 0.280f, 0.95f);

        internal static void Draw()
        {
            // IMGUI 每帧会走 Layout / 输入事件 / Repaint 多次，只有 Repaint 才真正提交绘制
            if (Event.current == null || Event.current.type != EventType.Repaint)
            {
                return;
            }
            if (MxUiGate.Hidden || MxUiGate.PhotoMode)
            {
                return;
            }
            float t = Now();
            if (t < 0f)
            {
                return;
            }

            float k = Mathf.Max(1f, Screen.height / 1080f);
            float barW = Mathf.Min(Mathf.Round(BarWidth * k), Screen.width * 0.9f);
            float barH = Mathf.Max(4f, Mathf.Round(BarHeight * k));
            float barX = Mathf.Round((Screen.width - barW) * 0.5f);
            float barTop = Mathf.Round(Screen.height - BottomMargin * k - barH);

            float edge = Mathf.Max(1f, Mathf.Round(2f * k));
            float tickOut = Mathf.Max(1f, Mathf.Round(3f * k));
            float cursorOut = Mathf.Max(1f, Mathf.Round(4f * k));

            Texture2D tex = White();
            GUI.depth = 1;
            Color old = GUI.color;

            // 底衬：外扩 2px 压一层淡黑，再用 1px 深边把条从画面里拎出来
            GUI.color = new Color(0f, 0f, 0f, 0.50f);
            GUI.DrawTexture(new Rect(barX - edge, barTop - edge, barW + edge * 2f, barH + edge * 2f), tex);
            GUI.color = new Color(0f, 0f, 0f, 0.70f);
            GUI.DrawTexture(new Rect(barX - 1f, barTop - 1f, barW + 2f, barH + 2f), tex);

            // 一天的时间带：相邻同色的段合并成一块，正常一天只画十来次
            float segW = barW / Segments;
            Color runColor = ColorAt(0.5f / Segments);
            float runX = barX;
            for (int i = 1; i <= Segments; i++)
            {
                bool last = (i == Segments);
                Color next = last ? runColor : ColorAt((i + 0.5f) / Segments);
                if (!last && SameColor(next, runColor))
                {
                    continue;
                }
                float x1 = last ? barX + barW : barX + segW * i;
                GUI.color = runColor;
                GUI.DrawTexture(new Rect(runX, barTop, x1 - runX, barH), tex);
                runX = x1;
                runColor = next;
            }

            // 日出 06:00 / 日落 18:00 两个刻度：短竖线伸出条外，指示分界
            GUI.color = new Color(1f, 0.94f, 0.85f, 0.85f);
            DrawTick(tex, barX + barW * 0.25f, barTop, barH, 1f, tickOut);
            GUI.color = new Color(1f, 0.86f, 0.72f, 0.85f);
            DrawTick(tex, barX + barW * 0.75f, barTop, barH, 1f, tickOut);

            // 当前时刻游标：白线从条上沿压下来，两端各露几像素
            GUI.color = new Color(1f, 1f, 1f, 0.95f);
            float cx = Mathf.Round(barX + barW * t);
            GUI.DrawTexture(new Rect(cx - 1f, barTop - cursorOut, 2f, barH + cursorOut * 2f), tex);

            // 时刻文字：10 分钟取整，压在条上方、底边与条留 4k 间隙
            float fontPx = Mathf.Max(12f, Mathf.Round(26f * k));
            GUIStyle st = TimeStyle(fontPx);
            float labelH = Mathf.Round(32f * k);
            Rect labelR = new Rect(barX, barTop - labelH - Mathf.Round(4f * k), barW, labelH);
            string txt = TimeText(t);
            GUI.color = new Color(1f, 0.98f, 0.94f, 0.96f);
            GUI.Label(labelR, txt, st);

            GUI.color = old;
        }

        private static void DrawTick(Texture2D tex, float x, float barTop, float barH, float w, float outPx)
        {
            GUI.DrawTexture(new Rect(Mathf.Round(x), barTop - outPx, w, barH + outPx * 2f), tex);
        }

        /// <summary>当前时刻归一化值；任一"不该显示/不该走时间"的条件命中就返回 -1。</summary>
        private static float Now()
        {
            GameManager gm = Singleton<GameManager>.Instance;
            if (gm == null || gm.IsUserControlLocked || TimeManager.InGameTime.IsStopped)
            {
                return -1f;
            }
            // 标题菜单与读档期没有主角实体，一律不画
            if (gm.GetLeaderHumanEntity() == null)
            {
                return -1f;
            }
            float t = gm.CurrentTimeOfDay;
            if (float.IsNaN(t) || t < 0f)
            {
                return -1f;
            }
            return Mathf.Clamp(t, 0f, 0.99999f);
        }

        /// <summary>两色是否可当作同一块画：分量差小于 1/255 量级就并成一段。</summary>
        private static bool SameColor(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.004f
                && Mathf.Abs(a.g - b.g) < 0.004f
                && Mathf.Abs(a.b - b.b) < 0.004f
                && Mathf.Abs(a.a - b.a) < 0.004f;
        }

        /// <summary>一天里的颜色：0~0.225 夜，0.225~0.25 转晨，0.25~0.30 亮起来，0.30~0.70 白昼，0.70~0.75 转暮，其余夜。</summary>
        private static Color ColorAt(float u)
        {
            if (u < 0.225f)
            {
                return Night;
            }
            if (u < 0.25f)
            {
                return Color.Lerp(Night, Dawn, (u - 0.225f) / 0.025f);
            }
            if (u < 0.30f)
            {
                return Color.Lerp(Dawn, Noon, (u - 0.25f) / 0.05f);
            }
            if (u < 0.70f)
            {
                return Noon;
            }
            if (u < 0.73f)
            {
                return Color.Lerp(Noon, Dusk, (u - 0.70f) / 0.03f);
            }
            if (u < 0.75f)
            {
                return Color.Lerp(Dusk, Night, (u - 0.73f) / 0.02f);
            }
            return Night;
        }

        /// <summary>时刻文字：小时:分钟，分钟按 10 取整（6 格/小时 = 144 格/天，约 6.25 秒一跳）。</summary>
        private static string TimeText(float t)
        {
            int slot = Mathf.FloorToInt(t * 144f);
            if (slot > 143)
            {
                slot = 143;
            }
            if (slot == _timeSlot)
            {
                return _timeText;
            }
            _timeSlot = slot;
            int hh = slot / 6;
            int mm = (slot % 6) * 10;
            _timeText = hh.ToString("00") + ":" + mm.ToString("00");
            return _timeText;
        }

        private static GUIStyle TimeStyle(float px)
        {
            if (_time == null)
            {
                _time = new GUIStyle(GUI.skin.label);
                _time.alignment = TextAnchor.MiddleCenter;
                _time.padding = new RectOffset(0, 0, 0, 0);
                _time.fontStyle = FontStyle.Bold;
                try
                {
                    _time.font = Font.CreateDynamicFontFromOSFont(
                        new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Meiryo", "Yu Gothic UI", "MS Gothic" }, 12);
                }
                catch (Exception)
                {
                }
            }
            if (!Mathf.Approximately(px, _builtFontSize))
            {
                _builtFontSize = px;
                _time.fontSize = Mathf.Max(9, Mathf.RoundToInt(px));
            }
            return _time;
        }

        private static Texture2D White()
        {
            if (_white == null)
            {
                _white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _white.SetPixel(0, 0, Color.white);
                _white.Apply();
                _white.hideFlags = HideFlags.HideAndDontSave;
            }
            return _white;
        }

        internal static void Reset()
        {
            _time = null;
            _builtFontSize = 0f;
            _timeSlot = int.MinValue;
            _timeText = null;
            if (_white != null)
            {
                UnityEngine.Object.Destroy(_white);
                _white = null;
            }
        }
    }
}
