using System;
using System.Collections.Generic;

namespace MMXR.Shared
{
    /// <summary>
    /// 服务登记：能被多个消费者共用的数据。提供方在 Awake 里 Provide，消费者按需 Demand / Release，
    /// 引用计数归零就「停」——提供方在自己的取数入口问 Active()，false 时直接给空结果、不做扫描。
    ///
    /// 与 MxDeps 的分工：
    ///   MxDeps 说「谁依赖谁、版本够不够」，插件已经加载出来就收不回去，只负责说清楚；
    ///   MxService 说「这块数据现在有没有人要」，是运行期成本开关，可以随时停 / 启。
    ///
    /// 消费者声明晚到是常态（BepInEx 的 Awake 顺序不保证），所以真正对账放在所有 Awake 跑完
    /// （MxHotkeyHost.Start）里的 ResolveAll，运行期 Demand / Release 立即生效并写日志。
    /// </summary>
    public static class MxService
    {
        /// <summary>全场景敌人清单：血条与距离标签共用，没人要就不扫。</summary>
        public const string EnemyTargets = "hud.enemy.targets";

        internal sealed class Svc
        {
            public string Id;
            public string Name;
            public string Purpose;
            public string Provider;
            public readonly List<string> Consumers = new List<string>();

            /// <summary>上一次对账算出来的状态，只在翻转时写日志，避免每次 Demand 刷屏。</summary>
            public bool Running;
            public bool Started;
        }

        private static readonly Dictionary<string, Svc> _svcs = new Dictionary<string, Svc>(StringComparer.Ordinal);
        private static readonly List<Svc> _order = new List<Svc>();

        // 服务状态的版本号：F1 面板据此判断要不要重建布局
        private static int _signature;
        internal static int Signature { get { return _signature; } }

        internal static List<Svc> List()
        {
            return _order;
        }

        internal static int Count { get { return _order.Count; } }

        /// <summary>登记一个服务（提供方在 Awake 里调）。重复登记以最后一次为准，消费者保留。</summary>
        public static void Provide(string id, string provider, string name, string purpose = null)
        {
            if (string.IsNullOrEmpty(id))
            {
                return;
            }
            Svc s;
            if (!_svcs.TryGetValue(id, out s))
            {
                s = new Svc { Id = id };
                _svcs[id] = s;
                _order.Add(s);
            }
            s.Provider = provider;
            s.Name = string.IsNullOrEmpty(name) ? id : MxHotkey.Clip(name, MxHotkey.MaxLabel, "服务名", provider);
            s.Purpose = string.IsNullOrEmpty(purpose) ? null : MxHotkey.Clip(purpose, MxHotkey.MaxHint, "服务用途", provider);
            Resolve(s);
        }

        /// <summary>消费者声明「我要这份数据」。同一个消费者重复调只算一次。</summary>
        public static void Demand(string id, string consumer)
        {
            Svc s;
            if (!_svcs.TryGetValue(id, out s) || string.IsNullOrEmpty(consumer))
            {
                if (!_svcs.ContainsKey(id))
                {
                    MxLog.W("服务未知：" + id + " 被 " + consumer + " 要求，但没人 Provide");
                }
                return;
            }
            if (s.Consumers.Contains(consumer))
            {
                return;
            }
            s.Consumers.Add(MxHotkey.Clip(consumer, MxHotkey.MaxLabel, "消费者名", id));
            Resolve(s);
        }

        /// <summary>消费者不再需要这份数据。没声明过也调用是安全的。</summary>
        public static void Release(string id, string consumer)
        {
            Svc s;
            if (!_svcs.TryGetValue(id, out s) || string.IsNullOrEmpty(consumer))
            {
                return;
            }
            if (!s.Consumers.Remove(consumer))
            {
                return;
            }
            Resolve(s);
        }

        /// <summary>现在有没有消费者。提供方逐帧/逐次取数前问这个，false 就别干活。</summary>
        public static bool Active(string id)
        {
            Svc s;
            return _svcs.TryGetValue(id, out s) && s.Consumers.Count > 0;
        }

        public static int ConsumerCount(string id)
        {
            Svc s;
            return _svcs.TryGetValue(id, out s) ? s.Consumers.Count : 0;
        }

        /// <summary>所有 Awake 跑完后统一对账并打表：谁在提供、谁在消费、启用还是跳过。</summary>
        internal static void ResolveAll()
        {
            int on = 0;
            for (int i = 0; i < _order.Count; i++)
            {
                Svc s = _order[i];
                Resolve(s, true);
                if (s.Running)
                {
                    on++;
                }
            }
            MxLog.I("服务检查 完成：登记 " + _order.Count + " 项，启用 " + on + " 项，跳过 " + (_order.Count - on) + " 项");
        }

        private static void Resolve(Svc s)
        {
            Resolve(s, false);
        }

        private static void Resolve(Svc s, bool force)
        {
            bool running = s.Consumers.Count > 0;
            if (!force && s.Started && s.Running == running)
            {
                return;
            }
            bool first = !s.Started;
            s.Started = true;
            s.Running = running;
            _signature++;

            string who = ConsumersText(s);
            if (running)
            {
                MxLog.I("服务 启用：" + s.Name + " ← " + who + "（" + s.Consumers.Count + " 个消费者）");
            }
            else if (!first)
            {
                MxLog.I("服务 暂停：" + s.Name + "（无消费者）");
            }
        }

        internal static string ConsumersText(Svc s)
        {
            if (s.Consumers.Count == 0)
            {
                return "无消费者";
            }
            return string.Join("、", s.Consumers.ToArray());
        }
    }
}
