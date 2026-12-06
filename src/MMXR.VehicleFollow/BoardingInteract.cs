using System;
using System.Reflection;
using HarmonyLib;
using Mm24f.Character;
using Mm24f.Core;
using Mm24f.Interact;
using UnityEngine;

namespace MMXR.VehicleFollow
{
    /// <summary>
    /// 步行上车兜底：只在玩家按下 Interact、原版检测器当前没有目标的那一帧，把
    /// <see cref="PatchUpdateFollowState.BoardingReachMeters"/> 内最近的战车临时塞进
    /// <see cref="ActionDetector"/>，随后仍由原版 <c>Action()</c> 走
    /// <c>ActionTarget.Action → 车 FSM 的 INTERACT</c>，事件与清空都是原版逻辑。
    ///
    /// 为什么不在 Update 里常驻注入：<c>ActionDetector.OnTriggerEnter</c> 只在
    /// "当前没有可交互目标"时才会接受新目标，常驻塞一辆车会把检测器一直占住，
    /// 半径内的道具、门、NPC 全被压掉。这里注入只活一帧，Action 结束即被原版清空。
    ///
    /// 原版判定本身没有距离函数：角色身上的 ActionDetector 触发盒碰到车的 ActionTarget
    /// 才算够得着。原版车 HIDING 贴玩家坐标，所以永远重叠；车改成 FOLLOW 后有真实位置，
    /// 这里补的就是"盒子够不到但人还在合理范围内"的那一段。
    /// </summary>
    [HarmonyPatch(typeof(ActionDetector), "Action")]
    internal static class BoardingInteractPatch
    {
        private static readonly FieldInfo FHandling = typeof(ActionDetector).GetField(
            "_handling", BindingFlags.Instance | BindingFlags.NonPublic);

        [HarmonyPrefix]
        private static void Prefix(ActionDetector __instance)
        {
            if (__instance == null || FHandling == null)
            {
                return;
            }
            try
            {
                if (FHandling.GetValue(__instance) != null)
                {
                    // 原版盒已经选中了目标（车边、道具、门、NPC），原版优先，不抢
                    return;
                }

                GameManager gm = Singleton<GameManager>.Instance;
                if (gm == null)
                {
                    return;
                }
                CharacterBrainBase brain = gm.GetPlayerBrain(nullable: true);
                if (brain == null || brain is VehicleBrain)
                {
                    // 在车上：换乘走原版 RideMenu / BoardingMenu
                    return;
                }
                if (!__instance.transform.IsChildOf(brain.transform))
                {
                    // 不是玩家的检测器（NPC / 车辆的）
                    return;
                }

                ActionTarget target = FindNearest(brain.transform.position,
                    PatchUpdateFollowState.BoardingReachMeters);
                if (target != null)
                {
                    FHandling.SetValue(__instance, target);
                }
            }
            catch (Exception)
            {
                // 交互失败不该影响原版按键流程
            }
        }

        private static ActionTarget FindNearest(Vector3 from, float reach)
        {
            if (reach <= 0f)
            {
                return null;
            }

            VehicleAiInput[] all = VehicleScan.All();
            ActionTarget best = null;
            float bestDist = reach;

            for (int i = 0; i < all.Length; i++)
            {
                VehicleAiInput ai = all[i];
                if (ai == null)
                {
                    continue;
                }
                VehicleBrain brain = ai.GetComponent<VehicleBrain>();
                if (brain == null || brain.GetEntity() == null)
                {
                    continue;
                }
                if (ai.AiState == VehicleAiInput.State.HIDING)
                {
                    // HIDING 的车贴在玩家坐标上，原版盒够得着，不需要兜底
                    continue;
                }
                float d = Vector3.Distance(from, brain.transform.position);
                if (d > bestDist)
                {
                    continue;
                }
                ActionTarget target = FindTarget(brain);
                if (target == null)
                {
                    continue;
                }
                best = target;
                bestDist = d;
            }
            return best;
        }

        private static ActionTarget FindTarget(VehicleBrain brain)
        {
            ActionTarget[] targets = brain.GetComponentsInChildren<ActionTarget>(true);
            for (int i = 0; i < targets.Length; i++)
            {
                ActionTarget t = targets[i];
                if (t != null && t.Interactable)
                {
                    return t;
                }
            }
            return null;
        }
    }
}
