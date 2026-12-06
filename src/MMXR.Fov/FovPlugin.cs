using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using Cinemachine;
using HarmonyLib;
using Mm24f.Core;
using MMXR.Shared;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace MMXR.Fov
{
    /// <summary>
    /// 视野（FOV）两档 + 强制关运动模糊。
    ///
    /// 为什么需要：原版设置里没有 FOV 项，第三人称相机的 Lens 是写死在 prefab 上的窄视野，
    /// 转向时画面角速度大，是玩久了犯晕的首要原因。
    ///
    /// 做法：全部虚拟相机都记下出厂 FOV，舒适档按倍数放大（倍数走 mmxr-tuning.json 的 FovComfortMul），
    /// 原版档原样还原；炮镜（_aimView）不参与，它的 FOV 归原版变焦管。
    /// 运动模糊不是选项——每两秒检查 PostProcessingVolume，发现被打开就 Override(false)。
    /// </summary>
    [BepInPlugin(MxId.Fov, "MMXR 视野", MxVersion.Value)]
    public class FovPlugin : BaseUnityPlugin
    {
        private const string ModeId = "fov.mode";

        /// <summary>两档：0 舒适（默认，放大视野）、1 原版。</summary>
        private static readonly string[] ModeNames = { "舒适", "原版" };

        /// <summary>参与改 FOV 的虚拟相机字段。炮镜 _aimView 不在列：它的 FOV 由原版变焦驱动。</summary>
        private static readonly string[] CamFields =
        {
            "_fieldVehicleFreeLook", "_fieldHumanFreeLook",
            "_dungeonVehicleFreeLook", "_dungeonHumanFreeLook",
            "_fieldVehicleLockOn", "_fieldHumanLockOn",
            "_dungeonVehicleLockOn", "_dungeonHumanLockOn"
        };

        private static readonly Dictionary<string, FieldInfo> _fields = new Dictionary<string, FieldInfo>();
        private static readonly Dictionary<string, float> _origin = new Dictionary<string, float>();

        private static int _mode;
        private static bool _dumped;
        private static bool _blurLogged;
        private static float _nextApply;
        private static float _nextBlurCheck;

        private void Awake()
        {
            MxHotkey.UseConfig("MMXR 视野", Config);
            MxDeps.RequireShared("MMXR 视野", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.Fov, "MMXR 视野", Info.Metadata.Version.ToString(), "FOV 两档 + 强制关运动模糊");
            // F6：视野在左下角键位条上占一格，键位重排后不再用 Ctrl 组合
            MxHotkey.RegisterCycle("MMXR 视野", ModeId, "视野", ModeNames, KeyCode.F6, false,
                "F6 循环：舒适（视野放大，默认）/ 原版", 40);
            MxHotkey.SetAlways(ModeId, true);
            MxHotkey.SetState(ModeId, 0);
            MxLog.I("视野 已装：默认「舒适」，倍数 FovComfortMul=" + Mul.ToString("0.00")
                + "；运动模糊强制关");
        }

        private void Update()
        {
            if (MxHotkey.Pressed(ModeId))
            {
                _mode = MxHotkey.Cycle(ModeId);
                MxLog.I("视野 切到 " + ModeNames[Mathf.Clamp(_mode, 0, ModeNames.Length - 1)]);
                Apply();
                _nextApply = Time.unscaledTime + 0.25f;
            }
            if (Time.unscaledTime >= _nextApply)
            {
                _nextApply = Time.unscaledTime + 0.25f;
                Apply();
            }
            if (Time.unscaledTime >= _nextBlurCheck)
            {
                _nextBlurCheck = Time.unscaledTime + 2f;
                KillMotionBlur();
            }
        }

        private static float Mul
        {
            // 原版出厂是 35° 竖直视野（≈60° 水平）；1.45 抬到 ≈50.75° 竖直（≈81° 水平）
            get { return Mathf.Clamp(MxTuning.Get("FovComfortMul", 1.45f), 1f, 2.5f); }
        }

        private void Apply()
        {
            CamController cc = Singleton<CamController>.Instance;
            if (cc == null || cc.Camera == null)
            {
                return;
            }
            bool comfort = _mode == 0;
            float mul = Mul;
            for (int i = 0; i < CamFields.Length; i++)
            {
                CinemachineVirtualCamera vc = Cam(cc, CamFields[i]);
                if (vc == null)
                {
                    continue;
                }
                LensSettings lens = vc.m_Lens;
                float orig;
                if (!_origin.TryGetValue(CamFields[i], out orig))
                {
                    orig = lens.FieldOfView;
                    if (orig <= 1f)
                    {
                        // 相机还没配过镜头，等下一轮再记
                        continue;
                    }
                    _origin[CamFields[i]] = orig;
                }
                float want = comfort ? orig * mul : orig;
                if (Mathf.Abs(lens.FieldOfView - want) > 0.01f)
                {
                    lens.FieldOfView = want;
                    vc.m_Lens = lens;
                }
            }
            if (!_dumped && _origin.Count >= 2)
            {
                _dumped = true;
                foreach (KeyValuePair<string, float> kv in _origin)
                {
                    MxLog.I("视野 出厂 " + kv.Key + " = " + kv.Value.ToString("0.0") + "°");
                }
            }
        }

        private static CinemachineVirtualCamera Cam(CamController cc, string field)
        {
            FieldInfo fi;
            if (!_fields.TryGetValue(field, out fi))
            {
                fi = AccessTools.Field(typeof(CamController), field);
                if (fi == null)
                {
                    MxLog.W("视野 找不到相机字段 " + field + "，跳过");
                    _fields[field] = null;
                    return null;
                }
                _fields[field] = fi;
            }
            if (fi == null)
            {
                return null;
            }
            try
            {
                return fi.GetValue(cc) as CinemachineVirtualCamera;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>运动模糊一律关掉：原版在调试画质菜单里才能关，正式界面没有入口。</summary>
        private static void KillMotionBlur()
        {
            if (MxTuning.Get("FovNoMotionBlur", 1f) < 0.5f)
            {
                return;
            }
            try
            {
                GameObject go = GameObject.FindWithTag("PostProcessingVolume");
                if (go == null)
                {
                    return;
                }
                PostProcessVolume vol = go.GetComponent<PostProcessVolume>();
                if (vol == null || vol.profile == null)
                {
                    return;
                }
                MotionBlur mb = vol.profile.GetSetting<MotionBlur>();
                if (mb == null || mb.enabled == null)
                {
                    return;
                }
                if (!_blurLogged)
                {
                    _blurLogged = true;
                    Bloom bl = vol.profile.GetSetting<Bloom>();
                    DepthOfField dof = vol.profile.GetSetting<DepthOfField>();
                    MxLog.I("后处理现状：运动模糊=" + (mb.enabled.value ? "开" : "关")
                        + "、泛光=" + (bl == null ? "无" : (bl.enabled.value ? "开" : "关"))
                        + "、景深=" + (dof == null ? "无" : (dof.enabled.value ? "开" : "关")));
                }
                if (mb.enabled.value || !mb.enabled.overrideState)
                {
                    mb.enabled.Override(false);
                    MxLog.I("运动模糊 已强制关闭");
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
