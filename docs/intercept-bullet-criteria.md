# 迎击弹型判据链

判定一发敌弹能不能被迎击，链条按**证据强度从高到低**排列。代码里**执行顺序不等于证据强度**——最不可靠的名字级/人工名单必须前置，否则来不及覆盖字段误标。

代码里只有三个入口：

| 入口 | 位置 | 作用 |
|---|---|---|
| 标可迎击 | `EnemyBulletIntercept.PatchEnemyBulletInterceptable.Prefix` | 这发弹进不进迎击系统 |
| 车被瞄准 | `TeamIntercept.PatchVehicleOnFired.Prefix` | 哪几台车有资格掷骰 |
| 人/狗被瞄准 | `TeamIntercept.PatchHumanOnFired.Prefix` | 步战「愛国者」代拦；大弾改全队互保后不再掐 |

---

## 一个必须先说清的事实：`大弾` 不等于实体炮弹

敌弹数据把喷吐、光束、音波、冷气、火炎、溶解液、電撃、体当たり、变身、机銃迎击，全都塞进 `大弾` + `PHYSICAL` + `_interceptable=0` 这个桶。

166 条大弾里，原版标为可迎击的只有 **3 条**：`ガンタウロス砲撃`、`礫王ワニゲバしっぽナパーム弾`、`ヨージンボーググレネード`。

所以「大弾只许本车拦」这条口径不能直接套在字段上，必须先筛掉桶里的非弹体。

---

## L0 弹体行为类（运行时实测，最硬）

**判据**：`FX_BulletBehaviourBase` 的派生类型，是这发弹在引擎怎么飞的物理事实。

| 类型 | 含义 | 处理 |
|---|---|---|
| `FX_ImmediateHitBulletBehaviour` | 生成即结算，没有飞行段 | 不标可迎击 |
| `FX_LaserBulletBehaviour` | 持续生长的激光判定线 | 不标可迎击（`EnemyBulletInterceptBeam=1` 可开） |
| `FX_GuidedBulletBehaviour` | 有飞行轨迹的实体弹 | 进入下一级 |

**现在可以全量判，不用实测。** `battleEffect.json` 每条招式都有 `BULLET` 记录的 `_assetName`，用三条实测样本反证过映射：`FX_Bullet_Hit_Immediately` → ImmediateHit、`*_Line_*` → Laser、其余 `*_Bullet_*` → Guided。全量 462 条：Guided 183、ImmediateHit 140、`*_Dummy` 29、`*_Line_*` 27、**无 `BULLET` 记录 83**。后三类加上 ImmediateHit 共 252 条在引擎层面就没有拦截机会。

**局限**：一条 effect_id 只有在战斗里真打出来过，才有这一级证据。462 条里只有 13 条有。

---

## L1 原版意图保护（不是白名单，是护栏）

**判据**：`_interceptable == 1`。作者已经认可这发弹能被迎击，命中者一律**不许 Deny**：

- 大弾桶内且名字不像特种载体的 → `LargeShell`（原为 SelfOnly，现已改为全队互保）
- 其余 → `Normal`

31 个 effectId（35 行）命中，但**有一条例外**被剔出保护：`EZ166_00_MISSILE_SMOKE`（デストレーラー多弾ミサイル・スモーク）。它 `_attack=0`、`_attackType=AT_ACC_DWN_M`（命中率下降）、`_aimCount=0`、`CIRCLE_AREA` 半径 15 对全体生效——是主弹的尾烟减益光环，不是飞行弹。全库 22 条 `_DWN_` 减益里只有它一条 `int=1`，那一下勾选更可能是成组连带。判据写成 `_attack==0 && _DWN_ && _aimCount==0` 即不保护，全库只命中这一条。

**反向不成立**：`_interceptable == 0` 里有 18 条名字明确是砲撃/榴弾/グレネード/ロケット的真炮弹。把 `=0` 当排除依据，等于照抄 35 条白名单，会把这 18 条真炮弹一起漏掉。

---

## L2 弹型字段

| 弹型 | 条数 | 处理 |
|---|---|---|
| `小弾` | 31 | 排除（子弹细而快，没有可打的截面） |
| `非実体弾` | 105 | 排除（墨汁 / 泡 / 花粉 / 溶解液 / ゲロ / 烟雾等） |
| `大弾` | 124 | 进 L3 的名字筛；筛后照常全队互保（2026-12-09 改） |
| `ミサイル` | 35 | 照常全队互保 |

---

## L3 属性字段

`_attackAttribute == BEAM`，43 条。价值在弹型字段骗人的时候，比如 `EZ523_00_BEAM`（ガンタウロスビーム）被归到 `ミサイル`，靠属性才排掉。

属性打架**不改变实体性**：`EZ544_00_THUNDER` 五条战技四条 LIGHTNING、一条 PHYSICAL，弹型全是 `非実体弾`，判 `NoBody` 没有歧义。只有弹型自身多值才算「不知道有没有实体」。

---

## L4 名字级判据（大弾桶专用）

**判据**：`大弾` 桶内，招式名本身指向什么。这是唯一能拆开这个桶的东西。

| 命中词 | 归 | 例 |
|---|---|---|
| ビーム / レーザー / 波動砲 | `Beam` | ビーム小中大、全方向ビーム、巨神兵ビーム(レーザーアーム)、甲羅ドーラ波動砲 |
| ガス / 噴射 / 火炎 / 冷凍 / 冷気 / 溶解液 / 音波 / 電撃 | `NoBody` | ガス噴射、口から噴射、冷凍噴射、火炎噴射、電撃中、音波大 |
| バルカン / 機銃 | `SmallBullet` | 機銃中、機銃大、バルカン(ダイダロス) |
| 体当たり / 変身 / 迎撃 | `NonAttack` | メカニコプター迎撃、ダイナモンガー迎撃、ホバリング・ノラ毛穴から迎撃 |

