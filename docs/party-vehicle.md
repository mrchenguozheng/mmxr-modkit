# PartyVehicle：非战斗时保留并跟随队友的战车

## 距离与试错（v1.11.49）

- **距离口径**：跟随侧所有距离都按模型中心算——`CenterXZ()` 取 `Collider.bounds.center` 的 XZ 投影（按 `GetInstanceID()` 缓存碰撞体，缺碰撞体退回 `transform.position`）。涉及槽位距离、与玩家间距、斥力、摆位基准、队友车间距、诊断日志 `pPos/cPos`。车壳间距仍按"两车半长之和 + 1.5 m"，炮管穿模不管。
- **参数热调**：23 项参数写在 `BepInEx\config\mmxr-tuning.json`，改完保存 1 s 内生效（`参数已更新（N 项）`），不重编译、不重载。首次运行自动生成模板。
- **F9**：立刻按读档摆位重摆一次（`InitSide/InitBack`），复现"刚接管"。
- **F10**：开关 CSV 遥测，0.2 s 一行到 `BepInEx\config\pv-telemetry.csv`（`gap/speed_rb/yaw/pitch/roll/playerSpeed`）。
- **跟随方式（v1.11.57）**：`NativeFollow=1` 走原版 NavMesh 驾驶（`GroundedMovement` + `agent.steeringTarget` 方向 + 按夹角降速 + 到达滞回）；`NativeFollow=0` 回到自写驱动。**只跟随，不摆位**：`AllowRelocate=0`，跑丢不瞬移。玩家车旁 `<NativePlayerGuard` 时往外侧偏，不顶它。

## 现象

原版里只有玩家开的那辆车常驻。队友各自乘车（`IsRiding == true`、`GetVehicle()` 有值）时，他们的车在非战斗状态下**完全看不见**；一进入战斗（`BattleManager.IsInWar`）才出现在玩家旁边跟着打，脱战后立刻消失。玩家步行时也一样，车被"收走"。

空车（司机为 `null`）反而是可见的，只是停着不动。

## 根因

`Mm24f.Character.VehicleAiInput.GetTransition()`（`out\game-code\Assembly-CSharp.decompiled.cs` L104408 起）判定顺序：

```
场景 == "IB"                      → NO_DRIVER
_battleBrain.IsDead               → BROKEN
driver != null && driver.Hp == 0  → DEAD_DRIVER
leader == driver && driver.IsRiding → MANUAL
!entity.IsOwned                   → NOT_OWNED
driver == null                    → NO_DRIVER
!BattleManager.IsInWar            → HIDING     ← 就是这里
否则                               → FOLLOW
```

`HIDING` 的进入动作（`EnterHidingState`）：

- `Stop()`：清自动驾驶与转向；
- `SwitchPhysics(false)`：所有 collider 变 trigger、`rigidbody.isKinematic = true`、关碰撞检测；
- `SwitchAgent(false, forceObstacleOff: true)`：关 NavMeshAgent；
- `_behavior.enabled = false`：停车辆行为逻辑；
- `CharacterDitherFade.Hide()`：整台车渐隐；
- 之后每帧 `UpdateHidingState()` 把 `transform.position/rotation` 直接贴到玩家（玩家步行时贴到玩家最后一辆车）身上。

所以车并没有被销毁或 SetActive(false)，而是一直骑着玩家的坐标、透明、无碰撞、无 AI。

## 履带与蜘蛛脚动画为什么依赖刚体速度

这条链决定了"车要看起来像在自己开"，是 v1.4 的改造依据：

- `VehicleBehavior.CurrentSpeed`（L105782）：`(!_rigidbody.isKinematic) ? _rigidbody.velocity.magnitude : _navMeshAgent.velocity.magnitude`，再乘 2.2369 转 km/h。
- 履带：`VehicleBehavior.Update()`（L106122）每帧调 `update_roller(m_rollers_L, m_WheelColliders[0])`（右同理）。`update_roller`（L105859）里 `angle_spd = CurrentSpeed * sign(wheel.rpm) * m_angle_factor`，再 `rollers.Update(angle_spd, ...)` 滚 UV 贴图。**rpm=0 或 CurrentSpeed=0 履带就停**。
- 蜘蛛脚（`IsTakayku()`，`m_trailType == TrailType.Trail_C`）：`UpdateTakyaku`（L105904）里 `num3 = Lerp(0.5, 1, CurrentSpeed / m_Topspeed)`，`SetFloat("WalkAnimationSpeedMultiplier", num3 * sign(wheel.rpm))`，再按状态发 Idle / Walk / Turn 触发器。

结论：**位置不能直接写 transform**。直写 transform 时刚体速度为 0，`CurrentSpeed` 恒 0，履带不滚、蜘蛛脚原地不动 —— 车看起来就是"滑行"（这正是 v1.3.0 交付后被实测出来的问题）。

## 与玩家的间距（v1.11.33，炮管穿模已放弃处理）

炮塔会转，炮管能伸出车头约 5 m，所以两车靠得近时主炮会插进玩家车身。这个视觉穿模**明确不管**：炮管没有碰撞体，插件也不再为它拉开间距。

