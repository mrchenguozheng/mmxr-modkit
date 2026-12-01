using System.Collections.Generic;
using HarmonyLib;
using Mm24f.Character;
using Mm24f.Core;
using UnityEngine;

namespace MMXR.PartyVehicle
{
    /// <summary>
    /// 主角战车的车灯增强。原版夜战/洞窟自动开的是 VehicleBehavior.SetSpotlight 里
    /// 从 _spotlightPrefab 实例化出来的两个灯（挂在 __LIGHT_00 / __LIGHT_01 定位点上），
    /// 参数全是 prefab 里写死的，所以只能等它生成完之后再调。
    ///
    /// 只改玩家自己那台，队友和敌方载具的灯不动；数值走 pv-tuning.json 热调：
    /// VehLightRange / VehLightIntensity / VehLightAngle。
    /// </summary>
    [HarmonyPatch(typeof(VehicleBehavior), "SetSpotlight")]
    internal static class PatchVehicleLight
    {
        private static bool _logged;
        private static float _nextRefresh;
        private static float _nextScan;
        private static readonly List<Light> _tracked = new List<Light>();

        /// <summary>
        /// 持续压参数（0.2 s 一次）。另外每 2 s 做一次兜底扫描：
        /// 热重载或灯已经在场上时 SetSpotlight 不会再触发，靠扫描才能把老灯重新纳管，
        /// 否则改完 JSON 要等灯关一次再开才生效。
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
                // 远光束是子物体上的独立 Light，父灯的 Light 关掉它不会跟着灭，得手动同步
                EnsureFarBeam(l);
            }
            PatchHumanLight.RefreshHuman();
        }

        /// <summary>
        /// 主灯是大角度、低亮度（近处不炸眼），远处还是吃不到光，所以每盏车灯再挂一束
        /// 窄而远的 Spot，只负责照亮远处中轴。挂在原灯的子节点上，位置朝向跟着原灯走。
        /// </summary>
        private static void EnsureFarBeam(Light baseLight)
        {
            Transform t = baseLight.transform;
            Transform existing = t.Find("pv_far_beam");
            // 关掉开关时不能只是不再新建：已经挂上去的子灯要显式关掉，否则会一直亮
            if (PatchUpdateFollowState.VehLightFarBeam < 0.5f)
            {
                if (existing != null)
                {
                    Light off = existing.GetComponent<Light>();
                    if (off != null && off.enabled)
                    {
                        off.enabled = false;
                    }
                }
                return;
            }
            if (existing != null)
            {
                Light lost = existing.GetComponent<Light>();
                ApplyFar(lost);
                if (lost != null)
                {
                    lost.enabled = baseLight.enabled;
                }
                return;
            }
            GameObject go = new GameObject("pv_far_beam");
            go.transform.SetParent(t, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            Light far = go.AddComponent<Light>();
            far.type = LightType.Spot;
            far.shadows = LightShadows.None;
            far.cullingMask = ~0;
            ApplyFar(far);
            far.enabled = baseLight.enabled;
        }

        private static void ApplyFar(Light far)
        {
            if (far == null)
            {
                return;
            }
            far.range = PatchUpdateFollowState.VehLightFarRange;
            far.intensity = PatchUpdateFollowState.VehLightFarIntensity;
            far.spotAngle = PatchUpdateFollowState.VehLightFarAngle;
            far.color = new Color(
                PatchUpdateFollowState.VehLightColorR,
                PatchUpdateFollowState.VehLightColorG,
                PatchUpdateFollowState.VehLightColorB);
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
                            if (lights[k] != null && !_tracked.Contains(lights[k]))
                            {
                                _tracked.Add(lights[k]);
                                LogOrigin(lights[k]);
                            }
                        }
                    }
                    break;
                }
            }
            catch (System.Exception)
            {
            }
        }

        private static void LogOrigin(Light l)
        {
            if (_logged)
            {
                return;
            }
            _logged = true;
            PartyVehiclePlugin.Log.LogInfo("[PV] 车灯原值 type=" + l.type
                + " range=" + l.range.ToString("0.##")
                + " intensity=" + l.intensity.ToString("0.##")
                + " angle=" + l.spotAngle.ToString("0.##")
                + " shadows=" + l.shadows
                + " cookie=" + (l.cookie != null ? l.cookie.name : "无")
                + " mask=" + l.cullingMask
                + " color=" + l.color);
        }

        private static void Apply(Light l)
        {
            float range = PatchUpdateFollowState.VehLightRange;
            float intensity = PatchUpdateFollowState.VehLightIntensity;
            float angle = PatchUpdateFollowState.VehLightAngle;
            if (range > 0f)
            {
                l.range = range;
            }
            if (intensity > 0f)
            {
                l.intensity = intensity;
            }
            if (angle > 0f)
            {
                l.spotAngle = angle;
            }
            l.color = new Color(
                PatchUpdateFollowState.VehLightColorR,
                PatchUpdateFollowState.VehLightColorG,
                PatchUpdateFollowState.VehLightColorB);
            if (PatchUpdateFollowState.VehLightNoCookie >= 0.5f && l.cookie != null)
            {
                l.cookie = null;
            }
            if (PatchUpdateFollowState.VehLightNoShadow >= 0.5f && l.shadows != LightShadows.None)
            {
                l.shadows = LightShadows.None;
            }
            // 原版 index=0 那盏灯的 cullingMask 被硬写成只有 Field 层，怪/车根本收不到这束光
            if (PatchUpdateFollowState.VehLightAllMask >= 0.5f && l.cullingMask != ~0)
            {
                l.cullingMask = ~0;
            }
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
                List<Light> all = new List<Light>(lights);
                if (all.Count == 0)
                {
                    return;
                }
                for (int i = 0; i < all.Count; i++)
                {
                    Light l = all[i];
                    if (l == null)
                    {
                        continue;
                    }
                    if (!_tracked.Contains(l))
                    {
                        _tracked.Add(l);
                    }
                    LogOrigin(l);
                    Apply(l);
                }
            }
            catch (System.Exception)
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

    /// <summary>
    /// 人形步行时的手电（HumanSpotlight，TurnOnSpotlight 里从 prefab 实例化）。
    /// 只压亮度/距离/角度/颜色，cullingMask 交给原版 SetLayer（它按队伍序号排除自己那层，
    /// 硬改会让自己被自己的手电照亮）。
    /// </summary>
    [HarmonyPatch(typeof(HumanSpotlight), "Setup")]
    internal static class PatchHumanLight
    {
        private static readonly List<Light> _tracked = new List<Light>();
        private static bool _logged;

        private static void Postfix(HumanSpotlight __instance)
        {
            try
            {
                if (__instance == null)
                {
                    return;
                }
                Light l = Traverse.Create(__instance).Field("_light").GetValue<Light>();
                if (l == null)
                {
                    return;
                }
                if (!_tracked.Contains(l))
                {
                    _tracked.Add(l);
                    if (!_logged)
                    {
                        _logged = true;
                        PartyVehiclePlugin.Log.LogInfo("[PV] 人物手电原值 type=" + l.type
                            + " range=" + l.range.ToString("0.##")
                            + " intensity=" + l.intensity.ToString("0.##")
                            + " angle=" + l.spotAngle.ToString("0.##")
                            + " shadows=" + l.shadows
                            + " cookie=" + (l.cookie != null ? l.cookie.name : "无")
                            + " mask=" + l.cullingMask);
                    }
                }
                ApplyHuman(l);
            }
            catch (System.Exception)
            {
            }
        }

        /// <summary>由 PatchVehicleLight.Refresh 每 0.2 s 顺带压一次，改 JSON 立即跟上。</summary>
        internal static void RefreshHuman()
        {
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
                    ApplyHuman(l);
                }
            }
        }

        private static void ApplyHuman(Light l)
        {
            float range = PatchUpdateFollowState.HumanLightRange;
            float intensity = PatchUpdateFollowState.HumanLightIntensity;
            float angle = PatchUpdateFollowState.HumanLightAngle;
            if (range > 0f)
            {
                l.range = range;
            }
            if (intensity > 0f)
            {
                l.intensity = intensity;
            }
            if (angle > 0f)
            {
                l.spotAngle = angle;
            }
            l.color = new Color(
                PatchUpdateFollowState.HumanLightColorR,
                PatchUpdateFollowState.HumanLightColorG,
                PatchUpdateFollowState.HumanLightColorB);
        }
    }
}
