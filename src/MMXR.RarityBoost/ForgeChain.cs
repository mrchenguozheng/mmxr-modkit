using System;
using System.Collections.Generic;
using Mm24f.Core;
using Mm24f.Master;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 改造链的星级阶梯。
    ///
    /// 原版进阶强化是一条条配方的链：武器是「原件 → 改 → 極」两级，
    /// 引擎则是「フレンド → 強力 → ゴールド → オメガ → ラスト」这种能到六段的长链。
    /// 每段都 +1 星的话，长链前四段就把 0~4 用完了，最后一次改造反而没星可升。
    ///
    /// 所以不再按「每段 +1」，改成按「这一段在链上走到第几层」直接给目标星级：
    ///   首段 1 星、末段 4 星、中间线性铺开（四舍五入）。
    ///   L=2（武器）：0 → 1 → 4
    ///   L=3：0 → 1 → 3 → 4
    ///   L=4：0 → 1 → 2 → 3 → 4
    ///   L=6：0 → 1 → 2 → 2 → 3 → 3 → 4
    /// 中间有个别段星级不动，但那一段换上去的本体攻击/载重照样涨，不是白改。
    /// 只升不降：原件本来是高星掉出来的，按 max(原星级, 目标) 取，绝不会被改低。
    ///
    /// 链结构不写死在代码里，启动后第一次用到时从 WeaponRecipe 全表现场建图，
    /// 表改了、加了新配方，行为跟着变。
    /// </summary>
    internal static class ForgeChain
    {
        private static readonly Dictionary<string, int> Depth = new Dictionary<string, int>();
        private static readonly Dictionary<string, int> Length = new Dictionary<string, int>();
        private static bool _built;
        private static bool _broken;

        /// <summary>这次改造之后应该到几星；取不到链信息时退回「原星级 + 1」。</summary>
        internal static int TargetStar(string recipeId, int current, string sourceItemId = null)
        {
            if (current >= 4)
            {
                return current;
            }
            EnsureBuilt();
            if (_broken)
            {
                return current + 1;
            }
            string weaponId = null;
            try
            {
                MmWeaponRecipe.Param param = Singleton<MasterManager>.Instance.WeaponRecipe.Find(recipeId);
                if (param != null)
                {
                    weaponId = param.WeaponId;
                }
            }
            catch (Exception)
            {
                return current + 1;
            }
            if (weaponId == null || !Depth.ContainsKey(weaponId))
            {
                return current + 1;
            }
            return Target(Depth[weaponId], sourceItemId, current, Length[weaponId]);
        }

        /// <summary>预览用：只有两端 itemId，没有 recipeId。</summary>
        internal static int TargetStarForPair(string fromItemId, string toItemId, int current)
        {
            if (current >= 4)
            {
                return current;
            }
            // 同件：补强（REINFORCEMENT）、轻量化（WEIGHT_SAVE）、撤销（UNDO）都是原地改数值，
            // 不换件也不进阶，星级必须原地不动。这里不判的话，链外的装备会吃兜底的 +1。
            if (string.IsNullOrEmpty(fromItemId) || string.IsNullOrEmpty(toItemId) || fromItemId == toItemId)
            {
                return current;
            }
            EnsureBuilt();
            if (_broken)
            {
                // 预览宁可不动星，也不能瞎升：实际星级在 CreateExecute 里另算，两处不能各说各话
                return current;
            }
            if (!Depth.ContainsKey(toItemId))
            {
                return current;
            }
            return Target(Depth[toItemId], fromItemId, current, Length[toItemId]);
        }

        /// <summary>
        /// 真正的定星。kTo 是目标件在链上的深度，sourceItemId 是这次当材料消耗掉的旧件。
        /// 旧件必须严格在链上更靠前，才算"往前走了一段"；同名重造深度不动，不给星，
        /// 否则反复用同名件 + 素材就能一星一星滚到顶。
        /// </summary>
        private static int Target(int kTo, string sourceItemId, int current, int len)
        {
            if (sourceItemId != null)
            {
                int kFrom;
                if (Depth.TryGetValue(sourceItemId, out kFrom) && kTo <= kFrom)
                {
                    return current;
                }
            }
            if (len <= 4)
            {
                // 短链（武器两段、引擎三段以内）：每改一段必 +1，到 5★ 为止。
                // 这里必须按"当前星级 + 1"算，不能按段位写死 —— 掉到的高星原件
                // 走下一段时如果目标星级还停在老段位，就会出现"改前 2★、改完还是 2★"。
                return Math.Min(4, current + 1);
            }
            // 长链（最长 6 段）：段位 +1 会把 0~4 在前四段用完，末段没星可升。
            // 改成按"这一段在链上走到第几层"直接给目标星级，中间有重复值，那几步不升。
            int want = Star(kTo, len);
            return want > current ? want : current;
        }

        /// <summary>第 k 段改完给几星。k=0 是没碰过的原件。</summary>
        private static int Star(int k, int len)
        {
            if (k <= 0)
            {
                return 0;
            }
            if (len <= 4)
            {
                // 短链（武器两段、引擎三段以内）就老实每段 +1，不到顶就不硬拉
                return Math.Min(4, k);
            }
            double x = 3.0 * (k - 1) / (len - 1);
            int v = 1 + (int)Math.Round(x, MidpointRounding.AwayFromZero);
            if (v < 1)
            {
                v = 1;
            }
            if (v > 4)
            {
                v = 4;
            }
            return v;
        }

        private static bool SameLine(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b) || a == b)
            {
                return false;
            }
            bool aWeapon = a.StartsWith("VWID_");
            bool bWeapon = b.StartsWith("VWID_");
            if (aWeapon && bWeapon)
            {
                return true;
            }
            bool aEngine = a.StartsWith("ENGINE");
            bool bEngine = b.StartsWith("ENGINE");
            return aEngine && bEngine;
        }

        private static void EnsureBuilt()
        {
            if (_built || _broken)
            {
                return;
            }
            _built = true;
            try
            {
                MmWeaponRecipe table = Singleton<MasterManager>.Instance.WeaponRecipe;
                if (table == null || table.List == null)
                {
                    _broken = true;
                    return;
                }
                Dictionary<string, List<string>> children = new Dictionary<string, List<string>>();
                HashSet<string> hasParent = new HashSet<string>();
                foreach (MmWeaponRecipe.Param p in table.List)
                {
                    if (p == null || !SameLine(p.MaterialA, p.WeaponId))
                    {
                        continue;
                    }
                    List<string> next;
                    if (!children.TryGetValue(p.MaterialA, out next))
                    {
                        next = new List<string>();
                        children[p.MaterialA] = next;
                    }
                    next.Add(p.WeaponId);
                    hasParent.Add(p.WeaponId);
                }
                int longest = 0;
                foreach (KeyValuePair<string, List<string>> kv in children)
                {
                    if (hasParent.Contains(kv.Key) || kv.Value.Count == 0)
                    {
                        continue;   // 不是链头
                    }
                    string c = kv.Key;
                    int len = 0;
                    while (children.ContainsKey(c) && children[c].Count > 0 && len < 64)
                    {
                        c = children[c][0];
                        len++;
                    }
                    int i = 0;
                    string n = kv.Key;
                    while (i < 64)
                    {
                        Depth[n] = i;
                        Length[n] = len;
                        if (!children.ContainsKey(n) || children[n].Count == 0)
                        {
                            break;
                        }
                        n = children[n][0];
                        i++;
                    }
                    if (len > longest)
                    {
                        longest = len;
                    }
                }
                MxLog.I("改造链建图完成：链上 " + Depth.Count + " 件装备，最长 " + longest + " 段");
            }
            catch (Exception e)
            {
                _broken = true;
                MxLog.W("改造链建图失败，退回每段 +1：" + e.Message);
            }
        }
    }
}