- 跟随态只保留原来的弱斥力：10 m 内方向偏一点、速度减半，纯安全网。
- 遥控态（`RemoteDrive.GapFloor`）按两车半长之和 + 1.5 m 缓冲刹车（巴士 8.55 m、坦克 7.9 m），防止车壳互砸，不是为了炮管。
- 初摆 `InitSide 9` / `InitBack 3`，回到读档时贴近并排的原始参数。

## 现行跟随方式（v1.11.5，覆盖下面所有历史描述）

**尾迹已整套移除**。槽位就是玩家车头正后方的一串点：

| 项 | 实现 |
|---|---|
| 槽位 | `玩家位置 − 车头方向 × back + 玩家右向 × (±8 m)` |
| 距离 | `back = 15 + (order / 2) × 10`；左后 −6 m、右后 +6 m，两车直线距离约 16 m |
| 排序 | `SlotOrderFor` 按 `BoxCollider` 本地最长边升序，最小的一辆排最前（最近） |
| 横偏 | 有：左后 −6 m、右后 +6 m，横距 12 m |
| 尾迹 | 无。`TrailRoute.cs` 已移出编译目录 |
| 速度 | 玩家速度 + `clamp((flatDist-3)*1.2, -9, 12)`，上限 30，`>60 m` 抬 34；离玩家 10 m 内减半 |
| 反应 | 只对起步生效，固定 1 s；玩家停车不延迟，立刻收油靠位 |
| 转弯半径 | `14 × clamp(车长/7.4, 1, 1.35) × tan28.6°/tan(maxSteer)`，夹 10–40 m；弯道限速 `sqrt(5R)` |
| 到位圈 | `SettleDist = 4.5 m`，起步阈值 `ChaseDist = 8 m` |
| 前探 | 中线 + 左右边线三条平行射线（偏 ±(车宽/2−0.6)）各 9 m，再打 ±30° 判哪侧空 |
| 瞬移 | 只有摆位：接管首帧、连续两次卡住、掉队 150/120 m 持续 8 s |
| 压障碍 | 目标点被堵就把距离往玩家方向收 3 m 再试 |

下面「实现（v1.8.0）」及之后各节保留作为历史记录，其中尾迹、车道、`SettleTimeout`、倒车脱困等描述均已被后续版本替换。

## 实现（`src\MMXR.Vehicle`，v1.8.0）

四个补丁点：

1. **`GetTransition` 前缀**——完整复刻原版判定链，只在"非战斗 + 有司机 + 司机不是领队 + 非基地"这一支把结果改成 `FOLLOW` 并跳过原版。另外先按 `leader.GetVehicle().EntityId` 识别玩家自己那辆，直接给 `MANUAL`，确保玩家的车绝不会被本插件接管。

