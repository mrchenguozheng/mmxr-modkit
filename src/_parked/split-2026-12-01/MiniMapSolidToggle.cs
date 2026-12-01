using System.Reflection;
using System.Text;
using HarmonyLib;
using Mm24f.UI.Hud;
using UnityEngine;
using UnityEngine.UI;

namespace MMXR.PartyVehicle
{
    /// <summary>
    /// 小地图不透明开关。原版小地图是靠 CanvasGroup.alpha 做 0↔1 淡入淡出，
    /// 而且进战斗/开菜单时会主动淡出；这里开开关就直接把 alpha 顶住 1，图面始终实心。
    /// 快键 F6 切换；默认值走 pv-tuning.json 的 MiniMapSolid（1=不透明，0=原版）。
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
            get { return PatchUpdateFollowState.MiniMapSolid > 0f; }
            set { PatchUpdateFollowState.MiniMapSolid = value ? 1f : 0f; }
        }

        private static void Postfix(MiniMapController __instance)
        {
            if (!_init)
            {
                _init = true;
                _fGroup = AccessTools.Field(typeof(MiniMapController), "m_canvasGroup");
                _fMapImage = AccessTools.Field(typeof(MiniMapController), "m_MiniMapImage");
            }
            GameObject root = _fMapImage != null ? _fMapImage.GetValue(__instance) as GameObject : null;
            if (!Enabled)
            {
                RestoreAncestors();
                return;
            }
            if (_fGroup != null)
            {
                CanvasGroup g = _fGroup.GetValue(__instance) as CanvasGroup;
                if (g != null && g.alpha < 1f)
                {
                    g.alpha = 1f;
                }
            }
            if (root != null)
            {
                // 关键：MiniMap 父节点上挂着一个写死 0.5 的 CanvasGroup，半透明就是它造成的
                PinAncestors(root);
            }

            if (DebugNoise && !_dumped)
            {
                _dumped = true;
                CanvasGroup g2 = _fGroup != null ? _fGroup.GetValue(__instance) as CanvasGroup : null;
                DumpAlphas(__instance, g2);
            }
        }

        /// <summary>把小地图自身及其父链上的 CanvasGroup alpha 全部顶到 1，并记住原值以便关掉后还原。</summary>
        private static void PinAncestors(GameObject root)
        {
            Transform t = root.transform;
            for (int i = 0; i < 5 && t != null; i++)
            {
                CanvasGroup cg = t.GetComponent<CanvasGroup>();
                if (cg != null && cg.alpha < 1f)
                {
                    if (!_origAlpha.ContainsKey(cg))
                    {
                        _origAlpha[cg] = cg.alpha;
                    }
                    cg.alpha = 1f;
                }
                t = t.parent;
            }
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
                StringBuilder sb = new StringBuilder("[PV] 小地图 alpha 普查 canvas=");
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
                PartyVehiclePlugin.Log.LogInfo(sb.ToString());
            }
            catch (System.Exception)
            {
            }
        }
    }
}
