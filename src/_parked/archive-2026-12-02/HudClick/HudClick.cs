using System;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MMXR.HudClick
{
    /// <summary>
    /// 把左下角那条按键提示（Character switch / Command / Main Menu / System Menu）变成可点元素。
    /// 目前只接通 System Menu：它对应 DebugSystemMenu.Open()，这条链路前面已经验证过。
    /// </summary>
    [BepInPlugin("mmxr.hudclick", "HUD Click", "0.1.0")]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;

        private int _frame;
        private bool _titleMode = true;
        private bool _eventSystemMade;
        private bool _dumped;

        /// <summary>TitleMain 只在标题菜单那屏存在；进游戏后它被卸载，插件随之停摆。</summary>
        private static bool TitleVisible()
        {
            var go = GameObject.Find("TitleMain");
            return go != null && go.activeInHierarchy;
        }

        // 第一项是动作名，后面是该提示在各语言下的文本
        private static readonly string[][] Entries =
        {
            new[] { "system",  "System Menu",      "システムメニュー", "系統選單",   "시스템 메뉴" },
            new[] { "main",    "Main Menu",        "メインメニュー",   "主選單",     "메인 메뉴" },
            new[] { "chara",   "Character switch", "キャラ切替",       "切換角色",   "캐릭터 변경" },
            new[] { "command", "Command",          "コマンド",         "指令",       "커맨드" },
        };

        private void Awake()
        {
            Log = Logger;
        }

        private void Update()
        {
            ++_frame;

            if (_frame % 30 == 0) { _titleMode = TitleVisible(); }
            // 只在标题菜单这一层工作。进游戏之后界面全是对象池复用的，
            // 继续每 30 帧全量扫描会给每个新冒出来的 UI 对象加组件和子物体，帧率会被拖死。
            if (!_titleMode) { return; }

            EnsureAnyKey();
            EnsureTitleMenu();

            if (_frame % 180 != 0) { return; }

            if (!_eventSystemMade && EventSystem.current == null)
            {
                var go = new GameObject("MMXR_EventSystem");
                go.AddComponent<EventSystem>();
                go.AddComponent<StandaloneInputModule>();
                _eventSystemMade = true;
                Log.LogInfo("event system created");
            }

            if (!_titleDumped) { DumpTitleTree(); }

            // 全屏透明点击层已经停用：它挂在 TitleMain 末尾，会抢走所有子菜单的点击。
            // PRESS ANY BUTTON 那屏的 StartPlate 本身是 MenuCursorTarget，已被通用遍历挂上点击。
            Scan();
        }

        private static GameObject _titleOverlay;
        private static object _titleCtrl;
        private static TitleAnyKey _anyKey;

        private int _menuFrame;
        private static readonly string[] TitleFields =
        {
            "_continueCursorTarget", "_loadCursorTarget", "_newGameCursorTarget",
            "_optionCursorTarget", "_languageCursorTarget", "_quitApplicationCursorTarget",
        };

        private bool _esLogged;
        private readonly System.Collections.Generic.HashSet<string> _guideSeen = new System.Collections.Generic.HashSet<string>();

        /// <summary>
        /// 标题菜单六项各挂一个点击：命中时触发该项自己的 OnDecide 事件，走原厂确认路径，
        /// 不直接调 OnContinue 之类的方法，避免绕过 MenuCursor 的状态。
        /// </summary>
        private void EnsureTitleMenu()
        {
            if (++_menuFrame % 30 != 0) { return; }

            if (!_esLogged)
            {
                _esLogged = true;
                var es = EventSystem.current;
                Log.LogInfo(es == null
                    ? "event system: none"
                    : "event system: " + es.name + " module=" + (es.currentInputModule == null ? "none" : es.currentInputModule.GetType().Name));
            }

            foreach (var o in Resources.FindObjectsOfTypeAll(typeof(TextMeshProUGUI)))
            {
                var tmp = o as TextMeshProUGUI;
                if (tmp == null) { continue; }
                var path = PathOf(tmp.transform);
                if (path.IndexOf("ButtonGuide_Right", StringComparison.Ordinal) < 0) { continue; }
                if (!_guideSeen.Add(path)) { continue; }
                Log.LogInfo("guide| " + (tmp.gameObject.activeInHierarchy ? "A" : "-") + " | " + path + " | " + tmp.text.Replace("\n", " ").Trim());
            }

            var tct = FindType("Mm24f.UI.TitleController");
            if (tct == null) { return; }
            if (_titleCtrl == null) { _titleCtrl = UnityEngine.Object.FindObjectOfType(tct); }
            if (_titleCtrl == null) { return; }

            int added = 0;
            foreach (var name in TitleFields)
            {
                var f = tct.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
                if (f == null) { continue; }

                var target = f.GetValue(_titleCtrl) as Mm24f.UI.MenuCursorTarget;
                if (target == null) { continue; }

                if (!EnsureHit(target, name)) { continue; }
                added++;
            }

            if (added > 0) { Log.LogInfo("title menu wires added " + added); }

            // 子菜单：凡是当前可见的 MenuCursorTarget 都挂点击，走同一个 OnDecide。
            var all = Resources.FindObjectsOfTypeAll(typeof(Mm24f.UI.MenuCursorTarget));
            int subAdded = 0;
            foreach (var o in all)
            {
                var t = o as Mm24f.UI.MenuCursorTarget;
                if (t == null || !t.gameObject.activeInHierarchy) { continue; }
                if (EnsureHit(t, "sub")) { subAdded++; }
            }
            if (subAdded > 0) { Log.LogInfo("submenu wires added " + subAdded); }

            // 右下角按钮提示（ButtonGuide_Right）：Text_Content 是本地化后的 Confirm / Cancel，
            // 按文本识别后挂点击，动作是"对当前选中项确认 / 取消"，与按对应键等价。
            int guideAdded = 0;
            foreach (var o in Resources.FindObjectsOfTypeAll(typeof(TextMeshProUGUI)))
            {
                var tmp = o as TextMeshProUGUI;
                if (tmp == null || !tmp.gameObject.activeInHierarchy) { continue; }
                var path = PathOf(tmp.transform);
                if (path.IndexOf("ButtonGuide_Right", StringComparison.Ordinal) < 0) { continue; }
                // 只取文案层作为兜底，图标字母才是权威判定
                if (path.IndexOf("/Text_Content", StringComparison.Ordinal) < 0) { continue; }
                if (!IsVisible(tmp.rectTransform)) { continue; }

                var s = tmp.text == null ? "" : tmp.text.Trim();
                if (s.Length == 0) { continue; }

                // ButtonGuide 的 Button_00/01 是跨面板复用的：主菜单时两者都是 Confirm+B，
                // 切到 Select Language 后 Button_00 变成 Return+A，对象和文本都沿用原来那套。
                // 所以动作不能在这里固化，统一记 guide_auto，点击那一刻再去读图标字母。
                var letter = IconLetter(tmp.transform.parent);
                var action = "guide_auto";
                if (letter == null && !ContainsAny(s, ConfirmWords) && !ContainsAny(s, CancelWords))
                {
                    if (_guideSeen.Add("guide:" + s)) { Log.LogInfo("guide text unmatched: [" + s + "] @" + path); }
                    continue;
                }

                // 挂在整个 Button_XX 上，用一个比按钮本身略大的透明子物体兜住图标圆圈和文字。
                // 直接给 Button_XX 加 Image 不行：那个节点的 rect 只罩住文字，点图标会漏；改它的 sizeDelta
                // 又会被 LayoutGroup 覆盖，所以另起子物体。
                var holder = tmp.transform.parent;
                if (holder == null || holder.Find("MMXR_GuideHit") != null) { continue; }
                var hrt = holder as RectTransform;
                if (hrt == null) { continue; }

                var ggo = new GameObject("MMXR_GuideHit");
                var grt = ggo.AddComponent<RectTransform>();
                grt.SetParent(holder, false);
                grt.anchorMin = new Vector2(0.5f, 0.5f);
                grt.anchorMax = new Vector2(0.5f, 0.5f);
                grt.pivot = new Vector2(0.5f, 0.5f);

                // Button_XX 里面有 LayoutGroup，会把新加的子物体按布局重排（宽度直接压成 0），
                // 声明 ignoreLayout 之后再设尺寸和位置才保得住。
                var le = ggo.AddComponent<LayoutElement>();
                le.ignoreLayout = true;

                grt.anchoredPosition = Vector2.zero;
                grt.sizeDelta = new Vector2(hrt.rect.width + 8f, hrt.rect.height + 34f);
                // anchoredPosition 在这儿对不上（LayoutGroup 会把锚点也拧一下），直接按世界中心摆。
                grt.position = hrt.TransformPoint(hrt.rect.center);

                var img = ggo.AddComponent<Image>();
                img.color = new Color(0f, 0f, 0f, 0f);
                img.raycastTarget = true;

                var b2 = ggo.AddComponent<HudButton>();
                b2.Action = action;
                EnsureRaycaster(tmp);
                guideAdded++;
                Log.LogInfo("guide button: " + action + " <- [" + s + "] @" + PathOf(holder)
                    + " box=" + (int)grt.sizeDelta.x + "x" + (int)grt.sizeDelta.y);
            }
            if (guideAdded > 0) { Log.LogInfo("guide wires added " + guideAdded); }

            var mc = UnityEngine.Object.FindObjectOfType(typeof(Mm24f.UI.MenuCursor)) as Mm24f.UI.MenuCursor;
            if (mc != null) { SyncCursor(mc); }
        }

        /// <summary>
        /// 鼠标点项是直接 Decide、不经过 MenuCursor，所以换面板后 Current 还停在上一屏的项上。
        /// 这里在 Current 为 null 或已经隐藏时，把它校到当前面板最靠上的那一项（菜单首项）。
        /// </summary>
        private void SyncCursor(Mm24f.UI.MenuCursor mc)
        {
            var cur = mc.Current;
            if (cur != null && cur.gameObject.activeInHierarchy) { return; }

            Mm24f.UI.MenuCursorTarget best = null;
            var bestY = float.MinValue;
            foreach (var o in Resources.FindObjectsOfTypeAll(typeof(Mm24f.UI.MenuCursorTarget)))
            {
                var t = o as Mm24f.UI.MenuCursorTarget;
                if (t == null || !t.gameObject.activeInHierarchy) { continue; }
                var path = PathOf(t.transform);
                if (path.IndexOf("Canvas/TitleMain/", StringComparison.Ordinal) < 0) { continue; }

                var label = PickLabel(t);
                if (label == null || !label.gameObject.activeInHierarchy) { continue; }

                var y = label.rectTransform.position.y;
                if (y > bestY) { bestY = y; best = t; }
            }

            if (best == null) { return; }
            mc.ResetCurrent(best);
            Log.LogInfo("cursor resynced -> " + PathOf(best.transform) + " [" + LabelText(best) + "]");
        }

        private static string LabelText(Mm24f.UI.MenuCursorTarget t)
        {
            var tmp = PickLabel(t);
            return tmp == null ? "" : tmp.text.Replace("\n", " ").Trim();
        }

        /// <summary>
        /// 给一个 MenuCursorTarget 造一块只覆盖它自己这一行的透明点击区。
        /// 原厂文案的 RectTransform 高 145、行距只有 90，直接拿文案当命中区会让相邻两项互相重叠，
        /// 所以另起一个 height = 行距 - 6 的子物体，并把原文案的 raycastTarget 关掉。
        /// </summary>
        private static bool EnsureHit(Mm24f.UI.MenuCursorTarget t, string tag)
        {
            if (t.transform.Find("MMXR_Hit") != null) { return false; }

            var label = PickLabel(t);
            if (label == null) { return false; }

            // 标题菜单把几层面板同时留在场景里 active，只是靠 CanvasGroup 的 alpha 或挪出屏幕来隐藏。
            // 不按「真可见」过滤的话，隐藏面板上的项也会被挂上点击区、互相重叠。
            if (!IsVisible(label.rectTransform)) { return false; }

            var src = label.rectTransform;

            var go = new GameObject("MMXR_Hit");
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(src.parent, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);

            var dy = 0f;
            var up = t.Up;
            var dn = t.Down;
            if (up != null) { var u = PickLabel(up); if (u != null) { dy = Mathf.Abs(u.rectTransform.position.y - src.position.y); } }
            if (dy <= 0f && dn != null) { var d = PickLabel(dn); if (d != null) { dy = Mathf.Abs(d.rectTransform.position.y - src.position.y); } }

            // 上限 130：个别项的 Down 指到隔了好几行的目标，dy 会算成 360，那样命中区会盖住邻居。
            var h = dy > 0f ? Mathf.Min(Mathf.Max(24f, dy - 6f), 130f) : Mathf.Min(src.rect.height, 86f);
            var w = src.rect.width > 0f ? src.rect.width : 400f;

            rt.sizeDelta = new Vector2(w, h);
            rt.position = src.TransformPoint(src.rect.center);

            var img = go.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0f);
            img.raycastTarget = true;

            label.raycastTarget = false;

            var b = go.AddComponent<HudButton>();
            var cap = t;
            b.Callback = delegate { Decide(cap); };

            EnsureRaycaster(label);
            Log.LogInfo("hitbox: " + tag + " " + (int)w + "x" + (int)h + " <- [" + label.text.Replace("\n", " ").Trim() + "] @" + PathOf(t.transform));
            return true;
        }

        private static TextMeshProUGUI PickLabel(Mm24f.UI.MenuCursorTarget target)
        {
            TextMeshProUGUI fallback = null;
            foreach (var cand in target.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (string.IsNullOrEmpty(cand.text)) { continue; }
                if (cand.gameObject.activeInHierarchy) { return cand; }
                if (fallback == null) { fallback = cand; }
            }
            return fallback;
        }

        private static readonly Vector3[] _corners = new Vector3[4];

        /// <summary>
        /// 标题菜单把好几层面板同时留在场景里 active，隐藏靠的是 CanvasGroup 的 alpha 或把东西挪出屏幕。
        /// 所以「真可见」= 父链上 CanvasGroup alpha 够高，且矩形至少有一角落在屏幕内。
        /// </summary>
        private static bool IsVisible(RectTransform rt)
        {
            if (rt == null) { return false; }

            for (var t = (Transform)rt; t != null; t = t.parent)
            {
                var cg = t.GetComponent<CanvasGroup>();
                if (cg != null && cg.alpha < 0.15f) { return false; }
            }

            rt.GetWorldCorners(_corners);
            var w = (float)Screen.width;
            var h = (float)Screen.height;
            var minX = float.MaxValue; var maxX = float.MinValue;
            var minY = float.MaxValue; var maxY = float.MinValue;
            for (var i = 0; i < 4; i++)
            {
                if (_corners[i].x < minX) { minX = _corners[i].x; }
                if (_corners[i].x > maxX) { maxX = _corners[i].x; }
                if (_corners[i].y < minY) { minY = _corners[i].y; }
                if (_corners[i].y > maxY) { maxY = _corners[i].y; }
            }
            return maxX >= 0f && minX <= w && maxY >= 0f && minY <= h;
        }

        private static void Decide(Mm24f.UI.MenuCursorTarget target)
        {
            try
            {
                var n = target.OnDecide == null ? -1 : target.OnDecide.GetPersistentEventCount();
                Log.LogInfo("title decide: " + PathOf(target.transform) + " listeners=" + n);
                if (target.OnDecide == null) { Log.LogWarning("OnDecide is null"); return; }
                target.OnDecide.Invoke(target);
                ClickGate.Arm(0.45f);
                Log.LogInfo("title decide invoked");
            }
            catch (Exception e)
            {
                Log.LogError("title decide failed: " + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>
        /// PRESS ANY BUTTON 那屏原厂只认手柄确认键，键盘和鼠标基本没反应。
        /// 挂一个常驻监听：面板可见超过 0.5 秒后，任意键盘/鼠标/手柄键都走 OnTitle()。
        /// </summary>
        private void EnsureAnyKey()
        {
            if (_anyKey != null) { return; }
            var go = new GameObject("MMXR_TitleAnyKey");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _anyKey = go.AddComponent<TitleAnyKey>();
            Log.LogInfo("any-key listener installed");
        }

        /// <summary>
        /// 标题那一屏只吃手柄/键盘，鼠标点了没反应。
        /// TitleMain 下铺一层全屏透明 Image，只在 _title 面板可见时生效，点击走 OnTitle()。
        /// </summary>
        private void EnsureTitleOverlay()
        {
            var tct = FindType("Mm24f.UI.TitleController");
            if (tct == null) { return; }
            if (_titleCtrl == null) { _titleCtrl = UnityEngine.Object.FindObjectOfType(tct); }
            if (_titleCtrl == null) { return; }

            var f = tct.GetField("_title", BindingFlags.Instance | BindingFlags.NonPublic);
            var titleGo = f == null ? null : f.GetValue(_titleCtrl) as GameObject;
            if (titleGo == null) { return; }

            var show = titleGo.activeInHierarchy;

            if (_titleOverlay == null)
            {
                if (!show) { return; }
                var titleMain = GameObject.Find("TitleMain");
                if (titleMain == null) { return; }

                _titleOverlay = new GameObject("MMXR_TitleClick");
                var rt = _titleOverlay.AddComponent<RectTransform>();
                _titleOverlay.transform.SetParent(titleMain.transform, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;

                var img = _titleOverlay.AddComponent<Image>();
                img.color = new Color(0f, 0f, 0f, 0f);
                img.raycastTarget = true;

                _titleOverlay.AddComponent<HudButton>().Action = "title_start";

                var canvas = titleMain.GetComponentInParent<Canvas>();
                if (canvas != null && canvas.GetComponent<GraphicRaycaster>() == null)
                {
                    canvas.gameObject.AddComponent<GraphicRaycaster>();
                }
                Log.LogInfo("title overlay created under " + titleMain.name);
            }

            if (_titleOverlay.activeSelf != show) { _titleOverlay.SetActive(show); }
        }

        private bool _titleDumped;
        private int _titleCount;

        /// <summary>标题画面这一屏到底由什么对象承载，先看清楚再谈点击。</summary>
        private void DumpTitleTree()
        {
            var s = UnityEngine.SceneManagement.SceneManager.GetSceneByName("Title");
            if (!s.isLoaded) { return; }
            _titleDumped = true;

            Log.LogInfo("=== title tree ===");
            foreach (var root in s.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (_titleCount >= 200) { return; }
                    _titleCount++;

                    var sb = new System.Text.StringBuilder(PathOf(t));
                    sb.Append(" self=").Append(t.gameObject.activeSelf);
                    foreach (var c in t.GetComponents<Component>())
                    {
                        if (c == null) { continue; }
                        sb.Append(' ').Append(c.GetType().Name);
                    }
                    Log.LogInfo(sb.ToString());
                }
            }
        }

        private void Scan()
        {
            var texts = Resources.FindObjectsOfTypeAll(typeof(TextMeshProUGUI));
            int added = 0;

            if (!_dumped && texts.Length > 0)
            {
                _dumped = true;
                Log.LogInfo("dump: " + texts.Length + " TMP components");
                int shown = 0;
                foreach (var o in texts)
                {
                    var t = o as TextMeshProUGUI;
                    if (t == null) { continue; }
                    var s = t.text;
                    if (string.IsNullOrEmpty(s)) { continue; }
                    var path = PathOf(t.transform);
                    var act = t.gameObject.activeInHierarchy ? "A" : "-";
                    Log.LogInfo("dump| " + act + " | " + path + " | " + s.Replace("\n", " ").Trim());
                    if (++shown >= 250) { break; }
                }
            }

            foreach (var o in texts)
            {
                var t = o as TextMeshProUGUI;
                if (t == null) { continue; }
                var s = t.text;
                if (string.IsNullOrEmpty(s)) { continue; }

                foreach (var entry in Entries)
                {
                    if (!Matches(s, entry)) { continue; }
                    if (t.GetComponent<HudButton>() != null) { break; }

                    var b = t.gameObject.AddComponent<HudButton>();
                    b.Action = entry[0];
                    t.raycastTarget = true;
                    EnsureRaycaster(t);
                    added++;
                    Log.LogInfo("hud button added: " + entry[0] + " <- [" + s.Trim() + "] @" + PathOf(t.transform));
                    break;
                }
            }

            if (added > 0) { Log.LogInfo("hud scan added " + added); }
        }

        private static string PathOf(Transform t)
        {
            var sb = new System.Text.StringBuilder(t.name);
            for (var p = t.parent; p != null; p = p.parent)
            {
                sb.Insert(0, p.name + "/");
            }
            return sb.ToString();
        }

        private static bool Matches(string text, string[] entry)
        {
            var t = text.Trim();
            for (int i = 1; i < entry.Length; i++)
            {
                if (t == entry[i]) { return true; }
            }
            return false;
        }

        private static void EnsureRaycaster(TextMeshProUGUI t)
        {
            var canvas = t.GetComponentInParent<Canvas>();
            if (canvas == null) { return; }
            if (canvas.GetComponent<GraphicRaycaster>() == null)
            {
                canvas.gameObject.AddComponent<GraphicRaycaster>();
            }
        }

        private static readonly string[] ConfirmWords = { "Confirm", "Decide", "決定", "確認", "確定", "确定", "확인" };
        private static readonly string[] CancelWords = { "Cancel", "Back", "Return", "キャンセル", "取消", "戻る", "戻", "취소" };

        /// <summary>Button_XX 下 Text_Content 的当前文案（面板切换后会被游戏改写，所以每次现读）。</summary>
        private static string GuideText(Transform holder)
        {
            if (holder == null) { return ""; }
            var c = holder.Find("Text_Content");
            var tmp = c == null ? null : c.GetComponent<TextMeshProUGUI>();
            if (tmp == null) { tmp = holder.GetComponentInChildren<TextMeshProUGUI>(true); }
            return tmp == null || tmp.text == null ? "" : tmp.text.Trim();
        }

        /// <summary>Button_XX 下的 ButtonIcon 里那个手柄键字母：A 或 B。</summary>
        private static string IconLetter(Transform holder)
        {
            if (holder == null) { return null; }
            var icon = holder.Find("ButtonIcon");
            if (icon == null) { return null; }
            var tmp = icon.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp == null || tmp.text == null) { return null; }
            var s = tmp.text.Trim().ToUpperInvariant();
            return s.Length == 1 ? s : null;
        }

        private static bool ContainsAny(string text, string[] words)
        {
            foreach (var w in words)
            {
                if (text.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) { return true; }
            }
            return false;
        }

        /// <summary>
        /// 用 MenuCursor 的当前目标执行确认或取消，等价于按 Decide / Cancel 键。
        /// </summary>
        private static void ConfirmCurrent(bool cancel)
        {
            try
            {
                var mcType = FindType("Mm24f.UI.MenuCursor");
                if (mcType == null) { Log.LogWarning("no MenuCursor type"); return; }

                var mc = UnityEngine.Object.FindObjectOfType(mcType);
                if (mc == null) { Log.LogWarning("no MenuCursor instance"); return; }

                var curProp = mcType.GetProperty("Current");
                var cur = curProp == null ? null : curProp.GetValue(mc) as Mm24f.UI.MenuCursorTarget;
                // 鼠标点项是直接 Decide、不经过 MenuCursor，所以切面板后 Current 可能还指着上一屏的项。
                // 这种情况宁可不动，也不要拿一个已经隐藏的项去执行（在 Options 里误触发 Continue 会直接读档）。
                if (cur == null || !cur.gameObject.activeInHierarchy)
                {
                    Log.LogWarning("guide: current target missing or hidden, skip (" + (cur == null ? "null" : PathOf(cur.transform)) + ")");
                    return;
                }

                if (cancel)
                {
                    Log.LogInfo("guide cancel on " + PathOf(cur.transform));
                    cur.OnCancel.Invoke(cur);
                    ClickGate.Arm(0.4f);
                    return;
                }

                var into = cur.Into;
                Log.LogInfo("guide confirm on " + PathOf(cur.transform));
                cur.OnDecide.Invoke(cur);
                ClickGate.Arm(0.45f);
                if (into != null && into == cur.Into)
                {
                    var mi = mcType.GetMethod("MoveInto", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (mi != null) { mi.Invoke(mc, new object[] { into }); }
                }
            }
            catch (Exception e)
            {
                Log.LogError("guide action failed: " + e.GetType().Name + ": " + e.Message);
            }
        }

        internal static void Run(string action, GameObject source)
        {
            try
            {
                switch (action)
                {
                    case "system":
                        {
                            var root = FindCanvas("Canvas - ScreenOverlay") ?? FindCanvas(null);
                            if (root == null) { Log.LogWarning("no canvas for system menu"); return; }
                            Mm24f.UI.SystemMenu.SystemMenu.Open(root.transform, null);
                            Log.LogInfo("system menu opened by click");
                        }
                        break;

                    case "main":
                        Mm24f.UI.MainMenu.MainMenuRoot.Open(null);
                        Log.LogInfo("main menu opened by click");
                        break;

                    case "title_start":
                        {
                            var tct = FindType("Mm24f.UI.TitleController");
                            if (tct == null) { Log.LogWarning("no TitleController"); return; }
                            var inst = UnityEngine.Object.FindObjectOfType(tct);
                            if (inst == null) { Log.LogWarning("no TitleController instance"); return; }
                            var onTitle = tct.GetMethod("OnTitle", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                            if (onTitle == null) { Log.LogWarning("no OnTitle"); return; }
                            onTitle.Invoke(inst, null);
                            Log.LogInfo("title screen advanced by click");
                        }
                        break;

                    case "guide_auto":
                        {
                            var holder = source == null ? null : source.transform.parent;
                            var letter = IconLetter(holder);
                            if (letter == "A") { Log.LogInfo("guide auto: A(H) -> cancel"); ConfirmCurrent(true); }
                            else if (letter == "B") { Log.LogInfo("guide auto: B(J) -> confirm"); ConfirmCurrent(false); }
                            else
                            {
                                var text = GuideText(holder);
                                if (ContainsAny(text, ConfirmWords)) { ConfirmCurrent(false); }
                                else if (ContainsAny(text, CancelWords)) { ConfirmCurrent(true); }
                                else { Log.LogWarning("guide auto: cannot resolve @" + PathOf(holder)); }
                            }
                        }
                        break;

                    case "guide_B":
                    case "guide_confirm":
                        ConfirmCurrent(false);
                        break;

                    case "guide_A":
                    case "guide_cancel":
                        ConfirmCurrent(true);
                        break;

                    default:
                        Log.LogInfo("action [" + action + "] clicked, not wired yet (" + source.name + ")");
                        break;
                }
            }
            catch (Exception e)
            {
                Log.LogError("click " + action + " failed: " + e.GetType().Name + ": " + e.Message);
            }
        }

        private static Canvas FindCanvas(string name)
        {
            var list = Resources.FindObjectsOfTypeAll(typeof(Canvas));
            Canvas byName = null;
            Canvas overlay = null;
            Canvas any = null;

            foreach (var o in list)
            {
                var c = o as Canvas;
                if (c == null || !c.gameObject.activeInHierarchy) { continue; }
                if (byName == null && name != null && c.name == name) { byName = c; }
                if (overlay == null && c.renderMode == RenderMode.ScreenSpaceOverlay) { overlay = c; }
                if (any == null) { any = c; }
            }

            return byName ?? overlay ?? any;
        }

        internal static Type FindType(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = null;
                try { t = asm.GetType(fullName, false); } catch { }
                if (t != null) { return t; }
            }
            return null;
        }
    }

    /// <summary>
    /// 全局点击闸门。三条规则：
    /// 1) 任何一次有效点击后 lock 0.35 秒，期间所有点击丢弃 —— 覆盖"点进子菜单后，新菜单项正好
    ///    出现在同一坐标被第二下点击穿透"和双击重复触发；
    /// 2) 同一点位 0.55 秒内再次点击丢弃（双击的 down/up 抖动、以及 overlay 与文本同时命中）；
    /// 3) 界面跳转类动作在回调内部额外 Arm，延长锁定期到动画结束。
    /// </summary>
    internal static class ClickGate
    {
        private const float LockAfterClick = 0.35f;
        private const float SamePointWindow = 0.55f;
        private const float SamePointRadius = 60f;

        private static float _blockUntil;
        private static float _lastAt = -99f;
        private static Vector2 _lastPos;
        private static string _lastId = "";

        internal static bool Allow(string id, Vector2 pos)
        {
            var now = Time.unscaledTime;

            if (now < _blockUntil)
            {
                Plugin.Log.LogInfo("debounce drop: " + id + " (lock " + Math.Round(_blockUntil - now, 2) + "s)");
                return false;
            }

            if (now - _lastAt < SamePointWindow && Vector2.Distance(pos, _lastPos) < SamePointRadius)
            {
                Plugin.Log.LogInfo("debounce drop: " + id + " (same point as " + _lastId + ")");
                return false;
            }

            return true;
        }

        internal static void Record(string id, Vector2 pos)
        {
            _lastAt = Time.unscaledTime;
            _lastPos = pos;
            _lastId = id;
            _blockUntil = Math.Max(_blockUntil, Time.unscaledTime + LockAfterClick);
        }

        internal static void Arm(float seconds)
        {
            _blockUntil = Math.Max(_blockUntil, Time.unscaledTime + seconds);
        }
    }

    /// <summary>
    /// 标题屏的任意键监听：只在 `_title` 面板真正可见、且已稳定 0.5 秒之后才接管，
    /// 命中后调用 TitleController.OnTitle()，并给自己 0.5 秒冷却，避免和透明点击层重复触发。
    /// </summary>
    public class TitleAnyKey : MonoBehaviour
    {
        private Type _tct;
        private UnityEngine.Object _inst;
        private GameObject _titleGo;
        private float _shownAt = -1f;
        private float _busyUntil;

        private void Update()
        {
            if (Time.unscaledTime < _busyUntil) { return; }

            if (_tct == null) { _tct = Plugin.FindType("Mm24f.UI.TitleController"); }
            if (_tct == null) { return; }

            if (_inst == null)
            {
                _inst = UnityEngine.Object.FindObjectOfType(_tct);
                _titleGo = null;
            }
            if (_inst == null) { return; }

            if (_titleGo == null)
            {
                var f = _tct.GetField("_title", BindingFlags.Instance | BindingFlags.NonPublic);
                if (f == null) { return; }
                _titleGo = f.GetValue(_inst) as GameObject;
                if (_titleGo == null) { return; }
            }

            if (!_titleGo.activeInHierarchy)
            {
                _shownAt = -1f;
                return;
            }

            if (_shownAt < 0f) { _shownAt = Time.unscaledTime; return; }
            if (Time.unscaledTime - _shownAt < 0.5f) { return; }
            if (!Input.anyKeyDown) { return; }

            KeyCode hit = KeyCode.None;
            for (int i = 0; i < 512; i++)
            {
                var k = (KeyCode)i;
                if (Input.GetKeyDown(k)) { hit = k; break; }
            }

            _busyUntil = Time.unscaledTime + 0.5f;
            _shownAt = -1f;
            ClickGate.Arm(0.6f);
            Plugin.Log.LogInfo("any-key hit: " + hit + " -> advance title");
            Plugin.Run("title_start", gameObject);
        }
    }

    public class HudButton : MonoBehaviour, IPointerClickHandler
    {
        public string Action;
        public System.Action Callback;

        public void OnPointerClick(PointerEventData eventData)
        {
            var pos = eventData == null ? Vector2.zero : eventData.position;
            var id = Callback != null ? "menu:" + gameObject.name : Action;

            if (!ClickGate.Allow(id, pos)) { return; }
            ClickGate.Record(id, pos);

            if (Callback != null) { Callback(); return; }
            Plugin.Run(Action, gameObject);
        }
    }
}