2. **`UpdateFollowState` 前缀**——非战斗时接管驱动：
   - `agent.updatePosition = false`、`agent.isStopped = true`、`ResetPath()`；`rigidbody.isKinematic = **false**`（保留物理，让速度、碰撞、`CurrentSpeed` 都成立）；
   - 每帧只写 `rigidbody.velocity`。速度 = **玩家刚体水平速度 + 相对编队点的收敛项**：`extra = clamp((flatDist - 3) * 1.2, -9, 12)`，再 clamp 到 0–30 m/s。落后最多比玩家快 12 m/s、超前最多慢 9 m/s，避免"掉到 30 m 外就一路 30 m/s 冲过头"；
   - **跟随有驾驶员反应延迟**：玩家起步（上一帧 < 1 且当前 > 3 m/s）后，每辆车**随机 1.5–4 s** 才给油；玩家急停（> 5 → < 1 m/s）随机 0.5–1.2 s 后收油。延迟只在离编队点 25 m 内有效——玩家跑远了它就不再愣着，否则 4 s 延迟会被甩到 70 m 外触发瞬移。反应期内按 14 m/s² 收油；正常加速 20 m/s²、减速 10 m/s² 限幅；
   - **停车后找位有时限**：玩家停下后每辆车随机 2.5–4.5 s 的窗口，窗口内继续往编队位挪，到期无论到没到都熄火冻结（登记 `_settleAt = -1`，不会重新开窗反复小动），并丢掉这个够不着的点位，下次起步重挑；
   - **碰撞是实的**：插件不调用任何 `Physics.IgnoreCollision`，队友车与玩家车、队友车彼此都按物理碰。不挤压靠选位下限（车身不重叠）与接管首帧摆位；
   - **转向按底盘类型分**（`VehicleBehavior.IsTakayku()` = `m_trailType == TrailType.Trail_C`）：
     - 蜘蛛脚（`Trail_C`）：车头 `MoveTowardsAngle`，低速 540°/s（可以原地转身、没有转弯半径），速度 > 6 m/s 后线性降到 150°/s（高速还在原地打转就成了陀螺）；
     - 履带（`Trail_A/B`）：**转弯半径按这辆车自己的参数算**。读 `m_NormalMaxSteering`（最大转向角，弧度）与 `m_SteeringReactionRate`（响应速率），自行车模型 `R = L / tan(δ)`，基准车（28.6°）取 14 m，即 `turnRadius = clamp(14 * tan(0.5) / tan(maxSteer), 10, 40)`，角速度 `maxYawRate = speed / turnRadius * Rad2Deg * clamp(steerRate, 0.6, 2)`（12–150°/s 限幅，掉头 `|Δ|>100°` 放宽到 ≥100°/s）；
     - **方位偏差 > 55° 时位置直接沿目标方向走**，车头再慢慢摆过来（`flatDist > 4 m` 才启用）。否则车只肯沿车头走，玩家一拐弯它就绕弧跑到几十米外，接着被瞬移摆回来；
   - **倒车**：编队点落在车尾方向（`forward·dir < -0.55`）且距离 < 20 m 时，车头不动、速度朝车尾倒过去（上限 12 m/s）。蜘蛛脚不走这条，它原地转更快；
   - **离玩家太近时加斥力**：9 m 内按 `(9 - gap)/9 * 2.2` 往玩家外侧推方向，`gap < 6 m` 车速减半。碰撞已恢复，这一条负责别一头顶上去；
   - **双方静止**（`playerSpeed < 0.5 && flatDist < 2`）时 `Freeze()` + `SetBehavior(behavior, false)`：保持非 kinematic（kinematic 会让 `CurrentSpeed` 走 `agent.velocity`，实测飘到 577 km/h、履带疯转），只清 `velocity`/`angularVelocity` 并 `Sleep()`，再关 `VehicleBehavior.enabled` 让履带滚动与蜘蛛脚动画整段不执行；同时车头 `Slerp` 到玩家朝向；
   - **卡死检测**：每 1.2 s 采样位置，位移 < 0.6 m 且目标速度 > 1.5 m/s 记一次卡死；卡住即 `Freeze()` 熄火，超过 1.5 s 说明这个编队点这一带进不去，直接换位重挑（不再死等）；
   - **瞬移摆位**（撤销"掉队就刷"）：只有三种情况会 `Movement.ResetTransform`：① 接管首帧且距离 > 3 m；② 连续 2 次卡死且离点 > 6 m；③ **离编队点 > 45 m 且持续 3 s**——如果这辆车在玩家镜头视野内（相机前向 60° 内、90 m 内），阈值放宽到 60 m，避免画面里凭空瞬移。
   - 进入战斗后**一次性**恢复原版：`updatePosition = false`、`isStopped = false`、`Warp(当前位置)` 对齐 NavMeshAgent 内部位置，`isKinematic = false`、`SetBehavior(..., true)`，然后 `return true` 交回原版。

3. **`CapSpeed` 前缀**——跟随中的车跳过 `VehicleBehavior.CapSpeed()`（L106761 把速度截到 `m_Topspeed`）。不跳过的话，玩家全速时队友车受自身极速限制，永远差一截追不上。

4. **插件 `Update()` 兜底**（0.5 s 一次）——把仍在 `HIDING` 的队友车 `SetState(FOLLOW)` 强拉出来，覆盖补丁没走到的路径（例如跨场景重建、进出基地）。

跟随中的车之间**不再** `Physics.IgnoreCollision`：v1.6.0 起车-车、车-玩家都按物理实碰。防挤压改由两条保证：选位要求车身不重叠（玩家与自身 bounds 各取长半径 + 1.2 m 作为最小间距），接管首帧（`_needSpawn`）把还贴在玩家身上的车先摆到编队点再驱动。

## 尾迹跟随（v1.10.0 起，现行）

不再以玩家为圆心算点位：整个编队改成「队友走玩家走过的路」。

1. `TrailRoute` 每帧收一个玩家位置（位移不足 1 m 的丢掉），保留最近 400 m。单步跨 25 m 判定为瞬移（读档、换载具），整条尾迹直接重置。
2. 每辆车把自己的位置投影到尾迹上，得到弧长 `s`（离玩家多少米）、切向、带符号横偏。
3. 槽位 = 尾迹上 `s = slotDist` 的点，再沿切向的右侧向量横偏 `SlotSide`。`PointFromEnd(slotDist)` 拿到的点必定在玩家刚走过的地面上，所以不需要 NavMesh 采样，也不会像极坐标选位那样左右换边。
4. 纯追踪：目标弧长取 `s − Lookahead`，但用 `max(slotDist, …)` 卡住，车不会一路贴到玩家车尾。
5. 速度 = 玩家水平速度 + 到槽位的收敛项；`flatDist > 60 m` 时把上限从 30 抬到 34 m/s，先把人追上再回落。

| 参数 | 值 | 含义 |
|---|---|---|
| `SlotDist` | 18 m | 槽位在尾迹上的弧长 |
| `SlotSide` | 5 m | 槽位相对尾迹中线的横偏（右路 +、左路 −） |
| `Lookahead` | 12 m | 纯追踪前视距离 |
| `ChaseDist` | 6 m | 离槽位超过这个距离才起步 |
| `SettleDist` | 3 m | 到槽位的容错圈，进圈且玩家已停就熄火 |
| `CreepSpeed` | 2.5 m/s | 还差一截没到位时的最低趋近速度（v1.11.2 加，修玩家停车后卡在 8 m 外不动） |
| `ReactDelay` | 1 s | 起步/停车时的驾驶员反应延迟（固定值） |

