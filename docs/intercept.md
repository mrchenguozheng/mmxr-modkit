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

`TeamIntercept.Roll` 读的是**那台车自己的** `GetAllTraitChip()`，跨车不共享。

## 原版可迎击面

`enemyAct.json` 580 条里 `_interceptable = true` 的有 **35 条**：31 条 `ミサイル`、3 条 `大弾`、1 条 `非実体弾`（CIRCLE_AREA，没有飞行弹体，实际不会触发迎击）。末速 100~155 m/s（`ヨージンボーググレネード` 100 最慢，`カタストロプス第４形態ミサイルポッドアーム` 155 最快）。

## 五个武器孔都能改成 S-E

`chassisMount.json` 27 个孔位配置里 `_se` 字段从未出现 `DISABLE`，任何孔都能改成 S-E。`MountRecords` 实际只用 `[0]`，数组 1~4 是死数据。

原版**跨车不互保**：`OnFired` 只读被瞄准那台车自己的 `GetAllTraitChip()` 和武器，队友车不参与判定。1.21.74 起这一层由 `TeamIntercept` 整条接管。

## 本项目的改动

### 1. 无限弹（`mmxr_overrides.txt`）

第 10-18 行把 9 把 `_magazine` 全改 0（`IsBulletInfinity` 恒真，`UseBullet` 不扣弹）。**准确率没有覆盖，仍是原版 18~65**（覆盖表第 7 行写明「保持原版 18~65，不覆盖」），所以无芯片时单车命中率只有 19%~66%。

### 2. 迎击由 `TeamIntercept` 接管（`src\MMXR.Combat\TeamIntercept.cs`）

**为什么不能留在原版链路上**：`VehicleBrain.InterceptCoroutine` → `EmitIntercepter` → `EmitBullet` 里，`BattleCalculator.Calculate(attacker, bulletRef.BattleBrain, ...)` 的 defender 取自敌弹 GameObject 的 `ReferenceHelper`，而 `ReferenceHelper.Get(bullet, findBrain:false)` 不会给弹体解析出 `BattleBrain`，defender 恒为 null；`DamageStatement` 构造第一行 `defender.GetType()` 就抛 NullReference，伤害语句一条都加不上。于是 `IsAllMiss()` 恒真，`FX_LaserBulletBehaviour.Growing` 走 miss 分支 `LostAndRelease()`，永远到不了 `L86777` 的 `Intercepted()`——**光束照出、弹照中**，与距离无关。所以 `PatchVehicleOnFired` / `PatchHumanOnFired` 现在 `return false`，原版那条链路不再执行。

**参与范围**

- 受害车本身（受害方是车时）+ 队伍里所有有人开、没死、带迎击件的车。
- 硬上限用游戏自己的离队阈值：野外 `TOO_FAR_AWAY_FIELD_THRESHOLD = 250 m`，迷宫 `TOO_FAR_AWAY_DUNGEON_THRESHOLD = 50 m`（`Const.Get` 运行时读，读不到退回 250）。这是引擎在 `ExitDeadState`、跟随逻辑里把掉队角色瞬移回玩家身边的同一组常量，也就是场上真实存在的队友车与玩家车的最大间距；不存在 300 m 外的队友车。
- `TeamGuard = 0` 时只保留受害车自己。

**判定：只看命中率，不看几何**

- 每台车每一件 `RangeShapeType == INTERCEPT` 且 `IsShotPossible()` 的 SE 各自掷一次骰，`chance = ceil(Accuracy × 芯片倍率)`（与原版 `VehicleBattleBrain.OnFired` 同式），芯片只算那台车自己的 `GEIGEKI`。
- 各件之间完全独立：一件中了不打断后面的件，一台车没中不影响别的车（原版是 `break`）。
- 任一件掷中即算拦截成功；不预测 beam 能不能在物理上够到敌弹。

**闸门与销毁**

- 闸门统一按受害车：`|弹 − 受害车| ≤ 0.6 × 触发时的初始距离`，最长等 4 s。这是唯一的时间概念，不参与能否命中的计算。
- 到闸门后，所有参与的件各出一根 beam；`HitDelay`（默认 0.12 s）后调 `bullet.Intercepted()` 销毁敌弹。
- `FX_GuidedBulletBehaviour.Intercepted()` 是 `Release()` + `Hit(intercepted:true)`，跳过伤害结算；其余弹型的 `Intercepted()` 是空实现，退化为直接销毁 GameObject。因此导弹与普通实体弹都能真正拦掉。

