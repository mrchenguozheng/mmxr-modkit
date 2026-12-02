using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Core;
using Mm24f.Library;
using UnityEngine;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 血条与距离标签共用的敌人清单。
    /// `FindObjectsOfType` 是全场景遍历 + 每次分配一个数组，两个插件各扫一遍等于双倍；
    /// 这里一秒扫一次、两边共用同一份结果，逐帧只遍历数组。
    /// </summary>
    internal static class EnemyCache
    {
        private static EnemyBrain[] _all = new EnemyBrain[0];
        private static float _nextScan;

        internal static EnemyBrain[] All()
        {
            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + 1f;
                _all = UnityEngine.Object.FindObjectsOfType<EnemyBrain>();
            }
            return _all;
        }

        /// <summary>清空缓存（切场景/关功能时用，下一帧重新扫）。</summary>
        internal static void Reset()
        {
            _all = new EnemyBrain[0];
            _nextScan = 0f;
        }
    }
}