共 42 条被这一步从大弾桶里摘出去（37 条弹体 + 5 条动作）。

**只作用于大弾桶**：名字里带敌人名（レーザービートル、ガンタウロス）会污染匹配，比如 `レーザービートル殴る` 是打撃、`バルカン機銃` 是小弾，它们已经被 L2 正确归类，不需要也不该让名字规则再碰。

**证据强度**：低，但可追溯——每条在表里都带原文招式名，能人工逐条看。

---

## L5 人工名单

```python
NONATTACK_DENY  # 数据标成大弾、实际是变身/无人机/空动作
EZ106/A/B/C_00_TRANSFORM, EZ702_00_FORM2/FORM3_TRANSFORM,
EZ702_00_FORM2_DRONE, なし                     # 8 条

VARIANT_DENY    # 同招变体共用一枚弹体，弹型字段随附带效果分裂
EZ131_00_INK    # なんたいキャノンタコスミ 与 ATK/DEF/CRT DWN 三个变体
EZ532_00_BARK   # クラスタクィーン吠える 与 DEF/SPD/DOD/CRT UP 四个变体
                                               # 2 条

NONBODY_ALLOW   # 归在非実体弾、实打实是实体爆炸物，放行
EZ551_00_METEOBOMB, EZ705_00_MISSILE           # 2 条
```

---

## L6 冲突兜底

同一 effect_id 的 `_bulletType` 多值且不属已知变体 → `Ambiguous`。当前 **0 条**。留枚举做将来的兜底位。

---

## 当前账目

316 条入表，462 个 effect_id 其余 146 条按 Normal 放行：

| 判据 | 条数 |
|---|---|
| `LargeShell` | 124（其中 72 条 Guided 实体弹，52 条是空壳），一律全队互保 |
| `NoBody` | 105 |
| `Beam` | 43 |
| `SmallBullet` | 31 |
| `NonAttack` | 11 |
| `Variant` | 2 |
| `Ambiguous` | 0 |

复核：0 漏登记、0 归类不一致、0 多余、0 重复。`LargeShell` 的 124 条里，46 条在 `battleEffect` 里根本没有特效定义（日文键名占位行，如 `砲撃中`、`斬撃`、`ミサイル`），4 条是 `FX_Bullet_Hit_Immediately`，1 条 Dummy，1 条 Line —— 这 52 条标成本车可拦也不会真的拦到东西。真正生效的是 72 条 Guided。

---

## 修正记录

1. **`NONBODY_ALLOW` 曾是死代码。** 名单定义了但分类链从不读，`EZ551_00_METEOBOMB`、`EZ705_00_MISSILE` 一直被排除，和「放行」相反。已接入。
2. **冲突判据过宽。** 原来「属性不同」也算冲突，`EZ544_00_THUNDER` 被误判 `Ambiguous`。现在只看弹型多值。
3. **`EZ131_00_INK` / `EZ532_00_BARK` 不是真歧义。** 是基础招式与附带效果变体共用一枚弹体，归 `Variant`。
4. **`EZ166_00_MISSILE_SMOKE` 先误排、后误救。** 第一版按 `非実体弾` 排除是对的；第二版拿 `int=1` 当证据把它救回来是错的——它零伤害、`aimCount=0`、范围光环，原版那次勾选是成组连带。现已用 `debuff_only` 判据退回 `NoBody`。
5. **大弾桶里 42 条非弹体被当成炮弹开成本车可拦。** 光束、喷吐、声波、机銃、迎击动作全部按名字筛出去。
6. **步战通道曾漏大弾。** `HumanBattleBrain.OnFired` 只认 `Interceptable`，带 `BF_GEIGEKI_PG`（愛国者）时会对大弾掷骰代拦。当时加过 `SelfOnly` 早退；2026-12-09 大弾改为全队互保后，该早退不再触发，步战恢复对实体弹代拦，与新口径一致。
7. **车通道掐断安全。** `VehicleBattleBrain.OnFired` 反编译确认整段只有迎击逻辑。

---

## 仍未验证的部分

- L0 只覆盖 13/462，其余靠字段与名字。
- 124 条 `LargeShell` 里名字普通的仍有可能是特效载体，没有逐条开打验证。
- `火炎剣`（bt=大弾）名字含「火炎」被归 `NoBody`，结果是「不拦」，但它是斩击，理由偏。
- `EZ001_00_BOMBING`（Ｂ５２アホウドリ新規攻撃用急降下）靠 L1 保护保留为可拦，名字像俯冲动作，存疑。
- `_rangeDistance` 全 100、`_rangeShapeType` 558/580 为 `SINGLE`，两个字段零区分力，不能当判据。

---

## 复核与变更

```
python out\_scratch\verify_bullet_table.py
python out\_scratch\verify_by_enemy_ai.py
```

变更只改生成器：

```
# 改 out\_scratch\gen_bullet_class.py 的 NONATTACK_DENY / VARIANT_DENY / NONBODY_ALLOW / NAME_* 词表
python out\_scratch\gen_bullet_class.py
python out\_scratch\verify_bullet_table.py
dotnet build src\MMXR.Combat\MMXR.Combat.csproj -c Release -v m -nologo "-p:BepInExCore=$PWD\ext\bepinex\BepInEx\core"
# 关游戏 → 复制 dll 到 BepInEx\plugins → 重开
```




