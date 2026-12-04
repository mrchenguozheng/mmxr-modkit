using System.Reflection;
using Cinemachine;
using HarmonyLib;
using Mm24f.Core;
using MMXR.Shared;
using UnityEngine;

namespace MMXR.FreeLook
{
    /// <summary>
    /// 在 CamController.Update 之后补一次鼠标位移。
    ///
    /// 原版同一段逻辑（见 Update 的 IL）：只有方向键读 "Camera Horizontal/Vertical"，
    /// 换算成角度后调 FreeCamera.SetDeltaAngle(dX, dY)。这里不改原版，只在它算完之后
    /// 额外把鼠标的这一帧位移叠加上去，方向键仍然可用。
    ///
    /// 炮镜（AIM_VIEW）走的是另一套：CinemachineVirtualCamera + CinemachinePOV，
    /// 相机角度就存在 _aimViewPov 的两个 AxisState.Value 里，直接往这两个值上加即可。
    /// 开镜时游戏会拿炮塔朝向重置一次 Value，之后没人再动它，所以叠加是稳的。
    /// </summary>
    [HarmonyPatch(typeof(CamController), "Update")]
    internal static class MouseLookPatch
    {
        /// <summary>度/像素位移单位。0.16 实测太肉，调到 0.5；可被 mmxr-tuning.json 的 MouseLookSens 覆盖。</summary>
        private const float DefaultSens = 0.5f;

        /// <summary>炮镜视角窄，同样的鼠标位移看着更猛，起步给 0.35；AimLookSens 可覆盖。</summary>
        private const float DefaultAimSens = 0.35f;

        /// <summary>每帧多少像素以内当手抖丢掉。MouseLookDeadzone 可覆盖，设 0 关掉。</summary>
        private const float DefaultDeadzone = 1.5f;

        private static readonly FieldInfo VcamField = AccessTools.Field(typeof(CamController), "_currentVirtualCamera");
        private static readonly FieldInfo LockField = AccessTools.Field(typeof(CamController), "_lockUserControl");
        private static readonly FieldInfo AimPovField = AccessTools.Field(typeof(CamController), "_aimViewPov");

        private static bool _lockedByUs;
        private static CursorLockMode _savedLock;
        private static bool _savedVisible;
        private static bool _logged;
        private static bool _loggedAim;

        private static void Postfix(CamController __instance)
        {
            if (__instance == null)
            {
                Release();
                return;
            }

            if (MxTuning.Get("MouseLook", 1f) < 0.5f || Locked(__instance))
            {
                Release();
                return;
            }

            CamController.CamMode mode = __instance.GetCamMode();
            if (mode == CamController.CamMode.AIM_VIEW)
            {
                AimLook(__instance);
                return;
            }
            if (mode != CamController.CamMode.FREELOOK)
            {
                Release();
                return;
            }

            FreeCamera free = null;
            if (VcamField != null)
            {
                Component vcam = VcamField.GetValue(__instance) as Component;
                if (vcam != null)
                {
                    free = vcam.GetComponent<FreeCamera>();
                }
            }
            if (free == null)
            {
                Release();
                return;
            }

            Hold();
            float dz = MxTuning.Get("MouseLookDeadzone", DefaultDeadzone);
            float dx = WithoutJitter(Input.GetAxisRaw("Mouse X"), dz);
            float dy = WithoutJitter(Input.GetAxisRaw("Mouse Y"), dz);
            if (dx == 0f && dy == 0f)
            {
                return;
            }

            float sens = MxTuning.Get("MouseLookSens", DefaultSens);
            if (sens <= 0f)
            {
                sens = DefaultSens;
            }
            // 实测：向右推鼠标要让 angleY 增大，画面才是「视角右转」；鼠标上推给正（相机下沉 = 抬头）
            free.SetDeltaAngle(dy * sens, dx * sens);
            if (!_logged)
            {
                _logged = true;
                MxLog.I("FREELOOK 鼠标视角：已接管（" + free.name + "）");
            }
        }

        /// <summary>炮镜：往 CinemachinePOV 的两个轴值上叠鼠标位移。</summary>
        private static void AimLook(CamController cam)
        {
            CinemachinePOV pov = AimPovField == null ? null : AimPovField.GetValue(cam) as CinemachinePOV;
            if (pov == null)
            {
                Release();
                return;
            }

            Hold();
            float dz = MxTuning.Get("MouseLookDeadzone", DefaultDeadzone);
            float dx = WithoutJitter(Input.GetAxisRaw("Mouse X"), dz);
            float dy = WithoutJitter(Input.GetAxisRaw("Mouse Y"), dz);
            if (dx == 0f && dy == 0f)
            {
                return;
            }

            float sens = MxTuning.Get("AimLookSens", DefaultAimSens);
            if (sens <= 0f)
            {
                sens = DefaultAimSens;
            }

            AddAxis(pov, true, dx * sens);
            AddAxis(pov, false, dy * sens);

            if (!_loggedAim)
            {
                _loggedAim = true;
                MxLog.I("FREELOOK 鼠标视角：炮镜已接管（" + cam.name + "）");
            }
        }

        /// <summary>AxisState 是结构体，改完要写回；不环绕的一侧按游戏给的 min/max 夹住。</summary>
        private static void AddAxis(CinemachinePOV pov, bool horizontal, float delta)
        {
            AxisState axis = horizontal ? pov.m_HorizontalAxis : pov.m_VerticalAxis;
            axis.Value += delta;
            if (axis.m_Wrap)
            {
                if (axis.Value > 180f)
                {
                    axis.Value -= 360f;
                }
                else if (axis.Value < -180f)
                {
                    axis.Value += 360f;
                }
            }
            else
            {
                if (axis.Value < axis.m_MinValue)
                {
                    axis.Value = axis.m_MinValue;
                }
                else if (axis.Value > axis.m_MaxValue)
                {
                    axis.Value = axis.m_MaxValue;
                }
            }

            if (horizontal)
            {
                pov.m_HorizontalAxis = axis;
            }
            else
            {
                pov.m_VerticalAxis = axis;
            }
        }

        /// <summary>
        /// 消手抖：小于 dz 像素的位移当噪声丢掉；超过的减掉 dz，于是刚过阈值时是从 0 平滑起步，
        /// 不会在阈值那一格突然跳一下。
        /// </summary>
        private static float WithoutJitter(float v, float dz)
        {
            if (dz <= 0f)
            {
                return v;
            }
            float a = Mathf.Abs(v);
            if (a <= dz)
            {
                return 0f;
            }
            return v - Mathf.Sign(v) * dz;
        }

        private static bool Locked(CamController cam)
        {
            if (LockField == null)
            {
                return false;
            }
            object raw = LockField.GetValue(cam);
            return raw is int && (int)raw != 0;
        }

        /// <summary>自由视角期间把光标钉在窗口里，否则鼠标滑到屏幕边缘就没有位移了。</summary>
        private static void Hold()
        {
            if (_lockedByUs)
            {
                return;
            }
            _savedLock = Cursor.lockState;
            _savedVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            _lockedByUs = true;
        }

        private static void Release()
        {
            if (!_lockedByUs)
            {
                return;
            }
            Cursor.lockState = _savedLock;
            Cursor.visible = _savedVisible;
            _lockedByUs = false;
        }

        /// <summary>插件卸载或场景切换时用，保证光标状态放回去。</summary>
        internal static void Shutdown()
        {
            Release();
        }
    }
}
