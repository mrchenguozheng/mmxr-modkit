# 游戏内可用按键提示（KeyHud）

游戏画面上常驻一块小型键盘提示，按角色当前是**步行**还是**坐在战车里**自动换那一套键位，只列这一状态下游戏代码真会读的动作。F1 开关。

- 插件源码 `src/KeyHud/KeyHud.cs`，产物 `src/KeyHud/bin/Release/KeyHints.dll`，部署到 `BepInEx\plugins\KeyHints.dll`
- 版本 1.0.0，GUID `mmxr.keyhints`

## 界面

左上角一块半透明面板，宽 340 逻辑像素（1080p 基准），标题左侧固定写「可用按键」，右侧是当前状态：`步行`（绿）/ `战车`（橙），战斗中追加 `· 战斗中`。左侧色条同色，底栏一行 `F1 隐藏`。

每行左边是键名列（浅底、金色字），右边是这一组键干什么。键名按 `字母 → 数字 → 空格 → 其他 → 方向箭头` 排序，所以是 `W S ↑ ↓`、`A D ← →`，不会把方向键顶到前面。带 Shift 组合的动作单独压成一格写 `⇧+方向`，小键盘重复绑定的写 `小4` `小6`。

分辨率按 `Screen.height / 1080` 缩放，缩到 0.82 就不再缩，避免 720p 下字太小。

## 两套键位

判定取自 `GameManager.Instance.GetLeaderHumanEntity().IsRiding`（`HumanEntity.IsRiding` 就是 `_ridingVehicleId` 非空），战斗中取 `BattleManager.IsInWar`。

| 步行 | 战车 |
|---|---|
| 前进 / 后退 `Move Vertical` | 加速 `Vehicle Accel` |
| 左右移动 `Move Horizontal` | 刹车 `Vehicle Brake` |
| 镜头 / 瞄准 `Camera Horizontal` | 转向 `Move Horizontal` |
| 镜头回中 `Camera Recenter` | 炮塔左转 `Turret Rotate L` |
| 交互 `Interact` | 炮塔右转 `Turret Rotate R` |
| 乘降菜单 `RideMenu` | 镜头回中 `Camera Recenter` |
| 行动菜单 `ActionMenu` | 交互 `Interact` |
| 主菜单 `OpenMainMenu` | 乘降菜单 `RideMenu` |
| 系统菜单 `OpenSystemMenu` | 行动菜单 `ActionMenu` |
| 换人 `CharaChange` | 主菜单 `OpenMainMenu` |
| 战斗中追加：逃跑开关 `Runaway` | 系统菜单 / 换人 / 战斗中追加逃跑开关 |

这张表不是照 `bindings` 全表抄的，是照**读键的代码**倒推的：

- 步行 `HumanUserInput.UserInput`（decompile L103903 起）读 `Move Horizontal/Vertical`、`Camera Recenter`、`Interact`、`OpenMainMenu`、`OpenSystemMenu`、`RideMenu`、`ActionMenu`，`Camera Horizontal/Vertical` 只在 LOCKON 且非战斗动作序列时用于切自由视角
- 战车 `VehicleUserInput.UserInput`（L109857 起）读 `Vehicle Accel/Brake`，转向复用 `Move Horizontal`（`INPUT_VEHICLE_STEER`），另有 `Camera Recenter`、`Interact`、三个菜单键
- `Turret Rotate L/R` 在 `RotateTurret`（L106876）里读，条件是自由瞄准且玩家是驾驶员
- `Runaway` 在战斗管理 `Update`（L114101）里读，只在战斗中且行动菜单没开
- `CharaChange` 在 L88542 读，全局可用
- **`Walk` 和 `Crouch` 是死绑定**：全工程没有任何 `GetButton("Walk")` / `GetButton("Crouch")`，`Walk` 只作动画状态名出现。键位面板能绑，但游戏不读，所以不上表

## 键位来源

`LoadBinds()` 先读 `BepInEx\config\mmxr_keys.txt`（键位面板保存的自定义键位，`Action = KeyCode Positive|Negative Mod`），没有或解析为空时回退 `mmxr_keys_defaults.txt`（首次运行抓的游戏默认快照，`action=N name=X key=Y pole=Z mod=W`）。两个文件都不在时该行显示 `—`。

所以键位面板里改完键，重进游戏 HUD 跟着变，不用另配一份。

## 开关

`Input.GetKeyDown(KeyCode.F1)`，只读不消费，不影响游戏输入。F1 在游戏里没有任何绑定；`OnDebug` 虽然挂在 F2，但那是 Rewired 表里的遗留项，legacy `InputManager` 里没有这个轴，零售版按不出来（见 `action-audit.md`）。

隐藏时 `Update` 直接返回，不再读状态；再按一次 F1 重新读并在状态变化时重建列表。

## 实现要点

- `OnGUI` + `GUI.matrix` 按屏幕高度等比缩放；全程只用 `GUI.DrawTexture` / `GUI.Label`，不拦鼠标
- 中文字体 `Font.CreateDynamicFontFromOSFont("Microsoft YaHei UI", …)`，失败回退 `GUI.skin.font`
- 行内容只在状态签名（步行/战车 × 是否战斗）变化时重建，不进每帧分配
- `_rows` 为空或拿不到 leader（标题页、加载中）时不画

## 验证

- 战车态：`bridge\shots\hud_veh.png`、`hud_walk3.png` 之前的 `t_title.png`（游戏直接续档进车里的场景），12 行，O 小7 加速 / P 小9 刹车 / A D ← → 转向 / K 小1 炮塔左转 …
- 步行态：`bridge\shots\hud_x3.png`，人在车里刚下车，11 行，W S ↑ ↓ 前进后退 / A D ← → 左右移动 / ⇧+方向 小4 小6 镜头瞄准 …
- F1：`bridge\shots\hud_hide.png`（按一次后干净无面板，底栏仍是游戏自己的 Character switch 等提示），再按一次恢复
- 战斗中那一行未实测（要进战斗触发 `IsInWar`）

## 编译 / 部署

```
& 'C:\Program Files\dotnet\dotnet.exe' build .\src\KeyHud\KeyHud.csproj -c Release -v m
Stop-Process -Name 'METAL MAX Xeno Reborn' -Force
Start-Sleep 8
Copy-Item src\KeyHud\bin\Release\KeyHints.dll 'C:\My\steamapps\common\Metal Max Xeno Reborn\BepInEx\plugins\' -Force
Start-Process 'steam://rungameid/1637230'
```

csproj 引 `BepInEx.dll`、`Assembly-CSharp.dll`、`UnityEngine.CoreModule`、`InputLegacyModule`、`IMGUIModule`、`TextRenderingModule`，全 `Private=false`。

## 坑

- 类型在命名空间里，不在全局：`GameManager` 在 `Mm24f.Core`，`BattleManager` 在 `Mm24f.Battle`，`HumanEntity` 在 `Mm24f.Character`。少了 `using` 会报 CS0246
- `Keypad7` 这类名字要先截成 `小7`，否则键名列会被撑爆
- 面板别放左下：游戏自己的按键提示条压在底部（`Character switch / Command / Main Menu / System Menu`），会和 HUD 重叠
