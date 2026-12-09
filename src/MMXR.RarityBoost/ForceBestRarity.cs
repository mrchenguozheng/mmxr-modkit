using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Mm24f.Item;
using Mm24f.UI;
using Mm24f.UI.MainMenu;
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
        internal static bool SetRarity(ItemEntityBase entity, int value)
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
    /// 进阶强化（CustomType.STRENGTHEN）必升一星。
    /// 判据是 materialEntity 非空：WeaponCustomMenu.ApplyCustom 只在 STRENGTHEN 分支把它传进来
    /// （旧武器当材料消费掉），ItemCreateMenu 新造传的是 null、rarity 传 -1。
    /// 合金改造（REMODELING_S/M/L）根本不经过 CreateExecute，所以没法靠它无限刷星——
    /// 这也是刻意保留的：合金可以反复加，一星一星往上滚会把稀有度体系彻底打穿。
    /// 必须改 rarity 参数而不是事后反射改 _rarity：星级在 ItemVehicleBase 构造里就定死，
    /// 攻击、重量这些派生值都按那时的星级算，事后改字段会让数值和显示对不上。
    /// </summary>
    [HarmonyPatch(typeof(WeaponRecipe), "CreateExecute")]
    internal static class PatchForgeUpRarity
    {
        /// <summary>这次改造后的实际星级；-1 = 不是改造，或者没升。ResultCustom 用它同步面板。</summary>
        internal static int LastForgeRarity = -1;

        private static void Prefix(string recipe_id, ref int rarity, ItemVehicleBase materialEntity)
        {
            LastForgeRarity = -1;
            try
            {
                if (materialEntity == null || rarity < 0 || rarity >= 4)
                {
                    return;   // 新造、异常星级、已经满星，都不碰
                }
                float chance = MxTuning.Get("ForgeUpRarity", 100f);
                if (chance <= 0f || UnityEngine.Random.value * 100f >= chance)
                {
                    return;
                }
                int before = rarity;
                int target = ForgeChain.TargetStar(recipe_id, rarity, materialEntity.ItemId);
                if (target <= before)
                {
                    return;   // 这一段在链上本来就到了该有的星级，不动
                }
                rarity = target;
                LastForgeRarity = rarity;
                MxLog.I("进阶升星 " + recipe_id + " " + (before + 1) + "★ → " + (target + 1) + "★");
            }
            catch (Exception)
            {
            }
        }

        /// <summary>材料不够时 CreateExecute 会返回 null，这次改造其实没发生，别把星级带给下一次。</summary>
        private static void Postfix(ItemEntityBase __result)
        {
            if (__result == null)
            {
                LastForgeRarity = -1;
            }
        }
    }

    /// <summary>
    /// 改造结果面板读的是 _resultEntity —— ApplyCustom 里 Clone 出来的副本，星级还停在改造前。
    /// 真正的装备已经按新星级生成，这里把副本的星级同步上去，面板才会显示成"升星了"，
    /// 攻击、重量的前→后对比也才对得上。同步时 LastForgeRarity 必然非空，
    /// 也就是说 _resultEntity 一定是 STRENGTHEN 分支的副本，改它不会碰到真装备。
    /// </summary>
    [HarmonyPatch(typeof(WeaponCustomMenu), "ResultCustom")]
    internal static class PatchResultPanelRarity
    {
        private static FieldInfo _customTypeField;

        private static void Prefix(WeaponCustomMenu __instance)
        {
            int target = PatchForgeUpRarity.LastForgeRarity;
            PatchForgeUpRarity.LastForgeRarity = -1;
            if (target < 0 || __instance == null)
            {
                return;
            }
            try
            {
                // 补强 / 轻量化 / 撤销这几条分支的 _resultEntity 就是车上的真装备本身（不是 Clone），
                // 只有进阶强化（CustomType.STRENGTHEN == 0）才允许把星级写到它身上。
                if (_customTypeField == null)
                {
                    _customTypeField = AccessTools.Field(typeof(WeaponCustomMenu), "_selectedCustomType");
                }
                object sel = _customTypeField != null ? _customTypeField.GetValue(__instance) : null;
                if (sel == null || Convert.ToInt32(sel) != 0)
                {
                    MxLog.W("结果面板星级同步被拦下：本次不是进阶强化（类型=" + sel + "）");
                    return;
                }
                FieldInfo fi = AccessTools.Field(typeof(WeaponCustomMenu), "_resultEntity");
                ItemEntityBase result = fi != null ? fi.GetValue(__instance) as ItemEntityBase : null;
                if (result != null)
                {
                    ForceBest.SetRarity(result, target);
                }
            }
            catch (Exception)
            {
            }
        }
    }

    /// <summary>
    /// 改造选择界面右侧的详情面板读的是 Clone 出来的预览件，_rarity 还停在旧值。
    /// 只靠 CreateExecute 抬星，结果面板对得上，选择界面会一直显示"改前几星就几星"，
    /// 玩家在按确定之前看不出会升。这里按同一套定星规则把预览件也抬上去。
    /// beforeItemEntity 只有改造预览会传（新造、详情、结果面板都不传），不会误伤别的界面。
    /// </summary>
    [HarmonyPatch]
    internal static class PatchPreviewRarity
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            string[] names = new string[] { "SetUpWeapon", "SetUpEngine" };
            for (int i = 0; i < names.Length; i++)
            {
                MethodBase m = AccessTools.Method(typeof(StatusVehicleDescription), names[i]);
                if (m != null)
                {
                    yield return m;
                }
            }
        }

        private static void Prefix(ItemEntityBase itemEntity, ItemEntityBase beforeItemEntity)
        {
            if (itemEntity == null || beforeItemEntity == null)
            {
                return;
            }
            try
            {
                // 同件预览 = 补强 / 轻量化 / 撤销：这三项只改 ReinforceStep，星级不许动
                if (itemEntity.ItemId == beforeItemEntity.ItemId)
                {
                    return;
                }
                int before = beforeItemEntity.Rarity;
                if (before < 0 || before >= 4)
                {
                    return;
                }
                int target = ForgeChain.TargetStarForPair(beforeItemEntity.ItemId, itemEntity.ItemId, before);
                if (target <= before)
                {
                    return;
                }
                if (ForceBest.SetRarity(itemEntity, target) && itemEntity is ItemVehicleBase)
                {
                    // 重量、攻击这些派生值按星级算，改完星要重算缓存
                    ((ItemVehicleBase)itemEntity).SetDirty();
                }
            }
            catch (Exception)
            {
            }
        }
    }

    /// <summary>
    /// 商店购买：ShopMenu.BuyExecution 同步调用 ShopItem.BuyExecute，后者在循环里
    /// Create(itemId, rarity, rarity) 然后立刻 AddItemIntoInventory。用 BuyExecution 的
    /// Prefix/Postfix 框住整个购买过程，只对车辆武器/引擎打开窗口，人类装备不参与。
    /// 不再直接挂 ShopItem.BuyExecute：那个补丁会在启动期提前初始化 ShopItem，导致
    /// MasterManager 未就绪时静态构造失败，整个进程的商店永久卡 Now Loading。
    /// </summary>
    [HarmonyPatch(typeof(ShopMenu), "BuyExecution")]
    internal static class PatchShopBuyWindow
    {
        private static void Prefix(ItemEntityBase itemEntity)
        {
            ShopWindow.Active =
                itemEntity is ItemVehicleWeaponEntity ||
                itemEntity is ItemVehicleEngineEntity;
        }

        private static void Postfix()
        {
            ShopWindow.Active = false;
        }

        private static void Finalizer(System.Exception __exception)
        {
            ShopWindow.Active = false;
        }
    }

    internal static class ShopWindow
    {
        internal static bool Active;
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
