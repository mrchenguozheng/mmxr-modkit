using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MMXR.Shared
{
    /// <summary>
    /// F1 快捷键一览的原生版：uGUI + 游戏自己的 TMP 字体与键帽贴图。
    ///
    /// 字体不是自己烘的，是从原版底部键位条上抄下来的那一支（<see cref="MxNativeUi"/> 由 MMXR.Hud 填），
    /// 所以字形、图集、材质都跟游戏 HUD 完全一致。代价是这些字体资产是静态子集，
    /// 只有游戏本地化表里出现过的字，插件文案得用繁体、并避开子集外的字，否则会出方框。
    /// 面板里所有文案统一过一遍 <see cref="Tc"/> 再上屏。
    ///
    /// 不是自绘：底层是 Image + TextMeshProUGUI，配色沿用 MxTheme，键帽是原版圆形金底贴图。
    /// 布局是「全屏一页、行高按行数压」，不做翻页——F1 只负责开/关。
    /// </summary>
    internal static class MxHotkeyPanel
    {
        private const float Inset = 8f;
        private const float RefW = 1920f;
        private const float RefH = 1080f;

        private const float TitleH = 34f;
        private const float GroupFont = 24f;
        private const float PurposeFont = 18f;
        private const float EntryFont = 22f;
        private const float KeyFont = 20f;

        // 整屏两列：先把左列填满再填右列；键帽尺寸照原版左下角 ButtonGuide 的圆形键位图标。
        private const float Gap = 32f;
        private const float MaxRowH = 52f;
        private const float KeyCol = 124f;
        private const float CapSize = 44f;

        private struct Row
        {
            public string Text;
            public string Key;
            public Color Ink;
            public int Kind;   // 0 组名、1 用途、2 条目
        }

        private sealed class View
        {
            public GameObject Go;
            public RectTransform Rect;
            public Image Cap;
            public Image Line;
            public Image Bar;
            public TextMeshProUGUI Key;
            public TextMeshProUGUI Label;
        }

        private static GameObject _root;
        private static RectTransform _panel;
        private static Image _bg;
        private static TextMeshProUGUI _title;
        private static CanvasGroup _group;

        private static readonly List<Row> _rows = new List<Row>();
        private static readonly List<View> _views = new List<View>();

        private static int _builtVersion = int.MinValue;
        private static int _builtTheme;
        private static int _builtService = int.MinValue;
        private static float _builtW = -1f;
        private static float _builtH = -1f;

        internal static void Tick(bool visible)
        {
            if (!visible || MxUiGate.Hidden || MxHotkey.PanelSuppressed)
            {
                Hide();
                return;
            }
            try
            {
                Ensure();
                if (!_fallbackAttached && MxNativeUi.LabelFont != null)
                {
                    _fallbackAttached = true;
                    AttachFallbacks();
                }
                if (MxNativeUi.LabelFont == null)
                {
                    // 原版键位条还没抓到外观（标题画面/载入中），等它传递过来
                    if (!_waitLogged)
                    {
                        _waitLogged = true;
                        MxLog.W("快捷键面板：等原版字体，键位条还没把外观递过来");
                    }
                    Hide();
                    return;
                }
                float cw, ch;
                MeasureRoot(out cw, out ch);
                if (_builtVersion != MxHotkey.Version || _builtTheme != MxTheme.Signature
                    || _builtService != MxService.Signature
                    || Mathf.Abs(cw - _builtW) > 1f || Mathf.Abs(ch - _builtH) > 1f)
                {
                    BuildLayout();
                }
                else if (MxNativeUi.LabelFont != _boundFont)
                {
                    RebindFont();
                }
                Show();
                if (!_stateLogged)
                {
                    _stateLogged = true;
                    MxLog.D("面板状态 根=" + _root.activeSelf + " alpha=" + _group.alpha.ToString("0.00")
                        + " 面板=" + _panel.rect.width.ToString("0") + "x" + _panel.rect.height.ToString("0")
                        + " 位置=" + _panel.position + " 行=" + _rows.Count + "/" + _views.Count
                        + " 字体=" + (MxNativeUi.LabelFont == null ? "null" : MxNativeUi.LabelFont.name)
                        + " 画布=" + _root.GetComponent<Canvas>().enabled);
                }
            }
            catch (Exception e)
            {
                MxLog.W("快捷键面板绘制失败：" + e.Message);
            }
        }

        private static TMP_FontAsset _boundFont;
        private static bool _waitLogged;
        private static bool _stateLogged;
        private static bool _missingLogged;
        private static bool _fallbackAttached;

        // ── 建面板 ─────────────────────────────────────────────────────────
        private static void Ensure()
        {
            if (_root != null)
            {
                return;
            }
            _root = new GameObject("MMXR_PluginPanel");
            UnityEngine.Object.DontDestroyOnLoad(_root);

            Canvas canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;   // 压在游戏 HUD 之上，否则被原生提示文字糊住

            CanvasScaler scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(RefW, RefH);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            _group = _root.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _group.alpha = 1f;

            GameObject panelGo = new GameObject("Panel", typeof(RectTransform));
            panelGo.transform.SetParent(_root.transform, false);
            _panel = panelGo.GetComponent<RectTransform>();
            _panel.anchorMin = Vector2.zero;
            _panel.anchorMax = Vector2.one;
            _panel.pivot = new Vector2(0.5f, 0.5f);
            _panel.offsetMin = new Vector2(Inset, Inset);
            _panel.offsetMax = new Vector2(-Inset, -Inset);

            _bg = panelGo.AddComponent<Image>();
            _bg.color = new Color(0.02f, 0.02f, 0.03f, 0.96f);
            _bg.raycastTarget = false;

            _title = NewText("Title", _panel, TitleH, 22f, MxTheme.Title);
            _title.fontStyle = FontStyles.Bold;
            RectTransform tr = _title.rectTransform;
            tr.anchorMin = new Vector2(0f, 1f);
            tr.anchorMax = new Vector2(1f, 1f);
            tr.pivot = new Vector2(0.5f, 1f);
            tr.anchoredPosition = new Vector2(0f, -6f);
            tr.sizeDelta = new Vector2(-28f, TitleH);
            tr.offsetMin = new Vector2(14f, -(6f + TitleH));
            tr.offsetMax = new Vector2(-14f, -6f);
        }

        /// <summary>
        /// 给面板字体挂上其余原版字体资产当回退：单一资产是静态子集，
        /// 「暫」「匯」「給」这类字它没有的，别的原版资产里往往有，串起来就不出方框。
        /// </summary>
        private static void AttachFallbacks()
        {
            if (MxNativeUi.LabelFont == null)
            {
                return;
            }
            TMP_FontAsset[] all = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            List<TMP_FontAsset> list = MxNativeUi.LabelFont.fallbackFontAssetTable;
            if (list == null)
            {
                list = new List<TMP_FontAsset>();
                MxNativeUi.LabelFont.fallbackFontAssetTable = list;
            }
            for (int i = 0; i < all.Length; i++)
            {
                TMP_FontAsset f = all[i];
                if (f == null || f == MxNativeUi.LabelFont || list.Contains(f))
                {
                    continue;
                }
                if (f.name.IndexOf("LiberationSans", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }
                list.Add(f);
            }
            MxLog.D("面板字体回退：" + list.Count + " 个");
        }

        private static TextMeshProUGUI NewText(string name, Transform parent, float h, float size, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
            t.font = MxNativeUi.LabelFont;
            if (MxNativeUi.LabelMaterial != null)
            {
                t.fontSharedMaterial = MxNativeUi.LabelMaterial;
            }
            t.fontSize = size;
            t.color = color;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.raycastTarget = false;
            t.alignment = TextAlignmentOptions.Left;
            RectTransform r = t.rectTransform;
            r.sizeDelta = new Vector2(0f, h);
            return t;
        }

        private static void EnsureView(int index)
        {
            while (_views.Count <= index)
            {
                GameObject go = new GameObject("Row" + _views.Count, typeof(RectTransform));
                go.transform.SetParent(_panel, false);
                View v = new View();
                v.Go = go;
                v.Rect = go.GetComponent<RectTransform>();
                v.Rect.anchorMin = new Vector2(0f, 1f);
                v.Rect.anchorMax = new Vector2(0f, 1f);
                v.Rect.pivot = new Vector2(0f, 1f);

                // 键帽：原版 ButtonGuide 的圆形金底
                GameObject capGo = new GameObject("Cap", typeof(RectTransform));
                capGo.transform.SetParent(go.transform, false);
                v.Cap = capGo.AddComponent<Image>();
                v.Cap.raycastTarget = false;
                RectTransform cr = v.Cap.rectTransform;
                cr.anchorMin = new Vector2(1f, 0.5f);
                cr.anchorMax = new Vector2(1f, 0.5f);
                cr.pivot = new Vector2(1f, 0.5f);
                cr.anchoredPosition = new Vector2(-KeyCol + CapSize, 0f);
                cr.sizeDelta = new Vector2(CapSize, CapSize);

                v.Key = NewText("Key", go.transform, CapSize, KeyFont, new Color(0.22f, 0.16f, 0.04f));
                v.Key.alignment = TextAlignmentOptions.Center;
                v.Key.overflowMode = TextOverflowModes.Overflow;
                v.Key.enableWordWrapping = false;
                RectTransform kr = v.Key.rectTransform;
                kr.anchorMin = new Vector2(1f, 0.5f);
                kr.anchorMax = new Vector2(1f, 0.5f);
                kr.pivot = new Vector2(0.5f, 0.5f);
                kr.anchoredPosition = new Vector2(-KeyCol + CapSize * 0.5f, 0f);
                kr.sizeDelta = new Vector2(CapSize + 16f, CapSize);

                // 原版列表的观感：行间一条细分隔线，组名前面一小段橙色竖条
                GameObject lineGo = new GameObject("Line", typeof(RectTransform));
                lineGo.transform.SetParent(go.transform, false);
                v.Line = lineGo.AddComponent<Image>();
                v.Line.raycastTarget = false;
                v.Line.color = new Color(1f, 1f, 1f, 0.08f);
                RectTransform lnr = v.Line.rectTransform;
                lnr.anchorMin = new Vector2(0f, 0f);
                lnr.anchorMax = new Vector2(1f, 0f);
                lnr.pivot = new Vector2(0.5f, 0f);
                lnr.offsetMin = new Vector2(4f, 0f);
                lnr.offsetMax = new Vector2(-4f, 1f);

                GameObject barGo = new GameObject("Bar", typeof(RectTransform));
                barGo.transform.SetParent(go.transform, false);
                v.Bar = barGo.AddComponent<Image>();
                v.Bar.raycastTarget = false;
                v.Bar.color = new Color(0.93f, 0.66f, 0.13f, 0.95f);
                RectTransform br = v.Bar.rectTransform;
                br.anchorMin = new Vector2(0f, 0f);
                br.anchorMax = new Vector2(0f, 1f);
                br.pivot = new Vector2(0f, 0.5f);
                br.offsetMin = new Vector2(1f, 4f);
                br.offsetMax = new Vector2(4f, -4f);

                v.Label = NewText("Label", go.transform, 20f, EntryFont, MxTheme.Text);
                RectTransform lr = v.Label.rectTransform;
                lr.anchorMin = new Vector2(0f, 0f);
                lr.anchorMax = new Vector2(1f, 1f);
                lr.offsetMin = new Vector2(MxTheme.EntryX, 0f);
                lr.offsetMax = new Vector2(-KeyCol, 0f);

                _views.Add(v);
            }
        }

        /// <summary>字体资产换了（换语言/换图）时把已有文字重新绑一遍。</summary>
        private static void RebindFont()
        {
            _boundFont = MxNativeUi.LabelFont;
            BindFont(_title);
            for (int i = 0; i < _views.Count; i++)
            {
                BindFont(_views[i].Key);
                BindFont(_views[i].Label);
            }
        }

        private static void BindFont(TextMeshProUGUI t)
        {
            if (t == null)
            {
                return;
            }
            t.font = MxNativeUi.LabelFont;
            if (MxNativeUi.LabelMaterial != null)
            {
                t.fontSharedMaterial = MxNativeUi.LabelMaterial;
            }
            t.SetAllDirty();
        }

        // ── 内容 ───────────────────────────────────────────────────────────
        private static void BuildLayout()
        {
            _rows.Clear();
            List<MxHotkeyEntry> list = MxHotkey.Entries();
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

            for (int gi = 0; gi < names.Count; gi++)
            {
                string nm = names[gi];
                string purpose = MxDeps.PurposeOf(nm);
                _rows.Add(new Row
                {
                    Text = Tc(nm),
                    Ink = MxTheme.Group,
                    Kind = 0
                });
                if (!string.IsNullOrEmpty(purpose))
                {
                    // 用途单独一行、小字：挤在组名后面会被截断，也和原版菜单的「标题＋说明」更像
                    _rows.Add(new Row
                    {
                        Text = Tc(purpose),
                        Ink = MxTheme.Purpose,
                        Kind = 1
                    });
                }
                List<MxHotkeyEntry> g = groups[nm];
                for (int j = 0; j < g.Count; j++)
                {
                    MxHotkeyEntry e = g[j];
                    Color ink = e.Passive
                        ? MxTheme.InkNeutral
                        : (e.States != null
                            ? (e.StateIndex == 0 ? MxTheme.InkOff : MxTheme.InkOn)
                            : (e.HasState ? (e.State ? MxTheme.InkOn : MxTheme.InkOff) : MxTheme.InkNeutral));
                    _rows.Add(new Row
                    {
                        Text = Tc(RowText(e)),
                        Key = Tc(MxHotkey.KeyText(e)),
                        Ink = ink,
                        Kind = 2
                    });
                }
            }

            if (MxService.Count > 0)
            {
                _rows.Add(new Row { Text = Tc("MMXR 服务"), Ink = MxTheme.Group, Kind = 0 });
                _rows.Add(new Row { Text = Tc("能被多个插件共用的数据；没有消费者时整块不启动"), Ink = MxTheme.Purpose, Kind = 1 });
                List<MxService.Svc> svcs = MxService.List();
                for (int i = 0; i < svcs.Count; i++)
                {
                    MxService.Svc s = svcs[i];
                    bool on = MxService.Active(s.Id);
                    _rows.Add(new Row
                    {
                        Text = Tc(s.Name + " ← " + MxService.ConsumersText(s)),
                        Key = on ? "啟用" : "跳過",
                        Ink = on ? MxTheme.InkOn : MxTheme.InkOff,
                        Kind = 2
                    });
                }
            }

            ApplyGeometry();

            _builtVersion = MxHotkey.Version;
            _builtTheme = MxTheme.Signature;
            _builtService = MxService.Signature;
            _boundFont = MxNativeUi.LabelFont;
        }

        /// <summary>画布的实际尺寸（参考分辨率单位）。CanvasScaler 第一帧还没算好时退回 1920×1080。</summary>
        private static void MeasureRoot(out float w, out float h)
        {
            RectTransform rt = _root.GetComponent<RectTransform>();
            w = rt.rect.width;
            h = rt.rect.height;
            if (w < 100f || h < 100f)
            {
                w = RefW;
                h = RefH;
            }
        }

        /// <summary>
        /// 排版：整屏摊成左右两列，先把左列填满再填右列；行高按每列行数摊、字号不再为塞一屏而压缩。
        /// 键帽尺寸对齐原版左下角 ButtonGuide 的圆形键位图标。
        /// </summary>
        private static void ApplyGeometry()
        {
            int total = _rows.Count;
            float w, h;
            MeasureRoot(out w, out h);
            _builtW = w;
            _builtH = h;

            float colW = (w - Inset * 2f - Gap) * 0.5f;
            int leftCount = SplitIndex(total);
            int perCol = Mathf.Max(1, Mathf.Max(leftCount, total - leftCount));
            float avail = h - Inset * 2f - TitleH - 8f;
            float rowH = Mathf.Clamp(avail / perCol, 26f, MaxRowH);
            float scale = Mathf.Clamp(rowH / 44f, 0.85f, 1f);
            float cap = Mathf.Clamp(rowH * 0.85f, 30f, CapSize);

            EnsureView(Mathf.Max(0, total - 1));
            for (int i = 0; i < _views.Count; i++)
            {
                View v = _views[i];
                bool used = i < total;
                if (v.Go.activeSelf != used)
                {
                    v.Go.SetActive(used);
                }
                if (!used)
                {
                    continue;
                }

                Row r = _rows[i];
                int col = i < leftCount ? 0 : 1;
                int line = i < leftCount ? i : i - leftCount;
                bool isEntry = r.Kind == 2 && !string.IsNullOrEmpty(r.Key);
                float fs = FontOf(r.Kind) * scale;

                RectTransform rr = v.Rect;
                rr.anchoredPosition = new Vector2(col == 0 ? 0f : colW + Gap,
                    -(TitleH + 4f + line * rowH));
                rr.sizeDelta = new Vector2(colW, rowH);

                bool showLine = r.Kind != 0;
                bool showBar = r.Kind == 0;
                if (v.Line.gameObject.activeSelf != showLine) { v.Line.gameObject.SetActive(showLine); }
                if (v.Bar.gameObject.activeSelf != showBar) { v.Bar.gameObject.SetActive(showBar); }

                RectTransform lr = v.Label.rectTransform;
                lr.offsetMax = new Vector2(isEntry ? -KeyCol : -8f, 0f);

                v.Label.fontStyle = r.Kind == 0 ? FontStyles.Bold : FontStyles.Normal;
                v.Label.fontSize = fs;
                v.Label.color = r.Ink;
                v.Label.text = r.Text;

                if (v.Cap.gameObject.activeSelf != isEntry)
                {
                    v.Cap.gameObject.SetActive(isEntry);
                }
                if (v.Key.gameObject.activeSelf != isEntry)
                {
                    v.Key.gameObject.SetActive(isEntry);
                }
                if (isEntry)
                {
                    v.Cap.sprite = MxNativeUi.CapSprite;
                    v.Cap.enabled = MxNativeUi.CapSprite != null;
                    v.Cap.color = Color.white;
                    v.Cap.rectTransform.sizeDelta = new Vector2(cap, cap);
                    v.Cap.rectTransform.anchoredPosition = new Vector2(-8f, 0f);   // 锚点在右缘，贴住行的右侧内边距

                    RectTransform kr = v.Key.rectTransform;
                    v.Key.text = r.Key;
                    if (r.Key.Length <= 3)
                    {
                        // 短键名照原版那样写在圆形键帽里
                        kr.sizeDelta = new Vector2(cap, cap);
                        kr.anchoredPosition = new Vector2(-8f - cap * 0.5f, 0f);
                        v.Key.alignment = TextAlignmentOptions.Center;
                        v.Key.fontSize = Mathf.Clamp(cap * 0.44f, 10f, 18f);
                        v.Key.color = new Color(1f, 0.98f, 0.92f);
                    }
                    else
                    {
                        // 长键名（滑鼠中鍵之类）排在键帽左边，右端对齐
                        float kw = KeyCol - cap - 18f;
                        kr.sizeDelta = new Vector2(kw, rowH);
                        kr.anchoredPosition = new Vector2(-8f - cap - 6f - kw * 0.5f, 0f);
                        v.Key.alignment = TextAlignmentOptions.Right;
                        v.Key.fontSize = Mathf.Clamp(cap * 0.44f, 10f, 17f);
                        v.Key.color = MxTheme.Text;
                    }
                }
            }

            _title.text = Tc("快捷鍵") + "　" + Tc(MxHotkey.Describe("center.panel")) + " 收起";
        }

        private static float FontOf(int kind)
        {
            return kind == 0 ? GroupFont : kind == 1 ? PurposeFont : EntryFont;
        }

        /// <summary>两列的分界：尽量落在组名那一行上，别把一个插件组的条目劈到两列。</summary>
        private static int SplitIndex(int total)
        {
            int ideal = (total + 1) / 2;
            int best = ideal;
            int bestD = int.MaxValue;
            for (int i = 2; i <= total - 2; i++)
            {
                if (_rows[i].Kind != 0)
                {
                    continue;
                }
                int d = Mathf.Abs(i - ideal);
                if (d < bestD)
                {
                    bestD = d;
                    best = i;
                }
            }
            return best;
        }

        private static string RowText(MxHotkeyEntry e)
        {
            if (e.Passive)
            {
                return "[被動] " + e.Label;
            }
            if (e.States != null && e.States.Length > 0)
            {
                int i = Mathf.Clamp(e.StateIndex, 0, e.States.Length - 1);
                return "[" + e.States[i] + "] " + e.Label;
            }
            return (e.HasState ? (e.State ? "[開] " : "[關] ") : "") + e.Label;
        }

        // ── 繁体 ───────────────────────────────────────────────────────────
        /// <summary>
        /// 面板文案统一转繁体：游戏这套字体是繁体子集，简体字大多不在图集里，直接上屏就是方框。
        /// 先按词改写（信息→資訊、日志→日誌这类），再逐字替换。
        /// </summary>
        private static string Tc(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return s;
            }
            for (int i = 0; i < Words.Length; i += 2)
            {
                if (s.IndexOf(Words[i], StringComparison.Ordinal) >= 0)
                {
                    s = s.Replace(Words[i], Words[i + 1]);
                }
            }
            char[] a = s.ToCharArray();
            for (int i = 0; i < a.Length; i++)
            {
                char c;
                if (Map.TryGetValue(a[i], out c))
                {
                    a[i] = c;
                }
            }
            return new string(a);
        }

        private static readonly string[] Words =
        {
            "信息", "資訊", "日志", "日誌", "图标", "圖示", "界面", "介面", "默认", "預設",
            "数据", "資料", "缓存", "快取", "输出", "輸出", "输入", "輸入", "存档", "存檔",
            "概率", "機率", "生成", "產生", "文本", "文字", "记录", "紀錄", "设置", "設定",
            "游戏", "遊戲", "代码", "代碼", "单位", "單位", "装甲", "裝甲", "弹药", "彈藥",
            // 下面这几个字原版任何一套字体资产里都没有，只能换说法
            "暂停", "停止", "导出", "输出", "只给", "只挂", "诊断", "资讯", "调试", "修改"
        };

        // 逐字简→繁：只覆盖面板实际用到的字，表里没有的原样保留。
        // 必须成对写，别用两串平行字符——少一个字就整体错位，是最难查的 bug。
        private static readonly string[] Pairs =
        {
            "键鍵", "资資", "讯訊", "图圖", "视視", "志誌", "阅閱", "与與", "这這", "个個", "开開", "关關", "启啟", "过過", "输輸", "隐隱", "暂暫", "设設", "备備", "记記", "录錄", "导導", "动動", "态態", "战戰", "车車", "队隊", "随隨", "远遠", "离離", "标標", "签籤", "缓緩", "条條", "级級", "胁脅", "缩縮", "机機", "轨軌", "绘繪", "装裝", "换換", "贴貼", "属屬", "宝寶", "挂掛", "纵縱", "断斷", "遥遙", "测測", "诊診", "务務", "据據", "费費", "块塊", "敌敵", "场場", "载載", "历歷", "单單", "数數", "认認", "产產", "制製", "冻凍", "结結", "击擊", "连連", "显顯", "实實", "员員", "军軍", "无無", "为為", "后後", "里裡", "发發", "复複", "学學", "觉覺", "亲親", "众眾", "铁鐵", "银銀", "强強", "击擊", "边邊", "达達", "两兩", "万萬", "气氣", "电電", "专專", "业業", "视視", "观觀", "议議", "讨討", "论論", "话話", "语語", "读讀", "写寫", "认認", "识識", "记記", "忆憶", "图圖", "画畫", "线線", "织織", "结結", "约約", "纯純", "纸紙", "织織"
        };

        private static readonly Dictionary<char, char> Map = BuildMap();

        private static Dictionary<char, char> BuildMap()
        {
            Dictionary<char, char> m = new Dictionary<char, char>(Pairs.Length);
            for (int i = 0; i < Pairs.Length; i++)
            {
                m[Pairs[i][0]] = Pairs[i][1];
            }
            return m;
        }
        // ── 显隐 ───────────────────────────────────────────────────────────
        private static void Show()
        {
            if (_group == null)
            {
                return;
            }
            if (!_root.activeSelf)
            {
                _root.SetActive(true);
            }
            if (!Mathf.Approximately(_group.alpha, 1f))
            {
                _group.alpha = 1f;
            }
        }

        private static void Hide()
        {
            if (_group != null && !Mathf.Approximately(_group.alpha, 0f))
            {
                _group.alpha = 0f;
            }
        }
    }
}
