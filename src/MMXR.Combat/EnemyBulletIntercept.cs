using System;
using System.IO;
using BepInEx;
using HarmonyLib;
using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Effect.Bullet;
using Mm24f.Item;
using Mm24f.Master;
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
#if DEBUG
        private static int _logLeft = 10;
#endif

        private static void Prefix(FX_BulletBehaviourBase __instance, ReferenceHelper target,
            ReferenceHelper owner, bool noHit, ref bool interceptable)
        {
#if DEBUG
            Probe(__instance, target, owner, interceptable);
#endif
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
                // 弹型口径：小弾与 BEAM 属性一律不拦（大弾另行限制为只许自己被瞄的车拦）
                string effectId = TeamIntercept.EffectIdOf(__instance);
                if (BulletClassTable.Of(effectId) == BulletKind.Deny)
                {
#if DEBUG
                    if (TeamIntercept.Probe >= 0.5f)
                    {
                        Core.Log.LogInfo("不拦 " + BulletClassTable.ReasonOf(effectId) + " " + effectId +
                                         " " + __instance.gameObject.name);
                    }
#endif
                    return;
                }
                if (target == null || !IsPartyTarget(target.BattleBrain))
                {
                    return;
                }
                interceptable = true;
#if DEBUG
                if (_logLeft > 0)
                {
                    _logLeft--;
                    Core.Log.LogInfo("敌方实弹标为可迎击 " + __instance.GetType().Name +
                                                     " ← " + Describe(owner) + " effectId=" + effectId +
                                                     " 判据=" + BulletClassTable.ReasonOf(effectId));
                }
#endif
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

        private static string Describe(ReferenceHelper owner)
        {
            try
            {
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

#if DEBUG
        // ---- 弹型探针（Probe=1 时把每发敌弹的弹型写进 BepInEx\mmxr-bullet-probe.log）----
        // 目的：确认 Initialize 的 Prefix 阶段能不能拿到「发射这一发的战技」，即
        //   EnemyBattleBrain.GetLastAct() 的 ItemId / EffectId / BulletType
        // 与弹体自身 GameObject 名是否对得上。对不上就说明 _currentAct 已被下一个动作覆盖。
        private static int _probeLines;
        private const int ProbeMax = 3000;
        private static string _probePath;

        private static void Probe(FX_BulletBehaviourBase bullet, ReferenceHelper target,
            ReferenceHelper owner, bool origInterceptable)
        {
            if (TeamIntercept.Probe < 0.5f || _probeLines >= ProbeMax || bullet == null)
            {
                return;
            }
            try
            {
                EnemyBattleBrain eb = owner != null ? owner.BattleBrain as EnemyBattleBrain : null;
                if (eb == null)
                {
                    // 非敌人发射：只记「拦截器」——目标是弹体本身（没有战斗大脑）的那种
                    if (owner != null && owner.BattleBrain != null && target != null && target.BattleBrain == null)
                    {
                        ReportInterceptor(bullet, owner, target);
                    }
                    return;
                }

                string id = "";
                string eff = "";
                string bt = "";
                int aim = 0;
                int fire = 0;
                try
                {
                    MmEnemyAct.Param act = eb.GetLastAct();
                    if (act != null)
                    {
                        id = act.ItemId;
                        eff = act.EffectId;
                        bt = act.BulletType;
                        aim = act.AimCount;
                        fire = act.FireCount;
                    }
                }
                catch (Exception)
                {
                }

                string go = "";
                try
                {
                    go = bullet.gameObject.name;
                }
                catch (Exception)
                {
                }
                string cls = bullet.GetType().Name;
                string goeff = "0";
                if (eff.Length > 0)
                {
                    goeff = go.IndexOf(eff, StringComparison.OrdinalIgnoreCase) >= 0 ? "1" : "0";
                }

                if (_probePath == null)
                {
                    _probePath = Path.Combine(Paths.BepInExRootPath, "mmxr-bullet-probe.log");
                }
                if (_probeLines == 0)
                {
                    File.AppendAllText(_probePath,
                        "# cls=弹体类型 go=GameObject名 own=发射者 id=战技ID eff=效果ID bt=弹型 " +
                        "aim/fire=目标数/段数 i0=调用时已可迎击 imm=瞬中弹 lz=光束 pt=目标是玩家 goeff=名字里含effectId\n");
                }
                _probeLines++;
                File.AppendAllText(_probePath,
                    "cls=" + cls +
                    " go=" + go +
                    " own=" + (owner != null ? owner.Name : "?") +
                    " id=" + id +
                    " eff=" + eff +
                    " bt=" + bt +
                    " aim=" + aim +
                    " fire=" + fire +
                    " i0=" + (origInterceptable ? "1" : "0") +
                    " imm=" + (bullet is FX_ImmediateHitBulletBehaviour ? "1" : "0") +
                    " lz=" + (bullet is FX_LaserBulletBehaviour ? "1" : "0") +
                    " pt=" + (target != null && IsPartyTarget(target.BattleBrain) ? "1" : "0") +
                    " goeff=" + goeff + "\n");
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// 拦截器弹体：owner 是我方车、target 是那发敌弹本身（没有战斗大脑）。
        /// 只要这一行出现，就证明 InterceptCoroutine 真的走到了 EmitIntercepter。
        /// </summary>
        private static void ReportInterceptor(FX_BulletBehaviourBase bullet, ReferenceHelper owner,
            ReferenceHelper target)
        {
            try
            {
                if (_probePath == null)
                {
                    _probePath = Path.Combine(Paths.BepInExRootPath, "mmxr-bullet-probe.log");
                }
                _probeLines++;
                string go = "";
                try
                {
                    go = bullet.gameObject.name;
                }
                catch (Exception)
                {
                }
                string tgo = "";
                try
                {
                    tgo = target.Object != null ? target.Object.name : "?";
                }
                catch (Exception)
                {
                }
                File.AppendAllText(_probePath,
                    "kind=interceptor cls=" + bullet.GetType().Name +
                    " go=" + go +
                    " own=" + owner.Name +
                    " tgt=" + tgo +
                    " t=" + Time.realtimeSinceStartup.ToString("F2") + "\n");
            }
            catch (Exception)
            {
            }
        }
#endif
    }

    /// <summary>
    /// 原版只有 FX_GuidedBulletBehaviour 实现了 Intercepted()，光束类继承的是空方法：
    /// 迎击激光打上去只播命中特效，敌弹照旧生长到玩家身上算伤害。
    /// 这里给所有弹体补上「被打中即作废」：挂标记 + 停掉自己。
    /// </summary>
    [HarmonyPatch(typeof(FX_BulletBehaviourBase), nameof(FX_BulletBehaviourBase.Intercepted))]
    internal static class PatchBulletIntercepted
    {
#if DEBUG
        private static int _hitLogLeft = 200;
#endif

        private static bool Prefix(FX_BulletBehaviourBase __instance)
        {
            try
            {
                if (__instance == null)
                {
                    return true;
                }
#if DEBUG
                if (_hitLogLeft > 0)
                {
                    _hitLogLeft--;
                    string n;
                    try
                    {
                        n = __instance.gameObject.name;
                    }
                    catch (Exception)
                    {
                        n = "?";
                    }
                    Core.Log.LogInfo("拦截弹命中 " + __instance.GetType().Name + " go=" + n +
                                     " t=" + Time.realtimeSinceStartup.ToString("F2"));
                }
#endif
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

    /// <summary>
    /// 光束型拦截弹的补洞。
    ///
    /// 【现象】迎击掷骰成功、拦截器弹体也确实生成（FX_VW_..._Beam_Bullet_02），
    /// 但敌弹照旧飞到眼前结算伤害，原版「拦截弹命中」日志一条都没有。
    ///
    /// 【代码链】拦截器的目标是「一发弹体」（ReferenceHelper 用 findBrain:false 取的，
    /// 没有战斗大脑），BattleCalculator 生成不出有效伤害语句，_damageStatements 为空，
    /// 于是 FX_BulletBehaviourBase.IsAllMiss() 恒 true，Growing() 每次都进 else 分支：
    ///
    ///     if (_laserLength >= magnitude) LostAndRelease();          ← ①
    ///     if (Physics.Raycast(..., SceneCollisions))                ← ②
    ///         Hit(..., miss: true, explosion: true);                 ← ③
    ///
    /// Intercepted() 写在 Hit() 的末尾（无条件），所以唯一入口是 ② 那道射线。
    /// 而 ② 的掩码是 SceneCollisions = FIELD_COLLISION | BULLET_COLLISION，
    /// 问的是「我正前方有没有挡路的东西」；激光射向的是空中的弹体，
    /// 这条射线沿途只有空气，打不到东西，③ 就进不去，Intercepted() 永远没机会被调。
    ///
    /// 【判定】不是设计，是半成品：Hit() 里那行 component.Intercepted() 是作者主动写的，
    /// 说明意图就是「激光打中弹体就作废它」；但触发条件挂在了场景射线上。
    /// 原版 9 件 INTERCEPT 武器全部 _attack = 0、_bulletBehaviorName 为空、_interceptable = False，
    /// 「能不能真拦下」完全由 _attackEffectId 指向的美术资源行为类决定，逻辑层没有约束。
    /// 触发率低（单件 31%）+ 失败表现成「播个命中特效」把它长期藏住了。
    ///
    /// 【修法】在 ① LostAndRelease 的 Prefix 处兜底：只要目标 GameObject 上确实是弹体，
    /// 就直接判它作废，跑在 ② 射线之前，不等那道永远打不中的检查。
    /// 判据是「目标身上有没有弹体」，所以敌人打玩家的激光（目标是车/人）不会命中这条逻辑。
    /// 这里只补出口，不改原版任何判定条件。
    /// </summary>
    [HarmonyPatch(typeof(FX_LaserBulletBehaviour), "LostAndRelease")]
    internal static class PatchLaserInterceptFallback
    {
        private static void Prefix(FX_LaserBulletBehaviour __instance)
        {
            try
            {
                if (__instance == null)
                {
                    return;
                }
                ReferenceHelper t = __instance.Target;
                if (t == null || t.Object == null)
                {
                    return;
                }
                FX_BulletBehaviourBase victim = t.Object.GetComponent<FX_BulletBehaviourBase>();
                if (victim == null)
                {
                    return;
                }
                if (victim.GetComponent<InterceptKilled>() != null)
                {
                    return; // 已经判过，别重复
                }
#if DEBUG
                Core.Log.LogInfo("激光兜底拦截 命中敌弹 " + victim.gameObject.name +
                                 " t=" + Time.realtimeSinceStartup.ToString("F2"));
#endif
                victim.Intercepted();
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("激光兜底拦截失败: " + e.Message);
            }
        }
    }

#if DEBUG
    /// <summary>
    /// 观测：激光弹体到底有没有走进 Hit()。
    /// miss=0 说明撞上了原版那条「有非 miss 伤害语句」的出口，miss=1 说明走的是
    /// 场景射线那条（也调 Hit，但 !miss 判据会跳过 ApplyDamageStatements）。
    /// 只要这个日志持续出现 miss=1 而「拦截弹命中」始终为 0，就证明 SceneCollisions
    /// 那道射线对空中弹体确实打不中，兜底是必需的。
    /// </summary>
    [HarmonyPatch(typeof(FX_LaserBulletBehaviour), "Hit")]
    internal static class PatchLaserHitProbe
    {
        private static int _left = 200;

        private static void Prefix(FX_LaserBulletBehaviour __instance, bool miss)
        {
            if (_left <= 0 || TeamIntercept.Probe < 0.5f)
            {
                return;
            }
            try
            {
                _left--;
                Core.Log.LogInfo("激光命中判定 go=" + __instance.gameObject.name +
                                 " miss=" + (miss ? "1" : "0") +
                                 " t=" + Time.realtimeSinceStartup.ToString("F2"));
            }
            catch (Exception)
            {
            }
        }
    }
#endif

#if DEBUG
    /// <summary>
    /// 观测用：记录拦截协程有没有真的跑起来。
    /// 原版 VehicleBrain.InterceptCoroutine 先等特效加载，再等敌弹飞到「距车 ≤ 初始距离 × 0.6」
    /// 才 EmitIntercepter；中途敌弹被销毁就 yield break 什么也不发。
    /// </summary>
    [HarmonyPatch(typeof(VehicleBrain), nameof(VehicleBrain.Intercept))]
    internal static class PatchInterceptStart
    {
        private static int _left = 200;

        private static void Prefix(FX_BulletBehaviourBase targetBullet, ItemVehicleWeaponEntity weapon)
        {
            if (_left <= 0)
            {
                return;
            }
            try
            {
                _left--;
                string n = "?";
                try
                {
                    n = targetBullet != null ? targetBullet.gameObject.name : "<null>";
                }
                catch (Exception)
                {
                }
                Core.Log.LogInfo("迎击协程启动 弹=" + n +
                                 " 武器=" + (weapon != null ? weapon.ItemId : "?") +
                                 " 余弹=" + (weapon != null ? weapon.BulletCount.ToString() : "?") +
                                 " 可射=" + (weapon != null && weapon.IsShotPossible() ? "1" : "0") +
                                 " t=" + Time.realtimeSinceStartup.ToString("F2"));
            }
            catch (Exception)
            {
            }
        }
    }
#endif
}
