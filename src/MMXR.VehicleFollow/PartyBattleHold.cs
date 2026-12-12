using System;
using HarmonyLib;
using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Character.Movement;
using Mm24f.Core;
using MMXR.Shared;
using UnityEngine;

namespace MMXR.VehicleFollow
{
    /// <summary>
    /// 战斗中步行的队友不往敌人那边冲。
    ///
    /// 原版行为（out\game-code\Assembly-CSharp.decompiled.cs，HumanAiInput.UpdateFollowState L99771）：
    /// 战斗里队友跟的不是玩家而是自己的战斗目标，站距取
    /// <c>敌人的 MasterData.DistancingLimit * 0.5</c>（L99817），所以一开打就往敌人身上跑。
    ///
    /// 这里只拦一件事：队友在战斗中下发、且比现在更靠近战斗目标的 MoveTo，改成原地不动。
    /// 跟随状态和出手前的 MoveToLineOfFire 都从 MovementBase.MoveTo 下发，一个钩子覆盖两条路径。
    /// 不动 AI、不改射程、不改攻击：射程不参与开火判定，站住了照样打得到。
    /// 往远处或侧面的移动不受影响。
    /// </summary>
    [HarmonyPatch(typeof(MovementBase), "MoveTo")]
    internal static class PartyBattleHoldPatch
    {
        private static bool _logged;

        [HarmonyPrefix]
        private static void Prefix(MovementBase __instance, ref Vector3 pos)
        {
            try
            {
                if (!BattleManager.IsInWar)
                {
                    _logged = false;
                    return;
                }

                HumanBrain brain = __instance.Brain as HumanBrain;
                if (brain == null)
                {
                    return;
                }

                GameManager gm = Singleton<GameManager>.Instance;
                if (gm == null)
                {
                    return;
                }

                // 玩家控制的那具人形不管
                if (ReferenceEquals(brain, gm.GetPlayerBrain(nullable: true)))
                {
                    return;
                }

                HumanEntity self = brain.GetEntity();
                if (self == null || gm.GetPartyIndex(self.EntityId) < 0)
                {
                    return;
                }

                BattleBrainBase target = brain.GetBattleBrain()?.GetTarget();
                if (!(target is EnemyBattleBrain))
                {
                    return;
                }

                Vector3 me = brain.transform.position;
                if (!Closer(pos, me, target.transform.position))
                {
                    return;
                }

                pos = me;
                if (!_logged)
                {
                    _logged = true;
                    MxLog.I("队友战斗站位 生效：战斗中不往敌人那边冲");
                }
            }
            catch (Exception)
            {
                // 站位失败不该影响原版移动
            }
        }

        /// <summary>to 是否比 from 更靠近 near（只用水平面，纵向高低不参与）。</summary>
        private static bool Closer(Vector3 to, Vector3 from, Vector3 near)
        {
            float dx1 = to.x - near.x;
            float dz1 = to.z - near.z;
            float dx2 = from.x - near.x;
            float dz2 = from.z - near.z;
            return dx1 * dx1 + dz1 * dz1 < dx2 * dx2 + dz2 * dz2 - 0.01f;
        }
    }
}