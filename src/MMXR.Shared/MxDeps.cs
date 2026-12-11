using System;
using System.Collections.Generic;
using System.Reflection;

namespace MMXR.Shared
{
    /// <summary>
    /// 插件依赖声明：谁依赖谁、需要什么最低版本。
    ///
    /// 用法（在被依赖方 Awake 里，可选，不写也行 —— 共享库自己会登记）：
    ///   MxDeps.Provide(MxId.Battle, "MMXR 警戒抑制", "1.16.68", "敌人警戒值冻结");
    /// 用法（在依赖方 Awake 里）：
    ///   MxDeps.Require("MMXR 信息界面", "mmxr.shared", "1.16.0");
    ///   MxDeps.RequireShared("MMXR 信息界面", "1.16.0");            // 依赖共享库的简写
    ///   MxDeps.Require("MMXR 信息界面", MxId.Battle, "1.16.0", true); // 可选依赖
    ///
    /// 校验时机：所有插件的 Awake 都跑完之后（MxHotkeyHost.Start 里）一次性核对。
    /// 缺失按硬依赖记 Error，版本不够也记 Error，可选依赖只记 Warning；
    /// 失败同时经 MxDiag 抛到调试面板，免得只在日志文件里躺着。
    /// 插件已经加载出来就收不回去 —— 这里只负责「说清楚」，不负责卸载。
    /// </summary>
    public static class MxDeps
    {
        /// <summary>共享库自己的依赖 guid，任何插件都可以用它判版本。</summary>
        public const string SharedGuid = MxId.Shared;

        /// <summary>
        /// 各插件声明的最低共享库版本。用常量而不是字面量，是因为 deploy.ps1 会用正则
        /// 把 `"MMXR ...", "x.y.z"` 这类写法钉成本次发布的版本号，字面量会被顺手改掉。
        /// </summary>
        public const string MinApiVersion = "1.16.0";

        private sealed class Provider
        {
            public string Guid;
            public string Name;
            public string Version;
            /// <summary>这个插件是干什么的，一句话，给人看的。</summary>
            public string Purpose;
        }

        private sealed class Need
        {
            public string Plugin;
            public string Guid;
            public string Min;
            public bool Optional;
        }

        private static readonly Dictionary<string, Provider> _providers = new Dictionary<string, Provider>();
        private static readonly List<Need> _needs = new List<Need>();
        private static bool _verified;

        /// <summary>共享库自己的版本（取程序集版本前三位，如 1.16.68）。</summary>
        public static string SharedVersion
        {
            get { return Trim(typeof(MxDeps).Assembly.GetName().Version); }
        }

        /// <summary>构建指纹：deploy.ps1 传进来的 1.18.x+&lt;git sha&gt;。手编的 dll 这里是空。</summary>
        public static string BuildStamp
        {
            get
            {
                try
                {
                    object[] attrs = typeof(MxDeps).Assembly.GetCustomAttributes(
                        typeof(System.Reflection.AssemblyInformationalVersionAttribute), false);
                    if (attrs != null && attrs.Length > 0)
                    {
                        string s = ((System.Reflection.AssemblyInformationalVersionAttribute)attrs[0]).InformationalVersion;
                        // 只有 deploy 传过 -p:InformationalVersion 才会带 "+"
                        if (!string.IsNullOrEmpty(s) && s.IndexOf('+') > 0)
                        {
                            return s;
                        }
                    }
                }
                catch (Exception)
                {
                }
                return null;
            }
        }

