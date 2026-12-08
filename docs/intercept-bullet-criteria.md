# 迎击弹型判据链

判定一发敌弹能不能被迎击，链条按**证据强度从高到低**排列。代码里**执行顺序不等于证据强度**——最不可靠的名字级/人工名单必须前置，否则来不及覆盖字段误标。

**2026-12-09 口径变更：拦截范围整体退回原版。** 只有 `enemyAct.json` 里 `_interceptable=1` 的招式可以被迎击；此前"实体大弾一律放开"的做法（净增 71 条普通炮击）已撤销。

代码里只有三个入口：

| 入口 | 位置 | 作用 |
|---|---|---|
| 标可迎击 | `EnemyBulletIntercept.PatchEnemyBulletInterceptable.Prefix` | 这发弹进不进迎击系统 |
| 车被瞄准 | `TeamIntercept.PatchVehicleOnFired.Prefix` | 哪几台车有资格掷骰（队友补位最多 `MaxHelpers` 台，不判距离/射程） |
| 人/狗被瞄准 | `TeamIntercept.PatchHumanOnFired.Prefix` | 步战「愛国者」代拦；`SelfOnly` 已无条目，不再单独掐大弾 |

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

## L1 原版允许集（拦截范围的边界）

**判据**：`_interceptable == 1`。这既是原版作者认可的「这发弹能被迎击」集合，也是本 Mod 当前的拦截范围上限：不在集合内的实体弹，一律不标可迎击。

- 大弾桶内且名字不像特种载体的 3 条 → `LargeShell`（全队互保）
- 其余 27 条（全是 `ミサイル`）→ 不入表，按未登记走 `Normal`

31 个 effectId（35 行）命中，但**有一条例外**被剔出保护：`EZ166_00_MISSILE_SMOKE`（デストレーラー多弾ミサイル・スモーク）。它 `_attack=0`、`_attackType=AT_ACC_DWN_M`（命中率下降）、`_aimCount=0`、`CIRCLE_AREA` 半径 15 对全体生效——是主弹的尾烟减益光环，不是飞行弹。全库 22 条 `_DWN_` 减益里只有它一条 `int=1`，那一下勾选更可能是成组连带。判据写成 `_attack==0 && _DWN_ && _aimCount==0` 即不保护，全库只命中这一条。

**为什么现在把 `=0` 当排除依据**：早前试过"反向不成立"——认为 `=0` 里还有真炮弹，拿它排除等于照抄白名单。实测该做法会把 71 条 `大弾`+`PHYSICAL`+单发的普通炮击（`EZ051/067/117/131/191/243/315/507/539/841_00_CANNON`、`EZ180_00_BOMB`、`EZ191_00_CANNONRUSH` 等，正是杂兵的主要输出）全部变成可拦，单发 93.6%、且是 3 台车接力，招式池期望约为原版的 5 倍，炮击型敌人的远程输出直接失去作用。所以 2026-12-09 决定退回原版范围，`_interceptable=0` 就是排除依据。

**大破不能迎击**：`IsShotPossible()` 在 `LARGE_BROKEN` 时返回 false，与原版一致。早前给大破车开 3 s 放行窗口、命中率再乘 0.5 的做法（`BrokenFactor`、`BrokenInterceptAllow`、`PatchBrokenShotPossible`）整段删除——SE 大破意味着 SP 归零，撑不了多久就得下车，没有讨论必要。

---

## L2 弹型字段

| 弹型 | 条数 | 处理 |
|---|---|---|
| `小弾` | 31 | 排除（子弹细而快，没有可打的截面） |
| `非実体弾` | 105 | 排除（墨汁 / 泡 / 花粉 / 溶解液 / ゲロ / 烟雾等） |
| `大弾` | 124 | 进 L3 名字筛；筛完只留原版允许集内的 3 条，其余 121 条 `LargeShellExtra` 退回不拦 |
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

332 条入表，462 个 effect_id 其余 130 条按 Normal 放行（其中 27 条是原版允许集里的导弹）：

| 判据 | 条数 |
|---|---|
| `LargeShell` | 3（原版 `_interceptable=1` 的实体炮弹：`EZ295_00_NAPALM`、`EZ523_00_CANNON`、`EZ813_00_GRENADE`），全队互保 |
| `LargeShellExtra` | 137（实体炮弹与实体飞行弹但原版没标可迎击），拒拦 |
| `NoBody` | 105 |
| `Beam` | 43 |
| `SmallBullet` | 31 |
| `NonAttack` | 11 |
| `Variant` | 2 |
| `Ambiguous` | 0 |

复核：0 漏登记、0 归类不一致、0 多余、0 重复。

**运行时真正能拦的 effectId = 30 条**：原版 `_interceptable=1` 的 31 条里，有实体飞行弹体的 30 条全部可拦（27 导弹 + 3 实体炮弹）；第 31 条 `EZ166_00_MISSILE_SMOKE` 是零伤害、无弹体的尾烟减益光环，不产生拦截机会。`NONBODY_ALLOW` 的 2 条放行已于 1.21.22 撤销，不再有任何额外放行。

`LargeShellExtra` 的 137 条不必再细究——其中 121 条来自 `大弾` 桶（71 条专用弹体炮击、46 条无特效定义的日文键名占位、4 条 `FX_Bullet_Hit_Immediately` 瞬中占位），另 16 条是 `EXTRA_DENY` 名单里分支链漏网的实体飞行弹（含 4 条 8~10 连发齐射）。它们即便标成可拦，运行时也大多没有拦截机会；现在是明确拒拦。

