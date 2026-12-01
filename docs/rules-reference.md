# 能改什么：规则参考

`BepInEx\config\mmxr_overrides.txt` 一行一条规则，竖线分隔五段：

```
表名 | id字段 | 匹配值 | 目标字段 | 新值
```

- 表名不带前导下划线（`systemConst`，不是 `_systemConst`）
- 匹配值留空表示该表所有行
- 目标字段带 `[n]` 改数组/列表元素（文本槽就是这个用法）
- 只支持绝对值赋值，不支持乘算
- 数值按原字段类型自动转换，写 `90` 进 float 字段也认

改完重启游戏即生效，只影响当次运行，不动 `resources.assets`，也不碰存档。

## 全局常量 systemConst（153 条，id 字段 `_name`）

全量清单见 `docs\masterdata-tables.txt`，下面是实际有手感的那些。

| 常量 | 默认 | 效果 |
|---|---|---|
| `SECONDS_IN_DAY` | 900 | 游戏内一昼夜的真实秒数，改 90 就是 10 倍速（已实测生效） |
| `DAY_TIME` / `NIGHT_TIME` | 8 / 20 | 昼夜分界点（24 小时制） |
| `MESSAGE_TEXT_LETTERS_PER_SECOND_1..5` | 10/20/40/80/1000000 | 对话框打字速度档位，5 是瞬显 |
| `ITEM_INVENTORY_MAX` | 99 | 单项物品持有上限 |
| `SHOP_MAX_SELECT` | 99 | 商店一次可选的件数 |
| `PARAMETER_MAX_1/2/3` | 9999/999/100 | 属性显示上限（1=HP 类，2=攻击类，3=百分比类） |
| `EXP_MAX` | 100000000 | 经验上限 |
| `SALE_CORRECTION` | 0.75 | 卖出价系数；稀有度 1..5 另有 `SALE_CORRECTION_RARITY1..5`（1/1.2/1.3/1.4/1.5） |
| `DAMAGE_PROBABILITY_1..8` | 0.5 / 0.33 | 装备损坏概率，调 0 就是永不损坏 |
| `BREAKAGE1/2_STATUS_CORRECTION` | 0.9 / 0.8 | 损坏后的状态衰减 |
| `DECREASE_DEATHMETER_ENEMY/SONZ/PARTY/IB` | 0.01 / 3 / 2 / 3 | 死亡计量衰减速度（`IB`=钢铁基地） |
| `DEATHMETER_INITIAL_VALUE` | 99 | 死亡计量初始值 |
| `MAIN_CANNON_SUPPORT_ENHANCEMENT` | 25 | 主炮辅助强化幅度 |
| `EXOSUIT_HULK_ENHANCEMENT` | 10 | 外骨骼强化幅度 |
| `ACCURACY_BASE` | 70 | 基础命中 |
| `BREAKFEVER_DAMAGE_SCALE_LV2/LV3/MAX` | 1.2/1.5/2 | 破坏狂热倍率 |
| `BREAKFEVER_RANGE_S/M` | 10/50 | 破坏热点触发距离 |
| `VW_RARITY_1..5_PROBABILITY` | 50/26/12/8/4 | 车载武器稀有度掉出权重 |
| `WEAPON_CUSTOM_PRICE_0_99` 等 6 条 | 50..500 | 人类武器改造价；`VEHICLE_CUSTOM_PRICE_*` 是车载版（100..1000） |
| `MOUNT_CUSTOM_PRICE_OPEN/CHANGE/CLOSE` | 1000/500/100 | 底盘开孔/改造/封孔价 |
| `SOCKET_CUSTOM_PRICE_OPEN/CLOSE` | 1000/300 | 装备插槽扩展价 |
| `MOUNT_CUSTOM_WEIGHT_OPEN/CLOSE` | 0.5 / -0.5 | 开孔带来的重量变化 |
| `SOCKET_CUSTOM_DEFENCE_OPEN/CLOSE` | -30 / 30 | 开孔带来的防御变化 |
| `REINFORCE+/-_WEIGHT/DEFENCE` | ±0.5 / ±5 | 强化方向对重量与防御的影响 |
| `LIKEABILITY_UP_TURN` / `_SCRAP_COUNT` / `_MOD_MANEY` | 1 / 5 / 250 | 好感度增长条件 |
| `RIDE_DISTANCE_LIMIT` | 60 | 可以骑乘的距离上限 |
| `TOO_FAR_AWAY_FIELD_THRESHOLD` / `_DUNGEON_THRESHOLD` | 250 / 50 | 判定过远脱战的距离 |
| `BATTLE_MENU_MIN_USE_INTERVAL` | 2 | 战斗菜单最小连用间隔 |
| `PLAY_DEAD_TIME` | 10 | 死亡后等待秒数 |
| `AIM_VIEW_TIME_SCALE` | 0.3 | 瞄准时的时间缩放 |
| `STAFFROLL_PROGRESS_SPEED_TRUE/FAKE` | 1 / 10 | 片尾字幕速度 |