**表现：beam 只是视觉**

- 自建：取武器自己的 BULLET 帧预制体（`FX_VW_MachineGun_Beam_Bullet_01~04`，保外观），卸掉 `FX_BulletBehaviourBase` 逻辑组件，由 `BeamDriver` 按 200 m/s 伸长，停留 0.08 s 后 0.18 s 淡出。
- 掷中的 beam 跟住敌弹、停在弹体上；没掷中的 beam 不认目标，沿出射方向从敌弹上穿过去、再多飞 `max(30 m, 距离 × 0.8)`，观感上就是「这一根打空了」。
- 不 `Initialize`、不加伤害语句、不调用 `EmitIntercepter`，所以不会二次触发 `OnFired`，也不参与判定。
- `AllBeam = 0` 时只有掷中的件出 beam，用于对照观感。

**配置**（`BepInEx\config\mmxr-intercept.json`）

| 键 | 默认 | 含义 |
| --- | --- | --- |
| `TeamGuard` | 1 | 1 = 全队参与；0 = 只有受害车 |
| `AllBeam` | 1 | 1 = 每个参与件都出 beam；0 = 只有掷中的出 |
| `HitDelay` | 0.12 | 闸门到销毁敌弹的延迟（秒） |

### 2b. 迎击件只有激光一种，机枪通道已删除

核定过的结论：全表 573 条武器里 `_rangeShapeType = INTERCEPT` 的只有 9 条，`_type` 全是 `SE`，BULLET 帧全是 `FX_VW_MachineGun_Beam_Bullet_*`。**没有制导或瞬中的迎击件，也没有迎击型的主炮/机枪**，所以不需要按特效名做二次过滤，也没有机枪通道。

| 武器 | 攻击特效 | BULLET 帧资源 |
| --- | --- | --- |
| `VWID_S_AT_PATRIOT` | `VEHICLE_SE_SAMPLE_0118` | `FX_VW_MachineGun_Beam_Bullet_02` |
| `VWID_S_LASER_GORGON` | `VEHICLE_SE_SAMPLE_0119` | `FX_VW_MachineGun_Beam_Bullet_02` |
| `VWID_S_BEAM_GUARDIAN` | `VEHICLE_SE_SAMPLE_0120` | `FX_VW_MachineGun_Beam_Bullet_01` |
| `VWID_S_NOSE_DETECTOR` | `VEHICLE_SE_SAMPLE_0121` | `FX_VW_MachineGun_Beam_Bullet_04` |
| `VWID_S_PHALANX_BREAKER` / `_2` / `_3` | `VEHICLE_SE_SAMPLE_0122`（三档共用） | `FX_VW_MachineGun_Beam_Bullet_01` |
| `VWID_S_FLASH_INTERCEPT_MYTH` | `VEHICLE_SE_SAMPLE_0123` | `FX_VW_MachineGun_Beam_Bullet_02` |
| `VWID_S_MACHINA_LIGHT_DISC` | `VEHICLE_SE_SAMPLE_0125` | `FX_VW_MachineGun_Beam_Bullet_02` |

9 把只对应 7 个特效 id；`VEHICLE_SE_SAMPLE_0124` 没有落在任何迎击件上。机枪通道 1.21.66 整段删除：`MgGuard` / `MgFactor` / `MgWave` 参数、`MgWaveState`、`PatchEnemyActWave` 一并移除，旧配置文件残留这几个键不影响加载。

### 3. 可迎击面 = 原版

不设弹型表、不放行名单：只认原版 `FX_BulletBehaviourBase.Interceptable` 字段（即 `enemyAct._interceptable`）。当前 `enemyAct.json` 580 条里 35 条为 true，可以拦；其余一律拦不住——包括普通炮击、机关枪、咬、撞击、斩击、瞬中光束。

1.21.22 曾用 `BulletClassTable`（332 条）+ `EnemyBulletIntercept`（强制改写 `interceptable`）维持一份放行账目，1.21.23 整段删除。

## 结论

漏拦的主因只剩掷骰：无芯片时单件 19%~66%，多件、多车叠加后整体漏拦率随之下降，与几何无关。`.magazine = 0` 只解决弹仓，不解决掷骰；要改强度就改准确或芯片倍率，不要往判定里加几何。