**距离口径（v1.10.8 写死）**：所有跟随判定只用 XZ 平面距离。尾迹采样时 `y` 归零，槽位点的 `y` 直接抄车辆自身高度，`dist` / `flatDist` / `gap` / 卡死位移全用 `Vector2` 算。纵向高低差不参与起步、到位、掉队任何判定，坡度只交给物理重力与贴地 raycast。代码里不再出现 `Vector3.Distance`。

车道分配按**车身尺寸**排序，不看队伍序号（v1.10.4）：尺寸键取 `Collider.bounds` 的水平最长边（米），全部在编车辆升序排列，最小的固定走左路（`lane = 1`），之后右、左交替，同一条路上第 `rank` 辆再往后错 `rank*6 m`。这样小的一定在大车左侧，不会出现大车压着小车的路线走。

尺寸只在该车第一次登记时量一次 —— `Collider.bounds` 是世界轴对齐盒，车头一转 x/z 就变，每帧重测会反复触发重排、两辆车来回换边。`RebalanceLanes` 顺手把 5 s 没被 `LaneFor` 调到的车清出排序，避免换车、下车后白占一个排位。

实测尺寸（Mesh 合并 AABB，游戏内米制；碰撞体与之基本一致，如 10shiki 的 BoxCollider 是 4.00×1.00×7.75）：

| 车 | 宽 m | 长 m | 高 m | 最长边（排序键） |
|---|---|---|---|---|
| monsterbuggy | 3.80 | 5.29 | 4.20 | 5.29（最小，固定左路） |
| pl-01 | 4.16 | 6.17 | 2.70 | 6.17 |
| takyaku（蜘蛛脚） | 6.22 | 6.28 | 2.93 | 6.28 |
| bisontef | 3.42 | 7.41 | 4.39 | 7.41 |
| nobus | 3.55 | 7.46 | 4.10 | 7.46 |
| redwolf | 4.59 | 7.68 | 2.81 | 7.68 |
| 10shiki | 4.09 | 7.69 | 3.63 | 7.69 |
| taikukun | 5.40 | 7.69 | 4.44 | 7.69 |
| rommelghost | 6.30 | 8.66 | 4.81 | 8.66 |
| ochibichan | 4.14 | 9.18 | 3.63 | 9.18（最长） |
| tank010_test | 3.92 | 7.69 | 3.85 | 7.69 |

测量方法：`scripts\mesh_aabb.py` 读每个 Mesh 的 `m_LocalAABB` 合并，Transform 缩放基本为 1（唯一非 1 的 `Box Collider` 是占位辅助对象，不是整车缩放）。

## 避障与「卡在墙前面」（v1.10.1）

尾迹跟随最大的漏洞是：**目标点总是尾迹上的点，但车到目标点的那段直线没人管**。车被挤下路、横偏 30 m 时，直线冲回尾迹经常隔着一道岩壁，于是一路顶墙 —— 卡死检测（1.2 s 内位移 < 0.6 m）会熄火，3.5 s 后再试，还是顶墙，看起来就永远卡着。

三层处理：

1. **回尾迹优先**：`SlotPoint()` 里 `|lateral| > 14 m` 时目标换成 `Project()` 给出的最近投影点，先回到玩家走过的那条路，再沿尾迹赶。
2. **前探绕行**：`ProbeWall()` 从车心抬 1.6 m，朝目标方向打 0°/±30° 三条 9 m 射线，中路命中就往空的一侧加 0.9 的侧向分量，保持 1.2 s。判定只用一条：命中面法线 `y < 0.6` 才算墙，沙丘缓坡放行 —— 否则车在起伏地形上会一路歪着走、绕着不存在的障碍转圈。
3. **停车持续找位**（v1.11.2）：玩家停车时不设超时、不放弃，车一直往槽位挪。此前 `capNear` 在 `playerSpeed = 0` 且 `flatDist < 8 m` 时会算成 0，车停在 8 m 外彻底走不动；旧的 60 s 超时又把状态锁成「放弃找位」，只要玩家不再移动就永久停住。现在补了 `CreepSpeed = 2.5 m/s` 下限，超时放弃逻辑整体删除，被挡住交给卡死检测（熄火 3.5 s → 重挑绕行边 → 连续两次卡住摆位）。

4. ~~**倒车脱困**（v1.10.2）~~ —— **v1.11.1 已按用户要求移除**。卡死时不再挂倒挡，改为原地熄火（`Freeze` + `SetBehavior(false)` + `_curSpeed=0`），3.5 s 仍未脱困就丢弃卡住标记、清 `stuckCount`、重挑绕行边；连续两次卡住（`stuckCount >= 2` 且 `dist > 6`）走摆位。保留的倒车只有三点掉头那一条（`|deltaYaw| > 110°` 且 15 m 内）。

日志判据（`` 行）：`arc` 与 `gap` 差出上百米、`lat` 三十几米、`cur=0.00 beh=False`，就是车脱离了尾迹且已熄火卡住。

