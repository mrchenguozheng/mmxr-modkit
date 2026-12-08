# 迎击（Intercept）机制

适用 1.21.16 起的代码状态。数据表在 `out\masterdata\`，弹速表 `out\bullet-speed.csv`。

## 一句话

一发敌弹只对应一次迎击判定，成功就发一根激光、弹仓扣 1；**同时来多少发就判多少次，没有并发上限**，真正的天花板是弹仓（原版 2~46 发）。

## 完整链路（全项目唯一一条）

| 步骤 | 位置 | 做什么 |
| --- | --- | --- |
| 1 | `FX_BulletBehaviourBase.Initialize` L83-86 | 每发敌弹生成时各自调一次 `target.BattleBrain.OnFired(this)` |
| 2 | `VehicleBattleBrain.OnFired` L390-417 | 判 `Interceptable` → 逐把武器掷骰 → 成功即 `break` |
| 3 | `VehicleBrain.Intercept` L540 / `InterceptCoroutine` L545-568 | 等到弹走过 60% 路程（`initialMagnitude*0.6f`）再发射 |
| 4 | `FxListenerBase.EmitIntercepter` L606-616 | `EmitBullet(..., noMiss: true)`，L438-441 强置 `isMiss=false` |
| 5 | `FX_LaserBulletBehaviour.Growing` L114-124 | `_laserLength += _velocity * DeltaTime`，每帧 `LookAt`，长度够到即命中 |
| 6 | `Hit` L172-178 | `Target.Object.GetComponent<FX_BulletBehaviourBase>()` → 调敌弹的 `Intercepted()` |
| 7 | `FX_GuidedBulletBehaviour.Intercepted` L232-239 | `Release()` + `Hit(null, forward, intercepted:true)` |
| 8 | `FX_GuidedBulletBehaviour.Hit` L194 | `if (!intercepted && !_hit && Target.IsAlive)` 才结算 `ApplyDamageStatements()` |

## 为什么只有激光类 S-E 拦得住

第 5 步的命中判定靠**激光长度**，不是碰撞体。所以能命中只有 Transform 的飞行弹体。

主炮/机枪是 `FX_GuidedBulletBehaviour`，命中靠 `Physics.RaycastAll(... "Hit" 层)` + `HitCollider.Brain == Target.BattleBrain`（L121）；敌弹身上没有 `HitCollider`，这条永远不成立，即使放开武器限制也拦不住。

9 把迎击 S-E 的攻击特效都是 `VEHICLE_SE_SAMPLE_0118`~`0125`，BULLET 帧为 `FX_VW_MachineGun_Beam_Bullet_01/02/03/04`（激光类）；其余 S-E 用 `FX_VW_SE_Missile_Bullet_*`（制导）或 `FX_Bullet_Hit_Immediately`（瞬中），都拦不住。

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

`enemyAct.json` 580 条只有 **35 条** `_interceptable = true`，全是导弹/火箭/榴弹/凝固汽油；炮击里唯一例外是「ガンタウロス砲撃」两条。末速 100~155 m/s（`ヨージンボーググレネード` 100 最慢，`カタストロプス第４形態ミサイルポッドアーム` 155 最快）。

## 五个武器孔都能改成 S-E

`chassisMount.json` 27 个孔位配置里 `_se` 字段从未出现 `DISABLE`，任何孔都能改成 S-E。`MountRecords` 实际只用 `[0]`，数组 1~4 是死数据。

原版**跨车不互保**：`OnFired` 只读被瞄准那台车自己的 `GetAllTraitChip()` 和武器，队友车不参与判定。本项目由 `TeamIntercept` 补上了这一层。

## 本项目的改动

### 1. 无限弹 + 准确提升（`mmxr_overrides.txt`）

第 8-16 行把 9 把 `_accuracy` 抬到 45/55/90/55/45/55/65/70/80；第 19-27 行 `_magazine` 全改 0（`IsBulletInfinity` 恒真，`UseBullet` 不扣弹）。

### 2. 全队互保（`src\MMXR.Combat\TeamIntercept.cs`）

`PatchVehicleOnFired` 接管原版 `OnFired` 并 `return false`，按「被瞄准的车 → 队友车由近到远」逐台 `TryOne`，同一发弹用 `InterceptClaimed` 标记只拦一次。参数在 `BepInEx\config\mmxr-intercept.json`：`TeamGuard=1`、`MaxHelpers=2`、`BrokenFactor=0.5`、`Popup=1`、`EnemyBulletIntercept=1`、`EnemyBulletInterceptBeam=0`。

### 3. 敌方实体弹药可迎击（`src\MMXR.Combat\EnemyBulletIntercept.cs`）

三个补丁：

- `FX_BulletBehaviourBase.Initialize` Prefix：`noHit == false`、非 `FX_ImmediateHitBulletBehaviour`、非（默认排除的）`FX_LaserBulletBehaviour`、目标是玩家队伍 → `interceptable = true`
- `Intercepted` Prefix：加 `InterceptKilled` 标记；非制导弹直接 `Object.Destroy(gameObject)` 并 `return false`
- `ApplyDamageStatements` Prefix：带 `InterceptKilled` 的弹不结算伤害

第二个补丁是必须的：`FX_LaserBulletBehaviour` **没有 override `Intercepted()`**，继承 base 空方法，不补这段则激光打上去只播特效、敌弹照旧结算。

## 结论：要不要再削

互保本身对结果贡献极小（单车 5 把漏 0.074%、三车互保漏 4×10⁻⁸）。真正杠杆是 override 把准确抬到 45~90 加上 `_magazine = 0`。若要削弱迎击，直接改数字（准确降到 30~50、恢复弹仓 8~16），不要动「必须装芯片才能互保」——那只会变成「花钱买更强免疫」，且「芯片同时管倍率与资格」会被当 bug 反馈。
