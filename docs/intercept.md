# 迎击（Intercept）机制

适用 1.21.23 起的代码状态。数据表在 `out\masterdata\`，弹速表 `out\bullet-speed.csv`。

## 一句话

一发敌弹只对应一次迎击判定，成功就发一根激光、弹仓扣 1；**同时来多少发就判多少次，没有并发上限**，真正的天花板是弹仓（原版 2~46 发）。

## 完整链路（全项目唯一一条）

| 步骤 | 位置 | 做什么 |
| --- | --- | --- |
| 1 | `FX_BulletBehaviourBase.Initialize` L83-86 | 每发敌弹生成时各自调一次 `target.BattleBrain.OnFired(this)` |
| 2 | `VehicleBattleBrain.OnFired` L390-417 | 判 `Interceptable` → 逐把武器掷骰 → 成功即 `break` |
| 3 | `VehicleBrain.Intercept` L540 / `InterceptCoroutine` L545-568 | 等到弹走过 60% 路程（`initialMagnitude*0.6f`，量的是**发射者自己**到弹的距离）再发射 |
| 4 | `FxListenerBase.EmitIntercepter` L606-616 | `EmitBullet(..., noMiss: true)`，L438-441 强置 `isMiss=false` |
| 5 | `FX_LaserBulletBehaviour.Growing` L114-124 | `_laserLength += _velocity * DeltaTime`，每帧 `LookAt`，长度够到即命中 |
| 6 | `Hit` L172-178 | `Target.Object.GetComponent<FX_BulletBehaviourBase>()` → 调敌弹的 `Intercepted()` |
| 7 | `FX_GuidedBulletBehaviour.Intercepted` L232-239 | `Release()` + `Hit(null, forward, intercepted:true)` |
| 8 | `FX_GuidedBulletBehaviour.Hit` L194 | `if (!intercepted && !_hit && Target.IsAlive)` 才结算 `ApplyDamageStatements()` |

## 为什么只有激光类 S-E 拦得住

第 5 步的命中判定靠**激光长度**，不是碰撞体。所以能命中只有 Transform 的飞行弹体。

主炮与普通机枪是 `FX_GuidedBulletBehaviour`，命中靠 `Physics.RaycastAll(... "Hit" 层)` + `HitCollider.Brain == Target.BattleBrain`（L121）；敌弹身上没有 `HitCollider`，这条永远不成立。

例外是 12 件光束机枪（扫描激光、突击激光、法老炮、太阳光束炮三档各 3 件）：它们的 BULLET 帧同样是 `FX_VW_MachineGun_Beam_Bullet_01~04`，弹体类与迎击 S-E 完全相同（`FX_LaserBulletBehaviour`，`_velocity = 200`）。它们不进迎击判定只因为 `_rangeShapeType = SECTOR_AREA`，不是 `INTERCEPT`。

9 把迎击 S-E 的攻击特效都是 `VEHICLE_SE_SAMPLE_0118`~`0125`，BULLET 帧为 `FX_VW_MachineGun_Beam_Bullet_01/02/03/04`（激光类）；其余 S-E 用 `FX_VW_SE_Missile_Bullet_*`（制导）或 `FX_Bullet_Hit_Immediately`（瞬中），都拦不住。这套弹体 prefab 一共被 31 件玩家武器共用（12 件光束机枪 + 10 件非迎击 SE + 9 件迎击 SE），`enemyAct` 580 条里用它的有 0 条。

## 并发与弹仓（原版口径）

- **一发弹只拦一次**：`OnFired` 里逐把掷骰，第一个成功就 `break`，不会两把 S-E 打同一发。
- **并发没有上限**：30 发导弹同帧生成 = 30 次独立 `OnFired`、30 个独立协程并行，无全局锁。同一把 S-E 可以对 A/B/C 各起一个协程。
- **弹仓才是上限**：判定成功当下 `UseBullet()` 扣 1；之后若 `targetBullet == null`（敌弹先打偏或消失），协程 `yield break` 但**弹不退**，即「预约即消耗」。
- **大破即归零**：`IsShotPossible()`（`ItemVehicleWeaponEntity` L136-147）在 `LARGE_BROKEN` 时恒 false，整场不能拦。

原版 9 把迎击 S-E 的弹仓（`itemVehicleWeapon.json`）：

| S-E | 准确 | 弹仓 | 射程 |
| --- | --- | --- | --- |
| ビームガーディアン | 65 | 2 | 140 |
| 機神護光輪 | 52 | 7 | 180 |
| レーザーゴーゴン | 32 | 16 | 130 |
| 鼻デテクター | 31 | 16 | 140 |
| 閃光迎撃神話 | 36 | 16 | 160 |
| ＡＴパトリオット | 18 | 32 | 120 |
| 拡散ファランクス | 21 | 36 | 150 |
| 拡散ファランクス改 | 24 | 40 | 150 |
| 拡散ファランクス極 | 27 | 46 | 150 |

## 迎击辅助芯片

`VCID_INT_ASSIST`，`_processType = GEIGEKI`，`_params = [2,0,0,0]`，`_useTiming = PASSIVE`，价格 88,000。全表 68 个芯片里 `GEIGEKI` 类只有这一颗。

算法（`VehicleBattleBrain.OnFired` L400-409）：所有 `GEIGEKI` 芯片的 `Params[0]` **求和**，和为 0 取 1，`chance = ceil(武器准确 × 和)`，再和 `Random.Range(0,100)` 比。**是乘数不是加数**：1 颗 ×2、2 颗 ×4、5 颗 ×10。

芯片槽数由 `chassisMount.json` 的 `MountRecords[0]._traitChips` 决定（`VehicleEntity` L469 固定 `new VehicleSocketEntity[5]`，L482 `ChangeSocketState(j < param.MountRecords[0].TraitChips)`），13 个底盘分布 1 槽 4 个 / 2 槽 1 个 / 3 槽 4 个 / 5 槽 4 个。`SetTraitChip` 无唯一性检查，同种可叠。

`TeamIntercept.TryOne` 读的是**被判定那台车自己的** `GetAllTraitChip()`，跨车不共享。

## 原版可迎击面

`enemyAct.json` 580 条里 `_interceptable = true` 的有 **31 条**，全是导弹/火箭/榴弹/凝固汽油；炮击里唯一例外是「ガンタウロス砲撃」等 3 条实体炮弹。31 条中 30 条有实体飞行弹体，第 31 条 `EZ166_00_MISSILE_SMOKE` 是无弹体的零伤害尾烟。末速 100~155 m/s（`ヨージンボーググレネード` 100 最慢，`カタストロプス第４形態ミサイルポッドアーム` 155 最快）。

## 五个武器孔都能改成 S-E

`chassisMount.json` 27 个孔位配置里 `_se` 字段从未出现 `DISABLE`，任何孔都能改成 S-E。`MountRecords` 实际只用 `[0]`，数组 1~4 是死数据。

原版**跨车不互保**：`OnFired` 只读被瞄准那台车自己的 `GetAllTraitChip()` 和武器，队友车不参与判定。本项目由 `TeamIntercept` 在原版之外补了这一层，不改原版那一层。

## 本项目的改动

### 1. 无限弹 + 准确提升（`mmxr_overrides.txt`）

第 8-16 行把 9 把 `_accuracy` 抬到 45/55/90/55/45/55/65/70/80；第 19-27 行 `_magazine` 全改 0（`IsBulletInfinity` 恒真，`UseBullet` 不扣弹）。

### 2. 队友补位（`src\MMXR.Combat\TeamIntercept.cs`）

被瞄准那一方的迎击**完全交回原版**：`PatchVehicleOnFired` / `PatchHumanOnFired` 只做补位，然后 `return true`，原版 `OnFired`（逐把掷骰、成功即停、60% 闸门）一行不改地跑；步行队员的「愛国者」技能也照旧。

在它之外，队伍里其它车各自再试一次：

- **候选**：队伍里有人开、没死、带迎击件的车，排除被瞄准那一台；不设台数上限。`TeamGuard=0` 时整层关掉，退回纯原版。
- **每件独立**：一台车的迎击件各掷各的骰，一件成功不打断其余（原版是 `break`）。
- **发射与闸门全部用原版**：`VehicleBrain.Intercept` → `InterceptCoroutine`，自己量 `initialMagnitude`（车体到弹），等到弹到自己 `0.6 ×` 初始距离才发射，内部 `noMiss`。不自己算提前量、不自己造闸门、不提前发。
- **赶不上就不掷骰、不扣弹**（`CanReachGate`）：三件事同时成立才参与——
  1. 弹道会从自己 `0.6 ×` 初始距离内掠过。横向偏移 `b > 0.75a`（`a` 为沿弹道的纵向距离）时距离最小值都大于闸门值，原版协程会空等；
  2. 闸门时刻早于弹命中被瞄准方；
  3. 闸门之后激光追得上：从闸门时刻起按 `200 m/s` 追、弹按 `155 m/s` 沿「弹→被瞄准方」直线飞，求交会时刻，要求 `slack > max(0.02 s, 命中时间 × 5%)`。
- **飘字**挂在 `VehicleFxController.EmitIntercepter` 的 postfix，我方车真正发出光束时才弹；原版协程发的那一根同样会弹，整发弹只弹一次。

**补位覆盖范围**（我方横排同深度、敌弹 155 m/s）

| 交战距离 | 横向间距上限 |
| --- | --- |
| 60 m | 约 20 m |
| 100 m | 约 50 m |
| 150 m | 约 60 m |
| 200 m | 约 70 m |

上限由「闸门点 + 激光追及」决定，不是算法取舍；弹更慢时更宽。正后方追尾在实战几何里不存在——走位受回合制与队伍间距限制，我方不会绕到受害车背后，所以不设前后判据。

**判据速查（1.21.73 口径）**

- 参与资格：`FX_BulletBehaviourBase.Interceptable` 为真、武器 `RangeShapeType == INTERCEPT`、`IsShotPossible()` 为真（大破即 false）。不再有 `InterceptClaimed` 认领标记。
- 台数：不设上限，队伍里每台有人开、没死、带迎击件的车都独立试一次；`TeamGuard=0` 时退回原版，只有被瞄准的那台拦。
- 预算常量：`LaserSpeed = 200`（迎击激光弹体 `_velocity`，见 `out\bullet-speed.csv`）、`EnemySpeedMax = 155`（最快敌弹末速，往严偏）。
- 开火闸门：原版 `InterceptCoroutine` 的「弹到自己 `0.6 × 初始距离`」，与是否补位无关；补位车也量自己，不量受害车。
- 芯片：`TeamIntercept.ChipOf` 读**那台车自己的** `GetAllTraitChip()`，跨车不共享。
- 被瞄准车走原版：成功即停，一台车只出一根；补位车每件独立，可能同时出多根。
- 为什么不能用距离不等式：激光每帧朝弹体当前位置伸长，实际收拢率是 `V − v_r`，`v_r` 从迎面 `−v` 到追尾 `+v`。车在弹体侧面时 `v_r` 介于两者之间。举例：`Dv=300`、`v=150`（剩 2.0 s），正后方 100 m 的车收拢仅 50，2.0 s 才接上（漏）；180 m 外迎面来的车收拢 350，0.51 s 接上（稳）。近的接不上、远的接得上，任何「按距离排序」或 `Dh < k·Dv` 的写法都会错。

### 2b. 迎击件只有激光一种，机枪通道已删除

核定过的结论：全表 573 条武器里 `_rangeShapeType = INTERCEPT` 的只有 9 条，`_type` 全是 `SE`，BULLET 帧全是 `FX_VW_MachineGun_Beam_Bullet_*`。**没有制导或瞬中的迎击件，也没有迎击型的主炮/机枪**，所以 `TryOne` 不需要再按特效名做二次过滤。

| 武器 | 攻击特效 | BULLET 帧资源 |
| --- | --- | --- |
| `VWID_S_AT_PATRIOT` | `VEHICLE_SE_SAMPLE_0118` | `FX_VW_MachineGun_Beam_Bullet_02` |
| `VWID_S_LASER_GORGON` | `VEHICLE_SE_SAMPLE_0119` | `FX_VW_MachineGun_Beam_Bullet_02` |
| `VWID_S_BEAM_GUARDIAN` | `VEHICLE_SE_SAMPLE_0120` | `FX_VW_MachineGun_Beam_Bullet_01` |
| `VWID_S_NOSE_DETECTOR` | `VEHICLE_SE_SAMPLE_0121` | `FX_VW_MachineGun_Beam_Bullet_04` |
| `VWID_S_PHALANX_BREAKER` / `_2` / `_3` | `VEHICLE_SE_SAMPLE_0122`（三档共用） | `FX_VW_MachineGun_Beam_Bullet_01` |
| `VWID_S_FLASH_INTERCEPT_MYTH` | `VEHICLE_SE_SAMPLE_0123` | `FX_VW_MachineGun_Beam_Bullet_02` |
| `VWID_S_MACHINA_LIGHT_DISC` | `VEHICLE_SE_SAMPLE_0125` | `FX_VW_MachineGun_Beam_Bullet_02` |

9 把只对应 7 个特效 id；`VEHICLE_SE_SAMPLE_0124` 没有落在任何迎击件上。

删除机枪通道的实际原因：旧通道按 `_type == MACHINE_GUN` 挑枪，不管这把枪打的是什么弹体。普通机枪是 `FX_GuidedBulletBehaviour`，命中要求敌弹身上有 `HitCollider`，对飞行弹体永远不成立，发出去只是一发打不中的弹、纯粹弹个假飘字；12 件光束机枪虽然是 `FX_LaserBulletBehaviour`、真要发也能拦，但它们的射程型是 `SECTOR_AREA`，本来就不属于迎击件表。两种枪按类型混在一条通道里，结果不可控，1.21.66 整段删掉：`MgGuard` / `MgFactor` / `MgWave` 参数、`MgWaveState`、`PatchEnemyActWave` 一并移除，旧配置文件里残留这几个键不影响加载。现在迎击只从 `RangeShapeType.INTERCEPT` 的武器里挑，也就是那 9 把 S-E。

### 3. 拦截范围严格等于原版

不设任何弹型表、不放行任何名单：只认原版 `FX_BulletBehaviourBase.Interceptable` 字段（即 `enemyAct._interceptable`）。原版标了可迎击的 30 条实体弹可以拦，其余一律拦不住——包括普通炮击、机关枪、咬、撞击、斩击、光束。

1.21.22 曾用 `BulletClassTable`（332 条）+ `EnemyBulletIntercept`（强制改写 `interceptable`）维持一份放行账目，1.21.23 整段删除：范围收回原版后，那套已经等价于空转，且 `FX_Bullet_Hit_Immediately` 这类瞬中弹体会被错误标成可迎击。

## 结论：要不要再削

互保本身对结果贡献极小（单车 5 把漏 0.074%、三车互保漏 4×10⁻⁸）。真正杠杆是 override 把准确抬到 45~90 加上 `_magazine = 0`。若要削弱迎击，直接改数字（准确降到 30~50、恢复弹仓 8~16），不要动「必须装芯片才能互保」——那只会变成「花钱买更强免疫」，且「芯片同时管倍率与资格」会被当 bug 反馈。
