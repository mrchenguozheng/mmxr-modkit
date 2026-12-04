# 输入坑：UnityEngine.Input.GetButton 读不到游戏动作

## 结论

本作的实际输入走 **Rewired**。插件的长期方案必须读 Rewired action；写 legacy `Input.GetButton("Turret Rotate R/L")` 读空，表现是“代码进了分支，但按键完全没反应”。

但别把它扩大成“所有游戏动作名 legacy 都读不到”：实测 `Vehicle Accel`（`O`）是有效的——按 O 战车真的会动。`globalgamemanagers` 里能解析到的 512 个 `m_Axes` 只有默认/手柄轴，`Turret Rotate` 相关 0 条，`Vehicle Accel` 也不在这批可见项里，可它确实生效，说明该文件还有没被这次解析覆盖的轴段。判断某个具体动作能不能读，只有两条路：查 `mmxr_keys_defaults.txt` 确认是 Rewired action，或者实机按一下看有没有反应。

## 证据

- `METAL MAX Xeno Reborn_Data/globalgamemanagers` 里的 `InputManager` 共 **512 个 `m_Axes`**，全部是 `Horizontal`、`Vertical`、`Fire1`、`Jump`、`Mouse X`、`Joy10Axis*`、`Joy10Button*` 这类默认/手柄轴，**`Turret` 相关 0 条**。
- 真正的动作在 Rewired 默认键位表 `BepInEx/config/mmxr_keys_defaults.txt`：
  - `action=42 name=Turret Rotate L` → `K` / `Keypad1`
  - `action=41 name=Turret Rotate R` → `L` / `Keypad3`
- `VehicleBehavior.RotateTurret` 里的 `Input.GetButton("Turret Rotate R/L")` 是 legacy 死路径；当前 build 下不能作为“手动转炮塔”的依据。
- 反过来说，游戏自己的 `Runaway`、`OpenMainMenu` 这类动作在战斗里是活的（按 V 会切自动攻击、`BattleManager.Update` 里 `Runaway` 会被翻转），所以拍照模式暂停时必须冻结这些读取者，不能指望“暂停了就读不到键”。见 `docs\photomode-feasibility.md` 的战斗输入隔离一节。

- 2026-12-04 复核注入链路：`keybd_event` 按住 `W` 期间 `bridge.ps1 "keys"` 返回 `held=[W] anyKey=True`，说明注入能到 Unity `Input` 层；同一时段按 `O`（`Vehicle Accel`）1.4 s 战车明显位移，按 `W` 1.3 s 车纹丝不动。**“车不动”先排除按错键**：载具油门是 `Vehicle Accel`（`O` / `Keypad7`）、刹车是 `Vehicle Brake`（`P` / `Keypad9`），`Move Vertical`（`W`/`S`）在车上不驱动油门。截图 `bridge\shots\drv0_s.jpg` / `drv1_s.jpg` / `drvO_s.jpg`。

## 失败现象

- 15:24 / 15:46 两版：手动没反应；日志里有 `TURRET 跟随：主炮底座已接管（自由视角）`，但没有 `TURRET 手动接管`。
- 15:56 版：加上 `Input.GetKey(KeyCode.L/K)` 和小键盘 `3/1` 兜底后可用。
- 说明直接原因是输入读取没命中，不是 `ShouldFollow` 顺序，也不是相机条件。

## 正确写法

```csharp
using Rewired;

Player player = ReInput.players.GetPlayer(0);
bool right = player.GetButton("Turret Rotate R");
bool left  = player.GetButton("Turret Rotate L");
```

- 正式件必须读 Rewired action，才能跟随游戏内改键和手柄。
- 不要把硬编码 `KeyCode` 当长期方案；`KeyCode` 只适合临时验证或兜底。
- 如果保留 legacy `Input.GetButton` 作为兼容分支，要 `try/catch`，未知轴可能抛异常或刷日志。

## 拦输入不能打 `UnityEngine.Input`

`UnityEngine.Input.GetButtonDown(string)` / `GetButton` / `GetAxis` / `GetKey` 都是 **InternalCall**（extern 声明，无托管 IL 方法体）。实测：

```powershell
$asm=[Reflection.Assembly]::LoadFrom('...\UnityEngine.InputLegacyModule.dll')
$asm.GetType('UnityEngine.Input').GetMethod('GetButtonDown',[type[]]@([string])).GetMethodImplementationFlags()
# => InternalCall ；GetMethodBody() 返回 $null
```

所以“一个 Harmony 前缀把全局 Input 静音”的想法做不通。可行的做法是给**读取者**打补丁（游戏侧每个 `Update` 里自己去调 `Input` 的方法是有 IL 体的），或者改 Rewired 的 Player 层。

## 两层输入：Rewired 与 legacy InputManager 同时存在

MMXR 的输入不是单一的。`globalgamemanagers` 里 `InputManager` 有 512 条 `m_Axes`，类型分布 `0:40 / 1:6 / 2:466`（0=key/mouse button，1=mouse move，2=joystick axis）。关键的是**同名轴的键盘版和摇杆版是分开的两条**，Unity 按名合并读取：

| 轴 | 键盘那条 | 摇杆那条 |
|---|---|---|
| `Horizontal` | left/right/a/d | joystick axis 0，dead 0.19，不反转 |
| `Vertical` | down/up/s/w | joystick axis 1，dead 0.19，**invert=true** |

所以任何 `Input.GetAxis("Horizontal"/"Vertical")` 的代码（包括 Asset Store 那套 `SimpleFPSController`）**天然接收左摇杆**，不需要额外适配；`Vertical` 反转是历史遗留，左摇杆往上推得正值。

Rewired 那边是另一套：`jdev` 返回 `joysticks=0`（本机无手柄），`jkeys` 与 `jmaps` 都只看到一张空的 `_defaultJoystickMaps#1 cat=0 layout=0`、元素 0 条。也就是这个 build 里玩家 0 上没有配置任何手柄 action 映射，键盘 map 才是真正在用的那层。手柄如果要用游戏动作，得先在游戏内设置里生成设备映射，Rewired 才会分配运行时 map。

判断一个功能吃哪层，别猜：`bridge.ps1 "axes <名字>"` 能读到 legacy 值，`bridge.ps1 "jdev"` 看设备，`bridge.ps1 "rkeys"` 看 Rewired 键盘绑定。

## 诊断顺序

1. 先看手动日志有没有打印；没有 → 输入没进来，或分支没进。
2. 再确认 action 是否存在于 `mmxr_keys_defaults.txt`，以及是 Rewired 还是 legacy InputManager。
3. 最后才查 `ShouldFollow`、相机模式、战斗目标这些条件。

## 关联

`MMXR.TurretFollow` 1.20.6。15:46 未提前判断变体备份在 `out/backups/turret-1546`，15:56 可用版备份在 `out/backups/turret-1556`。
