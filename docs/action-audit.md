# Action 消费审计 — 哪些键位游戏真的在读（2026-11-29）

目的：回答「面板上绑的这些功能键，按下去游戏里到底有没有反应」。做法不是猜，是扫 IL：
对 `Assembly-CSharp.dll` + `Assembly-CSharp-firstpass.dll` 里的每个方法，抓所有 `ldstr` 与所有
`Input::GetButton*/Rewired.Player::GetButton*` 调用点，看 action 名被谁读。

工具（`tools\`，都依赖 BepInEx 自带的 Mono.Cecil）：

| 脚本 | 用途 |
|---|---|
| `strref.ps1 -Asm <dll> -Needles a,b,c` | 某个字符串常量在哪些方法里出现 |
| `ildump.ps1 -Asm <dll> -Type T [-Method M]` | 打印类型/方法的完整 IL |
| `findtype.ps1 -Asm <dll> -Pattern 正则` | 按名字找类型 |
| `actionusers.ps1 -Asm a,b` | **汇总**：列出游戏代码真正读取的输入名 + 调用点（排除 Rewired 自带示例） |

## 输入链路（这是判断「改键有没有用」的前提）

游戏里绝大多数输入读的是 `Input` 类 —— 不是 `UnityEngine.Input`，而是
`Assembly-CSharp-firstpass.dll` 里的 `Rewired`「Unity Input 覆盖层」：

```
Input.GetButton(string name)
  → Rewired.Player.GetButton(name) / GetNegativeButton(name)   (ReInput 就绪时)
  → UnityEngine.Input.GetButton(name)                          (没有 Rewired Player 时回落)
```

所以名字就是 **Rewired action 名**，面板改 Rewired 的键盘 map 对这些读取**有效**。
（若回落分支生效，名字会变成 InputManager 的按钮名，那时改 Rewired map 就没用了——本项目实测 ReInput 正常，不走回落。）

## 结论表

「读取点」= 直接出现该 action 名的方法。只列 41 个 Action 里有结论的。

| Action | 默认键 | 读取点 | 实际行为 |
|---|---|---|---|
| Move Vertical | W / S / ↑ / ↓ | `MenuCursor.Update`、`SystemMenu.Update`、`HumanUserInput`、`VehicleUserInput` | 移动 + 菜单光标上下（菜单里是 `GetAxis` 阈值 + 长按连发） |
| Move Horizontal | A / D / ← / → | 同上 + `VehicleUserInput` | 移动 + 菜单光标左右 |
| Camera Vertical / Horizontal | ↑↓←→ + Shift、小键盘 | `CamController.Update`、`HumanUserInput`、`VehicleUserInput`、主菜单几个 3D 预览 | 转镜头（含锁定目标） |
| Aim Vertical / Horizontal | ↑↓←→ + Shift | `AimView.Update` | 瞄准 |
| Aim ZoomIn / Out | L / K、小键盘3 / 1 | `AimView.Update` | 瞄准缩放 |
| Camera Recenter | R | `HumanUserInput`、`VehicleUserInput` | 镜头回中 |
| Cursor Left / Right | ← / →、A / D | `SystemMenu.Update`、`SystemMenuTutorial.Update`、`DebugFlagMenu.Update`、`DebugItemMenu.Update`、`DebugSceneMenu.Update`、`DebugViewerMenu.Update` | 菜单 / 调试菜单左右切 |
| Interact | Space、J | `Interact.*`、`TravelPoint.Update`、`HumanUserInput`、`VehicleUserInput` | 交互/上下车/对话 |
| Decide / Keyboard Decide | J / Space | `MenuCursor.*`、`AimView`、`MessageWindow`、`CompanyLogo`、`StaffRoll`、`ActionMenuSkill.Decide` | 确认 |
| Cancel / Keyboard Cancel | H / Esc | 同上系列 | 取消 |
| ActionMenu / ActionMenuInformation | I / O | `HumanUserInput`、`VehicleUserInput`、四个 `ActionMenu*.ActionMenuUpdate` | 行动菜单 / 信息 |
| MainTab Next / Prev | K / L、小键盘1 / 3 | `ActionMenuRoot.ChangeTargetPartyMember`、`SkillTopMenu.Update`、`UiTabManager.Update` | 切页 |
| Turret Rotate L / R | K / L | `VehicleBehavior.RotateTurret` | 炮塔转 |
| Vehicle Accel / Brake | O / P、小键盘7 / 9 | `VehicleUserInput` | 载具油门/刹车 |
| RideMenu | E | `HumanUserInput`、`VehicleUserInput` | 乘降菜单 |
| CharaChange | U | `GameManager.Update` | 换人 |
| OpenSystemMenu | V（经 `MenuDefines.OpenSystemMenuKeyName`） | `GameManager.Update`、`HumanUserInput`、`VehicleUserInput` | 打开系统菜单 |
| OpenMainMenu | C（同上字段） | 同上 | 打开主菜单 |
| Function1 / Function2 | U / I | `CompanyLogo.Exec`（跳过开场 logo） | 开场只用于跳 logo |
| OnDebug | F2（只在 Rewired 表里，**正式版不生效**） | `MenuController.Update`（legacy `Input`） | 死代码，见下 |
| DebugLog | C（同上） | `MenuController.Update`（legacy `Input`） | 死代码 |
| DebugMenu | V（同上） | `MenuController.Update`（legacy `Input`） | 死代码 |
| Runaway | H / End | `BattleManager.Update` | 战斗中切换「逃跑」 |

## 调试四项到底干什么（`Mm24f.UI.MenuController.Update` 全文逻辑）

> 19 个调试面板各自能干什么、哪些还活着，见 `docs/original-debug-tools.md`。

```
if (!Input.GetButton("OnDebug")) return;                   // ← 总闸：不按住 End，下面全不执行
if (Input.GetButtonDown("DebugLog") && Logger.Instance != null)
        Logger.gameObject.SetActive(!activeSelf);           // 调试日志：显示/隐藏日志层
