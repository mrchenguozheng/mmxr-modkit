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

        /// <summary>场上载具清单：队伍跟随与小地图队友箭头共用。由 MMXR 队友战车跟随 提供。</summary>
        public const string WorldVehicles = "world.vehicles";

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

        // 消费者可能比提供方先声明（BepInEx 的 Awake 顺序不保证），先记账，Provide 时补进来
        private static readonly Dictionary<string, List<string>> _pending =
            new Dictionary<string, List<string>>(StringComparer.Ordinal);

        // 服务槽：提供方把扫描结果放进来，消费方自己 cast —— 类型不能进共享库
        private static readonly Dictionary<string, object> _slots =
            new Dictionary<string, object>(StringComparer.Ordinal);

        private static readonly Dictionary<string, Svc> _svcs = new Dictionary<string, Svc>(StringComparer.Ordinal);
        private static readonly List<Svc> _order = new List<Svc>();

        // 运行时断言的告警去重：同一件事只喊一次，避免提供方每秒扫一次就刷一行
        private static readonly HashSet<string> _warned = new HashSet<string>(StringComparer.Ordinal);

        private static void WarnOnce(string key, string msg)
        {
            if (_warned.Add(key))
            {
                MxLog.W(msg);
            }
        }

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
            else if (!string.IsNullOrEmpty(s.Provider) && !string.Equals(s.Provider, provider, StringComparison.Ordinal))
            {
                // 断言②：同一个服务被两个提供方登记，后面那个会盖掉前面的——必须显性化
                WarnOnce("dup:" + id, "服务 登记冲突：" + id + " 已由「" + s.Provider + "」提供，又被「" + provider + "」重复登记（后者覆盖，先查是不是多投了插件）");
            }
            s.Provider = provider;
            s.Name = string.IsNullOrEmpty(name) ? id : MxHotkey.Clip(name, MxHotkey.MaxLabel, "服务名", provider);
            s.Purpose = string.IsNullOrEmpty(purpose) ? null : MxHotkey.Clip(purpose, MxHotkey.MaxHint, "服务用途", provider);

            List<string> pend;
            if (_pending.TryGetValue(id, out pend))
            {
                _pending.Remove(id);
                for (int i = 0; i < pend.Count; i++)
                {
                    if (!s.Consumers.Contains(pend[i]))
                    {
                        s.Consumers.Add(pend[i]);
                    }
                }
            }
            Resolve(s);
        }

        /// <summary>消费者声明「我要这份数据」。同一个消费者重复调只算一次。</summary>
        public static void Demand(string id, string consumer)
        {
            if (string.IsNullOrEmpty(consumer))
            {
                return;
            }
            Svc s;
            if (!_svcs.TryGetValue(id, out s))
            {
                List<string> pend;
                if (!_pending.TryGetValue(id, out pend))
                {
                    pend = new List<string>();
                    _pending[id] = pend;
                }
                if (!pend.Contains(consumer))
                {
                    pend.Add(MxHotkey.Clip(consumer, MxHotkey.MaxLabel, "消费者名", id));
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

        /// <summary>提供方每次扫完把快照放进槽里；同 id 覆盖上一份。没人在要就丢弃——不许绕过引用计数偷偷供数。</summary>
        public static void Publish(string id, object snapshot)
        {
            if (string.IsNullOrEmpty(id))
            {
                return;
            }
            if (!Active(id))
            {
                WarnOnce("pub:" + id, "服务 丢弃快照：" + id + " 当前没有消费者，Publish 被忽略（提供方应先问 Active）");
                return;
            }
            _slots[id] = snapshot;
        }

        /// <summary>取最近一份快照；没有就返回 null。消费方自己 cast 成具体类型。</summary>
        public static object Fetch(string id)
        {
            object o;
            return _slots.TryGetValue(id, out o) ? o : null;
        }

        /// <summary>带消费者名的取数：没 Demand 过就来拿，等于绕过引用计数，会警告一次。</summary>
        public static object Fetch(string id, string consumer)
        {
            Svc s;
            if (!_svcs.TryGetValue(id, out s))
            {
                WarnOnce("fetchunknown:" + id + ":" + consumer, "服务 未知取数：" + consumer + " 取了没有提供方的服务 " + id);
                return null;
            }
            if (!string.IsNullOrEmpty(consumer) && !s.Consumers.Contains(consumer))
            {
                WarnOnce("fetchundemanded:" + id + ":" + consumer, "服务 越权取数：" + consumer + " 没 Demand 就 Fetch " + id + "（该服务的消费者应只在需要时登记）");
            }
            object o;
            return _slots.TryGetValue(id, out o) ? o : null;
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
            MxLog.I("服务检查 完成：登记 " + _order.Count + " 项，启用 " + on + " 项，跳过 " + (_order.Count - on) + " 项"
                + (_pending.Count > 0 ? "；无提供方：" + string.Join("、", new List<string>(_pending.Keys).ToArray()) : ""));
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

            // 停了就把快照扔掉：避免消费者回来时先读到一份已经过期的数据
            if (!running)
            {
                _slots.Remove(s.Id);
            }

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
