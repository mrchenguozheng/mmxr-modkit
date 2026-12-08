# 攻击属性与抗性

数据来自 `out\masterdata\enemy.json` / `enemyAct.json` / `systemConst.json`，逻辑在 `Mm24f.Battle.BattleCalculator`。

## 六种属性，第七种敌人不用

`Mm24f.Master.AttackAttribute` 枚举值：`PHYSICAL / FIRE / BEAM / LIGHTNING / SONIC / COLD / INSTADEATH`。敌人战技只用前六个，`INSTADEATH` 只给玩家技能和陷阱。

580 条敌人战技的分布：

| 属性 | 条数 | 典型来源 |
| --- | --- | --- |
| PHYSICAL 物理 | 490 | 炮击、撞、咬、斩击 |
| FIRE 火焰 | 35 | 凝固汽油、火焰喷射、火山 |
| BEAM 光束 | 34 | 激光、电磁炮、佛灭光线 |
| LIGHTNING 电击 | 11 | 机械魔鬼鱼电击、修理飞行器电击 |
| SONIC 音波 | 8 | 天线鼠音波、铜管报丧妖、佛灭战车御经 |
| COLD 冷气 | 2 | 只有 `ザムザ冷凍ガス` 一条 |

## 唯一结算入口

`BattleCalculator.DamageToAttributeResistance`（L16-64）：

```
非暴击：damage = (int)(damage - damage * num/100 + (num <= 100 ?  damageWidth : -damageWidth))
暴击  ：damage = (int)(damage - damage * num/100)            // num >= 101 时才进这个分支
```

`num` 由 `defender.GetAttributeResistance(attribute)` 取（`BattleBrainBase` L1065），**没有 0~100 的上下限**，实测 -150 到 250。

- **负数 = 易伤**：`メカエイ` 电抗 -150，雷属性伤害 ×2.5。
- **100 = 归零**：普通命中仍会拿到 `damageWidth`（伤害浮动零头，约为原始伤害的 0~6%）。
- **超过 100 = 吸收**：伤害算成负值，等效给敌人回血。

取值的字段：火 `enemyEntity.FireResistance`、电 `LightningResistance`、音 `SonicResistance`、冷 `ColdResistance`、光 `BeamResistance`；**物理不在实体上**，要从 `enemyEntity.MasterData.PhysicalResistance` 拿。

`damageWidth` 的算法在主结算 L644-660：先算 `damage = max(0, (attack - defence/2) * 弹种系数)`，再取 `Random.Range(0, damage/16 + 1)`。

## 弱点只影响 Break 槽

`EnemyBattleBrain.ReceiveDamageStatement` L338：`抗性 <= 40` 判为弱点，`atk_type = 1`（暴击记 2），喂给 `BreakFeverController.AddGaugeValue`。对应 `BREAKFEVER_WEAKNESS_S/M/L = 8/4/2`，普通 `3/2/1`。

破防后的伤害倍率上限 `BREAKFEVER_DAMAGE_SCALE_MAX = 2`。

## 司机技能挂在属性上

`FIRE_IQ / BEAM_IQ / FROST_IQ / SHOCK_IQ / SOUND_WAVE_IQ`，按 `Param%` 直接加算伤害（L52）。L18 有 `!(attacker is EnemyBattleBrain)` 前置条件，**只有玩家方享受，敌人不吃**。

## 暴击在 100% 抗性下归零（已修）

暴击分支没有 `damageWidth` 兜底，`num = 100` 时精确算出 0；普通命中反而还能啃掉 3%。结果堆暴击率在「抗性正好 100」的怪身上是反向收益。

修复：`src\MMXR.Combat\CritZeroFix.cs`，`DamageToAttributeResistance` Postfix，只在「暴击 + 结果 0 + `damageWidth > 0` + 抗性不超过 100」时回填 `damageWidth`。抗性 101 以上（吸收区）不动，不会把回血改成掉血。

## 拿非琳：全表唯一被当作谜题的设计

同名的 `ネフィリムウォール` 有两个 id，抗性分布完全相反：

| id | 名称 | 物 | 火 | 光 | 电 | 音 | 冷 | HP | 防御 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| EC02810 | 拿非琳之牆 | **0** | 150 | 150 | 150 | 150 | 150 | 8000 | 333 |
| EC02819 | 拿非琳之牆 | 50 | 29 | 200 | 29 | 29 | 29 | 8000 | 333 |
| EC02811 | 拿非琳之火 | 100 | 150 | 150 | 150 | 150 | **-45** | 8000 | 333 |
| EC02812 | 拿非琳光束 | 100 | 150 | 150 | 150 | **-45** | 150 | 8000 | 333 |
| EC02813 | 拿非琳閃電 | 100 | 150 | **-20** | 150 | **-20** | 150 | 8000 | 333 |
| EC02814 | 拿非琳聲波 | 100 | 150 | **-45** | 150 | 150 | 150 | 8000 | 333 |
| EC02815 | 拿非琳風雪 | 100 | **-45** | 150 | 150 | 150 | 150 | 8000 | 333 |
| EC02817 | 位元α | 50 | 29 | 29 | 200 | 29 | 29 | 3200 | 200 |
| EC02818 | 位元β | 50 | 200 | 29 | 29 | 29 | 29 | 3200 | 200 |

EC02810 物理抗 0，纯物理能打；其余五只物理抗 100，只剩 `damageWidth` 约 3%，8000 血要打上百发。即死抗 98，`IsBio()` 成立但命中率 = 武器即死率 - 98，基本堵死。

```text
物理抗 100 的伤害：damage - damage*100/100 + width = width ≈ damage/32（期望）
假设一炮净伤害 1300 → 约 40 点/发；破防 ×2 → 约 80 点/发
```

## 表现层靠美术，不靠统一 UI

没有共用图标栏或颜色编码，全靠每招自己的 `_effectId`：

- 火 → `FX_EZ###_00_Fire_Bullet_00` / `Napalm_Bullet` / `FireBall_Bullet`
- 光束 → `FX_EZ###_00_Beam_Line_00`，**一条从枪口拉到目标的线**，不是飞行弹
- 电 → `FX_EZ###_00_Thunder_Bullet_00` / `Lightning_Bullet`
- 音 → `FX_EZ###_00_Sound_Bullet_00` / `Sonic_Bullet` / `Vibration_Bullet`
- 冷 → 复用火焰弹体素材（`ヘドラス噴射` 一套）

识别属性主要看弹道形态：直线是 BEAM、飞行火球是 FIRE、折线闪光是 LIGHTNING。敌人侧没有任何属性标识，玩家武器详情面板（`StatusHumanDescription` L190-215）才有火/雷/音/冷/光束/即死六格徽章。

状态异常（`_attackType`：`AT_PARALYZE` / `AT_POISON_DAMAGE` / `AT_SINK` / `AT_FIRE_DAMAGE_S~L4` 等）走 `BuffEntity`，与属性正交，是另一套。

## 设计评价

骨架可用、落地偏弱：

- 84.5% 的战技是物理，属性在实战里几乎不构成问答。
- 玩家看不到敌人抗性（本次已补，见 `enemy-info-hud.md`）。
- 打弱点只加快 Break 槽，伤害本身只按抗性 ×1.45（弱抗 -45 时），正反馈靠玩家自己摸索。
- 负抗性无下限约束，-150 配 6 连发齐射 → 等效 ×15。
- `INSTADEATH` 混在 `AttackAttribute` 枚举里，语义是「命中方式」不是元素，`GetAttributeResistance` 要 switch 到 `InstadeathResistance`，两种概念耦合。