if (Input.GetButtonDown("DebugMenu")
    && !GameManager.IsUserControlLocked
    && !ActionMenu.IsOpened && !this.IsOpened)
        MenuController.OpenClose();                         // 调试菜单键：开/关系统菜单
```

要点：

- **这三个按钮在原版正式版里全都按不出来。** `Input.GetButton("OnDebug")` 是 legacy API，读的是 `InputManager.asset`；从 `globalgamemanagers` 导出的该资产共 512 条轴，逐条核对就是 Unity 默认模板（Horizontal / Vertical / Fire1-3 / Jump / Submit / Cancel，加各摇杆 `JoyNAxisM` 占位），**没有任何一条叫 OnDebug / DebugLog / DebugMenu，也没有任何 F1–F12 绑定**。轴不存在，`GetButton` 恒为 false，整段分支永远进不去。
- `BepInEx\config\mmxr_keys_defaults.txt` 里的 `action=47 name=OnDebug key=F2` 来自 **Rewired** 的 action 表（AgentBridge 从运行时 Rewired dump），是开发期遗留项；全程序集没有任何代码用 `player.GetButton("OnDebug")` 这类 Rewired 写法去读它。Rewired 那份表里有、legacy 这边没有，两者不是一回事。
- 所以 §调试四项 的下面三段是**代码原样**，只在开发者自己的机器上（InputManager 里还在）成立，零售版按不出来。
- **`调试日志`（DebugLog, C）**：切换 `Mm24f.Debugging.Logger` 单例所在对象的 `activeSelf`，即屏幕上日志层的显示/隐藏。原设计是按住 OnDebug 再按 C。
- **`调试菜单`（DebugMenu, V）**：调的不是 19 个 `DebugXxxMenu` 调试界面，而是 `MenuController.OpenClose()` —— 游戏自带的暂停/系统菜单（`Open()` 会 `TimeManager.Pause` + `LockPlayerControl`，`Close()` 反向）。真正的调试界面要靠 `DebugMenuLoader` 插件反射打开（见 `debugmenu.md`）。限制：玩家控制被锁、行动菜单已开、菜单已开时按不动。注意 DebugMenu 现在只绑 V，docs 旧版写的「V / F1」是 v3.9.1 的口径。
- **`高速移动`（DEBUG_HIGH_SPEED）**：**全程序集 0 引用**（既没有 `ldstr "DEBUG_HIGH_SPEED"`，也没有任何 `GetButton(int)` 形式的调用）。面板上绑它、按它，游戏完全不知道。属于 Rewired 里留了 action 但代码没接的死键。
- **`Runaway`（H / End）**：`BattleManager.Update` 里 `IsInWar && !ActionMenu.IsOpened && GetButtonDown` → 取反 `Runaway` 布尔。战斗外按无效。`End` 那一列是 Rewired 旧表里的同键，随 OnDebug 一起失效。

## 代码里找不到 action 名的（谨慎结论）

| Action | 情况 |
|---|---|
| `DEBUG_HIGH_SPEED` | 完全没有引用，死键 |
| `Cursor Up` / `Cursor Down` | 没有直接 `ldstr`。`MenuCursor` 的上下是**字段** `_up`/`_down`（由场景里菜单对象在 Inspector 配字符串），可能在预制体里填了 `Cursor Up`，只凭 dll 断言不了 |
| `Crouch` / `Menu` | 没有直接引用；`Menu` 只出现在 Rewired 自带 Demo 的字符串里 |
| `Walk` | 字符串出现在 `EnemyBehavior.get_IsIdling`、`VehicleBehavior.UpdateTakyaku`，但**不是**输入读取（是动画/状态名） |

`Cursor Up/Down` 若在预制体里被用作菜单上下，面板改了也仍然有效（因为走的是同一个 Rewired action 名）；只是没在代码里写死。

## 复现命令

```powershell
cd 'C:\My\Modding Projects\Metal Max Xeno Reborn Modding'
# 单个 action 被谁读
& .\tools\strref.ps1 -Asm 'C:\My\steamapps\common\Metal Max Xeno Reborn\METAL MAX Xeno Reborn_Data\Managed\Assembly-CSharp.dll' -Needles 'DebugLog'
# 全量清单
& .\tools\actionusers.ps1 -Asm 'C:\My\steamapps\common\Metal Max Xeno Reborn\METAL MAX Xeno Reborn_Data\Managed\Assembly-CSharp.dll','C:\My\steamapps\common\Metal Max Xeno Reborn\METAL MAX Xeno Reborn_Data\Managed\Assembly-CSharp-firstpass.dll'
```
