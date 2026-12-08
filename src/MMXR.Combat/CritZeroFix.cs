using System;
using HarmonyLib;
using Mm24f.Battle;
using Mm24f.Master;

namespace MMXR.Combat
{
    /// <summary>
    /// 修「暴击反而打不出伤害」。
    ///
    /// <c>BattleCalculator.DamageToAttributeResistance</c> 只有普通命中分支会加 <c>damageWidth</c>
    /// （伤害浮动的零头，通常是主伤害的 0~6%）；暴击分支走
    /// <c>damage - damage * num / 100</c>，没有任何浮动项兜底。
    /// 于是抗性正好 100% 的目标（拿非琳之火/光束/闪电/声波/风雪、雷射甲虫 250 那一类取整值）
    /// 普通命中还能啃掉 3% 的浮动伤害，暴击却精确算出 0 —— 堆暴击率等于自废输出。
    ///
    /// 这里只补这一处：暴击、结果为 0、原浮动值大于 0、且目标抗性不超过 100（还没进吸收区）时，
    /// 把结果回填成 damageWidth，与普通命中同口径。抗性 101 以上的吸收保持原样，不把回血改成掉血。
    /// </summary>
    [HarmonyPatch(typeof(BattleCalculator), "DamageToAttributeResistance")]
    internal static class PatchCriticalZeroDamage
    {
        private static int _logLeft = 5;

        private static void Postfix(BattleBrainBase defender, AttackAttribute attackAttribute,
            int damageWidth, bool isCritical, ref int __result)
        {
            try
            {
                if (!isCritical || __result > 0 || damageWidth <= 0 || defender == null)
                {
                    return;
                }
                int resistance = defender.GetAttributeResistance(attackAttribute);
                if (resistance > 100)
                {
                    return;
                }
                __result = damageWidth;
                if (_logLeft > 0)
                {
                    _logLeft--;
                    Core.Log.LogInfo("暴击抗性归零已补浮动伤害 " + damageWidth +
                                     " / 抗性 " + resistance + " / " + attackAttribute);
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