## 敌人 enemy（288 行，id 字段 `_enemyId`，如 `EC00010`）

| 字段 | 类型 | 说明 |
|---|---|---|
| `_hpMax` | int | 血量 |
| `_attack` / `_defend` | int | 攻防 |
| `_exp` | int | 经验 |
| `_species` | str | 种族，与 `itemSupplier` 掉落池挂钩 |
| `_defenceType` | str | 防御类型，与 `_bulletDamageBySpecies` 挂钩 |
| `_dynamicEnemyIds` | list[str] | 同族变体，5 元素 |

抗性字段成组出现，改时要按实际键名匹配。整批改血量：

```
enemy|_enemyId||_hpMax|99999
```

单改一只：

```
enemy|_enemyId|EC00010|_attack|1
```

## 掉落 itemSupplier（5,249 行，id 字段 `_itemSupplierId`）

- `_countRates`：4 元素 int 列表，默认 `10/50/30/10`，控制四个掉落位的命中权重
- `_itemLots`：列表，每项 `{_itemId, _lotRate}`，是实际掉落物池

列表元素只能按下标改，所以拿四档概率要写四条规则：

```
itemSupplier|_itemSupplierId|DUMMY_ENEMY_DROP|_countRates[0]|50
itemSupplier|_itemSupplierId|DUMMY_ENEMY_DROP|_countRates[1]|50
```

掉落池里换物品要按下标，改之前先用 `out\masterdata\itemSupplier.json` 确认该槽原来是什么。

## 人类装备：itemHumanWeapon(153) / itemHumanProtector(140) / itemHumanOther(249)

id 字段统一 `_itemId`，如 `HUMAN_WEAPON_SUDE`、`HPID_EMERGENCY_COWL`、`HOID_HEAL_CAPSULE`。

共同可改：`_price`（价格/卖价）、`_weight`（重量）、`_attack`（武器攻击）、`_defend`（防具防御）、`_durability`（耐久，如果该表有这个键）。

```
itemHumanWeapon||_price|1
```

上面这条把所有人类武器价格改成 1，等于全商店清仓。构建自己想要的规则时，先查 `docs\masterdata-schema.md` 对应表段的字段清单，别凭猜。

## 车载装备：itemVehicleWeapon(573) / itemVehicleEngine(101) / itemVehicleTraitChip

id 字段 `_itemId`，如 `VWID_C_PL_CANNON`、`ENGINE_RUSTED_ENGINE`。武器表 38 个字段，常用 `_price`、`_weight`、`_attack`、`_customType`（`NORMAL_CANNON` 一类）、`_bulletBehaviorName`。

引擎表关键字段是输出功率与重量，数值改了直接影响车速与载重。

## 底盘 chassis（13 行，id 字段 `_chassisId`）

`_chassisId` 如 `CHASSIS_TYPE10_005`，另有 `chassisMount`（10 行）管挂点。改底盘一般是改载重与基础防御。

## 文本 messageText（3,058 行，id 字段 `_msgId`）

`_texts` 是 4 元素列表，下标固定：`[0]` 日文、`[1]` 英文、`[2]` 繁体中文、`[3]` 韩文。游戏语言设成繁体（或英文）时读对应槽。

```
messageText|_msgId|ui_600_00_0001|_texts[2]|MOD 繼續
```

查条目用：

```powershell
py scripts\query_text.py "開新遊戲"
```

## 示例配置（可直接抄）

```
# 昼夜 10 倍速，背包上限提到 999
systemConst|_name|SECONDS_IN_DAY|_value|90
systemConst|_name|ITEM_INVENTORY_MAX|_value|999

# 装备永不损坏
systemConst|_name|DAMAGE_PROBABILITY_1|_value|0
systemConst|_name|DAMAGE_PROBABILITY_2|_value|0
systemConst|_name|DAMAGE_PROBABILITY_3|_value|0

# 所有敌人血量与经验同时抬高
enemy|_enemyId||_hpMax|9999

# 标题菜单文字
messageText|_msgId|ui_600_00_0001|_texts[2]|MOD 繼續
```

`DAMAGE_PROBABILITY_4..8` 同理，缺一条就还留一档概率，别漏。
