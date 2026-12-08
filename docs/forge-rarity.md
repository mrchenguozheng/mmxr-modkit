# 改造升星与稀有度

代码在 `src\MMXR.RarityBoost\ForgeChain.cs` + `PatchForgeUpRarity`（`ForceBestRarity.cs`）。
数据核对产物 `out\forge-steps.csv`（605 条：武器 540 + 引擎 65），重建脚本 `out\_scratch\build_forge_steps.py`。

## 三个会改动装备的入口

| 入口 | UI 位置 | 代码 | 走不走升星 |
| --- | --- | --- | --- |
| 进阶强化 | 改造菜单里「進階強化」 | `CustomType.STRENGTHEN` → `ApplyCustom` L561 → L580（武器）/ L590（引擎）→ `WeaponRecipe.CreateExecute(recipeId, 1, 原星级, 原实体)` | **是** |
| 改造（换装） | 同菜单的改造项 | 同一入口 | **是** |
| 合金改造 S/M/L | 同菜单，按背包合金数量列项 | `ApplyModAlloyS/M/L(int count)`，全文只 `_modAlloyS += count; OnChangeModAlloy();` | **否（刻意）** |

合金改造**没有次数上限 clamp**（`ItemVehicleBase` L181-197），改造次数 = 背包 `HOID_MOD_ALLOY_S/M/L` 数量；`WeaponCustomMenu` L1216-1226 只在有合金时列出选项。刻意不接升星，是防止刷满星。

## 大小强化的材料差异

同一件装备的进阶链是 `A → B → C`，每级一条配方，`_numA`（主材料数量）逐级递增，`_money`、`_ironScrap`、`_highTechScrap` 同步上涨。具体数额查 `out\forge-steps.csv` 的 `numA` / `money` / `scrap` 三列。

「一步到位」的直跳配方（`A → C`）也存在，材料总量比分两步少，但星级曾经只 +1 —— 这是第一版规则的漏洞，现在由阶梯规则统一。

## 链建图

运行时从 `Singleton<MasterManager>.Instance.WeaponRecipe.List` 现建图（`MmWeaponRecipe.Param` 的 `RecipeId` / `WeaponId` / `MaterialA` / `NumA` 全 public）。

- 边：`MaterialA` → `WeaponId`，且两者同前缀（`VWID_` 或 `ENGINE`）
- 链头：无父有子
- 沿链标 `Depth`（从链头数的段号）/ `Length`（整条链段数）

判「直跳」用图结构：若存在 C 使 `A→C` 与 `C→B` 同时成立，则 `A→B` 跨 2 级。

实测规模：武器 540 条配方 / 180 组三件套（跨 1 级 360、跨 2 级 180，最大链深 2）；引擎 65 条配方、每级都是 1 段（没有直跳），但链很长——`ENGINE_FRIEND` 系 6 段，トルネード / ディーゼル / トータル 4 段，クーリー / サイブリッド / V24ハルク / シルフィード / アホエンジン / サウルスエンジン 3 段。

链长分布：2 段 194 条、3 段 6 条、4 段 3 条、6 段 1 条、1 段 1 条。

## 星级阶梯规则

`ForgeChain.Star(k, len)`，`k` 是第几段（1 起），`len` 是链总段数：

```text
k = 0                 → 0
len <= 4              → min(4, k)                       // 每段 +1
len >  4              → 1 + round(3 * (k-1) / (len-1))   // 线性铺到 4
                        clamp 1..4，MidpointRounding.AwayFromZero
```

`TargetStar` 返回 `max(当前星级, 目标星级)`，只升不降；取不到链信息时退回 `current + 1`。

最终序列：

| 链长 | 星级走势 |
| --- | --- |
| 2 段 | 0 → 1 → 2 |
| 3 段 | 0 → 1 → 2 → 3 |
| 4 段 | 0 → 1 → 2 → 3 → 4 |
| 6 段 | 0 → 1 → 2 → 2 → 3 → 3 → 4 |

两条硬规矩：**首段必升**、**末段必升**；短链（≤4 段）每段 +1，不把末段直接拉到 4★。直跳配方和分两步走到同一终点时，最终星级一致。

## 引擎的特殊处理

引擎星级会进 `VW_RARITY_{rarity+1}_ENGINE_COEFFICIENT`，影响 `LoadCapability` 与 `RegularWeight`（`ItemVehicleEngineEntity` L26-50），所以引擎升星不是纯外观收益。引擎没有直跳配方，长链按上表铺开。

## 稀有度只影响四项

`VW_RARITY_n_*` 系数（n=1..5）：

| 系数 | 1★ | 2★ | 3★ | 4★ | 5★ |
| --- | --- | --- | --- | --- | --- |
| ATTACK_COEFFICIENT | 0 | 5 | 10 | 15 | 20 |
| INTERCEPT_COEFFICIENT | 0 | 1 | 2 | 3 | 4 |
| PROBABILITY | 50 | 26 | 12 | 8 | 4 |
| ENGINE_COEFFICIENT | 影响载重与重量 | | | | |

**不影响**耐久、防御、弹仓、射程。所以星级对迎击 S-E 的实际收益只是那 0~4 点迎击系数。

## 踩过的坑

- **直跳配方会亏星**：第一版规则是「只要 `rarity < 4` 就 +1」，A→C 的直跳配方也是一次 `CreateExecute`，于是分两步能到 3★、一步到位只到 2★。这是改成阶梯规则（按链段号算目标星级）的直接原因。
- **引擎被同一个入口误伤**：`ApplyCustom` L590 传的是 `_targetEngineEntity.Rarity`，引擎走同一个 `CreateExecute`。引擎星级会进 `VW_RARITY_n_ENGINE_COEFFICIENT` 影响载重与重量，不是纯外观收益，所以必须和武器一起按链铺开，不能一律 +1。
- **合金改造不能接升星**：`ApplyModAlloyS/M/L` 没有次数上限，接上升星等于用合金数量直接刷满星。
- **星级不是全属性倍率**：只影响攻击、迎击系数、触发概率（引擎另算载重）。别按「星级越高整体越强」来配平衡。

## 调试与核对

- 日志：`进阶升星 <recipeId> A★ → B★`
- 重算表：`python out\_scratch\build_forge_steps.py`，输出 `out\forge-steps.csv`
- 原始表：`out\masterdata\weaponRecipe.json`（752 行，字段 `_recipeId/_weaponId/_ironScrap/_highTechScrap/_materialA/_numA/_materialB/_numB/_money`，**无段位字段**）
