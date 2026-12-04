using System;
using System.Collections.Generic;
using System.Text;
using Mm24f.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 把原版底部键位条（<see cref="ButtonGuide"/> 的 FieldCommand/ButtonGuideField_Left）
    /// 复制一条出来，用来挂插件自己的快捷键，观感与游戏原生提示完全一致。
    ///
    /// 不直接改原对象：那条是 <see cref="FieldCommandGuide"/> 的私有字段，每帧按战斗/场景状态整条重写，
    /// 抢过来只会被覆盖。所以复制后禁用副本上的 ButtonGuide 组件，格子里的 TMP 全部自己写。
    ///
    /// 显隐直接抄游戏自己的判据：原版那条根节点（FieldCommand）什么时候隐藏，我们就什么时候隐藏，
    /// 不再自己拼 IsUserControlLocked / ActionMenu.IsOpened 那一串条件。
    /// </summary>
    internal static class NativeKeyBar
    {
        private const float AcquireInterval = 3f;

        /// <summary>要显示哪些插件键、用什么标签。按这个顺序取，最多 MaxSlots 条。</summary>
        private static readonly string[] Order =
        {
            "center.panel",
            "keypanel.panel",
            "unitinfo.mode",
            "photomode.toggle",
            "logview.history",
            "aggro.freeze"
        };

        private static readonly string[] Labels =
        {
            "快捷鍵",
            "按鍵圖",
            "資訊顯示",
            "拍照模式",
            "日誌",
            "警戒抑制"
        };

        private const int MaxSlots = 6;

        private class Slot
        {
            public GameObject Root;
            public TextMeshProUGUI Key;
            public TextMeshProUGUI Label;
            public GameObject Sub;
            public LocalizeFontAssetSwap KeyFont;
            public LocalizeFontAssetSwap LabelFont;
        }

        private static ButtonGuide _template;
        private static CanvasGroup _group;
        private static GameObject _bar;
        private static RectTransform _barRect;
        private static TMP_FontAsset _refKeyFont;
        private static Material _refKeyMaterial;
        private static float _refKeySize;
        private static Color _refKeyColor;
        private static Sprite _refCapSprite;
        private static TMP_FontAsset _refLabelFont;
        private static Material _refLabelMaterial;
        private static float _refLabelSize;
        private static Color _refLabelColor;
        private static readonly List<Slot> _slots = new List<Slot>();
        private static float _nextAcquire;
        private static bool _warned;
        private static string _signature;

        internal static void Tick()
        {
            if (!EnsureBar())
            {
                return;
            }
            RefreshContent();
            UpdateVisibility();
        }

        private static bool EnsureBar()
        {
            if (_bar != null)
            {
                return true;
            }
            if (Time.unscaledTime < _nextAcquire)
            {
                return false;
            }
            _nextAcquire = Time.unscaledTime + AcquireInterval;

            ButtonGuide src = FindTemplate();
            if (src == null)
            {
                if (!_warned)
                {
                    _warned = true;
                    MxLog.W("插件键位条 未找到原版 ButtonGuideField，暂不显示");
                }
                return false;
            }
            _template = src;
            try
            {
                Build(src);
                MxLog.I("插件键位条 已挂载 源=" + PathOf(src.transform));
                return true;
            }
            catch (Exception e)
            {
                MxLog.E("插件键位条 创建失败：" + e);
                _bar = null;
                return false;
            }
        }

        private static void Build(ButtonGuide source)
        {
            // 先把「正在跑的那一格」的贴图/字体/字号抄下来：prefab 里的默认值和运行时值不一样
            // （图标在运行时才被换成 Steam 那套圆形键帽，字体也是运行时换上去的），照 prefab 抄会得到方框+错字。
            CaptureReference(source);

            // 直接挂在原条的父节点下：原条在 Canvas - Perspective（ScreenSpaceCamera）里，
            // 自建 ScreenSpaceOverlay 画布会换一套坐标系，字号与位置都对不上。
            // 顺带白拿一条门控：原版那条被 FieldCommandGuide 整条关掉时，我们跟着一起消失。
            _bar = UnityEngine.Object.Instantiate(source.gameObject, source.transform.parent, false);
            _bar.name = "MMXR_KeyBar";
            _bar.transform.SetAsLastSibling();
            _bar.SetActive(true);

            ButtonGuide guide = _bar.GetComponent<ButtonGuide>();
            if (guide != null)
            {
                // 副本不用它的 InitializeElement / SetPlatformImage，格子内容全部自己写
                guide.enabled = false;
            }

            _group = _bar.GetComponent<CanvasGroup>();
            if (_group == null)
            {
                _group = _bar.AddComponent<CanvasGroup>();
            }
            _group.alpha = 1f;
            _group.blocksRaycasts = false;

            _barRect = _bar.GetComponent<RectTransform>();
            RectTransform srcRect = source.GetComponent<RectTransform>();
            if (_barRect != null && srcRect != null)
            {
                // 锚点、轴心照抄原条，只往上抬一条的高度 + 间距，保证两条永远左对齐、样式一致
                _barRect.anchorMin = srcRect.anchorMin;
                _barRect.anchorMax = srcRect.anchorMax;
                _barRect.pivot = srcRect.pivot;
                _barRect.localScale = srcRect.localScale;
                _barRect.localRotation = srcRect.localRotation;
                float lift = srcRect.rect.height * Mathf.Abs(srcRect.localScale.y)
                    + MxTuning.Get("NativeKeyBarGap", 10f);
                _barRect.anchoredPosition = srcRect.anchoredPosition + new Vector2(0f, lift);
            }

            HorizontalLayoutGroup hlg = _bar.GetComponent<HorizontalLayoutGroup>();
            if (hlg != null)
            {
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
            }
            ContentSizeFitter fitter = _bar.GetComponent<ContentSizeFitter>();
            if (fitter != null)
            {
                fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }

            _slots.Clear();
            CollectSlots(_bar.transform);
            if (_slots.Count == 0)
            {
                throw new Exception("原版键位条里没有 Button_NN 格子");
            }
            Diag(source);
            _signature = null;
        }

        /// <summary>
        /// 本机调试才跑的挂载诊断：打原版那一格与我们副本的字体/材质/字号/矩形/文本。
        /// 标了 [Conditional("DEBUG")]，Release 构建里调用点整条消失（deploy 默认就是 Release）。
        /// 这段是选模板选错、字形不对时唯一能一眼看出问题的地方，留着比事后重写划算。
        /// </summary>
        [System.Diagnostics.Conditional("DEBUG")]
        private static void Diag(ButtonGuide source)
        {
            try
            {
                Transform rf = source.transform.childCount > 0 ? source.transform.GetChild(0) : null;
                TextMeshProUGUI refLabel = rf == null ? null : rf.Find("Text_Content")?.GetComponent<TextMeshProUGUI>();
                TextMeshProUGUI refKey = rf == null ? null : rf.Find("ButtonIcon/Button/Text_Button")?.GetComponent<TextMeshProUGUI>();
                Dump("原版标签", refLabel);
                Dump("原版键", refKey);
                Dump("副本标签", _slots[0].Label);
                Dump("副本键", _slots[0].Key);
            }
            catch (Exception e)
            {
                MxLog.W("键位条诊断失败：" + e.Message);
            }
        }

        [System.Diagnostics.Conditional("DEBUG")]
        private static void Dump(string tag, TextMeshProUGUI t)
        {
            if (t == null)
            {
                MxLog.D(tag + " = null");
                return;
            }
            MxLog.D(tag + " font=" + (t.font == null ? "null" : t.font.name)
                + " mat=" + (t.fontSharedMaterial == null ? "null" : t.fontSharedMaterial.name)
                + " size=" + t.fontSize
                + " scale=" + t.rectTransform.lossyScale
                + " rect=" + t.rectTransform.rect
                + " text=" + t.text);
        }

        /// <summary>抄原版第一个格子的运行时外观：键帽贴图、字体、字号、颜色。</summary>
        private static void CaptureReference(ButtonGuide source)
        {
            Transform first = source.transform.childCount > 0 ? source.transform.GetChild(0) : null;
            if (first == null)
            {
                return;
            }
            Transform cap = first.Find("ButtonIcon/Button");
            if (cap != null)
            {
                Image img = cap.GetComponent<Image>();
                if (img != null)
                {
                    _refCapSprite = img.sprite;
                }
            }
            Transform key = first.Find("ButtonIcon/Button/Text_Button");
            if (key != null)
            {
                TextMeshProUGUI t = key.GetComponent<TextMeshProUGUI>();
                if (t != null)
                {
                    _refKeyFont = t.font;
                    _refKeyMaterial = t.fontSharedMaterial;
                    _refKeySize = t.fontSize;
                    _refKeyColor = t.color;
                }
            }
            Transform label = first.Find("Text_Content");
            if (label != null)
            {
                TextMeshProUGUI t = label.GetComponent<TextMeshProUGUI>();
                if (t != null)
                {
                    _refLabelFont = t.font;
                    _refLabelMaterial = t.fontSharedMaterial;
                    _refLabelSize = t.fontSize;
                    _refLabelColor = t.color;
                }
            }
            // 共享库的 F1 面板要用同一套字体与键帽，抄到的外观从这里递过去
            MxNativeUi.Provide(_refLabelFont, _refLabelMaterial, _refKeyFont, _refKeyMaterial, _refCapSprite);
        }

        private static void BindFont(TextMeshProUGUI text, TMP_FontAsset font, Material material)
        {
            if (text == null || font == null)
            {
                return;
            }
            try
            {
                text.font = font;
                if (material != null)
                {
                    text.fontSharedMaterial = material;
                }
                text.UpdateFontAsset();
                text.ForceMeshUpdate();
            }
            catch (Exception)
            {
            }
        }

        private static void CollectSlots(Transform bar)
        {
            for (int i = 0; i < bar.childCount; i++)
            {
                Transform child = bar.GetChild(i);
                if (!child.name.StartsWith("Button_", StringComparison.Ordinal))
                {
                    continue;
                }
                Slot slot = MakeSlot(child.gameObject);
                if (slot != null)
                {
                    _slots.Add(slot);
                }
            }
        }

        private static Sprite _capSprite;

        /// <summary>
        /// 方形键帽：原版运行时那套是 Steam 的圆形胶囊，插件这条按用户要求改成偏方的，
        /// 与底部原生手柄提示（主選單那种方块）同一种观感。
        /// 64×64 九宫格，border 20：宽键（F12）拉伸时圆角不变形。
        /// </summary>
        private static Sprite CapSprite()
        {
            if (_capSprite != null)
            {
                return _capSprite;
            }

            const int size = 64;
            const int radius = 6;
            const int border = 4;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.name = "MMXR_SquareCap";

            Color fill = new Color(0.10f, 0.11f, 0.09f, 0.96f);
            Color edge = new Color(0.84f, 0.76f, 0.42f, 1f);
            Color clear = new Color(0f, 0f, 0f, 0f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Min(x, size - 1 - x);
                    float dy = Mathf.Min(y, size - 1 - y);
                    float d;
                    if (dx < radius && dy < radius)
                    {
                        float ex = radius - dx;
                        float ey = radius - dy;
                        d = radius - Mathf.Sqrt(ex * ex + ey * ey);
                    }
                    else
                    {
                        d = Mathf.Min(dx, dy);
                    }

                    if (d < 0.5f)
                    {
                        tex.SetPixel(x, y, clear);
                    }
                    else if (d < border)
                    {
                        tex.SetPixel(x, y, edge);
                    }
                    else
                    {
                        tex.SetPixel(x, y, fill);
                    }
                }
            }

            tex.Apply(false, false);
            _capSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius + 2f, radius + 2f, radius + 2f, radius + 2f));
            _capSprite.name = "MMXR_SquareCap";
            return _capSprite;
        }

        private static Slot MakeSlot(GameObject go)
        {            Transform icon = go.transform.Find("ButtonIcon");
            Transform key = icon == null ? null : icon.Find("Button/Text_Button");
            Transform label = go.transform.Find("Text_Content");
            if (key == null || label == null)
            {
                return null;
            }
            Slot slot = new Slot();
            slot.Root = go;
            slot.Key = key.GetComponent<TextMeshProUGUI>();
            slot.Label = label.GetComponent<TextMeshProUGUI>();
            slot.Sub = icon.Find("Button/ButtonSub") == null ? null : icon.Find("Button/ButtonSub").gameObject;
            Hide(icon, "Text_Press");
            if (slot.Sub != null)
            {
                slot.Sub.SetActive(false);
            }

            Image cap = icon.Find("Button") == null ? null : icon.Find("Button").GetComponent<Image>();
            if (cap != null)
            {
                Sprite square = CapSprite();
                if (square != null)
                {
                    // 方形九宫格替掉原版圆胶囊：宽键拉伸时只拉中间，圆角保持
                    cap.sprite = square;
                    cap.type = Image.Type.Sliced;
                    cap.preserveAspect = false;
                }
                else if (_refCapSprite != null)
                {
                    cap.sprite = _refCapSprite;
                }
            }

            slot.KeyFont = slot.Key == null ? null : slot.Key.GetComponent<LocalizeFontAssetSwap>();
            slot.LabelFont = slot.Label == null ? null : slot.Label.GetComponent<LocalizeFontAssetSwap>();
            // 组件留着会在它自己的时机再换一次字体（就是会换坏的那条路径），外观已经钉死，停掉
            if (slot.KeyFont != null)
            {
                slot.KeyFont.enabled = false;
            }
            if (slot.LabelFont != null)
            {
                slot.LabelFont.enabled = false;
            }

            if (slot.Key != null)
            {
                BindFont(slot.Key, _refKeyFont, _refKeyMaterial);
                if (_refKeySize > 0f)
                {
                    slot.Key.fontSize = _refKeySize;
                }
                slot.Key.color = _refKeyColor;
                slot.Key.enableAutoSizing = false;
                // RectTransform 是左锚的，改宽度会把字往右推、压到标签上，先归中
                RectTransform kr = slot.Key.rectTransform;
                if (kr != null)
                {
                    kr.anchorMin = new Vector2(0.5f, 0.5f);
                    kr.anchorMax = new Vector2(0.5f, 0.5f);
                    kr.pivot = new Vector2(0.5f, 0.5f);
                    kr.anchoredPosition = Vector2.zero;
                    kr.sizeDelta = new Vector2(54f, 60f);
                }
            }
            if (slot.Label != null)
            {
                BindFont(slot.Label, _refLabelFont, _refLabelMaterial);
                if (_refLabelSize > 0f)
                {
                    slot.Label.fontSize = _refLabelSize;
                }
                slot.Label.color = _refLabelColor;
            }
            return slot;
        }

        private static void RefreshContent()
        {
            if (_bar == null)
            {
                return;
            }
            List<string> keys = new List<string>();
            List<string> labels = new List<string>();
            SoundContent(keys, labels);

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < keys.Count; i++)
            {
                sb.Append(keys[i]).Append('|').Append(labels[i]).Append(';');
            }
            string sig = sb.ToString();
            if (sig == _signature)
            {
                return;
            }
            _signature = sig;

            EnsureSlots(keys.Count);
            for (int i = 0; i < _slots.Count; i++)
            {
                Slot slot = _slots[i];
                bool on = i < keys.Count;
                if (slot.Root.activeSelf != on)
                {
                    slot.Root.SetActive(on);
                }
                if (!on)
                {
                    continue;
                }
                if (slot.Key != null)
                {
                    slot.Key.text = keys[i];
                }
                if (slot.Label != null)
                {
                    slot.Label.text = labels[i];
                }
            }
            if (_barRect != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_barRect);
            }
        }

        private static void SoundContent(List<string> keys, List<string> labels)
        {
            for (int i = 0; i < Order.Length && keys.Count < MaxSlots; i++)
            {
                string key = MxHotkey.Describe(Order[i]);
                if (string.IsNullOrEmpty(key) || key == "?" || key == "None")
                {
                    continue;
                }
                keys.Add(ShortKey(key));
                labels.Add(Labels[i]);
            }
        }

        /// <summary>F1 这种短键名保持原样；KeyCode 里没有别的长名字，留个兜底截断。</summary>
        private static string ShortKey(string key)
        {
            return key.Length > 4 ? key.Substring(0, 4) : key;
        }

        private static void EnsureSlots(int need)
        {
            while (_slots.Count < need && _slots.Count > 0)
            {
                GameObject copy = UnityEngine.Object.Instantiate(_slots[0].Root, _slots[0].Root.transform.parent, false);
                copy.name = "Button_MMXR_" + _slots.Count;
                copy.SetActive(true);
                Slot slot = MakeSlot(copy);
                if (slot == null)
                {
                    UnityEngine.Object.Destroy(copy);
                    return;
                }
                BindFont(slot.Key, _refKeyFont, _refKeyMaterial);
                BindFont(slot.Label, _refLabelFont, _refLabelMaterial);
                _slots.Add(slot);
            }
        }

        private static void UpdateVisibility()
        {
            if (_group == null)
            {
                return;
            }
            // 场景态（战斗/菜单/锁操作）由父节点继承而来：原版那条隐藏，我们跟着隐藏
            bool show = !MxUiGate.Hidden && MxTuning.Get("NativeKeyBar", 1f) > 0.5f;
            float target = show ? 1f : 0f;
            if (!Mathf.Approximately(_group.alpha, target))
            {
                _group.alpha = target;
            }
        }

        private static ButtonGuide FindTemplate()
        {
            try
            {
                ButtonGuide[] all = Resources.FindObjectsOfTypeAll<ButtonGuide>();
                for (int i = 0; i < all.Length; i++)
                {
                    ButtonGuide g = all[i];
                    if (g == null || !g.gameObject.scene.IsValid() || FindCanvas(g.transform) == null)
                    {
                        continue;
                    }
                    if (!g.name.StartsWith("ButtonGuideField", StringComparison.Ordinal))
                    {
                        continue;
                    }
                    // 只认「此刻真的在屏幕上、而且游戏已经往里写过字」的那一条：
                    // 场上有隐藏副本，文本为空、字体还没换过，
                    // 从它那儿抄运行时外观只会抄到占位值（方框键帽 + 无中文字形的字体）。
                    // 注意不要用 lossyScale 判断：原条在 ScreenSpaceCamera 画布下，scale 本来就极小。
                    if (!g.gameObject.activeInHierarchy)
                    {
                        continue;
                    }
                    if (g.transform.childCount == 0)
                    {
                        continue;
                    }
                    Transform labelT = g.transform.GetChild(0).Find("Text_Content");
                    TextMeshProUGUI label = labelT == null ? null : labelT.GetComponent<TextMeshProUGUI>();
                    if (label == null || string.IsNullOrEmpty(label.text))
                    {
                        continue;
                    }
                    return g;
                }
            }
            catch (Exception)
            {
            }
            return null;
        }

        private static void Hide(Transform parent, string path)
        {
            if (parent == null)
            {
                return;
            }
            Transform t = parent.Find(path);
            if (t != null)
            {
                t.gameObject.SetActive(false);
            }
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

        internal static void Reset()
        {
            _template = null;
            _barRect = null;
            _slots.Clear();
            _signature = null;
            _nextAcquire = 0f;
            _group = null;
            if (_bar != null)
            {
                UnityEngine.Object.Destroy(_bar);
            }
            _bar = null;
        }
    }
}
