using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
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
        /// <summary>
        /// 左右（yaw）灵敏度，单位是「度 / Mouse X 轴值」。
        /// Unity 的 Mouse X 已经是 像素 × InputManager.sensitivity(0.1)，所以 1.0 大致等于
        /// 每 10 个物理像素转 1°；0.5 时代甩满一屏（2560 px）才转 128°，所以显得不跟手。
        /// </summary>
        private const float DefaultSensX = 1.5f;

        /// <summary>上下（pitch）灵敏度。范围只有 ±60°，慢一些不碍事，单独给一档。</summary>
        private const float DefaultSensY = 0.6f;

        /// <summary>总乘数，老配置里的 MouseLookSens 仍然管用（默认 1）。</summary>
        private const float DefaultSensScale = 1f;

        /// <summary>炮镜视角窄，同样的鼠标位移看着更猛，起步给 0.35；AimLookSens 可覆盖。</summary>
        private const float DefaultAimSens = 0.35f;

        /// <summary>每帧多少像素以内当手抖丢掉。MouseLookDeadzone 可覆盖，设 0 关掉。</summary>
        private const float DefaultDeadzone = 0.5f;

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

            // 失焦就不再接管：Unity 的 Mouse X 来自 Raw Input，窗口在后台照样每帧给增量，
            // 不管的话切出去点别的窗口，视角会自己转掉；而 Cursor.lockState 又不会自己解除，
            // 光标被钉在游戏窗口里、别的窗口点不到。先还光标，回来再锁。
            if (!Win32.IsOwnForeground())
            {
                ReleaseOnBlur();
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
            float dx = Input.GetAxisRaw("Mouse X");
            float dy = WithoutJitter(Input.GetAxisRaw("Mouse Y"), dz);
            if (dx == 0f && dy == 0f)
            {
                return;
            }

            float scale = MxTuning.Get("MouseLookSens", DefaultSensScale);
            if (scale <= 0f)
            {
                scale = DefaultSensScale;
            }
            float sx = MxTuning.Get("MouseLookSensX", DefaultSensX);
            if (sx <= 0f)
            {
                sx = DefaultSensX;
            }
            float sy = MxTuning.Get("MouseLookSensY", DefaultSensY);
            if (sy <= 0f)
            {
                sy = DefaultSensY;
            }
            // 实测：向右推鼠标要让 angleY 增大，画面才是「视角右转」；鼠标上推给正（相机下沉 = 抬头）
            free.SetDeltaAngle(dy * sy * scale, dx * sx * scale);
#if DEBUG
            // 标定日志只在 Debug 构建里存在：Release 连调用点都不编译，不会有这个开关
            Calibrate(dx, dy, sx * scale, sy * scale);
#endif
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
            float dx = Input.GetAxisRaw("Mouse X");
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

#if DEBUG
        // ── 标定日志，只编译进 Debug 构建（deploy.ps1 -DebugBuild）。
        //    mmxr-tuning.json 里 "MouseLookLog": 1 打开，每秒打一行实际位移与转角，
        //    用来把「手感」换成可比较的数字（每 1000 px 转多少度），别再靠拍脑袋调。
        //    Release 构建里这段连同字段、调用点一起消失，正式包里没有这个开关；
        //    verify-rules.json 的 log_forbid 还钉了一条：正式日志里出现「FREELOOK 标定」即判失败。
        private static float _logNext;
        private static int _logFrames;
        private static float _sumDx;
        private static float _sumDy;
        private static float _sumYaw;
        private static float _sumPitch;

        private static void Calibrate(float dx, float dy, float sx, float sy)
        {
            if (MxTuning.Get("MouseLookLog", 0f) < 0.5f)
            {
                _sumDx = _sumDy = _sumYaw = _sumPitch = 0f;
                _logFrames = 0;
                _logNext = 0f;
                return;
            }

            _sumDx += dx;
            _sumDy += dy;
            _sumYaw += dx * sx;
            _sumPitch += dy * sy;
            _logFrames++;

            float now = Time.unscaledTime;
            if (_logNext <= 0f)
            {
                _logNext = now + 1f;
            }
            if (now < _logNext)
            {
                return;
            }
            if (_logFrames > 0)
            {
                float per1000 = Mathf.Abs(_sumDx) < 0.01f ? 0f : _sumYaw / _sumDx * 100f;
                MxLog.I("FREELOOK 标定 1 s：MouseX " + _sumDx.ToString("0.0")
                    + " 轴值 / MouseY " + _sumDy.ToString("0.0")
                    + " → 左右 " + _sumYaw.ToString("0.0") + "°、上下 " + _sumPitch.ToString("0.0") + "°"
                    + "；每 1000 px 左右约 " + per1000.ToString("0") + "°"
                    + "（sens " + sx.ToString("0.00") + "/" + sy.ToString("0.00") + "，"
                    + _logFrames + " 帧）");
            }
            _sumDx = _sumDy = _sumYaw = _sumPitch = 0f;
            _logFrames = 0;
            _logNext = now + 1f;
        }
#endif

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

        /// <summary>
        /// 窗口失焦时的解锁：直接放开，不还原 _savedLock。
        /// 游戏自己的光标状态可能在这期间变过，还原旧值容易把光标又锁回去。
        /// </summary>
        private static void ReleaseOnBlur()
        {
            if (!_lockedByUs)
            {
                return;
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _lockedByUs = false;
        }

        /// <summary>
        /// 前台判据：GetForegroundWindow 的 pid 是不是本进程。
        /// 不能只看 Application.isFocused —— 本作开着 runInBackground，切到浏览器它照样报 true。
        /// </summary>
        private static class Win32
        {
            [DllImport("user32.dll")]
            private static extern IntPtr GetForegroundWindow();

            [DllImport("user32.dll")]
            private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

            internal static bool IsOwnForeground()
            {
                try
                {
                    IntPtr fg = GetForegroundWindow();
                    if (fg == IntPtr.Zero)
                    {
                        return false;
                    }
                    uint pid;
                    GetWindowThreadProcessId(fg, out pid);
                    return pid == (uint)Process.GetCurrentProcess().Id;
                }
                catch (Exception)
                {
                    return true;
                }
            }
        }

        /// <summary>插件卸载或场景切换时用，保证光标状态放回去。</summary>
        internal static void Shutdown()
        {
            Release();
        }
    }
}
