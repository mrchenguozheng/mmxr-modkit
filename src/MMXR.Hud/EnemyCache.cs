using Mm24f.Battle;
using Mm24f.Character;
using MMXR.Shared;
using UnityEngine;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 血条/信息卡、距离标签、小地图红点共用的敌人清单，登记成共享库的一个服务（<see cref="MxService.EnemyTargets"/>）。
    ///
    /// 数据源不再是 1 Hz 的 <c>FindObjectsOfType&lt;EnemyBrain&gt;</c>（全场景遍历 + 每次分配一个数组），
    /// 直接读游戏自己的实战清单 <c>BattleBrainBase.Enemies</c>：
    /// 敌人 <c>OnEnable</c> 时 Add、<c>OnDestroy</c> 时 Remove（BattleBrainBase.cs L1004 / L1044 / L1049），
    /// 清单自维护，新刷的敌人当帧就能看见，不用等扫描周期。
    ///
    /// 两条规矩照旧：
    ///   1. 有消费者才取。信息显示切到「不显示」时血条与距离都 Release，这里直接返回空表。
    ///   2. 服务停了就把旧数组清掉，不留已销毁对象的引用。
    /// 同一帧内多个消费者共用一次转换结果（按 Time.frameCount 记戳），不做重复的 GetBrain。
    /// </summary>
    internal static class EnemyCache
    {
        private static readonly EnemyBrain[] Empty = new EnemyBrain[0];
        private static EnemyBrain[] _all = Empty;
        private static int _stamp = -1;

        internal static EnemyBrain[] All()
        {
            if (!MxService.Active(MxService.EnemyTargets))
            {
                if (_all.Length != 0)
                {
                    _all = Empty;
                }
                _stamp = -1;
                return _all;
            }

            if (_stamp == Time.frameCount)
            {
                return _all;
            }
            _stamp = Time.frameCount;

            System.Collections.Generic.IReadOnlyList<EnemyBattleBrain> src = BattleBrainBase.Enemies;
            int total = src == null ? 0 : src.Count;
            if (_all.Length != total)
            {
                _all = total == 0 ? Empty : new EnemyBrain[total];
            }
            int n = 0;
            for (int i = 0; i < total; i++)
            {
                EnemyBattleBrain eb = src[i];
                if (eb == null)
                {
                    continue;
                }
                // GetBrain() 取的是实例上缓存好的 CharacterBrainBase，不用 GetComponent
                EnemyBrain b = eb.GetBrain() as EnemyBrain;
                if (b != null)
                {
                    _all[n++] = b;
                }
            }
            if (n != _all.Length)
            {
                // 清单里混进了拿不到 EnemyBrain 的条目：只在这一种情况下重开一次，且下帧会按新的 total 走
                EnemyBrain[] trimmed = new EnemyBrain[n];
                System.Array.Copy(_all, trimmed, n);
                _all = trimmed;
            }
            return _all;
        }

        /// <summary>清空缓存（切场景/关功能时用，下一帧重新取）。</summary>
        internal static void Reset()
        {
            _all = Empty;
            _stamp = -1;
        }
    }
}