`LargeShellExtra` 的 121 条不必再细究——其中 71 条是专用弹体资源的炮击（`大弾`+`PHYSICAL`+`fireCount=1`），46 条在 `battleEffect` 里没有特效定义（日文键名占位行），4 条是 `FX_Bullet_Hit_Immediately` 瞬中占位（L0 本来就会挡掉）。这 121 条即便标成可拦，运行时也大多没有拦截机会；现在是明确拒拦。

---

## 修正记录

1. **`NONBODY_ALLOW` 曾是死代码。** 名单定义了但分类链从不读，`EZ551_00_METEOBOMB`、`EZ705_00_MISSILE` 一直被排除，和「放行」相反。已接入。
2. **冲突判据过宽。** 原来「属性不同」也算冲突，`EZ544_00_THUNDER` 被误判 `Ambiguous`。现在只看弹型多值。
3. **`EZ131_00_INK` / `EZ532_00_BARK` 不是真歧义。** 是基础招式与附带效果变体共用一枚弹体，归 `Variant`。
4. **`EZ166_00_MISSILE_SMOKE` 先误排、后误救。** 第一版按 `非実体弾` 排除是对的；第二版拿 `int=1` 当证据把它救回来是错的——它零伤害、`aimCount=0`、范围光环，原版那次勾选是成组连带。现已用 `debuff_only` 判据退回 `NoBody`。
5. **大弾桶里 42 条非弹体被当成炮弹开成本车可拦。** 光束、喷吐、声波、机銃、迎击动作全部按名字筛出去。
6. **步战通道曾漏大弾。** `HumanBattleBrain.OnFired` 只认 `Interceptable`，带 `BF_GEIGEKI_PG`（愛国者）时会对大弾掷骰代拦。当时加过 `SelfOnly` 早退；2026-12-09 大弾改为全队互保后，该早退不再触发，步战恢复对实体弹代拦，与新口径一致。
7. **车通道掐断安全。** `VehicleBattleBrain.OnFired` 反编译确认整段只有迎击逻辑。
8. **拦截范围一度超出原版。** 早前版本把实体大弾一律放行，71 条普通炮击（`CANNON`/`BOMB`，`大弾`+`PHYSICAL`+单发）从"不可拦"变成"93.6% 可拦"，叠加三车接力后招式池期望约为原版 5 倍。2026-12-09 按用户决定退回：只有 `_interceptable=1` 的 31 条可拦，新增 `LargeShellExtra` 判据承接那 121 条。
9. **大破仍能迎击已撤销。** 曾用 `BrokenInterceptAllow`（`IsShotPossible` 的 Postfix 放行 3 s）+ `BrokenFactor=0.5` 让 `LARGE_BROKEN` 的车继续掷骰。用户判断 SE 大破等于 SP 归零、车马上就废，没有保留意义。整段删除，`TryOne` 回到「`!IsShotPossible()` 就跳过」。
10. **互保保留，且不判距离。** 2026-12-09 拍板：队友补位（`TeamGuard=1`、`MaxHelpers=2`）保留，不做射程/距离校验。依据是原版本身不判距离：`VehicleBattleBrain.OnFired`（390–416）只看 `RangeShapeType == INTERCEPT`、`IsShotPossible()` 和「`ceil(Accuracy × chip) >= Random.Range(0,100)`」，从不读 SE 的 `_rangeDistance`（120~180）；`FX_BulletBehaviourBase.Initialize`（83–86）只对弹体锁定的 `target` 调一次 `OnFired`，原版没有队友响应路径。原版唯一与距离有关的是 `VehicleBrain.InterceptCoroutine`（551、561–562）的 `thresholdMagnitude = initialMagnitude * 0.6`——等弹体飞近到出发距离的 60% 才 `EmitIntercepter`，是发射时机的保障，不是参战资格筛选。互保直接调原版 `Intercept`，该门槛原样继承（`initialMagnitude` 改用接手车位置计算）。因此相对原版的偏离只有「参与掷骰的车从 1 台变成最多 3 台」这一处，距离维度没有新增规则，也不该再补射程校验。
11. **16 条实体弹漏网，1.21.22 补齐拒拦。** 1.21.20 只登记了 `大弾` 桶里的 121 条，另一批 `_interceptable=0`、`_bulletType` 不是 `大弾` 的招式落在分支链之外，被当作「未登记 → `Normal`」放行。逐条核对 BULLET 资产后确认其中 16 条有实体飞行弹体（7 条ミサイル、2 条非実体弾、6 条打撃、1 条斬撃），4 条还是 8~10 连发齐射。新增 `EXTRA_DENY` 名单全部归 `LargeShellExtra` 拒拦，同时删除 `NONBODY_ALLOW`（`EZ551_00_METEOBOMB`、`EZ705_00_MISSILE` 的放行）。运行时允许集从 46 条回到 30 条。此前「运行时 32 条」的说法只数了 `NONBODY_ALLOW` 两条，漏了这 16 条，是错的。

---

## 仍未验证的部分

- L0 只覆盖 13/462，其余靠字段与名字。
- `LargeShellExtra` 137 条里名字普通的仍有可能是特效载体，没有逐条开打验证；但它们现在是拒拦，错了也不会放大强度。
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




