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
    /// 小地图三档：0 原版、1 实心（我们的去半透明）、2 隐藏。
    /// 原版小地图是靠 CanvasGroup.alpha 做 0↔1 淡入淡出，而且进战斗/开菜单时会主动淡出；
    /// 「实心」档就把父链上那个写死 0.5 的组顶到 1，图面始终不透明；
    /// 「隐藏」档把控制器自己的显隐组按到 0，比原版的淡出更彻底（读图、战斗、菜单都不出现）。
    /// 快键 F5 循环；默认值走 mmxr-tuning.json 的 MiniMapMode（旧键 MiniMapSolid 仍认）。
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

        private const int ModeVanilla = 0;
        private const int ModeSolid = 1;
        private const int ModeHidden = 2;

        internal static int Mode
        {
            get
            {
                int m = MxTuning.GetInt("MiniMapMode", -1);
                if (m < 0)
                {
                    // 兼容旧键：MiniMapSolid=0 曾经表示「原版」，缺省是「实心」
                    m = MxTuning.Get("MiniMapSolid", 1f) > 0f ? ModeSolid : ModeVanilla;
                }
                return m < 0 ? ModeVanilla : (m > ModeHidden ? ModeHidden : m);
            }
            set
            {
                int m = value < 0 ? ModeVanilla : (value > ModeHidden ? ModeHidden : value);
                MxTuning.SetOverride("MiniMapMode", m);
            }
        }

        internal static int Cycle()
        {
            Mode = (Mode + 1) % 3;
            return Mode;
        }

        internal static string ModeName(int mode)
        {
            if (mode == ModeVanilla)
            {
                return "原版";
            }
            return mode == ModeSolid ? "实心" : "隐藏";
        }

        /// <summary>「实心」档才需要顶住父链 alpha。</summary>
        internal static bool Enabled
        {
            get { return Mode == ModeSolid; }
        }

        private static CanvasGroup _grp;
        private static GameObject _root;
        private static CanvasGroup[] _chain;
        private static bool _pinned;
        private static MiniMapController _instRef;
        private static bool _hiddenApplied;
        private static float _origOwnAlpha;
        private static bool _origBlocks;
        private static bool _origInteract;

        private static void Postfix(MiniMapController __instance)
        {
            if (!_init)
            {
                _init = true;
                _fGroup = AccessTools.Field(typeof(MiniMapController), "m_canvasGroup");
                _fMapImage = AccessTools.Field(typeof(MiniMapController), "m_MiniMapImage");
            }
            // 换图时控制器实例会换，缓存的组要跟着换，否则隐藏会按在旧对象上
            if (!ReferenceEquals(__instance, _instRef))
            {
                _instRef = __instance;
                _grp = _fGroup != null ? _fGroup.GetValue(__instance) as CanvasGroup : null;
            }

            int mode = Mode;
            if (mode == ModeHidden)
            {
                // 从「实心」切过来时先把顶住的祖先还原，免得回到原版档还留着实心
                if (_pinned)
                {
                    _pinned = false;
                    RestoreAncestors();
                }
                HideOwnGroup();
                return;
            }
            if (mode == ModeVanilla)
            {
                RestoreOwnGroup();
                if (_pinned)
                {
                    _pinned = false;
                    RestoreAncestors();
                }
                return;
            }
            RestoreOwnGroup();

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

        /// <summary>隐藏档：把控制器自己的显隐组按到 0。原版每帧都会把它写回目标值，所以只能每帧压。</summary>
        private static void HideOwnGroup()
        {
            if (_grp == null)
            {
                return;
            }
            if (!_hiddenApplied)
            {
                _hiddenApplied = true;
                _origOwnAlpha = _grp.alpha;
                _origBlocks = _grp.blocksRaycasts;
                _origInteract = _grp.interactable;
            }
            _grp.alpha = 0f;
            _grp.blocksRaycasts = false;
            _grp.interactable = false;
        }

        private static void RestoreOwnGroup()
        {
            if (!_hiddenApplied)
            {
                return;
            }
            _hiddenApplied = false;
            if (_grp != null)
            {
                // alpha 必须还回去：游戏只在自己的显隐时机写它，不会因为我们松手就淡回来，
                // 不还原就会停在 0，切到「原版 / 实心」都还是空的。
                _grp.alpha = _origOwnAlpha;
                _grp.blocksRaycasts = _origBlocks;
                _grp.interactable = _origInteract;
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
