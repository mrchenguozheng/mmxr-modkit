using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Character.Movement;
using Mm24f.Core;
using Mm24f.Map;
using Mm24f.Library;
using UnityEngine;
using UnityEngine.AI;

namespace MMXR.Vehicle
{
    [HarmonyPatch(typeof(VehicleAiInput), "GetTransition")]
    internal static class PatchGetTransition
    {
        private static bool _loggedPlayerCar;

        private static bool Prefix(VehicleAiInput __instance, ref VehicleAiInput.State __result)
        {
            try
            {
                if (Singleton<MapJumpManager>.Instance.CurrentSceneName == Const.IRONBASE_SCENE)
                {
                    return true; // 基地里原版给 NO_DRIVER
                }

                VehicleBrain brain = __instance.GetComponent<VehicleBrain>();
                if (brain == null)
                {
                    return true;
                }

                VehicleEntity entity = brain.GetEntity();
                if (entity == null)
                {
                    return true;
                }

                VehicleBattleBrain battleBrain = __instance.GetComponent<VehicleBattleBrain>();
                if (battleBrain != null && battleBrain.IsDead)
                {
                    return true; // BROKEN
                }

                HumanEntity driver = entity.GetDriver();
                if (driver != null && driver.Hp == 0)
                {
                    return true; // DEAD_DRIVER
                }

                GameManager gm = Singleton<GameManager>.Instance;
                HumanEntity leader = gm.GetLeaderHumanEntity(considerIronbase: true);

                // 玩家自己开的那辆永远交回原版 MANUAL，不参与本插件的任何接管
                VehicleEntity playerVehicle = leader != null ? leader.GetVehicle() : null;
                if (playerVehicle != null && entity.EntityId == playerVehicle.EntityId)
                {
                    if (!_loggedPlayerCar)
                    {
                        _loggedPlayerCar = true;
                        VehiclePlugin.Log.LogInfo("玩家车=" + entity.EntityId
                            + " driver=" + (driver != null ? driver.EntityId : "null")
                            + " riding=" + (driver != null ? driver.IsRiding.ToString() : "null"));
                    }
                    __result = VehicleAiInput.State.MANUAL;
                    return false;
                }

                if (leader == driver && driver.IsRiding)
                {
                    return true; // 玩家自己在开 → MANUAL
                }

                if (!entity.IsOwned)
                {
                    return true; // NOT_OWNED
                }

                if (driver == null)
                {
                    return true; // NO_DRIVER（空车，原版本来就可见）
                }

                if (BattleManager.IsInWar)
                {
                    return true; // 战斗中原版 FOLLOW
                }

                // 原版这里返回 HIDING（隐形）。改成 FOLLOW：车留在场上，可见。
                __result = VehicleAiInput.State.FOLLOW;
                return false;
            }
            catch (Exception e)
            {
                VehiclePlugin.Log.LogWarning("GetTransition 补丁异常: " + e.Message);
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(VehicleBehavior), "CapSpeed")]
    internal static class PatchCapSpeed
    {
        // 跟随中的车要能短时超过自身极速才能追上玩家，否则两车极速接近时永远差一截。
        // 但这个放行只针对"队友车"：玩家中途切换主控去开队友的车时，那辆车在
        // _drivenCars 里还留着记录，如果继续跳过 CapSpeed，玩家开的车就没有极速上限，
        // 一脚油门速度飞起、撞坡翻车。所以先判玩家车，是玩家车就走原版。
        private static bool Prefix(VehicleBehavior __instance)
        {
            if (BattleManager.IsInWar)
            {
                return true;
            }
            if (PatchUpdateFollowState.IsPlayerVehicle(__instance.gameObject))
            {
                return true;
            }
            return !PatchUpdateFollowState.IsDriven(__instance.gameObject);
        }
    }
}
