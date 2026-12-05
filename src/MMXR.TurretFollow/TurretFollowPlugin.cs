using System;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using MMXR.Shared;
using UnityEngine;
using Mm24f.Core;

namespace MMXR.Turret
{
    /// <summary>
    /// 炮塔跟随：玩家战车在自由视角下，主炮底座跟随相机的水平朝向。
    ///
    /// 原版 VehicleBehavior 已经有 Turret(_turretRoot)、RotateTurret() 和
    /// Turret Rotate L/R 手动旋转，所以这里不新建炮塔，只在 RotateTurret 前面
    /// 加一个“自由视角跟随”分支：命中条件时自己转，return false 跳过原版；
    /// 否则交还原版，战斗目标追踪、瞄准视角和敌方 AI 全部不受影响。
    ///
    /// 范围：
    ///   - 只对玩家驾驶的战车生效
    ///   - 只在 CamController.CamMode.FREELOOK 生效
    ///   - 只在没有战斗目标时生效
    ///   - 只转 _turretRoot（主炮底座）；机枪没有独立逻辑，作为底座的一部分机械联动
    ///   - 手动 Turret Rotate L/R 优先，松手后 2 秒内保持手动朝向，不跟相机
    /// </summary>
    [BepInPlugin(MxId.TurretFollow, "MMXR 炮塔跟随", "1.20.122")]
    public class TurretFollowPlugin : BaseUnityPlugin
    {
        internal static Harmony Harmony;
        internal static readonly List<Type> Pending = new List<Type>();
        private float _nextRetry;

        private void Awake()
        {
            MxDeps.RequireShared("MMXR 炮塔跟随", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.TurretFollow, "MMXR 炮塔跟随", Info.Metadata.Version.ToString(),
                "玩家战车自由视角下主炮底座跟随相机水平朝向");
            MxHotkey.RegisterPassive("MMXR 炮塔跟随", "turretfollow.passive", "炮塔跟随",
                "自由视角下主炮底座跟随相机；机枪随底座机械联动，不做独立旋转");

            Harmony = new Harmony(MxId.TurretFollow);
            MxPatches.PatchWhenReady(Harmony, GetType().Assembly, "TURRET", Pending, InMap);
        }

        /// <summary>进图判据：角色实体存在即已在场景里，标题期不挂补丁。</summary>
        private static bool InMap()
        {
            try
            {
                GameManager gm = Singleton<GameManager>.Instance;
                return gm != null && gm.GetLeaderHumanEntity() != null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void Update()
        {
            if (Pending.Count > 0 && Time.unscaledTime >= _nextRetry)
            {
                _nextRetry = Time.unscaledTime + 3f;
                MxPatches.Retry(Harmony, "TURRET", Pending);
            }
        }

        private void OnDestroy()
        {
            try
            {
                if (Harmony != null)
                {
                    Harmony.UnpatchSelf();
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
