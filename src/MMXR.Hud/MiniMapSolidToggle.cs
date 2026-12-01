using System.Reflection;
using System.Text;
using HarmonyLib;
using Mm24f.UI.Hud;
using UnityEngine;
using MMXR.Shared;
using UnityEngine.UI;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 小地图不透明开关。原版小地图是靠 CanvasGroup.alpha 做 0↔1 淡入淡出，
    /// 而且进战斗/开菜单时会主动淡出；这里开开关就直接把 alpha 顶住 1，图面始终实心。
    /// 快键 F6 切换；默认值走 mmxr-tuning.json 的 MiniMapSolid（1=不透明，0=原版）。
    /// </summary>
    [HarmonyPatch(typeof(MiniMapController), "Update")]
    internal static class PatchMiniMapSolid
    {
        private static FieldInfo _fGroup;
        private static FieldInfo _fMapImage;
        private static bool _init;
        private static bool _dumped;
        internal static bool DebugNoise;
        private static readonly System.Collections.Generic.Dictionary<CanvasGroup, float> _origAlpha = new System.Collections.Generic.Dictionary<CanvasGroup, float>();

        internal static bool Enabled
        {
            get { return MxTuning.Get("MiniMapSolid", 1f) > 0f; }
            set { MxTuning.SetOverride("MiniMapSolid", value ? 1f : 0f); }
        }

        private static CanvasGroup _grp;
        private static GameObject _root;
        private static CanvasGroup[] _chain;
        private static bool _pinned;

        private static void Postfix(MiniMapController __instance)
        {
            if (!_init)
            {
                _init = true;
                _fGroup = AccessTools.Field(typeof(MiniMapController), "m_canvasGroup");
                _fMapImage = AccessTools.Field(typeof(MiniMapController), "m_MiniMapImage");
            }
            if (!Enabled)
            {
                if (_pinned)
                {
                    _pinned = false;
                    RestoreAncestors();
                }
                return;
            }
            // 原版靠 CanvasGroup 做淡入淡出：SetActive 会改 alpha，弹系统提示/进战斗都走这条。
            // 所以必须每帧顶住；降到 4 Hz 就会看到 alpha 在 1 和游戏目标值之间来回跳（闪烁）。
            // 每帧成本 = 一次字段反射 + 缓存链上几个 alpha 比较。
            // 控制器自己那个 CanvasGroup 是游戏的显隐开关（战斗/菜单/读图时它会主动淡到 0），
            // 一律不碰，否则小地图会永远赖在屏幕上、连读图时都实心铺着。
            // 真正要治的是父链上那个写死 0.5 的组——只顶住"正在显示中"（alpha>0.05）的祖先。
            if (_grp == null)
            {
                _grp = _fGroup != null ? _fGroup.GetValue(__instance) as CanvasGroup : null;
            }

            GameObject root = _fMapImage != null ? _fMapImage.GetValue(__instance) as GameObject : null;
            if (root == null)
            {
                return;
            }
            if (!ReferenceEquals(root, _root))
            {
                _root = root;
                _chain = BuildChain(root);
            }
            if (_chain != null)
            {
                // 关键：MiniMap 父节点上挂着一个写死 0.5 的 CanvasGroup，半透明就是它造成的
                for (int i = 0; i < _chain.Length; i++)
                {
                    CanvasGroup cg = _chain[i];
                    // 跳过控制器自己的显隐组，也跳过已经淡到 0 的祖先
                    if (cg != null && !ReferenceEquals(cg, _grp) && cg.alpha > 0.05f && cg.alpha < 1f)
                    {
                        if (!_origAlpha.ContainsKey(cg))
                        {
                            _origAlpha[cg] = cg.alpha;
                        }
                        cg.alpha = 1f;
                        _pinned = true;
                    }
                }
            }

            if (DebugNoise && !_dumped)
            {
                _dumped = true;
                CanvasGroup g2 = _fGroup != null ? _fGroup.GetValue(__instance) as CanvasGroup : null;
                DumpAlphas(__instance, _grp != null ? _grp : g2);
            }
        }

        /// <summary>收集小地图自身及其父链上的 CanvasGroup，只在换图时重建一次；之后每帧只比 alpha。</summary>
        private static CanvasGroup[] BuildChain(GameObject root)
        {
            System.Collections.Generic.List<CanvasGroup> list = new System.Collections.Generic.List<CanvasGroup>(5);
            Transform t = root.transform;
            for (int i = 0; i < 5 && t != null; i++)
            {
                CanvasGroup cg = t.GetComponent<CanvasGroup>();
                if (cg != null)
                {
                    list.Add(cg);
                }
                t = t.parent;
            }
            return list.Count > 0 ? list.ToArray() : null;
        }

        private static void RestoreAncestors()
        {
            if (_origAlpha.Count == 0)
            {
                return;
            }
            foreach (CanvasGroup cg in _origAlpha.Keys)
            {
                if (cg != null)
                {
                    cg.alpha = _origAlpha[cg];
                }
            }
            _origAlpha.Clear();
        }

        /// <summary>一次性打印小地图各层 Image 的 alpha，用来确认半透明到底来自 CanvasGroup 还是图本身。</summary>
        private static void DumpAlphas(MiniMapController inst, CanvasGroup g)
        {
            try
            {
                GameObject root = _fMapImage != null ? _fMapImage.GetValue(inst) as GameObject : null;
                if (root == null)
                {
                    return;
                }
                StringBuilder sb = new StringBuilder("小地图 alpha 普查 canvas=");
                sb.Append(g != null ? g.alpha.ToString("0.##") : "null");
                Transform up = root.transform.parent;
                for (int i = 0; i < 6 && up != null; i++)
                {
                    CanvasGroup cg = up.GetComponent<CanvasGroup>();
                    sb.Append(" <- ").Append(up.gameObject.name).Append(":cg=")
                      .Append(cg != null ? cg.alpha.ToString("0.##") : "-");
                    up = up.parent;
                }
                sb.Append(" | ");
                RawImage raw = root.GetComponentInChildren<RawImage>(true);
                if (raw != null && raw.texture != null)
                {
                    sb.Append("raw=").Append(raw.texture.name).Append(" a").Append(raw.color.a.ToString("0.##")).Append(" | ");
                }
                Mask m = root.GetComponentInChildren<Mask>(true);
                if (m != null)
                {
                    sb.Append("mask=").Append(m.gameObject.name).Append(" showGraphic=").Append(m.showMaskGraphic).Append(" | ");
                }
                sb.Append("images:");
                Image[] imgs = root.GetComponentsInChildren<Image>(true);
                for (int i = 0; i < imgs.Length && i < 24; i++)
                {
                    Image img = imgs[i];
                    if (img == null)
                    {
                        continue;
                    }
                    sb.Append(img.gameObject.name).Append("=a").Append(img.color.a.ToString("0.##")).Append(' ');
                }
                MxLog.I(sb.ToString());
            }
            catch (System.Exception)
            {
            }
        }
    }
}
