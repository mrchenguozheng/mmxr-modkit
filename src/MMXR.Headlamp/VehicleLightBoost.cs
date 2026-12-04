using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Mm24f.Character;
using Mm24f.Core;
using Mm24f.Master;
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
    ///   1 更远：亮度、颜色、角度、cookie、阴影都沿用原版，只把 range 放大到原版 2 倍；
    ///   2 最远：同上，range 放大到原版 3 倍。
    /// 不再改色温，也不再把亮度抬到 8；亮度始终取原版 Light 的 intensity。
    ///
    /// 只改玩家自己那台，队友和敌方载具的灯不动。
    /// </summary>
    [HarmonyPatch(typeof(VehicleBehavior), "SetSpotlight")]
    internal static class PatchVehicleLight    {
        internal const int ModeVanilla = 0;
        internal const int ModeFar = 1;
        internal const int ModeFarthest = 2;

        /// <summary>当前灯档；0 原版、1 更远、2 最远。默认原版，不改原车灯。</summary>
        private static int _mode = ModeVanilla;

        private static bool _logged;
        private static float _nextRefresh;
        private static float _nextScan;
        /// <summary>上一次真正写进 Light 的档位。-1 表示还没写过。</summary>
        private static int _appliedMode = -1;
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

            // 档位没变就不重写灯的属性：cookie / shadows / cullingMask 每次赋值都可能让渲染管线重算，
            // 稳定状态下没必要每 0.2 s 全量刷一遍。新纳管的灯在 Track 里已经按当前档位写过一次。
            bool remode = _mode != _appliedMode;
            if (remode)
            {
                _appliedMode = _mode;
            }

            for (int i = _tracked.Count - 1; i >= 0; i--)
            {
                Light l = _tracked[i];
                if (l == null)
                {
                    _tracked.RemoveAt(i);
                    continue;
                }
                if (remode && l.enabled)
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

            float mul = _mode == ModeFar
                ? MxTuning.Get("VehLightRangeFarMul", 2f)
                : MxTuning.Get("VehLightRangeFarthestMul", 3f);

            // 以原版 range 为基准按倍数放大；原版本身更远时也不会反而变短
            if (mul > 0f)
            {
                l.range = o.Range * mul;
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
            OriginOf(l);
            if (!_tracked.Contains(l))
            {
                _tracked.Add(l);
                LogOrigin(l);
                // 新纳管的灯立刻按当前档位写一次；之后 Refresh 只在档位变化时才重写
                Apply(l);
            }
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

        internal static bool IsPlayerVehicle(VehicleBehavior beh)        {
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

    /// <summary>
    /// 后两档白天也亮。原版 <c>VehicleBehavior.UpdateSpotlight</c> 只在 <c>GameManager.IsNightTime</c>
    /// 为真时调用 TurnOnSpotlight 生成两盏 Spot，白天一律 TurnOff 把它们销毁；所以只把 range 放大
    /// 的话，白天照样不亮。
    ///
    /// 这里在档位非 0 时跳过昼夜判定，直接开灯。仍然尊重原版的四种「要求关灯」：
    /// requestOff（下车/熄火）、F_FORCE_FLASHLIGHT_OFF 剧情旗标、玩家手动开关拨到 OFF、
    /// 车辆 param 的 FlashlightControl = NEVER。
    /// </summary>
    [HarmonyPatch(typeof(VehicleBehavior), "UpdateSpotlight")]
    internal static class PatchVehicleLightAlwaysOn
    {
        /// <summary>灯不在场时的重试间隔。</summary>
        private const float RetryInterval = 0.5f;

        private static bool _init;
        private static float _nextTry;
        private static Action<VehicleBehavior> _turnOn;
        private static AccessTools.FieldRef<VehicleBehavior, List<GameObject>> _spotRef;
        private static AccessTools.FieldRef<VehicleBehavior, MmMap.FlashlightControl> _controlRef;

        private static void Ensure()
        {
            if (_init)
            {
                return;
            }
            _init = true;
            try
            {
                MethodInfo mi = AccessTools.Method(typeof(VehicleBehavior), "TurnOnSpotlight");
                _turnOn = mi != null ? AccessTools.MethodDelegate<Action<VehicleBehavior>>(mi) : null;
            }
            catch (Exception)
            {
                _turnOn = null;
            }
            try
            {
                _spotRef = AccessTools.FieldRefAccess<VehicleBehavior, List<GameObject>>("_spotlights");
            }
            catch (Exception)
            {
                _spotRef = null;
            }
            try
            {
                _controlRef = AccessTools.FieldRefAccess<VehicleBehavior, MmMap.FlashlightControl>("_flashlightControl");
            }
            catch (Exception)
            {
                _controlRef = null;
            }
        }

        private static bool Prefix(VehicleBehavior __instance, bool requestOff)
        {
            if (PatchVehicleLight.Mode == PatchVehicleLight.ModeVanilla || requestOff || __instance == null)
            {
                return true;
            }
            Ensure();
            if (_turnOn == null)
            {
                return true;
            }
            try
            {
                if (!PatchVehicleLight.IsPlayerVehicle(__instance))
                {
                    return true;
                }

                // 灯已经在场上：直接跳过原版的昼夜分支，什么都不做。
                // 每帧成本只有一次 List 遍历，不实例化、不改材质、不走反射。
                List<GameObject> live = _spotRef != null ? _spotRef(__instance) : null;
                if (live != null && live.Count > 0)
                {
                    bool anyAlive = false;
                    for (int i = 0; i < live.Count; i++)
                    {
                        if (live[i] != null)
                        {
                            anyAlive = true;
                            break;
                        }
                    }
                    if (anyAlive)
                    {
                        return false;
                    }
                    // 只剩被销毁的残骸：清掉，否则 TurnOnSpotlight 首行 Count != 0 会直接返回，永远重建不出来
                    live.Clear();
                }

                GameManager gm = Singleton<GameManager>.Instance;
                if (gm == null || gm.GetIntegerFlag("F_FORCE_FLASHLIGHT_OFF") != 0)
                {
                    return true;
                }
                HumanBehavior.FlashLightSwitch sw = __instance.FlashLight;
                if (sw == HumanBehavior.FlashLightSwitch.OFF)
                {
                    return true;
                }
                if (sw == HumanBehavior.FlashLightSwitch.AUTO && _controlRef != null
                    && _controlRef(__instance) == MmMap.FlashlightControl.NEVER)
                {
                    return true;
                }

                // 灯不在场：限流后重试。__LIGHT_00/01 定位点缺失或 prefab 出错时，原版 SetSpotlight
                // 每帧都会抛 ArgumentException 再被自己吞掉 —— 不限流就是每帧抛异常 + 每帧实例化尝试。
                if (Time.unscaledTime < _nextTry)
                {
                    return false;
                }
                _nextTry = Time.unscaledTime + RetryInterval;
                _turnOn(__instance);
                return false;
            }
            catch (Exception)
            {
                return true;
            }
        }
    }

}
