using System;
using System.Reflection;
using HarmonyLib;
using Mm24f.Character;
using UnityEngine;

#if MMXR_DEVTOOLS
namespace MMXR.AggroRange
{
    /// <summary>
    /// 开发期工具：Ctrl+F10 切换「敌人永不动怒」。整份文件包在 MMXR_DEVTOOLS 里，正式包不编译。
    ///
    /// 原理：敌人的警戒值是 <c>EnemyAiController._cautionLevel</c>，
    /// 只有 <c>UpdateCausionLevel()</c> 会把它往上推；推到 100 就进 BATTLE，
    /// 中间值进 CAUTION。开着这个开关时给该方法挂 Prefix 短路 ——
    /// 每帧先把 _cautionLevel 压回 0 再返回 false，于是永远进不了 CAUTION。
    ///
    /// 已经因为挨打或别的原因进了 CAUTION / BATTLE 的，每 0.5 s 扫一遍场上
    /// 的 EnemyAiController，把警戒值清零并 SetState(NORMAL) 推回去；
    /// 状态机自己会在 CAUTION 里看到值归零而退回 NORMAL。
    ///
    /// 关掉开关后一切恢复原样（Prefix 直接 return true），不需要重启游戏。
    /// </summary>
    internal static class NoAggroMode
    {
        internal static bool Enabled;

        private static readonly FieldInfo CautionField =
            AccessTools.Field(typeof(EnemyAiController), "_cautionLevel");

        private static readonly MethodInfo SetStateMethod =
            AccessTools.Method(typeof(EnemyAiController), "SetState",
                new Type[] { typeof(EnemyAiController.State) });

        private static float _nextSweep;

        /// <summary>给 EnemyAiController.UpdateCausionLevel 挂的 Prefix。</summary>
        internal static bool CautionPrefix(EnemyAiController __instance)
        {
            if (!Enabled)
            {
                return true;
            }

            if (CautionField != null && __instance != null)
            {
                CautionField.SetValue(__instance, 0f);
            }
            return false;
        }

        /// <summary>0.5 s 一次的兜底清扫：把已经开打的敌人推回站岗。</summary>
        internal static void Tick()
        {
            float now = Time.unscaledTime;
            if (now < _nextSweep)
            {
                return;
            }
            _nextSweep = now + 0.5f;

            EnemyAiController[] all = UnityEngine.Object.FindObjectsOfType<EnemyAiController>();
            for (int i = 0; i < all.Length; i++)
            {
                EnemyAiController ai = all[i];
                if (ai == null)
                {
                    continue;
                }

                if (CautionField != null)
                {
                    CautionField.SetValue(ai, 0f);
                }

                EnemyAiController.State st = ai.AiState;
                if ((st == EnemyAiController.State.CAUTION || st == EnemyAiController.State.BATTLE)
                    && SetStateMethod != null)
                {
                    try
                    {
                        SetStateMethod.Invoke(ai, new object[] { EnemyAiController.State.NORMAL });
                    }
                    catch (Exception)
                    {
                    }
                }
            }
        }
    }
}
#endif