## 转向与转弯半径（v1.10.3）

车不是悬浮物：位置永远沿车头方向走，车头角速度决定转弯半径，两者必须一致，否则看起来就是「转弯半径不对 / 被甩着拐」。

半径：`turnRadius = Clamp(14 × tan(0.5 rad) / tan(maxSteer), 10, 40)`，`maxSteer` 取 `VehicleBehavior.m_NormalMaxSteering`。基准车 28.6° 对应 14 m，转向角越大半径越小；实测 `steer=40°`，落在 10 m 下限。

角速度：`ω = max(speed, 2) / turnRadius`，夹在 `[6, 150]°/s`。旧版有个 `35°/s` 硬下限，本意防速度为 0 时 ω 归零、车头永远转不过来，副作用是 6 m/s 以下一律按小于设定半径急转——`v = 3` 配 `35°/s` 只有 4.9 m。

弯道限速：`|Δyaw| > 40°` 时速度不超过 `max(sqrt(8 × turnRadius), 5)`，半径 10 m 的车急弯限到 8.9 m/s。`v²/R` 超过这个量级，视觉上就是甩尾。

朝向与贴坡必须拆开：`up` 用 `Vector3.Slerp` 单独平滑贴坡，yaw 直接硬设 `newYaw`，再按欧拉角校正一次。旧版整帧 `Slerp(t.rotation, want, 6*dt)` 会把已算好的角速度再磨一遍，yaw 滞后，还会被坡面法线耦合带偏，沿海岸坡道跑时半径忽大忽小。

## 小地图队友箭头（v1.10.0 起）

原版 `Mm24f.UI.Hud.MiniMapController` 只维护一个 `m_PlayerIcon`，每帧把它设成 `Quaternion.Euler(0, 0, -玩家yaw + 180)`；地图图像 `m_MiniMapImage` 按玩家位置平移，图标挂在它下面，靠 `PosResetMapIcon()` 的 `-pos * MapScale - (半图尺寸 - Ofs)` 换算到地图坐标。队友车没有图标。

`MiniMapPartyIcons.cs` 走的是原版自己给第三方图标用的那套 `CreateMapIcon` 路子：克隆 `m_PlayerIcon` 做模板（同一张 sprite、同一个缩放），挂到 `m_MiniMapImage`，位置用同一份公式，旋转用同一个 `-yaw + 180`，再乘上图标的父级缩放。区别只有两点：颜色染成绿色以便和玩家区分；朝向取车头 yaw 而不是玩家 yaw。

- 挂在 `MiniMapController.UpdateOne` 的 Harmony Postfix 上，原版每帧更新完玩家图标后我们再更新队友。
- 车辆列表每 1 s 用 `FindObjectsOfType<VehicleAiInput>()` 重扫：排除玩家那辆（`VehicleEntity.EntityId` 比对）、`!ent.IsOwned` 的敌车与无主车、`GetDriver() == null` 的空车、`AiState == HIDING` 的隐形态。
- 显示范围和原版 `CheckDistance` 一致（`m_Radius / DrawScale` 之外不画）；染色递归整棵子物体，防止箭头画在子节点上漏染。
- `m_ready == false`（小地图未初始化）时全部隐藏；换图或换层导致 `m_MiniMapImage` 变成新实例时，整批图标销毁重建。
- csproj 因此需要 `UnityEngine.UI.dll` 引用（`Private=false`，不进包）。

## 选位（旧版 `SlotPoint`，v1.6.x ~ v1.9.1，v1.10.0 已整段删除）

以下内容只作历史留档。

不再用固定"左后/右后 40°"的点位：以玩家位置与朝向为基准生成候选，按玩家运动方向过滤，再逐个校验打分。

| 项 | 取值 |
|---|---|
| 角度语义 | 0 = 玩家正后方，±90 = 正侧方，180 = 玩家正前方 |
| 角度候选（v1.8.0） | 只有 ±110°（左后/右后偏侧）、±130°（更靠车尾）、±150°；正前后与正侧都不再用 |
| 前进时（玩家速度与车头同向） | 排除 `\|a\| > 145°`——±150 不占 |
| 倒车时（玩家速度与车头反向） | 排除 `\|a\| < 100°`——**整个后半区（正后到正侧）全让出来**，只留在侧前 |
| 半径 | 10 / 13 / 16 / 19 m |
| 距离下限 | 车身不重叠：`0.5*max(玩家长边) + 0.5*max(自身长边) + 1.2` m |
| 地形检测 | `Physics.OverlapBox(cand + up*(half.y+0.6), half, yaw, FIELD_COLLISION)` |
| 评分 | `-r*2.2 - sqrt(离自己距离) - \|120 - \|a\|\|*1.4`（偏向 120°，即左后/右后正中）；被别的车占用（角度差 <25° 且半径差 <4 m）扣 45 分；静止时 ±150 再扣 90 |
| 重挑时机 | 玩家位移 > 5 m 或车头转 > 25°，且距上次 ≥ 0.8 s |