        /// <summary>
        /// 跑我们的 BepInEx 版本，取 BepInEx.dll 的程序集版本（本机实测 5.4.23.2）。
        /// 不写成 [BepInDependency("BepInEx", …)]：BepInEx 5 的依赖表只查已加载插件，核心自身不在里面，
        /// 那样写会让每个插件都被判「缺依赖」直接拒绝加载（1.19.0 实测，23 条 Could not load）。
        /// 也不用 Paths.BepInExVersion —— 这版 BepInEx 没有这个成员（CS0117）。
        /// </summary>
        public static string BepInExVersion
        {
            get
            {
                try
                {
                    Version v = typeof(BepInEx.BaseUnityPlugin).Assembly.GetName().Version;
                    return v == null ? null : Trim(v);
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        /// <summary>
        /// 版本串保留到第四段：BepInEx 把补丁号编在 Revision 里
        /// （5.4.23.6 的 AssemblyVersion 就是 5.4.23.6，Build=23、Revision=6），
        /// 只取前三段会把 5.4.23.2 与 5.4.23.6 报成同一个「5.4.23」，排障时分不清玩家装的是哪版。
        /// </summary>
        private static string Trim(Version v)
        {
            if (v == null)
            {
                return "0.0.0";
            }
            string s = v.Major + "." + v.Minor;
            if (v.Build >= 0)
            {
                s += "." + v.Build;
            }
            if (v.Build >= 0 && v.Revision > 0)
            {
                s += "." + v.Revision;
            }
            return s;
        }

        /// <summary>登记一个可被依赖的提供方。重复登记以最后一次为准。purpose 是这个插件干什么，给人看的。</summary>
        public static void Provide(string guid, string name, string version = null, string purpose = null)
        {
            if (string.IsNullOrEmpty(guid))
            {
                return;
            }
            Provider old = _providers.ContainsKey(guid) ? _providers[guid] : null;
            _providers[guid] = new Provider
            {
                Guid = guid,
                Name = string.IsNullOrEmpty(name) ? guid : MxHotkey.Clip(name, MxHotkey.MaxPlugin, "依赖方名称", guid),
                Version = string.IsNullOrEmpty(version) ? "0.0.0" : version,
                // 不写就沿用上一次声明过的，免得重复登记把用途抹掉
                Purpose = string.IsNullOrEmpty(purpose)
                    ? (old == null ? null : old.Purpose)
                    : MxHotkey.Clip(purpose, MxHotkey.MaxHint, "用途", guid)
            };

            // 允许在 Start 之后才 Provide：补登之后重新核对一遍，别让晚到的插件漏检
            if (_verified)
            {
                VerifyAll();
            }
        }

        /// <summary>声明本插件依赖某个 guid，minVersion 为空表示只要存在即可。</summary>
        public static void Require(string plugin, string depGuid, string minVersion = null, bool optional = false)
        {
            if (string.IsNullOrEmpty(plugin) || string.IsNullOrEmpty(depGuid))
            {
                return;
            }
            for (int i = 0; i < _needs.Count; i++)
            {
                Need n = _needs[i];
                if (n.Plugin == plugin && n.Guid == depGuid)
                {
                    n.Min = minVersion;
                    n.Optional = optional;
                    return;
                }
            }
            _needs.Add(new Need { Plugin = plugin, Guid = depGuid, Min = minVersion, Optional = optional });
        }

        /// <summary>依赖共享库的简写，等价于 Require(plugin, "mmxr.shared", minVersion)。</summary>
        public static void RequireShared(string plugin, string minVersion = null)
        {
            Require(plugin, SharedGuid, minVersion);
        }

        /// <summary>一次性核对全部声明，返回不满足的条数。</summary>
        internal static void VerifyAll()
        {
            _verified = true;
            EnsureSharedProvider();

            // 运行环境先报一句：版本过低时不做拒绝（插件已经加载出来了），但要让日志与调试面板一眼看见
            string bep = BepInExVersion;
            if (bep == null)
            {
                MxLog.W("运行环境：读不到 BepInEx 版本（预期 5.4.x）");
            }
            else if (Compare(bep, "5.4.0") < 0)
            {
                MxLog.E("运行环境：BepInEx " + bep + " 低于要求的 5.4.0，补丁行为不可预期");
            }
            else
            {
                MxLog.I("运行环境：BepInEx " + bep);
            }

            int bad = 0;
            for (int i = 0; i < _needs.Count; i++)
            {
                Need n = _needs[i];
                Provider p;
                if (!_providers.TryGetValue(n.Guid, out p))
                {
                    bad++;
                    string msg = "依赖缺失：" + n.Plugin + " 需要 " + Describe(n);
                    if (n.Optional)
                    {
                        MxLog.W(msg + "（可选）");
                    }
                    else
                    {
                        MxLog.E(msg + "（未注册提供方）");
                        MxDiag.Log(msg);
                    }
                    continue;
                }

                if (!string.IsNullOrEmpty(n.Min) && Compare(p.Version, n.Min) < 0)
                {
                    bad++;
                    string msg = "依赖版本过低：" + n.Plugin + " 需要 " + Describe(n) + "，实际 " + p.Version;
                    if (n.Optional)
                    {
                        MxLog.W(msg + "（可选）");
                    }
                    else
                    {
                        MxLog.E(msg);
                        MxDiag.Log(msg);
                    }
                    continue;
                }

                MxLog.I("依赖 OK：" + n.Plugin + " ← " + p.Name + " " + p.Version
                    + (string.IsNullOrEmpty(n.Min) ? "" : "（要求 ≥ " + n.Min + "）"));
            }

            int cycles = ReportCycles();
            bad += cycles;
            MxLog.I("依赖检查 完成：声明 " + _needs.Count + " 条，不满足 " + bad + " 条");

            // 顺带把「谁声明了自己、什么版本」打一行，方便核对投放的是哪一版
            int n2 = 0;
            foreach (KeyValuePair<string, Provider> kv in _providers)
            {
                if (kv.Key == SharedGuid)
                {
                    continue;
                }
                n2++;
                MxLog.I("插件 已声明：" + kv.Value.Name + " " + kv.Value.Version + "（" + kv.Key + "）"
                    + (string.IsNullOrEmpty(kv.Value.Purpose) ? "" : " — " + kv.Value.Purpose));
            }
            MxLog.I("插件声明 完成：共 " + n2 + " 个插件，共享库 MMXR.Shared " + SharedVersion
                + (BuildStamp == null ? "（手编版本，无构建指纹）" : "（构建 " + BuildStamp + "）")
                + "，BepInEx " + (bep == null ? "未知" : bep));
            MxDiag.Log("MMXR " + SharedVersion + " 就绪：" + n2 + " 个插件，依赖检查 " + (bad == 0 ? "全部满足" : bad + " 条不满足"));
        }

        /// <summary>
        /// 查环：把「插件名 → 自身 guid」和「自身 guid → 依赖 guid」拼成有向图，DFS 找回到栈上的边。
        /// 成环（含自己依赖自己）按硬错误处理，计入不满足条数，并同时抛到日志与调试面板。
        /// 共享库本身不声明依赖，所以正常结构是三层：共享库 ← 各插件；插件之间要互相依赖时这里兜底。
        /// </summary>
        private static int ReportCycles()
        {
            if (_needs.Count == 0)
            {
                return 0;
            }

            Dictionary<string, string> ownGuid = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, Provider> kv in _providers)
            {
                ownGuid[kv.Value.Name] = kv.Key;
            }

            Dictionary<string, List<string>> adj = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            for (int i = 0; i < _needs.Count; i++)
            {
                Need n = _needs[i];
                string from;
                if (!ownGuid.TryGetValue(n.Plugin, out from))
                {
                    continue;
                }
                if (!_providers.ContainsKey(n.Guid))
                {
                    // 缺失的依赖已经在上面逐条报过，这里只查得到边的环
                    continue;
                }
                List<string> list;
                if (!adj.TryGetValue(from, out list))
                {
                    list = new List<string>();
                    adj[from] = list;
                }
                if (!list.Contains(n.Guid))
                {
                    list.Add(n.Guid);
                }
            }

            // 0 未访问，1 在递归栈上，2 已完成
            Dictionary<string, int> mark = new Dictionary<string, int>(StringComparer.Ordinal);
            List<string> stack = new List<string>();
            HashSet<string> reported = new HashSet<string>(StringComparer.Ordinal);
            int bad = 0;

            foreach (string start in adj.Keys)
            {
                if (!mark.ContainsKey(start))
                {
                    Walk(start, adj, mark, stack, reported, ref bad);
                }
            }
            return bad;
        }

        private static void Walk(string node, Dictionary<string, List<string>> adj, Dictionary<string, int> mark,
            List<string> stack, HashSet<string> reported, ref int bad)
        {
            mark[node] = 1;
            stack.Add(node);

            List<string> next;
            if (adj.TryGetValue(node, out next))
            {
                for (int i = 0; i < next.Count; i++)
                {
                    string to = next[i];
                    int state;
                    if (!mark.TryGetValue(to, out state))
                    {
                        Walk(to, adj, mark, stack, reported, ref bad);
                        continue;
                    }
                    if (state != 1)
                    {
                        // 已完成的节点不可能再回到栈上，跳过
                        continue;
                    }

                    // to 就在栈上 → 成环，把栈里从 to 开始的那一段取出来
                    int startIndex = stack.IndexOf(to);
                    List<string> ring = new List<string>();
                    for (int k = startIndex; k < stack.Count; k++)
                    {
                        ring.Add(stack[k]);
                    }
                    ring.Add(to);

                    // 同一个环可能从不同入口被走到，按节点集合去重
                    List<string> sorted = new List<string>(ring);
                    sorted.Sort(StringComparer.Ordinal);
                    string key = string.Join("|", sorted.ToArray());
                    if (!reported.Add(key))
                    {
                        continue;
                    }

                    bad++;
                    string path = string.Empty;
                    for (int k = 0; k < ring.Count; k++)
                    {
                        path += (k == 0 ? "" : " → ") + NameOf(ring[k]);
                    }
                    string msg = "依赖成环：" + path;
                    MxLog.E(msg);
                    MxDiag.Log(msg);
                }
            }

            stack.RemoveAt(stack.Count - 1);
            mark[node] = 2;
        }

        private static string NameOf(string guid)
        {
            Provider p;
            if (_providers.TryGetValue(guid, out p))
            {
                return p.Name;
            }
            return guid;
        }

        private static void EnsureSharedProvider()
        {
            if (_providers.ContainsKey(SharedGuid))
            {
                return;
            }
            _providers[SharedGuid] = new Provider
            {
                Guid = SharedGuid,
                Name = "MMXR.Shared",
                Version = SharedVersion,
                Purpose = "MMXR 共享库：快捷键、屏幕区域、日志、依赖与状态声明"
            };
        }

        /// <summary>按插件名或 guid 查这个插件是干什么的；没声明返回 null。</summary>
        public static string PurposeOf(string nameOrGuid)
        {
            if (string.IsNullOrEmpty(nameOrGuid))
            {
                return null;
            }
            Provider direct;
            if (_providers.TryGetValue(nameOrGuid, out direct))
            {
                return direct.Purpose;
            }
            foreach (KeyValuePair<string, Provider> kv in _providers)
            {
                if (kv.Value.Name == nameOrGuid)
                {
                    return kv.Value.Purpose;
                }
            }
            return null;
        }

        private static string Describe(Need n)
        {
            Provider p;
            if (_providers.TryGetValue(n.Guid, out p))
            {
                return p.Name + "（" + n.Guid + "）" + (string.IsNullOrEmpty(n.Min) ? "" : " ≥ " + n.Min);
            }
            return n.Guid + (string.IsNullOrEmpty(n.Min) ? "" : " ≥ " + n.Min);
        }

        /// <summary>按点分数字比较版本，非数字段按 0 处理（"1.16.68" vs "1.16.0"）。</summary>
        private static int Compare(string a, string b)
        {
            int[] x = Split(a);
            int[] y = Split(b);
            int len = Math.Max(x.Length, y.Length);
            for (int i = 0; i < len; i++)
            {
                int xi = i < x.Length ? x[i] : 0;
                int yi = i < y.Length ? y[i] : 0;
                if (xi != yi)
                {
                    return xi < yi ? -1 : 1;
                }
            }
            return 0;
        }

        private static int[] Split(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return new int[0];
            }
            string[] parts = s.Split('.');
            int[] ret = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                int v;
                ret[i] = int.TryParse(parts[i], out v) ? v : 0;
            }
            return ret;
        }
    }
}
