# 遥控接口（RemoteDrive，已停用）

> 2026-12-01：按用户要求把遥控功能独立出去、暂不使用。代码在 `src\_parked\RemoteDrive\`，不在 `PartyVehicle.csproj` 编译范围内，不再监听端口，DLL 里已无这部分代码。下面留作恢复时的协议参考，恢复步骤见 `src\_parked\RemoteDrive\README.md`。

给外部程序一个"方向盘"：插件开一个本机 TCP 端口，外部程序逐行发指令，插件把指令翻译成刚体速度。队友车原本由插件自己的跟随逻辑驾驶，一旦某辆车收到遥控指令，就整帧跳过编队逻辑、听外部指令；发 `follow` 或指令过期后自动交还。

- 地址：`127.0.0.1`，端口默认 `47777`
- 端口配置：`BepInEx\config\mmxr.partyvehicle.cfg` 的 `[Remote] Port`，`0` 表示关闭；改完要重启游戏（BepInEx 不支持热加载）
- 编码：UTF-8，**一行一条请求、一行一条响应**，长连接可连续发
- 解析：宽松 key-value，不是严格 JSON；键名必须带双引号，值可以是数字或字符串

## 车 ID

`car` 用实体 ID，日志 `` 行里的 `CHASSIS_PLT_010`、`CHASSIS_NOBUS_010` 就是。不确定时先发 `{"cmd":"status"}` 或看游戏日志。`"all"` / `"*"` 表示当前在场所有托管车。

## 指令

| cmd | 参数 | 说明 |
|---|---|---|
| `ping` | — | 探活，返回 `{"ok":true,"pong":1}` |
| `status` | — | 返回被遥控的车数与端口 |
| `sense` | — | 拉一份世界快照（见下），主线程 50 ms 刷新一次，滞后 < 50 ms |
| `manual` | `car`、`throttle`(-1..1)、`steer`(-1..1)、`ms`（默认 500）、`phys`（默认 1） | 给油门和方向。`phys:1` 走 `VehicleBehavior.Move`（轮子扭矩 / 刹车 / 侧向摩擦，和玩家车同一条输入链，有惯性）；`phys:0` 直接写刚体速度（秒响应，不受扭矩和极速影响）。`ms` 到期自动松开（防止外部程序断线后车一直踩油门） |
| `goto` | `car`、`x`、`z`、`speed`（默认 12） | 去世界坐标点。插件向 `NavMeshAgent` 要路径拐点，按拐点拧车头，接近终点收油 |
| `stop` | `car` | 立刻收停并交还编队逻辑（走轮子的车会先踩刹车停稳再交还，见下） |
| `follow` | `car` | 同 `stop`，语义上交还给插件跟随 |

响应统一 `{"ok":true,...}`，参数解析不出数字时用默认值。

## 世界快照（sense）

```json
{
  "ok": true,
  "player": {"x":512.3,"y":-2.7,"z":933.9,"yaw":132.0,"speed":0.0,"inBattle":false},
  "cars": [
    {"id":"CHASSIS_PLT_010","x":520.2,"y":-3.5,"z":946.3,"yaw":132.0,"speed":0.0,"remote":false,
     "pitch":1.2,"roll":-0.8,"groundY":-3.4,"slope":4.2,"aheadRise":0.6}
  ],
  "enemies": [ {"x":...,"y":...,"z":...,"dist":37.5} ],
  "terrain": {
    "groundY": -3.4, "slope": 4.2, "aheadRise": 0.6,
    "clearance": {"front":12.0,"frontLeft":9.4,"frontRight":12.0,"left":7.1,"right":12.0},
    "path": [[512.3,948.9],[520.0,952.0]]
  },
  "remote": 0
}
```

| 字段 | 含义 |
|---|---|
| `player` | 玩家脑（车或人），位置、车头 yaw、水平速度；`inBattle` 是 `BattleManager.IsInWar` |
| `cars` | 插件托管的所有队友车（同一个实体 ID 体系），`remote` 表示当前是否被外部接管 |
| `enemies` | `EnemyAiController` 全场扫描（0.5 s 一次），最多 8 个、120 m 内，带平面距离 |
| `terrain.groundY` / `slope` | 脚下射线（12 m）命中的地面高度、地面法线倾角 |
| `terrain.aheadRise` | 车头前 6 m 处地面高度 − 脚下高度，判断"前方是不是台阶/坡" |
| `terrain.clearance` | 正前/前左/前右/左/右 五个方向 SphereCast（半径 1 m、12 m），返回最近命中距离；12.0 = 12 m 内无遮挡 |
| `terrain.path` | `NavMeshAgent.path.corners` 前 6 个拐点（XZ），没烘焙网格就是空数组 |
| `cars[].pitch` / `roll` | 车身俯仰、侧倾角度（度）。`roll` 为正表示向右倾，翻车判定就看这两个值有没有逼近 ±90 |
| `cars[].groundY` / `slope` / `aheadRise` | 这一辆车**自己**脚下的地面高度、坡度、车头前 6 m 高差。遥控车开远之后顶层 `terrain` 已经没意义，要看这三个 |
| `remote` | 当前被遥控的车数 |

顶层 `terrain`（含 `clearance`、`path`）的探测主体固定取玩家车；玩家车不在时取第一辆队友车。它只描述玩家附近，遥控远端车时用 `cars[].groundY/slope/aheadRise`。

## 示例

```bash
# 探活
printf '{"cmd":"ping"}\n' | nc 127.0.0.1 47777

