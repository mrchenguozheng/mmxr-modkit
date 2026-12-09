# 改造升星与稀有度

代码在 `src\MMXR.RarityBoost\ForgeChain.cs` + `PatchForgeUpRarity`（`ForceBestRarity.cs`）。
数据核对产物 `out\forge-steps.csv`（605 条：武器 540 + 引擎 65），重建脚本 `out\_scratch\build_forge_steps.py`。表里的 `starFrom/starTo` 是按 1.21.26 之前的段位规则算的，结构列（`steps`/`chainLen`）可用，星级列只当历史快照。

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

`ForgeChain.Target(kTo, sourceItemId, current, len)`，`kTo` 是目标件在链上的段号（1 起），`len` 是链总段数：

```text
目标件深度 <= 旧件深度（同名重造）  → current（不给星）
len <= 4                          → min(4, current + 1)              // 每改一段必 +1
len >  4                          → max(current, 1 + round(3*(kTo-1)/(len-1)))   // 线性铺到 4
```

短链必须按「当前星级 + 1」算，不能按段位写死。曾经用过 `min(4, kTo)`，出过两个方向的问题：高星原件走到下一段时目标星级还停在老段位，改完还是原来那几星；低星原件直跳末段则一次跨两级（`WRID_4070` 的 1★ → 3★ 就是这么来的）。长链仍按段位摊平，因为 6 段链每段 +1 会在前四段用完 0~4，末段没星可升。

同名重造（配方 `MaterialA == WeaponId`，深度不前进）一律不给星，否则反复用同名件 + 素材就能把星级滚满。

最终序列（原件按 0 星起步时）：

| 链长 | 星级走势 |
| --- | --- |
| 2 段 | 0 → 1 → 2 |
| 3 段 | 0 → 1 → 2 → 3 |
| 4 段 | 0 → 1 → 2 → 3 → 4 |
| 6 段 | 0 → 1 → 2 → 2 → 3 → 3 → 4 |

短链的首段、末段都必升；长链中间有重复值，那几步星级不动。高星掉落的原件在一开始就领先，短链后续每段仍然 +1，直到 4 封顶。

## 选择界面也要显示预计星级

`WeaponCustomMenu` 右侧详情喂的是 `Clone(目标 WeaponId)`，`_rarity` 还停在旧值。`PatchPreviewRarity` 挂在 `StatusVehicleDescription.SetUpWeapon/SetUpEngine`，`beforeItemEntity` 非空（只有改造预览会传）时按同一套规则抬预览件星级并 `SetDirty()` 重算重量/攻击，按确定之前看到的就是真实结果。结果面板另由 `PatchResultPanelRarity` 同步。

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

- **别用段位当星级**：`min(4, kTo)` 只在「原件 0 星、一段一段往上改」时看着对。原件是掉落的高星件时，下一段目标星级跟当前一样，改完没反应（7mm 格林机枪改、甲虫式改都是 2 段链，2★ 原件改第一段仍是 2★）；原件星级低时直接改末段又会跨级（`WRID_4070` 1★ → 3★）。
- **直跳配方只算一次改造**：`A → C` 直跳也是一次 `CreateExecute`，按 +1 给星。它的好处是省材料、省一次操作，不是多给星。反过来按段位算会跳级，同样不行。
- **引擎被同一个入口误伤**：`ApplyCustom` L590 传的是 `_targetEngineEntity.Rarity`，引擎走同一个 `CreateExecute`。引擎星级会进 `VW_RARITY_n_ENGINE_COEFFICIENT` 影响载重与重量，不是纯外观收益，所以和武器走同一套规则。
- **合金改造不能接升星**：`ApplyModAlloyS/M/L` 没有次数上限，接上升星等于用合金数量直接刷满星。
- **同名重造要挡**：不加「深度必须前进」这道判断，反复拿同名件 + 素材改造就能一星一星滚到 5★。
- **星级不是全属性倍率**：只影响攻击、迎击系数、触发概率（引擎另算载重）。别按「星级越高整体越强」来配平衡。

## 调试与核对

- 日志：`进阶升星 <recipeId> A★ → B★`
- 重算表：`python out\_scratch\build_forge_steps.py`，输出 `out\forge-steps.csv`
- 原始表：`out\masterdata\weaponRecipe.json`（752 行，字段 `_recipeId/_weaponId/_ironScrap/_highTechScrap/_materialA/_numA/_materialB/_numB/_money`，**无段位字段**）
