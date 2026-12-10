using System;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Mm24f.Core;
using Mm24f.UI.Hud;
using UnityEngine;
using UnityEngine.UI;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 右下角小地图上方的昼夜进度条。
    ///
    /// 时间口径：<see cref="GameManager.CurrentTimeOfDay"/>（0~1 覆盖一天），
    /// 一天 = systemConst 的 SECONDS_IN_DAY = 900 现实秒 = 15 分钟。
    /// 太阳几何日出 06:00、日落 18:00（DayNightController 的 t*360-90），
    /// 光照强度渐变是 05:31~06:00 与 17:31~18:00，条上也按这两段画过渡色。
    ///
    /// 条宽直接取小地图 RectTransform 的屏幕宽度，圆形地图活着就自动对齐；
    /// 位置取圆顶上方 18 设计像素，正好落在原版「北」字上方。
    /// 游标连续走，数字按 5 分钟取整（1 游戏分钟 = 0.625 现实秒，5 分钟 = 3.125 秒一次）。
    ///
    /// 显隐跟原版 HUD 同一套判据：控制锁 / 游戏时间停 / 读图 / 拍照模式 / F3 小地图隐藏档。
    /// </summary>
    internal static class DayNightClock
    {
        /// <summary>条高（1080 设计像素）。</summary>
        private const float BarHeight = 8f;
        /// <summary>条底到小地图圆顶的距离（1080 设计像素）。</summary>
        private const float GapAboveMap = 18f;
        /// <summary>比例基准：小地图直径 240px 时，上面两个值就是最终像素，其它分辨率按直径等比放大。</summary>
        private const float DesignMapWidth = 240f;
        /// <summary>遮罩矩形里圆形有效区占边长的比例（实机 1920×1080 量得圆盘 350 / 遮罩 413 ≈ 0.85）。</summary>
        private const float MaskCircleRatio = 0.85f;
        /// <summary>渐变分段数：条宽约 310 设计像素，64 段每段不到 5px，看不出阶梯。</summary>
        private const int Segments = 64;

        private static FieldInfo _fMapImage;
        private static FieldInfo _fMiniMap;
        private static FieldInfo _fGroup;
        private static FieldInfo _fPlayerIcon;
        private static bool _fieldInit;
        private static MiniMapController _cand;
        private static float _nextScan;
        private static Rect _rectCache;
        private static float _nextRect;
        private static Rect _loggedRect;
        private static Texture2D _white;
        private static GUIStyle _time;
        private static float _builtFontSize;
        private static string _timeText;
        private static int _timeSlot = int.MinValue;
        private static readonly Vector3[] _corners = new Vector3[4];

        // 一天的颜色（sRGB）：0 夜 → 0.25 日出 → 0.70 全昼 → 0.75 日落 → 夜
        private static readonly Color Night = new Color(0.165f, 0.227f, 0.341f, 0.95f);
        private static readonly Color Dawn = new Color(0.750f, 0.500f, 0.250f, 0.95f);
        private static readonly Color Noon = new Color(0.900f, 0.740f, 0.447f, 0.95f);
        private static readonly Color Dusk = new Color(0.750f, 0.520f, 0.280f, 0.95f);

        internal static void Draw()
        {
            if (MxUiGate.Hidden || MxUiGate.PhotoMode)
            {
                return;
            }
            float t = Now();
            if (t < 0f)
            {
                return;
            }
            Rect map = MapRect();
            if (map.width <= 0f)
            {
                return;
            }

            // 遮罩矩形 413×413 里圆形有效区只占边长约 85%（实机量得圆盘 350），条的宽与竖距都按圆直径算
            float discW = Mathf.Round(map.width * MaskCircleRatio);
            float k = discW / DesignMapWidth;
            float barW = discW;
            float barH = Mathf.Max(3f, Mathf.Round(BarHeight * k));
            float barX = Mathf.Round(map.x + (map.width - discW) * 0.5f);
            // 遮罩矩形贴屏幕右缘时条会多出界几像素，夹回屏内
            barX = Mathf.Clamp(barX, 0f, Screen.width - barW);
            // 方位字「N」是画在圆内顶端的，不占圆外空间，条只贴圆顶上方一条间隙即可
            float gap = Mathf.Round(GapAboveMap * k);
            float barTop = Mathf.Round(map.y - gap - barH);
            barTop = Mathf.Max(Mathf.Round(2f * k), barTop);

            float edge = Mathf.Max(1f, Mathf.Round(2f * k));
            float tickOut = Mathf.Max(1f, Mathf.Round(3f * k));
            float cursorOut = Mathf.Max(1f, Mathf.Round(4f * k));

            Texture2D tex = White();
            GUI.depth = 1;
            Color old = GUI.color;

            // 底衬：外扩 2px 压一层淡黑，再用 1px 深边把条从天空里拎出来
            GUI.color = new Color(0f, 0f, 0f, 0.50f);
            GUI.DrawTexture(new Rect(barX - edge, barTop - edge, barW + edge * 2f, barH + edge * 2f), tex);
            GUI.color = new Color(0f, 0f, 0f, 0.70f);
            GUI.DrawTexture(new Rect(barX - 1f, barTop - 1f, barW + 2f, barH + 2f), tex);

            // 一天的时间带：每段颜色固定，只按段宽铺，不随时间重算
            float segW = barW / Segments;
            for (int i = 0; i < Segments; i++)
            {
                float x0 = barX + segW * i;
                float x1 = (i == Segments - 1) ? barX + barW : barX + segW * (i + 1);
                GUI.color = ColorAt((i + 0.5f) / Segments);
                GUI.DrawTexture(new Rect(x0, barTop, x1 - x0, barH), tex);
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

            // 时刻文字：5 分钟取整，字号按直径给，整块文字压在条上方、底边与条留 4k 间隙，不压条
            GUI.color = Color.white;
            float fontPx = Mathf.Max(12f, Mathf.Round(18f * k));
            GUIStyle st = TimeStyle(fontPx);
            float labelH = Mathf.Round(22f * k);
            Rect labelR = new Rect(barX, barTop - labelH - Mathf.Round(4f * k), barW, labelH);
            string txt = TimeText(t);
            float sh = Mathf.Max(1f, Mathf.Round(1.5f * k));
            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(labelR.x - sh, labelR.y, labelR.width, labelR.height), txt, st);
            GUI.Label(new Rect(labelR.x + sh, labelR.y, labelR.width, labelR.height), txt, st);
            GUI.Label(new Rect(labelR.x, labelR.y - sh, labelR.width, labelR.height), txt, st);
            GUI.Label(new Rect(labelR.x, labelR.y + sh, labelR.width, labelR.height), txt, st);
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
            // 标题菜单的背景里也挂着一份 MiniMapController（大圆装饰），没有主角实体就一律不画
            if (gm.GetLeaderHumanEntity() == null)
            {
                return -1f;
            }
            // F3 切到「隐藏」档时小地图本身不在，条也没了参照物，一起收
            if (PatchMiniMapSolid.Mode == 2)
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

        /// <summary>
        /// 小地图的屏幕矩形（IMGUI 坐标，y 向下）；找不到就返回宽 0。
        ///
        /// 不用 Singleton&lt;MiniMapController&gt;.Instance：标题菜单的背景里也有一份同名控制器，
        /// 它先 Awake 就被 DontDestroyOnLoad 顶成单例，进游戏后那份的图节点不参与 HUD，
        /// 拿它算出来的位置就是标题画面中间那道大圆弧。这里改成每秒扫一遍当前激活的实例，
        /// 只认「近方形、在屏幕右下、尺寸与屏幕高度成比例」的那个矩形。
        /// </summary>
        private static Rect MapRect()
        {
            if (!_fieldInit)
            {
                _fieldInit = true;
                _fMapImage = AccessTools.Field(typeof(MiniMapController), "m_MiniMapImage");
                _fMiniMap = AccessTools.Field(typeof(MiniMapController), "m_MiniMap");
                _fGroup = AccessTools.Field(typeof(MiniMapController), "m_canvasGroup");
                _fPlayerIcon = AccessTools.Field(typeof(MiniMapController), "m_PlayerIcon");
            }
            if (_cand == null || Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + 1f;
                _cand = FindCandidate();
            }
            if (_cand == null)
            {
                return new Rect();
            }
            if (_rectCache.width <= 0f || Time.unscaledTime >= _nextRect)
            {
                _nextRect = Time.unscaledTime + 1f;
                _rectCache = RectOf(_cand);
                if (_rectCache.width > 0f && _rectCache != _loggedRect)
                {
                    _loggedRect = _rectCache;
                    MxLog.I("昼夜条 定位 " + _rectCache.x.ToString("0") + "," + _rectCache.y.ToString("0")
                        + " " + _rectCache.width.ToString("0") + "x" + _rectCache.height.ToString("0")
                        + " 屏幕 " + Screen.width + "x" + Screen.height);
                }
            }
            return _rectCache;
        }

        private static MiniMapController FindCandidate()
        {
            MiniMapController[] arr = Resources.FindObjectsOfTypeAll<MiniMapController>();
            for (int i = 0; i < arr.Length; i++)
            {
                MiniMapController c = arr[i];
                if (c == null || !c.gameObject.activeInHierarchy)
                {
                    continue;
                }
                if (HasGoodRect(c))
                {
                    return c;
                }
            }
            return null;
        }

        private static bool HasGoodRect(MiniMapController c)
        {
            Rect r;
            if (TryNodeRect(GoOf(c, _fMapImage), out r) && Good(r))
            {
                return true;
            }
            if (TryNodeRect(GoOf(c, _fMiniMap), out r) && Good(r))
            {
                return true;
            }
            CanvasGroup cg = GroupOf(c);
            return cg != null && TryNodeRect(cg.gameObject, out r) && Good(r);
        }

        /// <summary>
        /// 圆盘本体：小地图贴图是张 1500×1400 的大图，被父链上某个圆形遮罩裁成圆。
        /// 从贴图节点向上找带 Mask / RectMask2D 的祖先，它的矩形就是圆的屏幕矩形（270×270 上下）。
        /// 找不到遮罩就退而取父链里「近方形、宽度占屏高 12%~34%」最宽的一层。
        /// </summary>
        private static Rect DiscRect(MiniMapController c)
        {
            Transform t = null;
            GameObject img = GoOf(c, _fMapImage);
            if (img != null)
            {
                t = img.transform;
            }
            if (t == null)
            {
                GameObject root = GoOf(c, _fMiniMap);
                if (root != null)
                {
                    t = root.transform;
                }
            }
            Rect maskRect = new Rect();
            Rect sizeRect = new Rect();
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < 12 && t != null; i++)
            {
                Rect r = RawRect(t);
                bool hasMask = t.GetComponent<Mask>() != null || t.GetComponent<RectMask2D>() != null;
                if (r.width > 0f)
                {
                    sb.Append(" [").Append(t.name);
                    if (hasMask)
                    {
                        sb.Append('*');
                    }
                    sb.Append(' ').Append(Fmt(r)).Append(']');
                    if (DiscLike(r))
                    {
                        if (hasMask && maskRect.width <= 0f)
                        {
                            maskRect = r;
                        }
                        if (r.width > sizeRect.width)
                        {
                            sizeRect = r;
                        }
                    }
                }
                t = t.parent;
            }
            Rect best = maskRect.width > 0f ? maskRect : sizeRect;
            Diag("disc best=" + Fmt(best) + " mask=" + Fmt(maskRect) + " chain=" + sb);
            return best;
        }

        private static bool DiscLike(Rect r)
        {
            if (r.width < Screen.height * 0.10f || r.width > Screen.height * 0.42f)
            {
                return false;
            }
            if (Mathf.Abs(r.height - r.width) > r.width * 0.30f)
            {
                return false;
            }
            return r.xMin > -r.width * 0.2f && r.yMin > -r.height * 0.2f;
        }

        private static Rect RawRect(Transform t)
        {
            if (t == null)
            {
                return new Rect();
            }
            RectTransform rt = t as RectTransform;
            if (rt == null)
            {
                return new Rect();
            }
            rt.GetWorldCorners(_corners);
            Canvas canvas = rt.GetComponentInParent<Canvas>();
            Camera cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                ? canvas.worldCamera
                : null;
            Vector2 bl = RectTransformUtility.WorldToScreenPoint(cam, _corners[0]);
            Vector2 tr = RectTransformUtility.WorldToScreenPoint(cam, _corners[2]);
            float left = Mathf.Min(bl.x, tr.x);
            float top = Screen.height - Mathf.Max(bl.y, tr.y);
            return new Rect(left, top, Mathf.Abs(tr.x - bl.x), Mathf.Abs(tr.y - bl.y));
        }

        /// <summary>
        /// 从「图节点 / 小地图根 / 显隐组节点」里挑合格的矩形，宽度最大的那个才是地图本体（小节点多是角标或图标）。
        /// 圆盘优先走 <see cref="DiscRect"/>；拿不到再退回这一套，并用玩家图标中心校正圆心。
        /// </summary>
        private static Rect RectOf(MiniMapController c)
        {
            Rect disc = DiscRect(c);
            if (disc.width > 0f)
            {
                return disc;
            }

            Rect best = new Rect();
            Rect img;
            Rect root;
            Rect grp = new Rect();
            CanvasGroup cg = GroupOf(c);
            bool hasImg = TryNodeRect(GoOf(c, _fMapImage), out img) && Good(img);
            bool hasRoot = TryNodeRect(GoOf(c, _fMiniMap), out root) && Good(root);
            bool hasGrp = cg != null && TryNodeRect(cg.gameObject, out grp) && Good(grp);
            if (hasImg && img.width > best.width)
            {
                best = img;
            }
            if (hasRoot && root.width > best.width)
            {
                best = root;
            }
            if (hasGrp && grp.width > best.width)
            {
                best = grp;
            }

            Rect icon;
            bool hasIcon = TryNodeRect(GoOf(c, _fPlayerIcon), out icon);
            if (best.width > 0f && hasIcon && icon.width > 0f && icon.width < best.width)
            {
                float rad = best.width * 0.5f;
                best = new Rect(icon.center.x - rad, icon.center.y - rad, rad * 2f, rad * 2f);
                Diag("icon=" + Fmt(icon) + " best=" + Fmt(best) + " img=" + Fmt(img) + " root=" + Fmt(root) + " grp=" + Fmt(grp));
            }
            else
            {
                Diag("best=" + Fmt(best) + " img=" + Fmt(img) + " root=" + Fmt(root) + " grp=" + Fmt(grp) + " icon=" + Fmt(icon));
            }
            return best;
        }

        private static CanvasGroup GroupOf(MiniMapController c)
        {
            try
            {
                return _fGroup != null ? _fGroup.GetValue(c) as CanvasGroup : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string Fmt(Rect r)
        {
            return r.width <= 0f ? "-" : (r.x.ToString("0") + "," + r.y.ToString("0") + " " + r.width.ToString("0") + "x" + r.height.ToString("0"));
        }

        private static string _diag;

        /// <summary>候选矩形组合变化才打一行，便于对位置，正常游玩不会刷日志。</summary>
        private static void Diag(string s)
        {
            if (s == _diag)
            {
                return;
            }
            _diag = s;
            MxLog.I("昼夜条 候选 " + s + " 屏幕 " + Screen.width + "x" + Screen.height);
        }

        private static GameObject GoOf(MiniMapController c, FieldInfo f)
        {
            try
            {
                return f != null ? f.GetValue(c) as GameObject : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static bool TryNodeRect(GameObject go, out Rect r)
        {
            r = new Rect();
            if (go == null)
            {
                return false;
            }
            RectTransform rt = go.transform as RectTransform;
            if (rt == null)
            {
                return false;
            }
            rt.GetWorldCorners(_corners);
            Canvas canvas = rt.GetComponentInParent<Canvas>();
            Camera cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                ? canvas.worldCamera
                : null;
            Vector2 bl = RectTransformUtility.WorldToScreenPoint(cam, _corners[0]);
            Vector2 tr = RectTransformUtility.WorldToScreenPoint(cam, _corners[2]);
            float left = Mathf.Min(bl.x, tr.x);
            float top = Screen.height - Mathf.Max(bl.y, tr.y);
            r = new Rect(left, top, Mathf.Abs(tr.x - bl.x), Mathf.Abs(tr.y - bl.y));
            return true;
        }

        /// <summary>像 HUD 小地图的矩形：近方形、宽度在屏高的 6%~45%、落在屏幕右半且偏下。</summary>
        private static bool Good(Rect r)
        {
            if (r.width < Screen.height * 0.06f || r.width > Screen.height * 0.45f)
            {
                return false;
            }
            if (Mathf.Abs(r.height - r.width) > r.width * 0.35f)
            {
                return false;
            }
            if (r.xMin < 0f || r.yMin < 0f)
            {
                return false;
            }
            if (r.xMin < Screen.width * 0.55f)
            {
                return false;
            }
            if (r.yMin < Screen.height * 0.45f)
            {
                return false;
            }
            return true;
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

        /// <summary>时刻文字：小时:分钟，分钟按 5 取整（12 格/小时 = 288 格/天）。</summary>
        private static string TimeText(float t)
        {
            int slot = Mathf.FloorToInt(t * 288f);
            if (slot > 287)
            {
                slot = 287;
            }
            if (slot == _timeSlot)
            {
                return _timeText;
            }
            _timeSlot = slot;
            int hh = slot / 12;
            int mm = (slot % 12) * 5;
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
            _fieldInit = false;
            _fMapImage = null;
            _fMiniMap = null;
            _fGroup = null;
            _fPlayerIcon = null;
            _cand = null;
            _nextScan = 0f;
            _rectCache = new Rect();
            _nextRect = 0f;
            _loggedRect = new Rect();
            if (_white != null)
            {
                UnityEngine.Object.Destroy(_white);
                _white = null;
            }
        }
    }
}
