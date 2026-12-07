using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Core;
using Mm24f.Library;
using Mm24f.Master;
using UnityEngine;

namespace MMXR.AggroRange
{
    /// <summary>
    /// 警戒距离两级缩放：按主角等级、再按双方威胁比。
    ///
    /// 原版敌人只有依次通过 ①视野角 ②视距 ③出生点领土 ④射线遮挡，
    /// 才会累积 _cautionLevel 进 CAUTION / BATTLE。这里只掐 ② 的视距，
    /// 其余判定全部保持原版（从背后摸、蹲掩体、引出领土照样有用）。
    ///
    /// 系数 = 等级项 × 威胁项：
    ///   等级项 f = clamp(1 - max(0, 等级 - AggroLvFree) * AggroLvPer, AggroMin, 1)
    ///   威胁项 m = 1 - K * (1 - q)
    ///     q = 这只怪对你的威胁度（0 毫无威胁 … 1 和我同级甚至更强）
    ///     K = 步行 AggroThreatWalk / 战车 AggroThreatVeh
    ///
    /// q 取两个比值里大的那个：
    ///   血量比 enemyHp / 我的耐久      —— 它比我还厚，就不算小怪
    ///   承伤比 enemyAttack / 我的耐久  —— 它一发能打掉我多少血
    /// 弱杂兵 q≈0 → 视距再乘 (1-K)；Boss 级 q≥1 → 乘 1，完全按等级项走，
    /// 也就是「杂兵当你不存在，硬的照旧盯着你」。步行耐久取 HpMax，战车取底盘 SP。
    /// </summary>
    [HarmonyPatch(typeof(EnemyAiController), "IsInEyesightDistance", new Type[] { typeof(CharacterBrainBase) })]
    internal static class PatchAggroRangeByLevel
    {
        private static readonly FieldInfo BrainF = AccessTools.Field(typeof(EnemyAiController), "_brain");
        private static readonly FieldInfo EntityF = AccessTools.Field(typeof(EnemyAiController), "_entity");
        private static readonly FieldInfo BattleBrainF = AccessTools.Field(typeof(EnemyAiController), "_battleBrain");

        // 玩家侧：每秒重扫一次
        private static int _plLv = 1;
        private static float _plHp = 1f;
        private static bool _plInVeh;
        private static float _nextPlayerScan;

        // 威胁项仅用于日志/展示，不参与判定
        private static float _levelF = 1f;

        // 敌人血量与攻击按主数据缓存：同一类型怪共用一条，难度系数存档内基本不变
        private static readonly ConditionalWeakTable<MmEnemy.Param, float[]> _enemyPower = new ConditionalWeakTable<MmEnemy.Param, float[]>();

        private static int _lastLogLv = -999;
        private static bool _lastLogVeh;

        private static bool Prefix(EnemyAiController __instance, CharacterBrainBase player, ref bool __result)
        {
            if (AggroTuning.AggroScale <= 0f)
            {
                return true;
            }

            EnemyBrain brain = BrainF != null ? BrainF.GetValue(__instance) as EnemyBrain : null;
            EnemyEntity ent = EntityF != null ? EntityF.GetValue(__instance) as EnemyEntity : null;
            if (brain == null || ent == null || player == null)
            {
                return true;
            }

            // 已经在战斗里的敌人不再缩视距。
            // UpdateBattleState 靠 IsInEyesightDistance 判断「还看不看得见玩家」，视距一缩，
            // 主炮远程命中的目标当场判成看不见，_blinded 跑满 SightlessKeepTime（1~2 秒）就
            // SetTarget(null) 退战。打起来之后一律走原版比较，警戒阶段的缩放照旧。
            // 注意这里只恢复原版视距，不做「记住被谁从多远打过」那类兜底：那种记忆会让怪
            // 一路追到记忆过期（比如桥上的死亡快递），比原版脱战更难缠。
            BattleBrainBase battleBrain = BattleBrainF != null ? BattleBrainF.GetValue(__instance) as BattleBrainBase : null;
            if (battleBrain != null && battleBrain.IsInBattle())
            {
                return true;
            }

            if (Time.unscaledTime >= _nextPlayerScan)
            {
                _nextPlayerScan = Time.unscaledTime + 1f;
                ScanPlayer();
            }

            float f = Factor(ent);
            if (f >= 0.999f)
            {
                return true;   // 不缩，直接走游戏自己的比较
            }

            __result = Utils.GetCharaToCharaDistance(brain, player) <= ent.EyesightDistance * f;
            return false;
        }

