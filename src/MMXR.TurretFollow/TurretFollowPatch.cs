using System;
using HarmonyLib;
using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Core;
using MMXR.Shared;
using UnityEngine;

namespace MMXR.Turret
{
    /// <summary>
    /// 只接管玩家战车在自由视角、无战斗目标时的炮塔旋转。
    /// 其它情况一律 return true，让原版 RotateTurret 继续处理：
    ///   - 有战斗目标：原版按 75°/s 追目标
    ///   - 瞄准视角：原版的手动/回正逻辑
    ///   - 敌方或队友 AI 战车：不碰
    /// </summary>
    [HarmonyPatch(typeof(VehicleBehavior), "RotateTurret")]
    internal static class PatchTurretFollow
    {
        private const float RotateSpeed = 75f;
        private const float ManualRotateSpeed = 90f;
        private const float DeadZone = 2f;
        private const float ManualHoldSeconds = 2f;

        private static float _manualUntil;
        private static VehicleBehavior _manualVehicle;
        private static VehicleBehavior _loggedVehicle;
        private static bool _manualLogged;
        private static bool _inputErrorLogged;
        private static bool _errorLogged;
        private static Transform _followingTransform;
        private static VehicleBehavior _followingVehicle;

        private static bool Prefix(VehicleBehavior __instance)
        {
            try
            {
                CamController camController = Singleton<CamController>.Instance;
                if (camController == null || __instance == null)
                {
                    return true;
                }

                // 手动 L/R 先于跟随判定处理：相机锁定的玩家车、自由视角、无战斗目标时，
                // 直接按原版 90°/s 转，不再依赖原版“领队 + AimView.IsOpenable”的早退条件。
                if (camController.GetCamMode() == CamController.CamMode.FREELOOK
                    && FollowingVehicle(camController) == __instance
                    && !TimeManager.SystemTime.IsStopped
                    && !HasCombatTarget(__instance)
                    && HandleManual(__instance, TimeManager.SystemTime.DeltaTime))
                {
                    return false;
                }

                if (!ShouldFollow(__instance, camController))
                {
                    return true;
                }

                Transform turret = __instance.Turret;
                if (turret == null || camController.Camera == null)
                {
                    return true;
                }
                if (TimeManager.SystemTime.IsStopped)
                {
                    return true;
                }

                float dt = TimeManager.SystemTime.DeltaTime;
                if (dt <= 0f)
                {
                    return true;
                }

                // 松手后保持手动朝向 2 秒，再交回相机跟随。
                if (_manualVehicle == __instance && Time.unscaledTime < _manualUntil)
                {
                    return false;
                }

                // 相机在自由视角里始终 LookAt 战车，forward 投影就是“越过战车看过去”的水平方向。
                Vector3 cameraForward = camController.Camera.transform.forward;
                Vector3 flat = Vector3.ProjectOnPlane(cameraForward, Vector3.up);
                if (flat.sqrMagnitude < 0.0004f)
                {
                    // 正上方俯视时水平方向退化；保持当前炮塔朝向，也不要让原版回正。
                    return false;
                }
                flat.Normalize();

                // 转到炮塔本地坐标，只算绕本地 up 的 yaw，不碰俯仰。
                Vector3 localTarget = turret.InverseTransformDirection(flat);
                localTarget = Vector3.ProjectOnPlane(localTarget, Vector3.up);
                if (localTarget.sqrMagnitude < 0.0004f)
                {
                    return false;
                }
                localTarget.Normalize();

                Vector3 localForward = Vector3.ProjectOnPlane(Vector3.forward, Vector3.up);
                float angle = Vector3.SignedAngle(localForward, localTarget, Vector3.up);
                if (Mathf.Abs(angle) <= DeadZone)
                {
                    return false;
                }

                float step = Mathf.Min(Mathf.Abs(angle), RotateSpeed * dt);
                turret.Rotate(Vector3.up, Mathf.Sign(angle) * step, Space.Self);

                if (_loggedVehicle != __instance)
                {
                    _loggedVehicle = __instance;
                    MxLog.I("TURRET 跟随：主炮底座已接管（自由视角）");
                }
                return false;
            }
            catch (Exception e)
            {
                if (!_errorLogged)
                {
                    _errorLogged = true;
                    MxLog.W("TURRET 跟随异常，交还原版: " + e);
                }
                return true;
            }
        }

