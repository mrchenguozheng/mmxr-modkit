using System;
using System.Collections.Generic;
using HarmonyLib;
using Mm24f.Character;
using Mm24f.Core;
using Mm24f.Master;
using UnityEngine;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 主角战车的车灯：一套自己的灯，跟原版那两盏 Spot 完全脱钩。
    ///
    /// 原版灯由 VehicleBehavior.UpdateSpotlight 按昼夜开关，参数写死在 _spotlightPrefab 里，
    /// 白天一律关掉，而且暗、近。这里不再改它、也不再劫持它的开关：
    /// 直接在 __LIGHT_00 / __LIGHT_01 两个定位点上另外 Instantiate 一套自己的灯
    /// （名字 mmxr_lamp），**不**登记进 VehicleBehavior._spotlights，
    /// 所以原版的 TurnOnSpotlight / TurnOffSpotlight、昼夜判定、下车 requestOff、
    /// F_FORCE_FLASHLIGHT_OFF 剧情旗标全都碰不到它。晚上两套叠在一起，原版那点亮度影响很小。
    ///
    /// 三档（自己的灯都跟昼夜无关，白天也亮）：
    ///   0 原版：自己的灯 enabled = false，画面完全交给原版那套 —— 原版灯在夜里会自己亮；
    ///   1 更远：range × 2.5，亮度沿用 prefab；
    ///   2 远光：range 比「更远」再远一截（× 4），亮度只加一点点（× 1.3）。
    /// 倍数走 mmxr-tuning.json（VehLamp*），基准值取自 _spotlightPrefab 而不是场上实例，
    /// 免得复用旧灯时把已经放大过一轮的值再放大一次。
    /// </summary>
    internal static class PatchVehicleLight
    {
        internal const int ModeOff = 0;
        internal const int ModeFar = 1;
        internal const int ModeBright = 2;

        private const string LampName = "mmxr_lamp";
        /// <summary>建灯失败时的重试间隔。</summary>
        private const float BuildRetry = 0.5f;
        /// <summary>兜底扫描玩家车的间隔（FindObjectsOfType 不算便宜）。</summary>
        private const float ScanInterval = 2f;

        private static int _mode = ModeOff;
        private static bool _bound;
        private static float _nextBuild;
        private static float _nextRefresh;
        private static float _nextScan;
        private static int _appliedMode = -1;

        private static GameObject _prefab;
        private static VehicleBehavior _car;
        private static float _baseRange = 60f;
        private static float _baseIntensity = 3f;
        private static AccessTools.FieldRef<VehicleBehavior, GameObject> _prefabRef;

        private static readonly List<Light> _lamps = new List<Light>();

        internal static int Mode
        {
            get { return _mode; }
        }

        internal static void SetMode(int mode)
        {
            _mode = Mathf.Clamp(mode, ModeOff, ModeBright);
            // 立刻在下一帧生效，不等 0.2 s 节流
            _nextRefresh = 0f;
        }

        /// <summary>每帧由 HeadlampPlugin.Update 调用，内部 0.2 s 节流。</summary>
        internal static void Refresh()
        {
            if (Time.unscaledTime < _nextRefresh)
            {
                return;
            }
            _nextRefresh = Time.unscaledTime + 0.2f;

            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + ScanInterval;
                ScanPlayerVehicle();
            }
            if (_car == null)
            {
                return;
            }

            Bind();
            TryGetPrefab();
            PruneLamps();

            if (_mode == ModeOff)
            {
                // 关：只把灯压暗，不销毁 —— 切回来时免一次 Instantiate
                for (int i = 0; i < _lamps.Count; i++)
                {
                    if (_lamps[i].enabled)
                    {
                        _lamps[i].enabled = false;
                    }
                }
                return;
            }

            if (_lamps.Count < 2 && Time.unscaledTime >= _nextBuild)
            {
                _nextBuild = Time.unscaledTime + BuildRetry;
                BuildLamps();
            }
            ApplyMode();
        }

        private static void Bind()
        {
            if (_bound)
            {
                return;
            }
            _bound = true;
            try
            {
                _prefabRef = AccessTools.FieldRefAccess<VehicleBehavior, GameObject>("_spotlightPrefab");
            }
            catch (Exception)
            {
                _prefabRef = null;
                MxLog.I("车灯 取不到 _spotlightPrefab 字段，独立灯无法建立");
            }
        }

        private static void TryGetPrefab()
        {
            if (_prefab != null || _prefabRef == null)
            {
                return;
            }
            try
            {
                _prefab = _prefabRef(_car);
            }
            catch (Exception)
            {
                _prefab = null;
            }
            if (_prefab == null)
            {
                return;
            }
            // 基准值取 prefab 原件：场上实例可能已经被上一轮档位改过
            Light pl = _prefab.GetComponent<Light>();
            if (pl != null)
            {
                _baseRange = pl.range > 0f ? pl.range : 60f;
                _baseIntensity = pl.intensity > 0f ? pl.intensity : 3f;
            }
        }

        private static void PruneLamps()
        {
            for (int i = _lamps.Count - 1; i >= 0; i--)
            {
                if (_lamps[i] == null)
                {
                    _lamps.RemoveAt(i);
                }
            }
        }

        private static void BuildLamps()
        {
            if (_car == null || _prefab == null)
            {
                return;
            }
            for (int idx = 0; idx <= 1; idx++)
            {
                Transform locator = FindByName(_car.transform, "__LIGHT_" + idx.ToString("00"));
                if (locator == null)
                {
                    continue;
                }
                // 同名直接复用：热重载插件后场上灯还在，不必重造
                Transform exist = locator.Find(LampName);
                if (exist != null)
                {
                    Light el = exist.GetComponent<Light>();
                    if (el != null && !_lamps.Contains(el))
                    {
                        _lamps.Add(el);
                    }
                    continue;
                }
                try
                {
                    GameObject go = UnityEngine.Object.Instantiate(_prefab, locator);
                    go.name = LampName;
                    Light l = go.GetComponent<Light>();
                    if (l == null)
                    {
                        UnityEngine.Object.Destroy(go);
                        continue;
                    }
                    int field = LayerMask.NameToLayer("Field");
                    if (idx == 0 && field >= 0)
                    {
                        l.cullingMask = 1 << field;
                    }
                    _lamps.Add(l);
                    MxLog.I("车灯 独立灯已挂 idx=" + idx
                        + " range=" + l.range.ToString("0.##")
                        + " intensity=" + l.intensity.ToString("0.##")
                        + " mask=" + l.cullingMask);
                }
                catch (Exception)
                {
                }
            }
            _appliedMode = -1;
        }

        private static void ApplyMode()
        {
            if (_appliedMode == _mode)
            {
                return;
            }
            _appliedMode = _mode;

            float rangeMul;
            float intensityMul;
            if (_mode == ModeFar)
            {
                rangeMul = MxTuning.Get("VehLampFarRangeMul", 2.5f);
                intensityMul = MxTuning.Get("VehLampFarIntensityMul", 1f);
            }
            else
            {
                rangeMul = MxTuning.Get("VehLampBrightRangeMul", 4f);
                intensityMul = MxTuning.Get("VehLampBrightIntensityMul", 1.3f);
            }
            if (rangeMul <= 0f)
            {
                rangeMul = 1f;
            }
            if (intensityMul <= 0f)
            {
                intensityMul = 1f;
            }

            for (int i = _lamps.Count - 1; i >= 0; i--)
            {
                Light l = _lamps[i];
                if (l == null)
                {
                    _lamps.RemoveAt(i);
                    continue;
                }
                l.range = _baseRange * rangeMul;
                l.intensity = _baseIntensity * intensityMul;
                l.enabled = true;
            }
        }

        private static void ScanPlayerVehicle()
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
                    bool same = _car != null && _car.GetInstanceID() == beh.GetInstanceID();
                    _car = beh;
                    if (!same)
                    {
                        // 换车：旧灯挂在旧车上，随旧车走；清表重新建
                        _lamps.Clear();
                        _prefab = null;
                        _appliedMode = -1;
                        MxLog.I("车灯 玩家车=" + beh.name);
                    }
                    return;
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

        internal static bool IsPlayerVehicle(VehicleBehavior beh)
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