只存角度与半径，玩家一动点位跟着走，所以不会钉死在某侧；两车会分别占左右两侧而不是抢同一个位置。一个都选不出来时退回左后/右后 16 m（按车辆序号分左右，避免两辆挤同一侧）。

底盘类型决定转向方式，`VehicleBehavior.IsTakayku()` 的实现就是 `m_trailType == TrailType.Trail_C`，反射读 `m_trailType` 即可：

| 战车 | `m_trailType` | 实测 `m_NormalMaxSteering` | 转向 |
|---|---|---|---|
| `CHASSIS_PLT_010` | `Trail_A` | ≈0.70 rad（40.1°） | 履带式，弧线，转弯半径 10 m |
| `CHASSIS_T30_010` | `Trail_C` | —（不走半径计算） | 蜘蛛脚，低速 540°/s 原地转身，高速降到 150°/s |

原版每辆车的转弯半径是 prefab 上各自的序列化字段乘出来的（`m_NormalMaxSteering` 最大转向角、`m_MaxTorgue` 扭矩、`m_NormalSidewayFrictionStiffness` 侧向摩擦），不是全队统一公式。插件只用到转向角 + 响应速率两个，所以半径差异体现在"同样速度下每辆车能甩多急的弯"：`m_NormalMaxSteering` 越小的车半径越大、在弯里越慢。

两个踩过的坑：

- `OverlapBox` 盒底原本贴地，沙丘起伏处会把自己脚下的地形判成障碍，候选全被否掉后就退化成贴脸位。盒中心抬到 `cand + up*(half.y + 0.6)` 才正常。
- 车辆序号仍必须用**司机**的 `GameManager.GetPartyIndex(driver.EntityId)`——车辆实体 ID 不在 `_saveData._party` 里，用车辆 ID 查恒得 -1。

## 两代死路（都实测过）

1. 沿用原版 `Movement.MoveTo` + `rigidbody.velocity = agent.nextPosition - transform.position`：非战斗下 `hasPath=True`、`dest` 正确、`agent.speed=40`，但车每秒只挪 0.3–0.6 m，`nextPosition` 恒等于 `transform.position`；改 `agent.updatePosition = true` 也一样。agent 推进链在非战斗下不可用。
2. v1.3.0 的 kinematic + 直写 transform：车能跟到编队位（`dist` 12.2 → 2.6），但 `CurrentSpeed` 恒 0，履带不转、蜘蛛脚不动，视觉上是滑行。

## Harmony 字段注入的坑

`VehicleAiInput` 的私有字段本身带下划线（`_rigidbody` / `_agent` / `_brain` / `_bodyCollider` / `_behavior`）。HarmonyX 注参数名时会**把前导下划线全部剥掉**，所以 `___rigidbody` 会去找 `rigidbody`，报 `No such field defined in class VehicleAiInput`；即使写四个下划线也一样。改用 `AccessTools.Field(typeof(VehicleAiInput), "_rigidbody")` 缓存 `FieldInfo` + `GetValue`。

## 实测（2026-11-29，Z01 沙漠）

日志每 5 s 一条 `<车> dist=… gap=… slot=角度/半径 pPos=… playerSpeed=… pFwd=… cur=… rb=… beh=… kin=… trail=… turn=… steer=…`。`dist` 是离编队点距离，`gap` 是离玩家车距离，`pFwd` 是玩家速度方向与车头的点积（-1 = 正在倒车，+1 = 前进，0 = 静止），`cur` 是 `VehicleBehavior.CurrentSpeed`（km/h），`rb` 是刚体水平速度，`beh` 是 `VehicleBehavior.enabled`，`turn` 是这车算出来的转弯半径（蜘蛛脚为 -1），`steer` 是 `m_NormalMaxSteering` 的度数。

| 场景 | dist | gap | slot | playerSpeed | cur（km/h） | rb | beh |
|---|---|---|---|---|---|---|---|
| 读档后静止（v1.6.1） | 0.7 / 0.9 | 9.9 / 13.1 | 80/10 与 -80/13 | 0.0 | 0.01 | 0.00 | False |
| 全速行进（v1.6.1） | 1–4 | 9.1–16.2 | ±80~±100 | 18.0 | 41–62 | 18–28 | True |
| 停车后到位（v1.6.1） | 0.9 / 1.3 | 10.7 / 16.6 | 80/10 与 100/16 | 0.0 | 0.03 | 0.01 | False |
| 加速右转 7 s（v1.7.0） | 7.2 / 4.4 | 8.7 / 17.3 | 80/10 与 -80/13 | 18.1 | 35 / 39 | 15.8 / 17.3 | True |
| 读档后静止（v1.8.0） | 0.3 / 2.5 | 9.8 / 12.5 | 110/10 与 -110/10 | 0.0 | 0.01 | 0.00 | False |
| 直线行驶（v1.8.0） | 3.4 / 1.6 | 9.4 / 11.2 | 110/10 与 -110/10 | 13.9 | 32 / 27 | 14.4 / 12.3 | True |
| 倒车（v1.8.0，`pFwd=-1`） | 3.0 / 3.1 | 10.6 / 13.1 | 110/10 与 -130/10 | 11.7–13.9 | 17 / 27 | 7.8 / 12.1 | True |

