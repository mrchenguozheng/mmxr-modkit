using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Core;
using Mm24f.Library;
using UnityEngine;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 血条与距离标签共用的敌人清单，登记成共享库的一个服务（<see cref="MxService.EnemyTargets"/>）。
    ///
    /// 两条规矩：
    ///   1. 有消费者才扫。信息显示切到「不显示」时两个消费者都会 Release，服务停摆，
    ///      这里直接返回空表、也不做 FindObjectsOfType（那是全场景遍历 + 每次分配一个数组）。
    ///   2. 服务停了就把旧数组清掉。跨场景时敌人会被销毁，攥着引用就是在攥已销毁的对象。
    /// </summary>
    internal static class EnemyCache
    {
        private static readonly EnemyBrain[] Empty = new EnemyBrain[0];
        private static EnemyBrain[] _all = Empty;
        private static float _nextScan;

        internal static EnemyBrain[] All()
        {
            if (!MxService.Active(MxService.EnemyTargets))
            {
                if (_all.Length != 0)
                {
                    _all = Empty;
                }
                _nextScan = 0f;   // 重新有人要时立刻扫一遍，不用等下一个周期
                return _all;
            }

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
            _all = Empty;
            _nextScan = 0f;
        }
    }
}
