using System;
using System.Collections.Generic;
using HarmonyLib;
using Mm24f.Character;
using Mm24f.Core;
using UnityEngine;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 主角战车的车灯档位。原版夜战/洞窟自动开的是 VehicleBehavior.SetSpotlight 里
    /// 从 _spotlightPrefab 实例化出来的两个灯（挂在 __LIGHT_00 / __LIGHT_01 定位点上），
    /// 参数全是 prefab 里写死的，所以只能等它生成完之后再调。
    ///
    /// 三档只改照射距离：
    ///   0 原版：把所有被改过的值还原；
    ///   1 更远：亮度、颜色、角度、cookie、阴影都沿用原版，只把 range 拉远；
    ///   2 最远：同上，range 再拉远。
    /// 不再改色温，也不再把亮度抬到 8；亮度始终取原版 Light 的 intensity。
    ///
    /// 只改玩家自己那台，队友和敌方载具的灯不动。
    /// </summary>
    [HarmonyPatch(typeof(VehicleBehavior), "SetSpotlight")]
    internal static class PatchVehicleLight
    {
        internal const int ModeVanilla = 0;
        internal const int ModeFar = 1;
        internal const int ModeFarthest = 2;

        /// <summary>当前灯档；0 原版、1 更远、2 最远。默认原版，不改原车灯。</summary>
        private static int _mode = ModeVanilla;

        private static bool _logged;
        private static float _nextRefresh;
        private static float _nextScan;
        private static readonly List<Light> _tracked = new List<Light>();
        private static readonly Dictionary<Light, LightOrigin> _origin = new Dictionary<Light, LightOrigin>();

        internal static int Mode
        {
            get { return _mode; }
        }

        internal static void SetMode(int mode)
        {
            _mode = Mathf.Clamp(mode, ModeVanilla, ModeFarthest);
            // 立即在下一帧重刷，不等原来的 0.2 s 节流
            _nextRefresh = 0f;
        }

        private sealed class LightOrigin
        {
            internal readonly float Range;
            internal readonly float Intensity;
            internal readonly float SpotAngle;
            internal readonly Color Color;
            internal readonly Texture Cookie;
            internal readonly LightShadows Shadows;
            internal readonly int CullingMask;

            internal LightOrigin(Light l)
            {
                Range = l.range;
                Intensity = l.intensity;
                SpotAngle = l.spotAngle;
                Color = l.color;
                Cookie = l.cookie;
                Shadows = l.shadows;
                CullingMask = l.cullingMask;
            }
        }

        /// <summary>
        /// 持续压档位（0.2 s 一次），每 2 s 兜底扫描一次玩家车灯。
        /// 热重载或灯已经在场上时 SetSpotlight 不会再触发，靠扫描才能把老灯重新纳管。
        /// </summary>
        internal static void Refresh()
        {
            if (Time.unscaledTime < _nextRefresh)
            {
                return;
            }
            _nextRefresh = Time.unscaledTime + 0.2f;
            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + 2f;
                ScanPlayerLights();
            }
            for (int i = _tracked.Count - 1; i >= 0; i--)
            {
                Light l = _tracked[i];
                if (l == null)
                {
                    _tracked.RemoveAt(i);
                    continue;
                }
                if (l.enabled)
                {
                    Apply(l);
                }
                // 旧版的外挂远光已停用；场上如果还留着旧子灯，顺手关掉
                DisableLegacyFarBeam(l);
            }
        }

        private static void DisableLegacyFarBeam(Light baseLight)
        {
            Transform t = baseLight.transform.Find("mmxr_far_beam");
            if (t == null)
            {
                return;
            }
            Light far = t.GetComponent<Light>();
            if (far != null && far.enabled)
            {
                far.enabled = false;
            }
        }

        private static void Apply(Light l)
        {
            LightOrigin o = OriginOf(l);
            if (o == null)
            {
                return;
            }

            // 先把灯恢复成原版值，再按档位只改 range。
            // intensity 始终用原版数值，不再用旧版的 VehLightIntensity=8。
            l.range = o.Range;
            l.intensity = o.Intensity;
            l.spotAngle = o.SpotAngle;
            l.color = o.Color;
            l.cookie = o.Cookie;
            l.shadows = o.Shadows;
            l.cullingMask = o.CullingMask;

            if (_mode == ModeVanilla)
            {
                return;
            }

            float range = _mode == ModeFar
                ? MxTuning.Get("VehLightRangeFar", 240f)
                : MxTuning.Get("VehLightRangeFarthest", 400f);

            // 原版灯本身已经比设定值更远时，不要让“更远/最远”反而变短
            if (range > 0f)
            {
                l.range = range > o.Range ? range : o.Range + 0.01f;
            }
        }

        private static LightOrigin OriginOf(Light l)
        {
            LightOrigin o;
            if (_origin.TryGetValue(l, out o))
            {
                return o;
            }
            o = new LightOrigin(l);
            _origin[l] = o;
            return o;
        }

        /// <summary>扫一遍玩家车上的 __LIGHT_00/__LIGHT_01，把里面的 Light 收进 _tracked。</summary>
        private static void ScanPlayerLights()
        {
            try
            {
                VehicleBehavior[] all = UnityEngine.Object.FindObjectsOfType<VehicleBehavior>();
                for (int i = 0; i < all.Length; i++)
                {
                    VehicleBehavior beh = all[i];
                    if (beh == null || !IsPlayerVehicle(beh))
                    {
                        continue;
                    }
                    for (int idx = 0; idx <= 1; idx++)
                    {
                        Transform locator = FindByName(beh.transform, "__LIGHT_" + idx.ToString("00"));
                        if (locator == null)
                        {
                            continue;
                        }
                        Light[] lights = locator.GetComponentsInChildren<Light>(true);
                        for (int k = 0; k < lights.Length; k++)
                        {
                            Track(lights[k]);
                        }
                    }
                    break;
                }
            }
            catch (Exception)
            {
            }
        }

        private static void Track(Light l)
        {
            if (l == null)
            {
                return;
            }
            if (!_tracked.Contains(l))
            {
                _tracked.Add(l);
                LogOrigin(l);
            }
            OriginOf(l);
        }

        private static void LogOrigin(Light l)
        {
            if (_logged)
            {
                return;
            }
            _logged = true;
            MxLog.I("车灯原值 type=" + l.type
                + " range=" + l.range.ToString("0.##")
                + " intensity=" + l.intensity.ToString("0.##")
                + " angle=" + l.spotAngle.ToString("0.##")
                + " shadows=" + l.shadows
                + " cookie=" + (l.cookie != null ? l.cookie.name : "无")
                + " mask=" + l.cullingMask
                + " color=" + l.color);
        }

        private static void Postfix(VehicleBehavior __instance, int index)
        {
            try
            {
                if (__instance == null || !IsPlayerVehicle(__instance))
                {
                    return;
                }
                Transform locator = FindByName(__instance.transform, "__LIGHT_" + index.ToString("00"));
                if (locator == null)
                {
                    return;
                }
                Light[] lights = locator.GetComponentsInChildren<Light>(true);
                for (int i = 0; i < lights.Length; i++)
                {
                    Light l = lights[i];
                    Track(l);
                    if (l != null)
                    {
                        Apply(l);
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        /// <summary>按名字在子树里找定位点，避免依赖 LocatorFinder 的命名空间。</summary>
        private static Transform FindByName(Transform root, string name)
        {
            if (root == null)
            {
                return null;
            }
            if (root.name == name)
            {
                return root;
            }
            for (int i = 0; i < root.childCount; i++)
            {
                Transform hit = FindByName(root.GetChild(i), name);
                if (hit != null)
                {
                    return hit;
                }
            }
            return null;
        }

        private static bool IsPlayerVehicle(VehicleBehavior beh)
        {
            VehicleBrain brain = beh.GetComponentInParent<VehicleBrain>();
            VehicleEntity ent = brain != null ? brain.GetEntity() : null;
            if (ent == null)
            {
                return false;
            }
            GameManager gm = Singleton<GameManager>.Instance;
            if (gm == null)
            {
                return false;
            }
            HumanEntity leader = gm.GetLeaderHumanEntity(considerIronbase: true);
            VehicleEntity pv = leader != null ? leader.GetVehicle() : null;
            return pv != null && pv.EntityId == ent.EntityId;
        }
    }

}