- 读档落地时两车在左后 110° / 右后 -110° 各 10 m，`beh=False` 履带与蜘蛛脚完全静止。
- 行进时两车始终留在左右后方，`gap` 9–11 m，不会跑到正侧或正前；起步阶段各车随机愣 1.5–4 s，不会跟玩家同时弹出去。
- 玩家停车后，两车在 2.5–4.5 s 窗口内继续找位，到期即使还差 6–7 m 也熄火冻结（实测 `cur≈0.01`、`beh=False`）。
- 倒车时（`pFwd=-1.00`）编队点从 110/-110 移到 110/-130，玩家正后整片让空，没有车压在倒车方向上。
- 画面：`bridge\shots\v18a.jpg` / `v18e.jpg`（v1.8.0 行驶中与停车后，两车都在左后/右后）、`v17t8.jpg` / `v17t9.jpg`（v1.7.0）、`v161a.jpg`（v1.6.1 落地）。

## 测试时怎么不被打（v1.10.5 起）

先把地图清点一遍：BuildSettings 里 18 张地图各有 `<mapId>_enemy.unity` 刷怪场景，用 `scripts\scene_spawn_tree.py` 数每个场景的 `enemySpawners` 容器子对象：

| 地图 | 刷怪点 | 事件刷怪点 |
|---|---|---|
| Z01 Tokyo Desert | 9 | 23 |
| Z02 Sumida River Bed | 10 | 9 |
| Z03 Taito Defense Zone | 10 | 13 |
| Z04 Urban Desert | 20 | 33 |
| Z05 Mishuku Base | 4 | 21 |
| Z06 Shinagawa Coastline | 5 | 2 |
| Z07 Shinagawa Wharf | 1 | 2 |
| D01–D04 / OP / LI / UT01–UT03 | 1–21 | 0–4 |
| **IB Iron Base** | **0** | **0** |

也就是没有「能开车跑起来还不遇怪」的现成地图：唯一 0 刷怪点的 IB 是室内基地，全场景只有 3 个 GameObject，摆不开编队。

所以改成插件侧抑制：**F8 切换「敌人永不动怒」**（`NoAggro.cs`）。敌人警戒值是 `EnemyAiController._cautionLevel`，只有 `UpdateCausionLevel()` 会往上推；开关打开后给它挂 Prefix，每帧先压回 0 再返回 false，于是永远进不了 CAUTION。已经因为挨打或别的原因进了 CAUTION / BATTLE 的，0.5 s 扫一遍场上的 `EnemyAiController`，清零后反射调 `SetState(NORMAL)` 推回站岗。关掉开关 Prefix 直接放行，立即恢复原版。

边界：只覆盖走 `EnemyAiController` 的普通敌人。剧情战、用自己脚本的 BOSS 不归它管，还可能被它硬拉进战斗。

## 步行队友的跟随（v1.11.0 起）

原版 `Mm24f.Character.HumanAiInput.UpdateFollowState`：目标就是玩家本人（战斗中改战斗目标），站位距离 `sqrt(9 + partyIndex*9)`（3.0 / 4.24 / 5.2 m），每 3 帧 `MoveTo`，到位后 `TurnTo` 面向玩家，战前战后超过阈值直接 `MoveToImmediate` 瞬移。

现在非战斗时整段被 `HumanFollow` 接管（Harmony Prefix，`return false`），规则与战车那套对齐：

| 项 | 实现 |
|---|---|
| 目标 | `GameManager.GetPlayerBrain()` —— 玩家上车返回战车 brain、下车返回本人 |
| 分道 | 沿尾迹纵向错开：`slot = 6 m + partyIndex × 10 m`（按车长约 9 m 取 10 m），不做左右横偏 |
| 寻路 | `brain.Movement.MoveTo(target)`（NavMeshAgent.SetDestination），每 3 帧下发；下发前 `NavMesh.SamplePosition(4 m)` 贴回导航网格 |
| 距离口径 | XZ 平面，到位阈值 3 m |
| 朝向 | 到位只 `StopMoving()`，不 `TurnTo`，保持最后身位朝向 |
| 远距补偿 | 无，删掉 `MoveToImmediate` 瞬移 |
| 反应 | 固定 1 s，玩家起步/停车各置一次 |
| 战斗 | `return true` 放行给原版 |

## 游戏内调试面板（v1.10.6 起）

独立插件 `DebugOverlay`（`src\DebugOverlay`，GUID `mmxr.logview`），屏幕左下角 IMGUI，**F7 开关**。

| 用法 | 行为 |
|---|---|
| `Overlay.Log("…")` | 一次性消息，活 8 s，最多 12 行，橙色字，适合状态切换流水 |
| `Overlay.Set("key", "…")` | 按 key 覆盖的常驻行，白色字；同一 key 不堆行，5 s 不更新自动消失 |
| `Overlay.Clear("key")` / `ClearAll()` | 删行 |
| `Overlay.Visible` | 总开关（F7 改的就是它） |