        private static bool HandleManual(VehicleBehavior vehicle, float dt)
        {
            if (dt <= 0f)
            {
                return false;
            }

            Transform turret = vehicle.Turret;
            if (turret == null)
            {
                return false;
            }

            // 优先读原版按钮；如果这版输入层读不到，退回默认键位 L/K 与小键盘 3/1。
            bool right = ManualButton("Turret Rotate R")
                || Input.GetKey(KeyCode.L) || Input.GetKey(KeyCode.Keypad3);
            bool left = ManualButton("Turret Rotate L")
                || Input.GetKey(KeyCode.K) || Input.GetKey(KeyCode.Keypad1);

            if (!right && !left)
            {
                // 松手后保持手动朝向 2 秒，再交回相机跟随。
                return _manualVehicle == vehicle && Time.unscaledTime < _manualUntil;
            }

            _manualVehicle = vehicle;
            _manualUntil = Time.unscaledTime + ManualHoldSeconds;
            if (right != left)
            {
                turret.Rotate(Vector3.up, (right ? 1f : -1f) * ManualRotateSpeed * dt, Space.Self);
            }
            if (!_manualLogged)
            {
                _manualLogged = true;
                MxLog.I("TURRET 手动接管：Turret Rotate L/R");
            }
            return true;
        }

        private static bool ManualButton(string name)
        {
            try
            {
                return Input.GetButton(name);
            }
            catch (Exception e)
            {
                if (!_inputErrorLogged)
                {
                    _inputErrorLogged = true;
                    MxLog.W("TURRET 手动输入读取失败，改用 KeyCode 兜底: " + e.GetType().Name + " " + e.Message);
                }
                return false;
            }
        }

        private static bool HasCombatTarget(VehicleBehavior vehicle)
        {
            VehicleBattleBrain battle = vehicle.GetComponent<VehicleBattleBrain>();
            if (battle == null)
            {
                return false;
            }
            BattleBrainBase target = battle.GetTarget();
            return target != null && target != battle;
        }

        private static bool ShouldFollow(VehicleBehavior vehicle, CamController camController)
        {
            if (vehicle == null || camController == null)
            {
                return false;
            }
            if (camController.GetCamMode() != CamController.CamMode.FREELOOK)
            {
                return false;
            }
            // 相机跟的是哪台车，先做轻量缓存；AI 战车每帧也会走 RotateTurret，
            // 不能对每台车都做 GetComponentInParent 和 GetPartyIndex。
            if (FollowingVehicle(camController) != vehicle)
            {
                return false;
            }

            VehicleBrain brain = vehicle.GetComponent<VehicleBrain>();
            if (brain == null)
            {
                return false;
            }

            VehicleEntity entity = brain.GetEntity();
            if (entity == null)
            {
                return false;
            }

            HumanEntity driver = entity.GetDriver();
            if (driver == null)
            {
                return false;
            }

            GameManager gameManager = Singleton<GameManager>.Instance;
            if (gameManager == null)
            {
                return false;
            }
            if (gameManager.GetPartyIndex(driver.EntityId) < 0)
            {
                return false;
            }
            if (gameManager.IsUserControlLocked)
            {
                return false;
            }

            VehicleBattleBrain battle = vehicle.GetComponent<VehicleBattleBrain>();
            if (battle != null)
            {
                BattleBrainBase target = battle.GetTarget();
                if (target != null && target != battle)
                {
                    // 有真实战斗目标时让原版追目标，不跟相机。
                    return false;
                }
            }

            return true;
        }

        private static VehicleBehavior FollowingVehicle(CamController camController)
        {
            Transform following = camController.Following;
            if (following == null)
            {
                _followingTransform = null;
                _followingVehicle = null;
                return null;
            }
            if (following == _followingTransform)
            {
                return _followingVehicle;
            }
            _followingTransform = following;
            _followingVehicle = following.GetComponentInParent<VehicleBehavior>();
            return _followingVehicle;
        }
    }
}
