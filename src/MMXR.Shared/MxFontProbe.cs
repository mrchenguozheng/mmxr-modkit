using System;
using System.Text;
using TMPro;
using UnityEngine;

namespace MMXR.Shared
{
    /// <summary>
    /// 字体探测（临时）：系统字库、TMP 运行时建动态字库、游戏自带字库的覆盖范围。
    /// 调法：bridge invoke MMXR.Shared.MxFontProbe Run
    /// </summary>
    public static class MxFontProbe
    {
        private const string Sample = "简体中文测试常用字集";

        public static void Run()
        {
            string[] installed = Font.GetOSInstalledFontNames();
            MxLog.I("字体探测：系统字库共 " + installed.Length + " 个");

            string[] want = { "Microsoft YaHei", "Microsoft YaHei UI", "SimSun", "SimHei", "DengXian", "KaiTi", "Noto Sans CJK SC" };
            foreach (string w in want)
            {
                bool has = Array.IndexOf(installed, w) >= 0;
                MxLog.I("  系统字体 " + w + " = " + has);
            }

            foreach (string w in want)
            {
                if (Array.IndexOf(installed, w) < 0) { continue; }
                Font f = null;
                try { f = Font.CreateDynamicFontFromOSFont(w, 32); }
                catch (Exception e) { MxLog.W("  " + w + " 建 Font 抛 " + e.GetType().Name + ": " + e.Message); continue; }
                if (f == null) { MxLog.W("  " + w + " 建 Font 返回 null"); continue; }

                bool legacy = false;
                try { legacy = f.HasCharacter(Sample[0]); } catch { }
                MxLog.I("  Font " + w + " name=" + f.name + " dynamic=" + f.dynamic + " HasCharacter(Sample[0])=" + legacy);

                try
                {
                    TMP_FontAsset fa = TMP_FontAsset.CreateFontAsset(f, 32, 5, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 512, 512, AtlasPopulationMode.Dynamic);
                    if (fa == null) { MxLog.W("  TMP " + w + " CreateFontAsset 返回 null"); continue; }
                    bool added = false;
                    try { added = fa.TryAddCharacters(Sample); } catch (Exception e) { MxLog.W("  TMP " + w + " TryAddCharacters 抛 " + e.Message); }
                    MxLog.I("  TMP " + w + " 字表=" + fa.characterTable.Count + " TryAdd=" + added
                        + " HasSample0=" + fa.HasCharacter(Sample[0]) + " atlas=" + (fa.atlasTexture != null)
                        + " populationMode=" + fa.atlasPopulationMode);
                }
                catch (Exception e) { MxLog.W("  TMP " + w + " 抛 " + e.GetType().Name + ": " + e.Message); }
            }

            MxLog.I("---- 游戏自带字库 ----");
            int n = 0;
            foreach (TMP_FontAsset fa in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            {
                if (fa == null) { continue; }
                n++;
                StringBuilder fb = new StringBuilder();
                if (fa.fallbackFontAssetTable != null)
                {
                    foreach (TMP_FontAsset x in fa.fallbackFontAssetTable) { if (x != null) { fb.Append(x.name).Append(' '); } }
                }
                MxLog.I("  [" + n + "] " + fa.name + " 字表=" + fa.characterTable.Count
                    + " mode=" + fa.atlasPopulationMode + " atlas=" + (fa.atlasTexture != null)
                    + " 简体覆盖=" + CountHit(fa, Sample) + "/" + Sample.Length
                    + " fallback=[" + fb.ToString().Trim() + "]");
            }
            MxLog.I("字体探测：共 " + n + " 套 TMP 字库");

            TMP_FontAsset def = TMP_Settings.defaultFontAsset;
            MxLog.I("默认字库=" + (def != null ? def.name : "null") + " 简体覆盖=" + (def != null ? CountHit(def, Sample) : 0) + "/" + Sample.Length);
        }

        private static int CountHit(TMP_FontAsset fa, string s)
        {
            int hit = 0;
            foreach (char c in s)
            {
                try { if (fa.HasCharacter(c)) { hit++; } }
                catch { }
            }
            return hit;
        }

        /// <summary>往游戏自带的动态字库里现场补简体字，再上屏看效果。</summary>
        public static void Fill()
        {
            TMP_FontAsset fa = FindFont("UDShinGoStdTC-Med SDF");
            if (fa == null) { MxLog.W("补字：找不到 UDShinGoStdTC-Med SDF"); return; }

            try { fa.ReadFontAssetDefinition(); } catch { }
            int before = fa.characterTable.Count;
            bool added = false;
            try { added = fa.TryAddCharacters(Sample); }
            catch (Exception e) { MxLog.W("补字：TryAddCharacters 抛 " + e.GetType().Name + ": " + e.Message); }
            MxLog.I("补字：字表 " + before + " -> " + fa.characterTable.Count + " TryAdd=" + added
                + " 覆盖=" + CountHit(fa, Sample) + "/" + Sample.Length
                + " atlas=" + fa.atlasWidth + "x" + fa.atlasHeight + " mode=" + fa.atlasPopulationMode);

            ShowSample(fa);
        }

        private static TMP_FontAsset FindFont(string name)
        {
            foreach (TMP_FontAsset fa in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            {
                if (fa != null && fa.name == name) { return fa; }
            }
            return null;
        }

        /// <summary>建一块临时版面，把简体样例用补过字的字库画出来，供截图核对。</summary>
        private static void ShowSample(TMP_FontAsset fa)
        {
            GameObject root = new GameObject("MMXR.FontSample");
            Canvas c = root.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 990;
            UnityEngine.UI.CanvasScaler sc = root.AddComponent<UnityEngine.UI.CanvasScaler>();
            sc.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920f, 1080f);
            sc.matchWidthOrHeight = 0.5f;

            GameObject bg = new GameObject("BG", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            bg.transform.SetParent(root.transform, false);
            RectTransform brt = (RectTransform)bg.transform;
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
            brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
            bg.GetComponent<UnityEngine.UI.Image>().color = new Color(0f, 0f, 0f, 1f);

            Line(root.transform, fa, "简体中文：快捷键面板 拍照 信息显示 小地图 警戒抑制 队友跟随", 40);
            Line(root.transform, fa, "生僻字：暂 汇 给 诊 试 复 杂 键 盘 鼠 标 缩 绘 纵 断 遥 测", 0);
            Line(root.transform, fa, "Traditional：快捷鍵面板 拍照 資訊顯示 小地圖 警戒抑制 隊友跟隨", -40);
        }

        /// <summary>用 uGUI 老式 Text + 系统字库直接画简体，绕开 TMP。</summary>
        public static void Legacy()
        {
            Font os = null;
            foreach (string n in new string[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "DengXian" })
            {
                try { os = Font.CreateDynamicFontFromOSFont(n, 32); } catch { os = null; }
                if (os != null) { MxLog.I("老式Text：用系统字体 " + n); break; }
            }
            if (os == null) { MxLog.W("老式Text：没拿到系统字体"); return; }

            GameObject root = new GameObject("MMXR.LegacySample");
            Canvas c = root.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 991;
            UnityEngine.UI.CanvasScaler sc = root.AddComponent<UnityEngine.UI.CanvasScaler>();
            sc.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920f, 1080f);
            sc.matchWidthOrHeight = 0.5f;

            LegacyLine(root.transform, os, "简体中文：快捷键面板 拍照 信息显示 小地图 警戒抑制 队友跟随", 120f);
            LegacyLine(root.transform, os, "生僻字：暂 汇 给 诊 试 复 杂 键 盘 鼠 标 缩 绘 纵 断 遥 测", 40f);
            LegacyLine(root.transform, os, "快捷键面板（18px）拍照 信息显示 小地图 警戒抑制", -40f, 18f);
        }

        private static void LegacyLine(Transform parent, Font os, string text, float y, float size = 32f)
        {
            GameObject go = new GameObject("Legacy", typeof(RectTransform), typeof(UnityEngine.UI.Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(1600f, 80f);
            rt.anchoredPosition = new Vector2(0f, y);
            UnityEngine.UI.Text t = go.GetComponent<UnityEngine.UI.Text>();
            t.font = os;
            t.fontSize = (int)size;
            t.color = Color.white;
            t.alignment = TextAnchor.MiddleCenter;
            t.text = text;
        }

        private static void Line(Transform parent, TMP_FontAsset fa, string text, float y)
        {
            GameObject go = new GameObject("Line", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(1600f, 80f);
            rt.anchoredPosition = new Vector2(0f, y);
            TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
            t.font = fa;
            t.fontSize = 32f;
            t.color = Color.white;
            t.alignment = TextAlignmentOptions.Center;
            t.text = text;
        }
    }
}