其他插件复用要引用 `LogView.dll`（`Private=false`）。中文字体走 `Font.CreateDynamicFontFromOSFont` 取系统雅黑，IMGUI 默认 Arial 会显示方块；字号按屏幕高度 1–2 倍缩放。

PartyVehicle 侧接了两类内容：
- 常驻行：顶部版本号与警戒抑制状态；每辆车一行 `车 ID [状态] lane sz arc dist lat gap v`，状态字是 `卡住等待 / 放弃找位 / 行进 / 熄火`。
- 事件行：`PartyVehiclePlugin.Event(msg)` 既写 `LogOutput.log` 也上屏，用在接管驱动、强制脱离 HIDING、卡住熄火、卡住超时、F8 切换。

## 步行上车判定（按 Interact 时 20 m 内兜底）

原版上车没有距离函数，判定全靠触发体：角色身上的 `Mm24f.Interact.ActionDetector`（带 Collider 的触发盒）碰到车上的 `Mm24f.Interact.ActionTarget`，图标才出现，按 `Interact` 才走车的 FSM `INTERACT` 事件。

原版非战斗时队友车是 HIDING：collider 全转 trigger，每帧把 `transform.position/rotation` 直接写成玩家坐标，所以检测盒永远与车重叠，不存在"够不着"。本插件把车改成 FOLLOW 后车有真实位置，停在玩家身后 15–18 m（`SlotBack` / `SlotGap`），角色的小盒够不到，才变成"得走到车边"。

`BoardingInteract.cs` 是 Harmony Prefix，挂在 `ActionDetector.Action` 上，只在按下 Interact 的那一帧起作用：

| 条件 | 行为 |
|---|---|
| 检测器当前已有目标（车边、道具、门、NPC） | 原版优先，不注入 |
| 检测器没有目标、玩家步行、检测器属于玩家 | 取半径内最近的战车，写进私有字段 `_handling`，同帧由原版 `Action()` 消费 |
| 玩家在车上、车处于 `HIDING`、检测器不是玩家的 | 跳过 |

半径取 `PatchUpdateFollowState.BoardingReachMeters`（默认 20 m）。注入只活一帧，`Action()` 结束时原版把 `Handling` 清空；不像常驻注入那样一直占着检测器、把半径内的道具/门/NPC 压掉。

按 Interact 仍走 `ActionDetector.Action()` → 车的 `ActionTarget.Action()` → FSM `INTERACT`，与走到车边触发是同一条路径；不改状态机、不挪车。交互图标仍只在原版触发盒够得到时显示。

参数是新增 key，已存在的 `BepInEx\config\mmxr-tuning.json` 不会自动补，要调就在文件里手加 `"BoardingReach": 20` 再重启。

## 已知限制

- 物理驱动会受地形阻挡：编队点落在岩石/建筑上、窄地形（洞窟、遗迹内部）时车会开不过去。卡住 1.5 s 会换位重挑；离点 > 45 m 且持续 3 s（镜头内 60 m）才 `ResetTransform` 摆过去，视觉上是一次瞬移。
- 停车窗口到期是"就地冻结"，所以偶尔会停在离理想位几米的地方、车头偏一点，下一段起步时才重挑位。
- 碰撞是实的：队友车会真的撞玩家车、撞地形、撞敌人。接管首帧靠摆位避免"贴脸挤压"，行驶中靠选位下限与 9 m 斥力避免顶撞；极端情况下（玩家斜插到队友车身侧）仍可能被顶一下。
- 战斗切换依赖 `BattleManager.IsInWar` 的边沿，切换那一帧会 `Warp` 一次。
- 未验证：跨场景 `MapJump` 重建后的表现、进入基地（IB）时的行为、dungeon 内跟随、玩家步行（下车）时的跟随。
- v1.10.0 尾迹跟随只做到编译通过 + 部署，没有实机跑过。首轮要看的是：起步是否挂 6 m 才走、稳态 `lateral` 是否收敛到 ±5 m、玩家原地转圈时队友会不会绕着自己打转（尾迹自交）。

## 游戏外操作备忘

- 启动：`& (Get-Process steam).Path -applaunch 1637230`
- 抢前台：`tools\focus.ps1`（`AttachThreadInput` + `SetForegroundWindow`，直接 `SetForegroundWindow` 会返回 False）。豆包客户端会反复抢占前台，每次投键前都要重新抢一次。
- 投键：`tools\hold.ps1` 用 PostMessage，**只对 Unity `Input` 层有效**（`bridge keys` 能看到 `held=[O]`），游戏读的是 Rewired，PostMessage 驱动不了车辆。
- `tools\sendkey.ps1` 用 `SendInput` 走系统输入队列，**Rewired 能看到**：实测长按 O 8 s，日志 `playerSpeed=18.0`，车真的开起来了。这是唯一可靠的自动开车手段。小键盘镜头 `NumPad4` 同样有效。
- 读档：标题画面 `bridge "cursor decide"` → 主菜单 Continue → `bridge "cursor decide"`，约 35–40 秒。
- 截图：窗口最大化后 2560×1406，用 `bridge -Json '{"commands":[{"cmd":"shot","name":"x","jpg":true}]}'` 出 jpg。