        private static float Factor(EnemyEntity ent)
        {
            float free = AggroTuning.AggroLvFree;
            float per = AggroTuning.AggroLvPer;
            float min = Mathf.Clamp(AggroTuning.AggroMin, 0f, 1f);
            _levelF = Mathf.Clamp(1f - Mathf.Max(0f, _plLv - free) * per, min, 1f);

            float k = Mathf.Clamp(_plInVeh ? AggroTuning.AggroThreatVeh : AggroTuning.AggroThreatWalk, 0f, 1f);
            float q = k > 0f ? Threat(ent) : 0f;
            float m = 1f - k * (1f - q);

            if (_plLv != _lastLogLv || _plInVeh != _lastLogVeh)
            {
                _lastLogLv = _plLv;
                _lastLogVeh = _plInVeh;
                Core.Log.LogInfo("警戒缩放 等级=" + _plLv
                    + " 状态=" + (_plInVeh ? "战车" : "步行")
                    + " 基础=" + _levelF.ToString("0.##")
                    + " 威胁K=" + k.ToString("0.##")
                    + " 最弱怪=" + Mathf.Clamp(_levelF * (1f - k), 0.08f, 1f).ToString("0.##"));
            }

            return Mathf.Clamp(_levelF * m, 0.08f, 1f);
        }

        /// <summary>0 = 完全不用怕，1 = 和我同级或更强（含 Boss/通缉级）。</summary>
        private static float Threat(EnemyEntity ent)
        {
            float hp = Mathf.Max(1f, _plHp);
            float eHp, eAtk;
            EnemyPower(ent, out eHp, out eAtk);
            float hpRatio = eHp / hp;
            float dmgRatio = eAtk / hp;   // 它一发能打掉我多少比例的血
            return Mathf.Clamp(Mathf.Max(hpRatio, dmgRatio), 0f, 1f);
        }

        private static void EnemyPower(EnemyEntity ent, out float hp, out float atk)
        {
            MmEnemy.Param md = ent.MasterData;
            float[] cached;
            if (md != null && _enemyPower.TryGetValue(md, out cached))
            {
                hp = cached[0];
                atk = cached[1];
                return;
            }
            hp = Mathf.Max(1f, ent.HpMax);
            atk = Mathf.Max(1f, ent.Attack);
            if (md != null)
            {
                _enemyPower.Remove(md);
                _enemyPower.Add(md, new float[] { hp, atk });
            }
        }

        /// <summary>主角等级与耐久：步行用本人 HpMax，坐车用底盘 SP（战车吃的是 SP，不是驾驶员血量）。</summary>
        private static void ScanPlayer()
        {
            _plLv = 1;
            _plHp = 1f;
            _plInVeh = false;
            try
            {
                CharacterBrainBase pb = Singleton<GameManager>.Instance.GetPlayerBrain(nullable: true);
                if (pb == null)
                {
                    return;
                }
                HumanBrain hb = pb as HumanBrain;
                if (hb != null)
                {
                    HumanEntity he = hb.GetEntity();
                    if (he != null)
                    {
                        _plLv = he.Level;
                        _plHp = he.HpMax;
                    }
                    return;
                }
                VehicleBrain vb = pb as VehicleBrain;
                if (vb != null)
                {
                    _plInVeh = true;
                    VehicleEntity ve = vb.GetEntity();
                    if (ve != null)
                    {
                        _plHp = Mathf.Max(1f, ve.SpMax);
                        HumanEntity drv = ve.GetDriver();
                        if (drv != null)
                        {
                            _plLv = drv.Level;
                        }
                    }
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
