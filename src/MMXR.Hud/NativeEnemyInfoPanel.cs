using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Mm24f.Character;
using Mm24f.Core;
using Mm24f.Master;
using Mm24f.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 把攻击菜单里的原版敌人信息面板（<see cref="ActionMenuInformation"/>）复制一份到独立 HUD 画布。
    /// 数据初始化仍走原版 Initialize(EnemyEntity, EnemyBrain)，所以抗性条、距离档、敌对状态的口径完全一致。
    ///
    /// 不能直接搬原对象：
    ///   - ActionMenuInformation.Start() 会把自己 SetActive(false)；
    ///   - ChangeActive / SetInformationActive 依赖攻击菜单的 MenuSlideInOut，直接搬会和菜单抢显隐。
    /// 所以复制后先禁用副本上的 ActionMenuInformation 组件，阻止它的 Start，再手动 Initialize。
    /// </summary>
    internal static class NativeEnemyInfoPanel
    {
        private static ActionMenuInformation _source;
        private static ActionMenuInformation _aimingPanel;
        private static CanvasGroup _aimingGroup;
        private static ActionMenuInformation _panel;
        private static CanvasGroup _group;
        private static GameObject _root;
        private static EnemyBrain _target;
        private static FieldInfo _infoField;
        private static FieldInfo _buttonTextField;
        private static bool _sourceWarned;
        private static bool _readyWarned;
        private static float _nextAcquire;
        private static float _nextAimScan;
        private static float _nextRefresh;
        private static float _alpha;
        private static float _targetAlpha;

        internal static bool Ready
        {
            get { return _panel != null; }
        }

        /// <summary>面板当前不透明度 0..1，给外部叠加层（血条）跟着淡入淡出用。</summary>
        internal static float Alpha
        {
            get { return _alpha; }
        }

        /// <summary>
        /// 面板在屏幕上的矩形，坐标是 GUI 口径（左上角原点、y 向下），给 IMGUI 叠加层定位用。
        /// 面板没显示时返回 false。
        /// </summary>
        internal static bool TryGetScreenRect(out Rect rect)
        {
            rect = _screenRect;
            if (_panel == null || !_panel.gameObject.activeInHierarchy)
            {
                return false;
            }
            RectTransform rt = _panel.GetComponent<RectTransform>();
            if (rt == null)
            {
                return false;
            }
            if (_corners == null)
            {
                _corners = new Vector3[4];
            }
            rt.GetWorldCorners(_corners);
            // 副本地处 ScreenSpaceOverlay：无相机投影，世界坐标即屏幕坐标（CanvasScaler 的缩放已含在内）
            Vector2 bl = RectTransformUtility.WorldToScreenPoint(null, _corners[0]);
            Vector2 tr = RectTransformUtility.WorldToScreenPoint(null, _corners[2]);
            rect = new Rect(bl.x, Screen.height - tr.y, tr.x - bl.x, tr.y - bl.y);
            _screenRect = rect;
            return rect.width > 1f && rect.height > 1f;
        }

        /// <summary>
        /// 可见面板（Information02 那一块，560×588）在屏幕上的矩形，GUI 口径（左上原点、y 向下）。
        /// 根对象自身只有 524×63，子节点是溢出画的，所以不能拿根矩形当面板范围。
        /// </summary>
        internal static bool TryGetPanelScreenRect(out Rect rect)
        {
            rect = default(Rect);
            if (_panel == null || !_panel.gameObject.activeInHierarchy)
            {
                return false;
            }
            if (_info2 == null)
            {
                _info2 = _panel.transform.Find("Information02");
            }
            RectTransform rt = _info2 as RectTransform;
            if (rt == null)
            {
                return false;
            }
            if (_corners == null)
            {
                _corners = new Vector3[4];
            }
            rt.GetWorldCorners(_corners);
            Vector2 bl = RectTransformUtility.WorldToScreenPoint(null, _corners[0]);
            Vector2 tr = RectTransformUtility.WorldToScreenPoint(null, _corners[2]);
            rect = new Rect(bl.x, Screen.height - tr.y, tr.x - bl.x, tr.y - bl.y);
            return rect.width > 1f && rect.height > 1f;
        }

        private static Transform _info2;
        private static Vector3[] _corners;
        private static Rect _screenRect;
        private static bool _layoutDumped;

        /// <summary>面板右下角那个「迎」字：目标敌人任一招式可被迎击时亮起。</summary>
        private static TextMeshProUGUI _mark;

        /// <summary>当前喂给面板的目标（血条取值用）。</summary>
        internal static EnemyBrain Target
        {
            get { return _target; }
        }


        /// <summary>调试用：把面板和两级子节点的名字/位置打印一次，好按实测值定血条位置。</summary>
        private static void DumpLayout(Transform t, int depth)
        {
            if (t == null || depth > 2)
            {
                return;
            }
            RectTransform rt = t as RectTransform;
            string info = rt == null
                ? "(no rect)"
                : "pos=" + rt.anchoredPosition.x.ToString("0") + "," + rt.anchoredPosition.y.ToString("0")
                  + " size=" + rt.sizeDelta.x.ToString("0") + "x" + rt.sizeDelta.y.ToString("0")
                  + " anchor=" + rt.anchorMin.x.ToString("0.0") + "," + rt.anchorMin.y.ToString("0.0")
                  + "->" + rt.anchorMax.x.ToString("0.0") + "," + rt.anchorMax.y.ToString("0.0");
            MxLog.I("面板结构 " + new string(' ', depth * 2) + t.name + "  " + info
                + (t.gameObject.activeSelf ? "" : " [关]"));
            for (int i = 0; i < t.childCount; i++)
            {
                DumpLayout(t.GetChild(i), depth + 1);
            }
        }

        internal static void SetTarget(EnemyBrain brain)
        {
            if (brain == null)
            {
                _target = null;
                return;
            }
            if (_target != brain)
            {
                _target = brain;
                _nextRefresh = 0f;
            }
        }

        internal static void Tick()
        {
            if (_target == null)
            {
                FadeOut();
                return;
            }

            EnemyEntity entity = null;
            try
            {
                entity = _target.GetEntity();
            }
            catch (Exception)
            {
            }
            if (entity == null || entity.Hp <= 0 || entity.MasterData == null || !_target.isActiveAndEnabled)
            {
                _target = null;
                FadeOut();
                return;
            }

            if (!Ready && !EnsurePanel())
            {
                FadeOut();
                return;
            }

            RefreshAimingPanel();
            // 拍照模式：面板的 Canvas 已被 HideUi 关掉，但这里的接管逻辑还在跑，
            // 会把血条/数字画在那个已经不可见的面板位置上，所以直接收手
            if (MxUiGate.Hidden || MxUiGate.PhotoMode || InAimView() || SourceVisible())
            {
                FadeOut();
                return;
            }

            if (!_panel.gameObject.activeSelf)
            {
                _panel.gameObject.SetActive(true);
                _alpha = 0f;
            }
            _targetAlpha = 1f;

            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + 0.3f;
                Refresh(entity);
            }
            StepAlpha();

            if (!_layoutDumped && _alpha > 0.5f)
            {
                _layoutDumped = true;
                Rect r;
                if (TryGetScreenRect(out r))
                {
                    MxLog.I("面板屏幕矩形 x=" + r.x.ToString("0") + " y=" + r.y.ToString("0")
                        + " w=" + r.width.ToString("0") + " h=" + r.height.ToString("0"));
                }
                DumpLayout(_panel.transform, 0);
            }
        }

        private static void RefreshAimingPanel()
        {
            if (Time.unscaledTime < _nextAimScan && _aimingPanel != null)
            {
                return;
            }
            _nextAimScan = Time.unscaledTime + 1f;
            try
            {
                ActionMenuInformation[] infos = Resources.FindObjectsOfTypeAll<ActionMenuInformation>();
                for (int i = 0; i < infos.Length; i++)
                {
                    ActionMenuInformation info = infos[i];
                    if (info != null && info.gameObject.scene.IsValid() && PathOf(info.transform).Contains("Aiming(Clone)"))
                    {
                        if (_aimingPanel != info)
                        {
                            _aimingPanel = info;
                            _aimingGroup = FindCanvasGroup(info.transform);
                        }
                        return;
                    }
                }
            }
            catch (Exception)
            {
            }
            _aimingPanel = null;
            _aimingGroup = null;
        }

        /// <summary>
        /// 炮镜/射击瞄准模式打开时，原版 AimView 已经接管整个瞄准界面；
        /// 插件这份常驻信息卡必须整体让位，否则在 1920x1080 下会被屏幕下沿裁掉一截。
        /// </summary>
        private static bool InAimView()
        {
            try
            {
                return !AimView.IsOpenable;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool SourceVisible()
        {
            try
            {
                if (_aimingPanel != null && _aimingPanel.gameObject.activeInHierarchy)
                {
                    if (_aimingGroup == null)
                    {
                        _aimingGroup = FindCanvasGroup(_aimingPanel.transform);
                    }
                    if (_aimingGroup != null)
                    {
                        return _aimingGroup.alpha > 0.01f;
                    }
                    return true;
                }
                return _source != null && _source.gameObject.activeInHierarchy;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void Refresh(EnemyEntity entity)
        {
            if (_panel == null || _target == null)
            {
                return;
            }
            try
            {
                _panel.Initialize(entity, _target);
                UpdateInterceptMark(entity);
            }
            catch (Exception e)
            {
                if (!_readyWarned)
                {
                    _readyWarned = true;
                    MxLog.W("原生敌人面板 刷新失败：" + e.Message);
                }
            }
        }

        private static void FadeOut()
        {
            _targetAlpha = 0f;
            if (_panel != null && _panel.gameObject.activeSelf)
            {
                StepAlpha();
            }
        }

        private static void StepAlpha()
        {
            if (_panel == null)
            {
                return;
            }
            if (_group != null)
            {
                _alpha = Mathf.MoveTowards(_alpha, _targetAlpha, Time.unscaledDeltaTime * 8f);
                _group.alpha = _alpha;
            }
            else
            {
                _alpha = _targetAlpha;
            }
            if (_alpha <= 0.001f && _targetAlpha <= 0f)
            {
                _panel.gameObject.SetActive(false);
                _alpha = 0f;
            }
        }

        private static bool EnsurePanel()
        {
            if (_panel != null)
            {
                return true;
            }
            if (Time.unscaledTime < _nextAcquire)
            {
                return false;
            }
            _nextAcquire = Time.unscaledTime + 3f;

            ActionMenuInformation source = FindSource();
            if (source == null)
            {
                if (!_sourceWarned)
                {
                    _sourceWarned = true;
                    MxLog.W("原生敌人面板 未找到 ActionMenuInformation，先保留旧信息卡");
                }
                return false;
            }
            _source = source;
            try
            {
                Build(source);
                MxLog.I("原生敌人面板 已接管 源=" + PathOf(source.transform) + " 画布=" + PathOfCanvas(source));
                return true;
            }
            catch (Exception e)
            {
                MxLog.E("原生敌人面板 创建失败：" + e);
                return false;
            }
        }

        private static void Build(ActionMenuInformation source)
        {
            Canvas sourceCanvas = FindCanvas(source.transform);

            _root = new GameObject("MMXR_NativeEnemyInfo");
            UnityEngine.Object.DontDestroyOnLoad(_root);

            Canvas canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            canvas.pixelPerfect = sourceCanvas != null && sourceCanvas.pixelPerfect;

            CanvasScaler scaler = _root.AddComponent<CanvasScaler>();
            CopyScaler(sourceCanvas, scaler);

            GameObject clone = UnityEngine.Object.Instantiate(source.gameObject, _root.transform, false);
            clone.name = "MMXR_EnemyInfoPanel";
            _panel = clone.GetComponent<ActionMenuInformation>();
            if (_panel == null)
            {
                throw new Exception("clone 上没有 ActionMenuInformation");
            }
            _panel.enabled = false;

            _group = clone.GetComponent<CanvasGroup>();
            if (_group == null)
            {
                _group = clone.AddComponent<CanvasGroup>();
            }
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _group.alpha = 0f;

            RectTransform rect = clone.GetComponent<RectTransform>();
            if (rect != null)
            {
                float scale = MxTuning.Get("NativeEnemyPanelScale", 1f);
                rect.localScale = new Vector3(scale, scale, 1f);
                rect.localRotation = Quaternion.identity;
                PlaceTopLeft(rect, clone.transform, scale);
            }

            HideButtonText();
            BuildInterceptMark(clone.transform);
            HidePath(clone.transform, "Information01/GuideButton");
            HidePath(clone.transform, "Information01/Text_Close");
            HidePath(clone.transform, "Information02/GuideButton");
            HidePath(clone.transform, "Information02/Text_Close");
            clone.SetActive(false);
        }

        /// <summary>
        /// 固定贴屏幕左上角。CanvasScaler 走 ScaleWithScreenSize（参考 1920×1080），画布坐标全在
        /// 参考分辨率空间里，所以这里只写参考像素边距，换任何分辨率都按同一比例缩放，不会出现
        /// 「1920 下正确、2560 下跑出屏幕」。
        /// 对齐基准取 Information02（560×588，真正可见的那块）：根对象只有 524×63，子节点是溢出画的，
        /// 拿根矩形对齐会算偏。
        /// </summary>
        private static void PlaceTopLeft(RectTransform rect, Transform root, float scale)
        {
            float marginX = MxTuning.Get("NativeEnemyPanelMarginX", 24f);
            float marginY = MxTuning.Get("NativeEnemyPanelMarginY", 30f);

            RectTransform content = root.Find("Information02") as RectTransform;
            Vector2 offset = Vector2.zero;
            Vector2 size = new Vector2(560f, 588f);
            if (content != null)
            {
                offset = content.anchoredPosition;
                size = content.sizeDelta;
                if (size.x < 1f || size.y < 1f)
                {
                    size = content.rect.size;
                }
            }
            offset *= scale;
            size *= scale;

            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(
                marginX + size.x * 0.5f - offset.x,
                -marginY - size.y * 0.5f - offset.y);
        }

        private static void HidePath(Transform root, string path)
        {
            try
            {
                Transform t = root.Find(path);
                if (t != null)
                {
                    t.gameObject.SetActive(false);
                }
            }
            catch (Exception)
            {
            }
        }

        private static void HideButtonText()
        {
            try
            {
                if (_buttonTextField == null)
                {
                    _buttonTextField = AccessTools.Field(typeof(ActionMenuInformation), "_buttonText");
                }
                if (_buttonTextField == null)
                {
                    return;
                }
                TextMeshProUGUI[] buttons = _buttonTextField.GetValue(_panel) as TextMeshProUGUI[];
                if (buttons == null)
                {
                    return;
                }
                for (int i = 0; i < buttons.Length; i++)
                {
                    if (buttons[i] != null)
                    {
                        buttons[i].gameObject.SetActive(false);
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// 右列「距离 / 状态」下面还空着一格（实测 Information02 里 Distance 在 (167,-40)、
        /// Status 在 (167,-132)，再往下到面板底沿约 -294 都没东西），把「迎」放那儿。
        /// 克隆 Text_Name 而不是新建 TMP：字体、材质、描边都继承当前语言的 UI 设置，
        /// 换语言也不会变豆腐字。克隆对象不在 _name 数组里，原版 SetText 不会覆盖它。
        ///
        /// 坐标全部写的是 CanvasScaler 参考分辨率空间的像素（1920×1080，跟
        /// <see cref="CopyScaler"/> 复制来的原版画布设置一致），不是物理像素；
        /// 对象又挂在 NativeEnemyPanelScale 的缩放根下面，所以换分辨率、改面板缩放
        /// 都会整体等比跟着走，不会出现 1080p 对、4K 跑位。
        /// </summary>
        private static void BuildInterceptMark(Transform root)
        {
            try
            {
                Transform info2 = root.Find("Information02");
                Transform nameT = info2 == null ? null : info2.Find("Text_Name");
                if (nameT == null)
                {
                    return;
                }
                GameObject go = UnityEngine.Object.Instantiate(nameT.gameObject, info2, false);
                go.name = "MMXR_InterceptMark";
                _mark = go.GetComponent<TextMeshProUGUI>();
                if (_mark == null)
                {
                    UnityEngine.Object.Destroy(go);
                    return;
                }
                // 本地化组件会在切语言时把 text 改成某个 key，这里要的是固定一个「迎」字
                MonoBehaviour[] behaviours = go.GetComponents<MonoBehaviour>();
                for (int i = 0; i < behaviours.Length; i++)
                {
                    MonoBehaviour mb = behaviours[i];
                    if (mb != null && mb != _mark && mb.GetType().Name == "LocalizeText")
                    {
                        mb.enabled = false;
                    }
                }
                RectTransform rt = go.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0.5f, 0.5f);
                    rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.anchoredPosition = new Vector2(167f, -238f);
                    rt.sizeDelta = new Vector2(140f, 90f);
                }
                _mark.text = "迎";
                _mark.alignment = TextAlignmentOptions.Center;
                _mark.enableAutoSizing = false;
                _mark.fontSize = 21f;
                _mark.color = new Color(1f, 0.62f, 0.15f, 1f);
                go.SetActive(false);
            }
            catch (Exception e)
            {
                MxLog.W("迎击标记创建失败：" + e.Message);
            }
        }

        /// <summary>
        /// 原版面板里那五根耐性条的图标边长，单位是 CanvasScaler 参考空间像素（面板 560×588）。
        /// 取的是克隆面板上 _iconBlue[0] 的实际尺寸，所以跟当前 prefab、当前面板缩放完全一致；
        /// 取不到返回 0，调用方自己兜底。给面板外面的叠加层（血量条 + 招式属性图标）对齐用。
        /// </summary>
        internal static float AttrIconDesignSize()
        {
            try
            {
                if (_panel == null)
                {
                    return 0f;
                }
                if (_iconBlueField == null)
                {
                    _iconBlueField = AccessTools.Field(typeof(ActionMenuInformation), "_iconBlue");
                }
                if (_iconBlueField == null)
                {
                    return 0f;
                }
                Image[] icons = _iconBlueField.GetValue(_panel) as Image[];
                if (icons == null || icons.Length == 0 || icons[0] == null)
                {
                    return 0f;
                }
                RectTransform rt = icons[0].rectTransform;
                if (rt == null)
                {
                    return 0f;
                }
                float h = Mathf.Max(rt.rect.height, rt.rect.width);
                return h > 1f ? h : 0f;
            }
            catch (Exception)
            {
                return 0f;
            }
        }

        private static FieldInfo _iconBlueField;

        /// <summary>
        /// 判定「这个敌人的招式里有没有能迎击的」：六个 act 槽逐个查 masterdata，
        /// 只看原版字段 <c>Interceptable</c>。口径与原版完全一致——原版 <c>enemyAct</c> 里
        /// <c>_interceptable = 1</c> 的那 31 条，不加任何 Mod 侧的放行特例。
        /// </summary>
        private static void UpdateInterceptMark(EnemyEntity entity)
        {
            if (_mark == null)
            {
                return;
            }
            bool has = false;
            try
            {
                MmEnemy.Param md = entity == null ? null : entity.MasterData;
                if (md != null)
                {
                    IReadOnlyList<string> ids = md.EnemyActIds;
                    for (int i = 0; i < ids.Count; i++)
                    {
                        string id = ids[i];
                        if (string.IsNullOrEmpty(id))
                        {
                            continue;
                        }
                        MmEnemyAct.Param act = Singleton<MasterManager>.Instance.EnemyActs.Find(id);
                        if (act != null && act.Interceptable)
                        {
                            has = true;
                            break;
                        }
                    }
                }
            }
            catch (Exception)
            {
            }
            if (_mark.gameObject.activeSelf != has)
            {
                _mark.gameObject.SetActive(has);
            }
        }

        private static ActionMenuInformation FindSource()
        {
            ActionMenuInformation template = null;
            ActionMenuInformation active = null;
            ActionMenuInformation fallback = null;
            try
            {
                ActionMenuInformation[] infos = Resources.FindObjectsOfTypeAll<ActionMenuInformation>();
                for (int i = 0; i < infos.Length; i++)
                {
                    ActionMenuInformation info = infos[i];
                    if (info == null || !info.gameObject.scene.IsValid() || FindCanvas(info.transform) == null)
                    {
                        continue;
                    }
                    if (fallback == null)
                    {
                        fallback = info;
                    }
                    string path = PathOf(info.transform);
                    if (path.Contains("Aiming(Clone)"))
                    {
                        active = info;
                    }
                    else if (path.Contains("/Aiming/"))
                    {
                        template = info;
                    }
                }
                _aimingPanel = active;
                _aimingGroup = active == null ? null : FindCanvasGroup(active.transform);
                if (template != null)
                {
                    return template;
                }
                if (active != null)
                {
                    return active;
                }
                if (fallback != null)
                {
                    return fallback;
                }
            }
            catch (Exception)
            {
            }

            try
            {
                if (_infoField == null)
                {
                    _infoField = AccessTools.Field(typeof(ActionMenuRoot), "_InformationComponent");
                }
                ActionMenuRoot[] roots = Resources.FindObjectsOfTypeAll<ActionMenuRoot>();
                for (int i = 0; i < roots.Length; i++)
                {
                    ActionMenuRoot root = roots[i];
                    if (root == null || !root.gameObject.scene.IsValid())
                    {
                        continue;
                    }
                    ActionMenuInformation info = _infoField == null ? null : _infoField.GetValue(root) as ActionMenuInformation;
                    if (info != null)
                    {
                        return info;
                    }
                }
            }
            catch (Exception)
            {
            }

            return null;
        }

        private static Canvas FindCanvas(Transform t)
        {
            while (t != null)
            {
                Canvas c = t.GetComponent<Canvas>();
                if (c != null)
                {
                    return c;
                }
                t = t.parent;
            }
            return null;
        }

        private static CanvasGroup FindCanvasGroup(Transform t)
        {
            while (t != null)
            {
                CanvasGroup g = t.GetComponent<CanvasGroup>();
                if (g != null)
                {
                    return g;
                }
                t = t.parent;
            }
            return null;
        }

        private static void CopyScaler(Canvas sourceCanvas, CanvasScaler dst)
        {
            CanvasScaler src = null;
            if (sourceCanvas != null)
            {
                src = sourceCanvas.GetComponent<CanvasScaler>();
            }
            if (src != null)
            {
                dst.uiScaleMode = src.uiScaleMode;
                dst.referenceResolution = src.referenceResolution;
                dst.screenMatchMode = src.screenMatchMode;
                dst.matchWidthOrHeight = src.matchWidthOrHeight;
                dst.referencePixelsPerUnit = src.referencePixelsPerUnit;
            }
            else
            {
                dst.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                dst.referenceResolution = new Vector2(1920f, 1080f);
                dst.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                dst.matchWidthOrHeight = 0.5f;
                dst.referencePixelsPerUnit = 100f;
            }
        }

        private static string PathOf(Transform t)
        {
            if (t == null)
            {
                return "(null)";
            }
            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }

        private static string PathOfCanvas(ActionMenuInformation source)
        {
            Canvas c = FindCanvas(source.transform);
            return c == null ? "(none)" : PathOf(c.transform);
        }

        internal static void Reset()
        {
            _target = null;
            _targetAlpha = 0f;
            _alpha = 0f;
            if (_root != null)
            {
                UnityEngine.Object.Destroy(_root);
            }
            _root = null;
            _panel = null;
            _group = null;
            _mark = null;
            _source = null;
            _aimingPanel = null;
            _aimingGroup = null;
            _nextAcquire = 0f;
            _nextAimScan = 0f;
            _nextRefresh = 0f;
        }
    }
}
