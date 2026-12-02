using System;
using System.Reflection;
using HarmonyLib;
using Mm24f.Item;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 星级（rarity）本来是在 ItemVehicleBase 构造里用 LotRarity 按概率表抽的：
    /// VW_RARITY_1..5_PROBABILITY = 50/26/12/8/4，抽出来 0..4（显示 ★1..★5）。
    /// 这里不动主数据，只在"新获得"的三条路径上按概率抬星：
    ///   1) ItemSupplier.GetItemEntity —— 怪物掉落、地图拾取、宝箱等全部走这里；
    ///   2) WeaponRecipe.CreateExecute —— 制造界面新造，rarity 参数为 -1 时才是新造；
    ///      改造（STRENGTHEN）会传入原装备的 rarity，属于继承星级，这里刻意跳过。
    /// 商店路径由 PatchShopBuyWindow / PatchShopWeaponCreate / PatchShopEngineCreate 补上。
    /// </summary>
    internal static class ForceBest
    {
        private static readonly bool[] _logged = new bool[3];

        internal static void Apply(ItemEntityBase entity, int source)
        {
            if (MxTuning.Get("ForceBestRarity", 1f) < 0.5f || entity == null)
            {
                return;
            }
            int current = entity.Rarity;
            if (current < 0)
            {
                // 人物武器/护甲/芯片本来就没有星级（Rarity=-1，UI 不显示星条），不碰
                return;
            }
            if (current >= 4)
            {
                return;
            }
            // 概率抬升：一次判定，按 +4/+3/+2/+1 的顺序吃概率，剩余不变。
            // 默认 2 / 5 / 10 / 30（%），合计 47% 会抬星；四项都可在 mmxr-tuning.json 里改。
            float p4 = MxTuning.Get("RarityBoost4", 2f);
            float p3 = MxTuning.Get("RarityBoost3", 5f);
            float p2 = MxTuning.Get("RarityBoost2", 10f);
            float p1 = MxTuning.Get("RarityBoost1", 30f);
            float roll = UnityEngine.Random.value * 100f;
            int boost = 0;
            if (roll < p4)
            {
                boost = 4;
            }
            else if (roll < p4 + p3)
            {
                boost = 3;
            }
            else if (roll < p4 + p3 + p2)
            {
                boost = 2;
            }
            else if (roll < p4 + p3 + p2 + p1)
            {
                boost = 1;
            }
            if (boost <= 0)
            {
                return;
            }
            int target = current + boost;
            if (target > 4)
            {
                target = 4;
            }
            int gained = target - current;
            if (SetRarity(entity, target) && source >= 0 && source < _logged.Length && !_logged[source])
            {
                _logged[source] = true;
                MxLog.I("星级 +" + gained + "（" + (current + 1) + "★ → " + (target + 1) + "★，"
                    + "来源=" + (source == 0 ? "掉落/拾取" : (source == 1 ? "制造" : "商店")) + "）");
            }
        }

        /// <summary>_rarity 是 ItemEntityBase 的 protected 字段，子类没有覆盖，逐层往上找。</summary>
        private static bool SetRarity(ItemEntityBase entity, int value)
        {
            try
            {
                Type t = entity.GetType();
                FieldInfo fi = null;
                while (t != null && fi == null)
                {
                    fi = t.GetField("_rarity", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    t = t.BaseType;
                }
                if (fi == null)
                {
                    return false;
                }
                fi.SetValue(entity, value);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    [HarmonyPatch]
    internal static class PatchDropRarity
    {
        /// <summary>ItemSupplier 的命名空间和反编译清单对不上（按清单落在 Mm24f.Core 里），
        /// 这里按类型名运行时解析，避免写错命名空间。</summary>
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(AccessTools.TypeByName("ItemSupplier"), "GetItemEntity");
        }

        private static void Postfix(ItemEntityBase __result)
        {
            ForceBest.Apply(__result, 0);
        }
    }

    [HarmonyPatch(typeof(WeaponRecipe), "CreateExecute")]
    internal static class PatchCraftRarity
    {
        private static void Postfix(ItemEntityBase __result, int rarity)
        {
            if (rarity == -1)
            {
                ForceBest.Apply(__result, 1);
            }
        }
    }

    /// <summary>
    /// 商店购买：BuyExecute 内部循环调 Create(itemId, rarity, rarity) 直接塞进背包，
    /// 没有返回值可抓，所以用一个短时窗标记：BuyExecute 期间（最多 1 s）创建的武器/引擎
    /// 都算商店货。改造/掉落/制造在同一帧内不会被误判，它们走的是别的入口。
    /// </summary>
    [HarmonyPatch(typeof(ShopItem), "BuyExecute")]
    internal static class PatchShopBuyWindow
    {
        internal static float Until;

        private static void Prefix()
        {
            Until = UnityEngine.Time.unscaledTime + 1f;
        }

        private static void Postfix()
        {
            Until = 0f;
        }

        private static void Finalizer(System.Exception __exception)
        {
            Until = 0f;
        }
    }

    internal static class ShopWindow
    {
        internal static bool Active
        {
            get { return UnityEngine.Time.unscaledTime < PatchShopBuyWindow.Until; }
        }
    }

    [HarmonyPatch]
    internal static class PatchShopWeaponCreate
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(ItemVehicleWeaponEntity), "Create",
                new[] { typeof(string), typeof(int), typeof(int) });
        }

        private static void Postfix(ItemEntityBase __result)
        {
            if (ShopWindow.Active)
            {
                ForceBest.Apply(__result, 2);
            }
        }
    }

    [HarmonyPatch]
    internal static class PatchShopEngineCreate
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(ItemVehicleEngineEntity), "Create",
                new[] { typeof(string), typeof(int), typeof(int) });
        }

        private static void Postfix(ItemEntityBase __result)
        {
            if (ShopWindow.Active)
            {
                ForceBest.Apply(__result, 2);
            }
        }
    }
}
