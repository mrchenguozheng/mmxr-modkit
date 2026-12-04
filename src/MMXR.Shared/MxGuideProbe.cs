using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace MMXR.Shared
{
    /// <summary>
    /// 试验件：把游戏「控制器導覽」页（Canvas/TitleMain/Option/Option_Controller/ControllerImageSteam）
    /// 整块挂进 MMXR 自建的 Canvas。
    /// 两条路：① 直接 Clone（只在标题菜单能取到源，跨场景后字体图集会掉字）；
    ///         ② 在标题菜单 Bake 成一张贴图再显示（不依赖游戏的字体与图集，进游戏后照常显示）。
    /// 只由 bridge 的 invoke 调（invoke MMXR.Shared.MxGuideProbe Toggle / Bake），不占热键。
    /// </summary>
    public static class MxGuideProbe
    {
        private const string SourcePath = "Canvas/TitleMain/Option/Option_Controller/ControllerImageSteam";

        private static GameObject _root;
        private static GameObject _page;
        private static GameObject _bakedView;
        private static Texture2D _baked;

        private sealed class Runner : MonoBehaviour
        {
            internal IEnumerator Bake()
            {
                // CanvasScaler 要等一帧才算好 scaleFactor，首批就直接量会量成 1 倍（页面会被放大裁掉）
                yield return null;
                Canvas.ForceUpdateCanvases();
                yield return new WaitForEndOfFrame();
                MxGuideProbe.DoBake();
            }
        }

        /// <summary>在标题菜单调：把当前这页整块截成一张贴图，之后不依赖游戏的字体与图集。</summary>
        public static void Bake()
        {
            if (_page == null) { Build(); }
            if (_page == null) { return; }
            Runner r = _root.AddComponent<Runner>();
            r.StartCoroutine(r.Bake());
        }

        public static void Toggle()
        {
            if (_page == null && _bakedView == null)
            {
                Build();
                return;
            }
            SetVisible(!_root.activeSelf);
        }

        public static void SetVisible(bool on)
        {
            if (_root == null) { return; }
            _root.SetActive(on);
            MxLog.I("导览实验：显示=" + on);
        }

        private static void Build()
        {
            Transform src = FindByPath(SourcePath);
            if (src == null)
            {
                // 标题菜单没加载时再找一次不到就报出来，方便判断「是不是只有标题菜单才有」
                MxLog.W("导览实验：找不到 " + SourcePath);
                return;
            }

            CreateRoot();

            _page = UnityEngine.Object.Instantiate(src.gameObject, _root.transform, false);
            _page.name = "GuidePage";
            _page.SetActive(true);

            RectTransform prt = (RectTransform)_page.transform;
            prt.anchorMin = new Vector2(0.5f, 0.5f);
            prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.anchoredPosition = Vector2.zero;
            prt.localScale = Vector3.one;

            CanvasGroup cg = _page.GetComponent<CanvasGroup>();
            if (cg != null) { cg.alpha = 1f; cg.blocksRaycasts = false; cg.interactable = false; }

            MxLog.I("导览实验：克隆完成 " + Describe(_page.transform));
        }

        private static void CreateRoot()
        {
            _root = new GameObject("MMXR.GuideProbe");
            UnityEngine.Object.DontDestroyOnLoad(_root);

            Canvas canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 950;

            CanvasScaler scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            CanvasGroup group = _root.AddComponent<CanvasGroup>();
            group.alpha = 1f;
            group.blocksRaycasts = false;
            group.interactable = false;

            GameObject bg = new GameObject("Backdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bg.transform.SetParent(_root.transform, false);
            RectTransform brt = (RectTransform)bg.transform;
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.one;
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            bg.GetComponent<Image>().color = new Color(0.02f, 0.02f, 0.03f, 0.94f);
        }

        /// <summary>把当前活着的克隆按屏幕像素裁出来，存成一张自己的 Texture2D，再关掉活对象。</summary>
        internal static void DoBake()
        {
            if (_page == null) { return; }

            RectTransform prt = (RectTransform)_page.transform;
            float sf = _root.GetComponent<Canvas>().scaleFactor;

            // 这一页的内容（手柄图、键列）比它自己的 rect 还大，按所有 Image 的实际外框量，
            // 只量 rect 会把上下的标签裁掉。
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            Vector3[] corner = new Vector3[4];
            foreach (Image img in _page.GetComponentsInChildren<Image>(true))
            {
                RectTransform rt = img.rectTransform;
                if (rt.rect.width < 1f || rt.rect.height < 1f) { continue; }
                rt.GetWorldCorners(corner);
                for (int i = 0; i < 4; i++)
                {
                    if (corner[i].x < minX) { minX = corner[i].x; }
                    if (corner[i].y < minY) { minY = corner[i].y; }
                    if (corner[i].x > maxX) { maxX = corner[i].x; }
                    if (corner[i].y > maxY) { maxY = corner[i].y; }
                }
            }
            // 文字框比图还靠外（最下面那行标签就是），一并算进外框
            foreach (TMPro.TextMeshProUGUI tmp in _page.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true))
            {
                if (string.IsNullOrEmpty(tmp.text)) { continue; }
                RectTransform rt = tmp.rectTransform;
                rt.GetWorldCorners(corner);
                for (int i = 0; i < 4; i++)
                {
                    if (corner[i].x < minX) { minX = corner[i].x; }
                    if (corner[i].y < minY) { minY = corner[i].y; }
                    if (corner[i].x > maxX) { maxX = corner[i].x; }
                    if (corner[i].y > maxY) { maxY = corner[i].y; }
                }
            }
            if (minX > maxX) { minX = prt.rect.xMin; maxX = prt.rect.xMax; minY = prt.rect.yMin; maxY = prt.rect.yMax; }

            // 最下面一行（L 上一頁/砲塔左旋轉）画在键列图外框之外，这里留一点余量再裁
            const float Pad = 30f;
            minX -= Pad; minY -= Pad; maxX += Pad; maxY += Pad;

            int w = Mathf.RoundToInt(maxX - minX);
            int h = Mathf.RoundToInt(maxY - minY);
            int x = Mathf.Clamp(Mathf.RoundToInt(minX), 0, Screen.width - 1);
            int y = Mathf.Clamp(Mathf.RoundToInt(Screen.height - maxY), 0, Screen.height - 1);
            w = Mathf.Clamp(w, 1, Screen.width - x);
            h = Mathf.Clamp(h, 1, Screen.height - y);

            Texture2D full = CaptureScreen();
            if (full == null) { return; }

            _baked = new Texture2D(w, h, TextureFormat.RGBA32, false);
            _baked.SetPixels(full.GetPixels(x, y, w, h));
            _baked.Apply();
            _baked.name = "MMXR.GuidePage.Baked";
            UnityEngine.Object.Destroy(full);

            UnityEngine.Object.Destroy(_page);
            _page = null;

            BuildBakedView(w, h, sf);
            MxLog.I("导览实验：烘图完成 " + w + "x" + h + "（屏幕 " + Screen.width + "x" + Screen.height + "）");
        }

        private static void BuildBakedView(int w, int h, float sf)
        {
            if (_bakedView != null) { UnityEngine.Object.Destroy(_bakedView); }

            _bakedView = new GameObject("GuideBaked", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            _bakedView.transform.SetParent(_root.transform, false);

            if (sf <= 0.01f) { sf = 1f; }

            RectTransform rt = (RectTransform)_bakedView.transform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w / sf, h / sf);
            rt.anchoredPosition = Vector2.zero;

            Image img = _bakedView.GetComponent<Image>();
            img.sprite = Sprite.Create(_baked, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f);
            img.type = Image.Type.Simple;
            img.preserveAspect = false;
        }

        /// <summary>共享库没引用 ScreenCaptureModule，这里反射调一次。</summary>
        private static Texture2D CaptureScreen()
        {
            Type t = Type.GetType("UnityEngine.ScreenCapture, UnityEngine.ScreenCaptureModule");
            if (t == null)
            {
                foreach (System.Reflection.Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    t = a.GetType("UnityEngine.ScreenCapture", false);
                    if (t != null) { break; }
                }
            }
            if (t == null) { MxLog.W("导览实验：拿不到 ScreenCapture"); return null; }

            System.Reflection.MethodInfo m = t.GetMethod("CaptureScreenshotAsTexture", Type.EmptyTypes);
            if (m == null) { MxLog.W("导览实验：ScreenCapture 没有 CaptureScreenshotAsTexture"); return null; }
            return m.Invoke(null, null) as Texture2D;
        }

        private static string Describe(Transform t)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(t.name).Append(" ").Append(((RectTransform)t).rect.width).Append("x").Append(((RectTransform)t).rect.height);
            int images = 0, texts = 0;
            foreach (Image i in t.GetComponentsInChildren<Image>(true)) { if (i.sprite != null) { images++; } }
            foreach (TMPro.TextMeshProUGUI x in t.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true)) { if (!string.IsNullOrEmpty(x.text)) { texts++; } }
            sb.Append(" 图=").Append(images).Append(" 文=").Append(texts);
            return sb.ToString();
        }

        private static Transform FindByPath(string path)
        {
            Transform best = null;
            foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (t == null) { continue; }
                if (!string.Equals(PathOf(t), path, StringComparison.OrdinalIgnoreCase)) { continue; }
                // 同一个路径可能在标题 Canvas 和被销毁的副本里各有一份，只认还在场景里的
                if (t.gameObject.scene.IsValid()) { best = t; }
            }
            return best;
        }

        private static string PathOf(Transform t)
        {
            StringBuilder sb = new StringBuilder(t.name);
            for (Transform p = t.parent; p != null; p = p.parent) { sb.Insert(0, p.name + "/"); }
            return sb.ToString();
        }
    }
}