# 让 PLT 往前开 3 秒、同时右转
printf '{"cmd":"manual","car":"CHASSIS_PLT_010","throttle":0.8,"steer":0.4,"ms":3000}\n' | nc 127.0.0.1 47777

# 让两辆车都开去 (480, 900)
printf '{"cmd":"goto","car":"all","x":480,"z":900,"speed":14}\n' | nc 127.0.0.1 47777

# 交还跟随
printf '{"cmd":"follow","car":"all"}\n' | nc 127.0.0.1 47777
```

Python 客户端见 `scripts\remote_drive_demo.py`。

## 为什么只给"油门/方向/目标点"

驾驶本身（贴地、防翻、卡死脱困、斥力）还在插件里，外部只需要给意图。想换成完全外部的控制器（比如自己算好每一帧的油门和方向），用 `manual` 每 100–200 ms 发一条就行；想用外部寻路（A*、路网、学习模型），发 `goto` 让插件处理局部避障。

## 已知限制

- `goto` 只用 `NavMeshAgent.path.corners[1]` 作下一个拐点，不是完整轨迹跟踪；NavMesh 没覆盖的区域会退化成直线。
- 遥控车会避让玩家车（v1.11.45）：判据只看速度在"指向玩家"方向的投影 `closing`，不看车头。`closing > 1` 且刹车距 `closing²/80` 大于剩余余量时松油；距离进到"两车半长之和 + 1.5 m"（巴士 8.55 m、坦克 7.9 m）以内，除非明确往外走（`closing < -0.5`），一律停住。触发后有 0.6 s 锁定期，期间整帧跳过指令、`Move(0,0,false)` 踩死刹车并清水平速度。`goto` 在 `floor+6` 内限速 4 m/s、`floor+2` 内归零。
- 实测（v1.11.45）：15 m/s `goto` 冲向玩家，在 11.3 m 开始刹、停在 9.0 m；`manual` 0.9 油门 13 m/s 冲，停在 8.9 m；全程玩家车位移 0.00 m。避让只保护玩家，不保护别的队友车。炮管穿模不处理。
- 已经贴进下限的车只能用倒车解套（`manual` + `throttle < 0`，锁定期内也放行），否则任何朝玩家的指令都会被锁住不动。
- 遥控期间不参与编队，不会自动摆位；卡住要外部自己处理（`stop` 后交还即可）。
- `manual` 走轮子（`phys:1`）时轮子扭矩是锁存的：`stop`、`follow`、`ms` 到期都不会立刻松掉，插件会保留一条收油记录持续踩刹车，直到车速 < 0.5 m/s 才真正交还。这期间 `sense` 里该车仍然是 `remote:true`。
- 一辆车一条指令，互不干扰：两辆车可以同时各自 `manual` 出不同的油门和方向，也可以只控一辆、另一辆继续跟随。
- 只监听回环地址，没有鉴权。想局域网控制需要自己改 `IPAddress.Loopback`。
