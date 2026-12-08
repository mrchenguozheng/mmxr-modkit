using System;
using HarmonyLib;
using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Effect.Bullet;
using UnityEngine;

namespace MMXR.Combat
{
    /// <summary>
    /// 让敌人的实体弹药一律可被迎击。
    ///
    /// 原版只有 enemyAct / 载具武器表里 _interceptable = true 的招式才会走到 OnFired，
    /// 580 条敌方招式里只有 35 条（全是导弹/火箭/榴弹），普通炮击一条都没有。
    /// 这里挂在弹体初始化入口：只要这发弹是「以玩家队伍为目标飞过来的实体弹」，
    /// 就强制把 interceptable 置 true，之后全队互保那套（TeamIntercept）就会接管判定。
    ///
    /// 只动这一个布尔，弹速、伤害、命中率一概不碰；
    /// 瞬中弹（没有飞行过程）和可选的光束弹默认不动。
    /// </summary>
    [HarmonyPatch(typeof(FX_BulletBehaviourBase), nameof(FX_BulletBehaviourBase.Initialize))]
    internal static class PatchEnemyBulletInterceptable
    {
        private static int _logLeft = 10;

        private static void Prefix(FX_BulletBehaviourBase __instance, ReferenceHelper target,
            bool noHit, ref bool interceptable)
        {
            try
            {
                TeamIntercept.Tick();
                if (interceptable || noHit || __instance == null)
                {
                    return;
                }
                if (TeamIntercept.EnemyBulletIntercept < 0.5f)
                {
                    return;
                }
                // 瞬中弹是生成即结算，没有可拦的飞行段
                if (__instance is FX_ImmediateHitBulletBehaviour)
                {
                    return;
                }
                // 光束是持续生长的判定线，严格说不算实体弹药，默认放过（开关可开）
                if (__instance is FX_LaserBulletBehaviour && TeamIntercept.EnemyBulletInterceptBeam < 0.5f)
                {
                    return;
                }
                if (target == null || !IsPartyTarget(target.BattleBrain))
                {
                    return;
                }
                interceptable = true;
                if (_logLeft > 0)
                {
                    _logLeft--;
                    Core.Log.LogInfo("敌方实弹标为可迎击 " + __instance.GetType().Name +
                                                     " ← " + Describe(__instance));
                }
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("实体弹可迎击判定失败: " + e.Message);
            }
        }

        /// <summary>被瞄准的这东西是不是玩家队伍（车看司机，人看 partyIndex）。</summary>
        private static bool IsPartyTarget(BattleBrainBase brain)
        {
            if (brain == null)
            {
                return false;
            }
            VehicleBattleBrain vb = brain as VehicleBattleBrain;
            if (vb != null)
            {
                return TeamIntercept.IsPartyVehicle(vb.GetEntity());
            }
            HumanBattleBrain hb = brain as HumanBattleBrain;
            if (hb != null)
            {
                return TeamIntercept.IsPartyHuman(hb.GetEntity());
            }
            return false;
        }

        private static string Describe(FX_BulletBehaviourBase bullet)
        {
            try
            {
                ReferenceHelper owner = bullet.Owner;
                if (owner != null)
                {
                    return owner.Name;
                }
            }
            catch (Exception)
            {
            }
            return "?";
        }
    }

    /// <summary>
    /// 原版只有 FX_GuidedBulletBehaviour 实现了 Intercepted()，光束类继承的是空方法：
    /// 迎击激光打上去只播命中特效，敌弹照旧生长到玩家身上算伤害。
    /// 这里给所有弹体补上「被打中即作废」：挂标记 + 停掉自己。
    /// </summary>
    [HarmonyPatch(typeof(FX_BulletBehaviourBase), nameof(FX_BulletBehaviourBase.Intercepted))]
    internal static class PatchBulletIntercepted
    {
        private static bool Prefix(FX_BulletBehaviourBase __instance)
        {
            try
            {
                if (__instance == null)
                {
                    return true;
                }
                if (__instance.GetComponent<InterceptKilled>() == null)
                {
                    __instance.gameObject.AddComponent<InterceptKilled>();
                }
                // 制导弹自己会 Release + Hit(intercepted:true)，伤害在那边就作废了
                if (__instance is FX_GuidedBulletBehaviour)
                {
                    return true;
                }
                // 其余弹体（光束、瞬中）没有实现，直接收掉
                UnityEngine.Object.Destroy(__instance.gameObject);
                return false;
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("弹体拦截收尾失败: " + e.Message);
                return true;
            }
        }
    }

    /// <summary>
    /// 兜底：弹体被打中那一刻可能已经排进同一帧的伤害结算，
    /// 只要身上有拦截标记就不再应用伤害语句。
    /// </summary>
    [HarmonyPatch(typeof(FX_BulletBehaviourBase), "ApplyDamageStatements")]
    internal static class PatchBlockInterceptedDamage
    {
        private static bool Prefix(FX_BulletBehaviourBase __instance)
        {
            if (__instance == null)
            {
                return true;
            }
            return __instance.GetComponent<InterceptKilled>() == null;
        }
    }

    /// <summary>标记这一发弹已经被迎击命中，伤害不再结算。</summary>
    internal class InterceptKilled : MonoBehaviour
    {
    }
}
