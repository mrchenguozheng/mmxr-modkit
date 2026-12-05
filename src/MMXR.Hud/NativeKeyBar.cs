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

        /// <summary>
        /// 要显示哪些插件键、用什么标签。按这个顺序取，最多 MaxSlots 条。
        /// 顺序即键位顺序（F1→F8），从左到右读下去就是键号递增；
        /// 只放非调试的开关：日志、诊断、遥测、警戒抑制这些排障键不进这条，免得占着左下角。
        /// 拍照模式内部的快门（F9）与时间档（PageUp/PageDown）只在拍照里有效，也不占这条。
        /// </summary>
        private static readonly string[] Order =
        {
            "center.panel",
            "unitinfo.mode",
            "unitinfo.minimap",
            "headlamp.mode",
            "photomode.toggle",
            "fov.mode",
            "radio.next",
            "radio.toggle"
        };

        private static readonly string[] Labels =
        {
            "快捷键",
            "敌人信息",
            "小地图",
            "车灯",
            "拍照模式",
            "视野",
            "电台切歌",
            "电台开关"
        };

        private const int MaxSlots = 8;

        private class Slot
        {
            public GameObject Root;
            public TextMeshProUGUI Key;
            public TextMeshProUGUI Label;
            public GameObject Sub;
            public LocalizeFontAssetSwap KeyFont;
            public LocalizeFontAssetSwap LabelFont;
            public Text KeyText;
            public Text LabelText;
            public LayoutElement LabelLayout;
        }

        private static ButtonGuide _template;
        private static GameObject _sourceGo;
        private static CanvasGroup _sourceGroup;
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
        private static Font _scFont;
        private static readonly List<Slot> _slots = new List<Slot>();
        private static float _nextAcquire;
        private static float _nextDiag;
        private static bool _warned;
        private static string _signature;
        /// <summary>未经加工的原始格子，缺格子时只从它复制，避免把已加工的文字层再叠一层。</summary>
        private static GameObject _rawSlot;

        internal static void Tick()
        {
            if (!EnsureBar())
            {
                return;
            }
            RefreshContent();
            UpdateVisibility();
            UpdateSongLabel();
        }

        private static bool InMap()
        {
            try
            {
                Mm24f.Core.GameManager gm = Mm24f.Core.Singleton<Mm24f.Core.GameManager>.Instance;
                return gm != null && gm.GetLeaderHumanEntity() != null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool EnsureBar()
        {
            if (_bar != null)
            {
                return true;
            }
            // 原版键位条只在进图后才存在：标题画面里 FindObjectsOfTypeAll 扫全场景要 ~290 ms，
            // 而且找不到模板还会每 3 s 重试一次。进图之前直接不试。
            if (!InMap())
            {
                return false;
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
            _sourceGo = src.gameObject;
            _sourceGroup = src.GetComponent<CanvasGroup>();
            try
            {
                Build(src);
                MxLog.I("插件键位条 已挂载 源=" + PathOf(src.transform));
                return true;
            }
            catch (Exception e)
            {
                MxLog.E("插件键位条 创建失败：" + e.ToString());
                if (_bar != null)
                {
                    UnityEngine.Object.Destroy(_bar);
                }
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
            _rawSlot = CloneRawSlot(_bar.transform);
            CollectSlots(_bar.transform);
            if (_slots.Count == 0)
            {
                throw new Exception("原版键位条里没有 Button_NN 格子");
            }
            Diag(source);
            _signature = null;
            CreateSongLabel();
        }

        private static TextMeshProUGUI _song;
        private static RectTransform _songRect;

        /// <summary>键位条上方那行「电台 · 曲名」，字体与字号抄条里第一个格子。</summary>
        private static void CreateSongLabel()
        {
            if (_song != null || _bar == null || _slots.Count == 0)
            {
                return;
            }
            TextMeshProUGUI refKey = _slots[0].Key != null ? _slots[0].Key : _slots[0].Label;
            GameObject go = new GameObject("MMXR_RadioSong", typeof(RectTransform));
            go.transform.SetParent(_bar.transform.parent, false);
            TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
            if (refKey != null)
            {
                t.font = refKey.font;
                t.fontSharedMaterial = refKey.fontSharedMaterial;
                t.fontSize = refKey.fontSize;
            }
            t.color = new Color(0.88f, 0.9f, 0.94f, 1f);
            t.alignment = TextAlignmentOptions.BottomLeft;
            t.raycastTarget = false;
            t.text = "";
            _songRect = t.rectTransform;
            _songRect.anchorMin = _barRect.anchorMin;
            _songRect.anchorMax = _barRect.anchorMax;
            _songRect.pivot = new Vector2(0f, 0f);
            _songRect.sizeDelta = new Vector2(900f, 44f);
            _song = t;
            go.SetActive(false);
        }

        /// <summary>只在电台有歌在放、且键位条本身可见时才跟着出现。</summary>
        private static void UpdateSongLabel()
        {
            if (_song == null || _songRect == null || _barRect == null)
            {
                return;
            }
            string text = MxRadioLabel.Text;
            bool show = !string.IsNullOrEmpty(text) && _group != null && _group.alpha > 0.01f;
            if (_song.gameObject.activeSelf != show)
            {
                _song.gameObject.SetActive(show);
            }
            if (!show)
            {
                return;
            }
            if (_song.text != text)
            {
                _song.text = text;
            }
            float h = _barRect.rect.height * Mathf.Abs(_barRect.localScale.y);
            _songRect.anchoredPosition = _barRect.anchoredPosition + new Vector2(0f, h + 6f);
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

        /// <summary>系统字库里的简体字体（uGUI Text 用）。</summary>
        private static Font SimplifiedFont()
        {
            if (_scFont != null)
            {
                return _scFont;
            }
            string[] prefer = { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "DengXian", "SimSun" };
            foreach (string name in prefer)
            {
                try
                {
                    _scFont = Font.CreateDynamicFontFromOSFont(name, 24);
                }
                catch (Exception)
                {
                    _scFont = null;
                }
                if (_scFont != null)
                {
                    MxLog.I("键位条 简体字体：" + name);
                    return _scFont;
                }
            }
            MxLog.W("键位条 简体字体：系统字库一个都取不到");
            return null;
        }

        /// <summary>
        /// 原版键位条的 TMP 字体是日文字形（UDShinGoStd），没有「键」「显」这类简体专用字，
        /// 直接写简体会掉成方框。游戏里用 TMP 动态造字体拿不到可用图集（实测整条变方框），
        /// 所以标签改用 uGUI Text + 系统雅黑，键名（F1 这种拉丁字符）仍走原版 TMP。
        /// </summary>
        private static Text MakeLabelText(TextMeshProUGUI tmp)
        {
            if (tmp == null)
            {
                return null;
            }
            Font f = SimplifiedFont();
            if (f == null)
            {
                return null;
            }
            try
            {
                // 不跟 TMP 挤在同一个 GameObject 上：同物体挂两个 Graphic 容易出问题，另起子物体
                GameObject go = new GameObject("MMXR_Label_SC", typeof(RectTransform));
                go.layer = tmp.gameObject.layer;
                RectTransform rt = (RectTransform)go.transform;
                rt.SetParent(tmp.rectTransform, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                rt.localScale = Vector3.one;

                Text lt = go.AddComponent<Text>();
                lt.font = f;
                lt.fontSize = Mathf.Max(12, Mathf.RoundToInt((_refLabelSize > 0f ? _refLabelSize : 22f) * 1.1f));
                lt.color = _refLabelColor;
                lt.alignment = TextAnchor.MiddleLeft;
                lt.horizontalOverflow = HorizontalWrapMode.Overflow;
                lt.verticalOverflow = VerticalWrapMode.Overflow;
                lt.supportRichText = false;
                lt.raycastTarget = false;
                Shadow sh = go.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.9f);
                sh.effectDistance = new Vector2(1f, -1f);
                // TMP 关掉后它在布局里不再报宽度，靠 LayoutElement 把这一格撑到文字实际宽度，
                // 否则所有标签会挤成一串
                LayoutElement le = tmp.GetComponent<LayoutElement>();
                if (le == null)
                {
                    le = tmp.gameObject.AddComponent<LayoutElement>();
                }
                le.minWidth = 40f;
                le.preferredWidth = 88f;
                tmp.enabled = false;
                return lt;
            }
            catch (Exception e)
            {
                MxLog.E("键位条 简体标签创建失败：" + e.ToString());
                return null;
            }
        }


        /// <summary>
        /// 键名（F1 这类）也用 uGUI Text + 系统字体：原版 TMP 的键名在场景切换后会跟着原条换字号，
        /// 「F1」被矩形裁成只剩半个字，且它的字体只有拉丁数字，何必再跟它绑一起。
        /// </summary>
        private static Text MakeKeyText(TextMeshProUGUI tmp)
        {
            if (tmp == null)
            {
                return null;
            }
            Font f = SimplifiedFont();
            if (f == null)
            {
                return null;
            }
            try
            {
                GameObject go = new GameObject("MMXR_Key_SC", typeof(RectTransform));
                go.layer = tmp.gameObject.layer;
                RectTransform rt = (RectTransform)go.transform;
                rt.SetParent(tmp.rectTransform, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                rt.localScale = Vector3.one;

                Text kt = go.AddComponent<Text>();
                kt.font = f;
                kt.fontSize = Mathf.Max(10, Mathf.RoundToInt((_refKeySize > 0f ? _refKeySize : 20f) * 0.9f));
                kt.color = new Color(1f, 0.87f, 0.50f, 1f);
                kt.alignment = TextAnchor.MiddleCenter;
                kt.horizontalOverflow = HorizontalWrapMode.Overflow;
                kt.verticalOverflow = VerticalWrapMode.Overflow;
                kt.supportRichText = false;
                kt.raycastTarget = false;
                kt.fontStyle = FontStyle.Bold;
                Shadow sh = go.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.9f);
                sh.effectDistance = new Vector2(1f, -1f);
                tmp.enabled = false;
                return kt;
            }
            catch (Exception e)
            {
                MxLog.E("键位条 键名文字创建失败：" + e.ToString());
                return null;
            }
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

        /// <summary>把第一个原始格子留一份不加工的副本；后面缺格子只从它复制。</summary>
        private static GameObject CloneRawSlot(Transform bar)
        {
            for (int i = 0; i < bar.childCount; i++)
            {
                Transform child = bar.GetChild(i);
                if (!child.name.StartsWith("Button_", StringComparison.Ordinal))
                {
                    continue;
                }
                GameObject raw = UnityEngine.Object.Instantiate(child.gameObject, bar, false);
                raw.name = "MMXR_RawSlot";
                raw.SetActive(false);
                return raw;
            }
            return null;
        }

        private static Slot MakeSlot(GameObject go)
        {
            Transform icon = go.transform.Find("ButtonIcon");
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

            // 不用任何键帽贴图：底图整块关掉，键名只作为文字显示（用户要求，不画方框）
            Image cap = icon.Find("Button") == null ? null : icon.Find("Button").GetComponent<Image>();
            if (cap != null)
            {
                cap.enabled = false;
            }
            // 圆帽没了，原来给 54 宽的图标位留着会拉出大片空白，收窄到文字宽度附近
            if (icon != null)
            {
                LayoutElement le = icon.GetComponent<LayoutElement>();
                if (le == null)
                {
                    le = icon.gameObject.AddComponent<LayoutElement>();
                }
                le.preferredWidth = 50f;
                le.minWidth = 50f;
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
                // 没有金色底了，原版那套深色字会看不见，换成亮金色字
                slot.Key.color = new Color(1f, 0.87f, 0.50f, 1f);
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
                // 键名也不留在原版 TMP 上：进隧道这类场景原条会换字号/缩放，F1 会被裁成半个字。
                // 和标签同一套系统字体渲染，字号按矩形自己撑，不再跟着原版 TMP 走。
                slot.KeyText = MakeKeyText(slot.Key);
            }
            if (slot.Label != null)
            {
                // 原版字体是日文字形，简体标签会掉字：标签改走 uGUI Text + 系统雅黑
                slot.LabelText = MakeLabelText(slot.Label);
                slot.LabelLayout = slot.LabelText == null ? null : slot.Label.GetComponent<LayoutElement>();
                if (slot.LabelText == null)
                {
                    BindFont(slot.Label, _refLabelFont, _refLabelMaterial);
                }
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
                if (slot.KeyText != null)
                {
                    slot.KeyText.text = keys[i];
                }
                else if (slot.Key != null)
                {
                    slot.Key.text = keys[i];
                }
                if (slot.LabelText != null)
                {
                    slot.LabelText.text = labels[i];
                    if (slot.LabelLayout != null)
                    {
                        float w = slot.LabelText.preferredWidth;
                        if (w < 40f)
                        {
                            w = 40f;
                        }
                        slot.LabelLayout.preferredWidth = w + 4f;
                        slot.LabelLayout.minWidth = w + 4f;
                    }
                }
                else if (slot.Label != null)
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
                // 多态动作（F3 信息显示、F5 小地图）跟 F1 面板用同一处取值，标签带上当前档位
                string state = MxHotkey.StateName(Order[i]);
                labels.Add(state == null ? Labels[i] : "[" + state + "] " + Labels[i]);
            }
        }

        /// <summary>
        /// 键帽只放得下 3~4 个字：单键短名原样用，组合键压成「C+F9 / S+F9 / A+F9」这种两段式，
        /// 免得 Ctrl+F10 被整体截断成「Ctrl」——以前带修饰键的键就是因为这个没法进条。
        /// </summary>
        private static string ShortKey(string key)
        {
            int plus = key.IndexOf('+');
            if (plus <= 0 || plus >= key.Length - 1)
            {
                return key.Length > 4 ? key.Substring(0, 4) : key;
            }
            string mod = key.Substring(0, plus);
            string rest = key.Substring(plus + 1);
            if (rest.Length > 3)
            {
                rest = rest.Substring(0, 3);
            }
            switch (mod)
            {
                case "Ctrl": return "C+" + rest;
                case "Shift": return "S+" + rest;
                case "Alt": return "A+" + rest;
                default: return (mod.Length > 1 ? mod.Substring(0, 1) : mod) + "+" + rest;
            }
        }

        private static void EnsureSlots(int need)
        {
            while (_slots.Count < need && _slots.Count > 0)
            {
                GameObject prototype = _rawSlot != null ? _rawSlot : _slots[0].Root;
                GameObject copy = UnityEngine.Object.Instantiate(prototype, prototype.transform.parent, false);
                copy.name = "Button_MMXR_" + _slots.Count;
                copy.SetActive(true);
                Slot slot = MakeSlot(copy);
                if (slot == null)
                {
                    UnityEngine.Object.Destroy(copy);
                    return;
                }
                BindFont(slot.Key, _refKeyFont, _refKeyMaterial);
                if (slot.LabelText == null)
                {
                    BindFont(slot.Label, _refLabelFont, _refLabelMaterial);
                }
                _slots.Add(slot);
            }
        }

        /// <summary>
        /// 原版那条此刻是否露在屏幕上。读的是它自己的 activeInHierarchy（含全部祖先）
        /// 加 CanvasGroup 透明度 —— 游戏用 <c>FieldCommandGuide.Update</c> 里的
        /// <c>_rootPanel.SetActive(!flag)</c> 控制，判据是 ForceHidden / IsUserControlLocked /
        /// IsInExclusiveMode 那一串；我们不去复刻这串条件，直接看结果，才不会和原版错开。
        /// </summary>
        private static bool NativeGuideVisible()
        {
            if (_sourceGo == null)
            {
                RebindSource();
                if (_sourceGo == null)
                {
                    return true;
                }
            }
            if (!_sourceGo.activeInHierarchy)
            {
                return false;
            }
            if (_sourceGroup == null)
            {
                _sourceGroup = _sourceGo.GetComponent<CanvasGroup>();
            }
            return _sourceGroup == null || _sourceGroup.alpha > 0.01f;
        }

        /// <summary>场景切换会把原版那条整个重建，父节点下按名字重新认一次。</summary>
        private static void RebindSource()
        {
            if (_bar == null)
            {
                return;
            }
            Transform parent = _bar.transform.parent;
            if (parent == null)
            {
                return;
            }
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform t = parent.GetChild(i);
                if (t == _bar.transform || !t.name.StartsWith("ButtonGuideField", StringComparison.Ordinal))
                {
                    continue;
                }
                if (!t.gameObject.activeInHierarchy)
                {
                    continue;
                }
                _sourceGo = t.gameObject;
                _sourceGroup = t.GetComponent<CanvasGroup>();
                return;
            }
        }

        private static void UpdateVisibility()
        {
            if (_group == null)
            {
                return;
            }
            // 跟 F1 面板互斥：面板开着时上面已经有整页键位，这条就别再摆一份；
            // 面板收起时它才出来当常驻速查。一个键管两件事，不用再记第二个键。
            bool show = NativeGuideVisible()
                && !MxUiGate.Hidden
                && !MxHotkey.PanelOpen
                && MxTuning.Get("NativeKeyBar", 1f) > 0.5f;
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
            DiagCandidates();
            return null;
        }

        /// <summary>找不到模板时限流打印一遍候选，弄清到底哪一条不满足条件。</summary>
        private static void DiagCandidates()
        {
            if (Time.unscaledTime < _nextDiag)
            {
                return;
            }
            _nextDiag = Time.unscaledTime + 60f;
            try
            {
                ButtonGuide[] all = Resources.FindObjectsOfTypeAll<ButtonGuide>();
                StringBuilder sb = new StringBuilder("键位条 模板候选 " + all.Length + " 个：");
                for (int i = 0; i < all.Length; i++)
                {
                    ButtonGuide g = all[i];
                    if (g == null)
                    {
                        continue;
                    }
                    string txt = "-";
                    if (g.transform.childCount > 0)
                    {
                        Transform t = g.transform.GetChild(0).Find("Text_Content");
                        TextMeshProUGUI tm = t == null ? null : t.GetComponent<TextMeshProUGUI>();
                        txt = tm == null ? "noTMP" : ("「" + tm.text + "」enabled=" + tm.enabled);
                    }
                    sb.Append("\n  ").Append(g.name)
                      .Append(" scene=").Append(g.gameObject.scene.IsValid())
                      .Append(" active=").Append(g.gameObject.activeInHierarchy)
                      .Append(" canvas=").Append(FindCanvas(g.transform) != null)
                      .Append(" kids=").Append(g.transform.childCount)
                      .Append(" label=").Append(txt);
                }
                MxLog.I(sb.ToString());
            }
            catch (Exception e)
            {
                MxLog.W("键位条 候选诊断失败：" + e.Message);
            }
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
            _sourceGo = null;
            _sourceGroup = null;
            _barRect = null;
            _slots.Clear();
            _signature = null;
            _nextAcquire = 0f;
            _group = null;
            _rawSlot = null;
            if (_bar != null)
            {
                UnityEngine.Object.Destroy(_bar);
            }
            _bar = null;
        }
    }
}