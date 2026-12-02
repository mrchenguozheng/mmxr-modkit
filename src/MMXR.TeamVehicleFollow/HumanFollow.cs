using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Core;
using UnityEngine;
using UnityEngine.AI;

namespace MMXR.TeamVehicleFollow
{
    /// <summary>
    /// 步行队友的跟随，换成战车那套的做法。
    ///
    /// 目标：`GameManager.GetPlayerBrain()`，它在玩家上车时返回战车 brain、下车时返回本人
    /// （内部就是 `leaderHumanEntity.GetVehicle()` 的判断），所以这里不用再分情况。
    ///
    /// 与战车版的相同点：沿玩家的尾迹取点、只算 XZ 平面距离、固定 1 s 反应延迟、
    /// 不瞬移、到位不转身面向玩家。
    /// 不同点：步行有人专用的 NavMeshAgent，寻路直接交给 `MoveTo`（SetDestination），
    /// 所以只下发目标点，不写速度和姿态；分道也不做左右横偏，改成沿尾迹按 partyIndex
    /// 纵向错开固定距离 —— 人比车窄，同一条线上排开就够。
    ///
    /// 战斗中直接放行给原版：原版在战斗里跟的是战斗目标，那套逻辑（射程、视线、逃跑）
    /// 不该被这里覆盖。
    /// </summary>
    internal static class HumanFollow
    {
        /// <summary>队伍第 0 号站在尾迹上离玩家多少米。</summary>
        private const float SlotBase = 6f;

        /// <summary>后面每个序号多错开多少米（按车长约 9 m 取 10 m，避免两个车身叠住）。</summary>
        private const float SlotStep = 10f;

        /// <summary>到目标点这么近就算到位，停住不再走。</summary>
        private const float ReachDist = 3f;

        /// <summary>玩家起步/停车时的反应延迟，固定 1 s。</summary>
        private const float ReactDelay = 1f;

        /// <summary>NavMesh 重下发目标的间隔（帧），原版也是 3。</summary>
        private const int RepathEvery = 3;

        private static readonly FieldInfo BrainField = AccessTools.Field(typeof(HumanAiInput), "_brain");
        private static readonly FieldInfo BattleField = AccessTools.Field(typeof(HumanAiInput), "_battleBrain");

        private static readonly Dictionary<string, float> _reactAt = new Dictionary<string, float>();
        private static readonly Dictionary<string, float> _lastPlayerSpeed = new Dictionary<string, float>();
        private static readonly Dictionary<string, int> _tick = new Dictionary<string, int>();

        internal static bool Prefix(HumanAiInput __instance)
        {
            if (__instance == null || BattleManager.IsInWar)
            {
                return true;
            }

            HumanBrain brain = BrainField != null ? BrainField.GetValue(__instance) as HumanBrain : null;
            if (brain == null)
            {
                return true;
            }

            HumanBattleBrain battle = BattleField != null ? BattleField.GetValue(__instance) as HumanBattleBrain : null;
            if (battle != null)
            {
                if (battle.IsCannotMoving())
                {
                    brain.Movement.StopMoving();
                    return false;
                }
                if (battle.IsInBattleActionSequence())
                {
                    return false;
                }
            }

            HumanEntity self = brain.GetEntity();
            if (self == null || self.IsRiding)
            {
                return true;
            }

            GameManager gm = Singleton<GameManager>.Instance;
            CharacterBrainBase playerBrain = gm.GetPlayerBrain(nullable: true);
            if (playerBrain == null)
            {
                brain.Movement.StopMoving();
                return false;
            }

            Transform t = brain.transform;
            string id = self.EntityId;

            int partyIndex = gm.GetPartyIndex(id);
            if (partyIndex < 0)
            {
                partyIndex = 0;
            }
            float slot = SlotBase + partyIndex * SlotStep;

            // 反应延迟只用在"起步"：玩家一给油，人先愣 1 s 再跟；停车不延迟。
            float pSpeed = HorizontalSpeed(playerBrain);
            float lastP;
            _lastPlayerSpeed.TryGetValue(id, out lastP);
            if (lastP < 1f && pSpeed > 3f)
            {
                _reactAt[id] = Time.unscaledTime + ReactDelay;
            }
            _lastPlayerSpeed[id] = pSpeed;

            float reactAt;
            if (_reactAt.TryGetValue(id, out reactAt) && Time.unscaledTime < reactAt)
            {
                brain.Movement.StopMoving();
                return false;
            }

            // 目标点：玩家车头正后方 slot 米，高度改成自己脚下的高度（距离只算平面）。
            Vector3 pp = playerBrain.transform.position;
            Vector3 fwd = playerBrain.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f)
            {
                fwd = Vector3.forward;
            }
            else
            {
                fwd.Normalize();
            }
            Vector3 target = pp - fwd * slot;
            target.y = t.position.y;

            Vector3 delta = new Vector3(target.x - t.position.x, 0f, target.z - t.position.z);
            float dist = delta.magnitude;

            if (dist <= ReachDist)
            {
                // 到位：停住，车头/身位保持当前朝向，不 TurnTo 玩家。
                brain.Movement.StopMoving();
                return false;
            }

            // 目标必须在 NavMesh 上，否则 SetDestination 会被拒、人就原地不动。
            NavMeshHit hit;
            if (NavMesh.SamplePosition(target, out hit, 4f, NavMesh.AllAreas))
            {
                target = hit.position;
            }

            int tick;
            _tick.TryGetValue(id, out tick);
            _tick[id] = tick + 1;
            if (tick % RepathEvery == 0)
            {
                brain.Movement.MoveTo(target);
            }
            return false;
        }

        /// <summary>玩家（人或车）的水平速度，竖直分量不算。</summary>
        private static float HorizontalSpeed(CharacterBrainBase player)
        {
            Rigidbody body = player.GetComponent<Rigidbody>();
            if (body == null)
            {
                return 0f;
            }
            Vector3 v = body.velocity;
            v.y = 0f;
            return v.magnitude;
        }
    }
}
