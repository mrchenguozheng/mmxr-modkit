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

## 诊断顺序

1. 先看手动日志有没有打印；没有 → 输入没进来，或分支没进。
2. 再确认 action 是否存在于 `mmxr_keys_defaults.txt`，以及是 Rewired 还是 legacy InputManager。
3. 最后才查 `ShouldFollow`、相机模式、战斗目标这些条件。

## 关联

`MMXR.TurretFollow` 1.20.6。15:46 未提前判断变体备份在 `out/backups/turret-1546`，15:56 可用版备份在 `out/backups/turret-1556`。
