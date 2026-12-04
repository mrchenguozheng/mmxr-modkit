# 拍照模式插件可行性记录

日期：2026-12-03
状态：MVP 已实现并全部验收（进入/退出、轨道机位、缩放、截图、非战斗与战斗两种场景下的输入隔离、相机回位）；V1/V2 未做。
版本：1.20.9（1.20.8 起挂 Harmony 输入闸门，1.20.9 补 `GameManager` 玩家控制锁）。
目标：自由机位、隐藏 UI、暂停/慢动作、景深与滤镜、直接输出 PNG。
约束：独立插件，不改战斗逻辑，不碰存档。

## 已实现（MVP）

代码：`src\MMXR.PhotoMode\PhotoModePlugin.cs`，GUID `mmxr.1b6ea1f5`，显示名 `MMXR 拍照模式`。

- F7 进入/退出；F12 拍照；两个键直接读 `Input.GetKeyDown`，不受 F1 一览收起限制。
- 进入：`CamController.RequestExclusive()`、`LockPlayerControl()`、禁用主相机 `CinemachineBrain`、禁用场上 `FreeCamera`、`TimeManager.SystemTime.Pause()`。
- 机位：围绕 `Following` 的 `__CAMERA` 轨道机位；右键拖动旋转，滚轮缩放；`SphereCastNonAlloc` 防穿墙，radius 0.5–40 m。
- 轴心兜底：某些剧情/载具状态下 `CamController.Following` 为空，但主相机仍由 Cinemachine 驱动；此时反射读 `CinemachineBrain.ActiveVirtualCamera.Follow` 作为轴心，避免“没有跟随目标”直接拒绝进入。
- UI：`PerspectiveCanvas.RequestCanvasHide()` + 枚举全部 `Canvas` 保存 `enabled` 后统一关闭；退出还原。
- 左上 F1 面板：进入时 `MxHotkey.SuppressPanel(true)`，同时收起面板并暂停 F1 轮询；退出 `false`，用户按 F1 可再打开。F1 面板也在截图前关闭，PNG 不会带插件面板。
- 截图：`ScreenCapture.CaptureScreenshotIntoRenderTexture` + Blit 翻转 + `EncodeToPNG`，输出到 `BepInEx\photos\MMXR_<时间>.png`。
- 退出：恢复 UI、时间、相机位置/旋转/nearClip/FOV/targetTexture、FreeCamera、CinemachineBrain、主相机独占、光标。

### 实机结果（2026-12-03，Z01_map / CHASSIS_TYPE10_005）

- 进入日志：`Canvas=9，FreeCamera=1，CinemachineBrain=1`。
- 进入后截图：游戏 HUD 全部隐藏，只剩插件左下角 IMGUI 提示。
- F12 路径：生成 1920×1080 PNG，文件约 2.46 MB，画面干净、无 HUD、无插件提示。
- 鼠标轨道：模拟右键拖动后相机绕到战车侧后方；滚轮两次半径从 20.2 m 变为 18.6 m。
- 退出截图：HUD（左上信息卡、距离标签、小地图、底部键位提示）恢复；相机回到进入前第三人称视角。
- 连续两次进入/退出无 `UnlockPlayerControl invalid lock count`，无相机独占异常。
- F1 面板与游戏“指令”菜单同时打开时进入：F1 面板、“指令”菜单和 HUD 全部消失；F12 产出 1920×1080 干净 PNG；退出后游戏“指令”菜单与原 HUD 恢复，F1 面板保持收起，再按 F1 可重新打开。
- 人工验收（2026-12-03）：退出时相机回到进入拍照模式那一刻的状态，`FreeCamera` 立即回位，无延迟或残余偏移。
- 注意：上一条“暂停期间动作键不触发任何游戏行为”的结论只对**非战斗**成立。战斗状态下 `BattleManager` / `GameManager` / `MenuCursor` / `AimView` 的 Update 仍在跑、仍在读键，见下节。

## 战斗状态的输入隔离（1.20.8 / 1.20.9）

### 问题

非战斗场景里暂停后按键没反应，是因为那些读取者自己判了 `SystemTime.IsStopped`。战斗里不是这样：

| 读取点 | 行为 | 是否看暂停/锁 |
| --- | --- | --- |
| `Mm24f.Battle.BattleManager.Update`（`BattleManager.cs:239`） | `Input.GetButtonDown("Runaway")` → 翻 `Runaway` | 不看 |
| `Mm24f.Core.GameManager.Update`（`GameManager.cs:731/735`） | `KeyCode.L` → `AutoUpdateLeader()`；`OpenMainMenuKeyName` → 翻 `_autoAttack` 并写存档 | 不看 |
| `Mm24f.UI.MenuCursor.Update`（281 行起） | 整套菜单光标：上/下/决定/取消 + `Move Vertical/Horizontal` | 不看 |
| `Mm24f.UI.AimView.Update`（240 行起） | Decide/Cancel 会真的开火 | 不看 |

所以战斗中暂停进拍照模式，按 V 会切“自動攻擊ON”（持久化）、按 H 会翻 `Runaway`（退出拍照后 `EscapeHudController` 立刻显示“逃跑”）。实测复现过 V 这一条。

### 走不通的方案

“Harmony 前缀打 `UnityEngine.Input.GetButtonDown(string)`”是一次性全局拦法，但那个方法是 **InternalCall**（extern，无 IL 方法体），Harmony 挂不上。已用 `GetMethodImplementationFlags()` 实测确认：`implflags=InternalCall`、`GetMethodBody()` 为空。同理 `GetAxis`、`GetKey` 也不行。

### 采用方案：冻结“读取者”

`src\MMXR.PhotoMode\PhotoInputFreeze.cs`，对四个组件的 `Update` 打 Harmony 前缀，激活时直接跳过原方法：

```csharp
[HarmonyPatch(typeof(BattleManager), "Update")]   // 撤逃、自动攻击相关
[HarmonyPatch(typeof(GameManager), "Update")]     // L 键切领队、V 切自动攻击
[HarmonyPatch(typeof(MenuCursor), "Update")]      // 菜单光标
[HarmonyPatch(typeof(AimView), "Update")]         // 瞄准界面的开火/取消
```

- 只跳 Update 逻辑，不禁用组件、不改 `enabled`。`GameManager.Update` 里还跑着环境音、`InGameTime` 累加、死亡计、奖杯、spawner 重生检查，整组件禁用风险大得多。
- 闸门开关是同步代码：`Enter` 里 `LockPlayerControl()` 之后、`Pause()` 之前打开；`Exit` 第一步就关掉，后面任何一步抛异常都不会把游戏输入永久冻住。
- 1.20.9 追加：除了 `CamController.LockPlayerControl()`，同时调用 `GameManager.LockPlayerControl()`。前者只影响读 `CamController` 锁的代码，`GameManager.IsUserControlLocked` 是另一套计数，角色/载具输入、键位提示、逃跑 HUD 都看它。

### 实机结果（1.20.8 / 1.20.9，Z01_map 真实战斗）

- 对照组（闸门外）：战斗内按 V → 立刻出现黄色“自動攻擊ON”横幅，底部提示从“開始自動攻擊”变“停止自動攻擊”；再按 V 复原。
- 拍照模式内：F7 进入，日志 `输入闸门：已冻结 BattleManager.Update 等遗留输入读取`；连按 V / H / 方向下 / 空格 / J，画面与状态零变化；F7 退出后 HUD、指令菜单、底部提示全部复原，仍是“開始自動攻擊”，没有“逃跑”HUD。
- 无 `UnlockPlayerControl invalid lock count`，进入/退出可反复。
- 撤逃（`Runaway`）的现场确认：真打起来之后按菜单走“攻擊→武器→目标”确认，游戏进入 **“撤退中”** 横幅状态，底部 guide 从“開始自動攻擊”变“中止撤退”，战车自行后撤；必须跑出敌人警戒范围才算逃掉。这就是用户最初报的“战斗里按出逃跑”。
- 撤逃的触发条件也核对过：`BattleManager.Update` 里 `Runaway` 翻转被 `!ActionMenu.IsOpened` 门控。指令菜单（含武器/目标子列表）打开时按 H 完全没反应（H 在 `mmxr_keys_defaults.txt` 里同时绑了 `Cancel`(21) 和 `Runaway`(54)，此时只当取消用）；菜单一关就在同一处生效。
- 因此“拍照模式里不能按出逃跑”的成立条件是：暂停期间 `BattleManager.Update` 整体不跑。这正是四个冻结补丁做的事。尚缺一条“菜单已关 + 相机在拍照模式内按 H”的逐帧对照，但 `Runaway` 全工程只有 `BattleManager.cs` 读写，没有第二个写入点。

### 已知残留

- 敌人红色目标线、自车青色瞄准激光是世界空间 `LineRenderer`，不属于 Canvas，拍照时仍会进画面。要干净战斗照需要再单独处理这层。

## 抄游戏自己的两处写法（1.20.11）

### 入口门控：单点判断，别事后补救

游戏把“能不能开菜单”压在一处：`MenuController.Update` 的 `(!IsUserControlLocked || IsOpened) && !ActionMenu.IsOpened`，判定通过就只调一个幂等的 `OpenClose()`。

拍照模式照这个结构，进入前先过 `CanEnter()`：

| 条件 | 提示 |
| --- | --- |
| `ActionMenu.IsOpened` | 游戏指令菜单开着，先选一个指令关掉 |
| `MenuController.IsOpened` | 系统菜单开着，先关掉 |
| `GameManager.IsUserControlLocked` | 玩家控制被锁（对话/演出中），此时拍照会拍进过场状态 |

拒绝时只在左下角弹一行 2.5 秒自动消失的提示 + 一条 `Warning` 日志，不进入、不动相机。这比 1.20.7 那套“先进去再把 F1 面板和游戏菜单硬藏起来”干净，也不会出现“拍完照退出后菜单状态错乱”。

### 暂停/锁的来源与计数

游戏的 `TimeKeeper.Pause([CallerFilePath])` 会把调用方源码路径一并带上，出 `invalid lock count` 时能直接看出是谁多解了一次。拍照模式借这个思路：

- `SystemTime.Pause("PhotoMode.Enter")` / `Resume("PhotoMode.Exit")` 带来源名字。
- 进入日志：`…，暂停计数=1，控制锁=相机 1 / 全局 1`；退出日志：`…（暂停计数=0，控制锁=相机 0 / 全局 0）`。
- 三个数都是反射读的私有字段：`TimeKeeper._pauseCount`、`CamController._lockUserControl`、`GameManager._lockUserControl`；读不到时打 `-1`，不抛异常。

实测（1.20.11，Z01_map）：主菜单/指令菜单开着按 F7 被拒并出提示；正常进入 `暂停计数=1，控制锁=相机 1 / 全局 1`，退出 `0/0`，无 `invalid lock count`。

## 结论

可行。相机接管、暂停、UI 隐藏、截图四条链路都有现成入口，不需要从零写渲染管线。

真正的难点不在相机，而在两件事：

1. 游戏 UI 分布在多个 Canvas 根上，`PerspectiveCanvas` 只覆盖其中一层。
2. 暂停后角色位移会停，但输入仍可能被游戏逻辑读到，需要单独隔离。

## 已证实的地基

| 能力 | 现成入口 | 结论 |
| --- | --- | --- |
| 接管主相机 | `Mm24f.Core.CamController.RequestExclusive()` / `ReleaseExclusive()`，以及 `Camera`、`Following` 字段 | 可直接用；重复请求会抛异常，需自己记状态 |
| 锁定相机输入 | `CamController.LockPlayerControl()` / `UnlockPlayerControl()` | 只锁相机，不锁角色 |
| 轨道相机 | `Mm24f.Core.FreeCamera`：跟随 `__CAMERA`，`_offsetZ=-8`，俯仰夹在 `-60..60`，带 SphereCast | 可参考，但不是自由飞行；距离和俯仰不适合近景 |
| 暂停 | `TimeManager.SystemTime.Pause()` / `Resume()`，按引用计数 | 可与游戏自身暂停共存 |
| 非缩放时间 | `TimeManager.RealDeltaTime` | 慢动作/UI 动画可用 |
| 隐藏透视 UI | `Mm24f.UI.PerspectiveCanvas.RequestCanvasHide()` / `ReleaseCanvasHide()`，引用计数 | 官方入口，只覆盖透视层 |
| 隐藏覆盖层 | `Mm24f.UI.ScreenOverlayCanvas` 单例根节点 | 需要自己保存/恢复 CanvasGroup，不建议直接 SetActive |
| 截图 | `src\AgentBridge\AgentBridge.cs` 的 `Shot()`：`CaptureScreenshotIntoRenderTexture` + Blit 翻转 + `EncodeToPNG` | 屏幕分辨率下已验证 |
| 后处理 | `Managed\Unity.Postprocessing.Runtime.dll` 存在 | 主相机是否挂 `PostProcessLayer`、Volume 层是否匹配，未确认 |
| RT 拍照 | 主菜单 `Mm24f.UI.MainMenu.Photograph3D.SetRenderTexture()` | 证明 RT 路径存在，但只拍主菜单模型，不能直接用于 gameplay |

## 实现路线

### 1. 接管主相机，不新建相机

新相机要复制后处理、HDR、剔除层和 Cinemachine 配置，容易出现两套后处理。可行的做法是直接接管现有主相机：

1. 记录相机位置、旋转、FOV、nearClip、targetTexture、`CinemachineBrain` 状态。
2. 调用 `CamController.RequestExclusive()`，阻止游戏再切自由视角、锁定视角、事件相机。
3. 调用 `TimeManager.SystemTime.Pause()`。
4. 禁用 `CinemachineBrain`，并禁用当前活跃的 `FreeCamera` 组件。
5. 相机改为手动轨道/自由飞行控制。
6. 退出时按记录反向恢复。

第 4 步不能省。`CinemachineBrain` 关掉只停止 VirtualCamera 驱动，`FreeCamera.Update()` 仍会每帧写相机位置；`RequestExclusive()` 只阻止新的相机切换，不会停掉已经挂在当前 VirtualCamera 上的脚本。

### 2. 相机机位

轨道模式：

- 轴心取角色 `__CAMERA`，找不到时退回角色胸口高度。
- 参数：yaw、pitch、radius、FOV、roll。
- pitch 不沿用 `FreeCamera` 的 ±60，近景需要更大范围。
- 用 SphereCast 防穿墙，nearClip 降到 0.03 左右，避免贴近角色时被裁掉。
- radius 下限约 0.5m，防止相机进入角色模型内部。

自由飞行模式：

- WASD + QE 升降，右键或按住某键转视角。
- 与轨道模式共用同一台主相机，只切换控制逻辑。
- 自由飞行不需要碰撞，但要允许“穿墙取景”，这是拍照模式的正常需求。

### 3. 暂停与慢动作

- 暂停用 `SystemTime.Pause()`，不要直接写 `Time.timeScale`；`TimeManager` 每帧会覆盖它。
- 慢动用 `SystemTime.TimeScale`，但游戏逻辑仍在跑，只适合“慢动作”而不是“冻结”。
- 暂停后部分 UI 动画走 `unscaledDeltaTime` 仍会动，这是预期行为。
- 音频是否随暂停停止未确认；必要时加 `AudioListener.pause`，但 Wwise 是否绕过它要实测。

### 4. 隐藏 UI

分三层处理：

1. `PerspectiveCanvas.RequestCanvasHide()`：处理透视 UI。
2. `ScreenOverlayCanvas`：保存根节点下所有 `CanvasGroup` 的 alpha，设 0、关闭 raycast，退出还原。
3. 其它 Canvas：运行时枚举，按根节点和 renderMode 分类，只处理游戏 HUD，不动拍照模式自己的 UI。

不建议直接 `SetActive(false)` 整棵 Canvas，容易把布局、事件和单例状态弄坏。

`MxUiGate` 目前只有一个 Loading 探针，要加“拍照模式抑制”不能直接覆盖原探针；应扩展成多条件，或由拍照插件在进入时单独禁用 MMXR HUD 组件。

### 5. 截图

原生分辨率：

- 复用 `AgentBridge.Shot()` 的路径：`WaitForEndOfFrame` 后 `CaptureScreenshotIntoRenderTexture`，Blit 翻转，读回 `Texture2D`，`EncodeToPNG`。
- 抓图前必须隐藏拍照模式自己的 UI，否则会一起截进去。

高分辨率：

- 临时给主相机挂 `RenderTexture`，手动 `Camera.Render()`，再读回。
- 需要验证 `PostProcessLayer` 在 `targetTexture` 下是否正常；这条没有现成证据。
- `ScreenCapture.CaptureScreenshot(path, superSize)` 也能出 2×，但无法控制 21:9 等画幅。

透明背景：

- `RenderTextureFormat.ARGB32` + `clearFlags=SolidColor` + 透明 clear color + 关 skybox。
- 后处理可能写 alpha，bloom 边缘也可能不干净；归到后期功能。

### 6. 插件外壳

- 新建独立插件工程，走现有 `MxHotkey`、`MxService`、`MxId` 约定。
- 新插件在 `MxId` 加常量，并在 `docs\plugin-center-registry.md` 登记 guid；guid 不能复用。
- 拍照模式 UI 先用 IMGUI 做最小闭环，后续再考虑 uGUI。
- 截图逻辑复制 `AgentBridge` 的实现，不依赖开发插件 `DEV_AgentBridge`。

## 分档范围

### MVP

- 进入/退出拍照模式
- 暂停
- 接管主相机
- 轨道机位
- 隐藏游戏 UI
- 原生分辨率 PNG

### V1

- FOV / roll
- 自由飞行
- 2× / 4× 截图
- 三分线网格
- 机位预设
- 隐藏角色

### V2

- 景深
- 滤镜
- 透明背景 PNG
- 时间/天气
- 姿势控制
- 相册

V2 里的时间/天气和姿势控制工作量明显高于相机本身，先不放进 MVP。

## 下次开工前的验证清单

1. 运行时 dump 全部 Canvas：根节点、renderMode、active、CanvasGroup，确认游戏 HUD 到底有几层。
2. dump 主相机组件：`CinemachineBrain`、`PostProcessLayer`、`PostProcessVolume`、Volume 的 LayerMask。
3. 实测 `CamController.RequestExclusive()` 进入/退出不抛异常，退出后游戏相机能正常回位。
4. 实测禁用 `FreeCamera` 后，暂停状态下主相机仍能手动移动并渲染。
5. 实测隐藏 UI 后截图干净，退出后 HUD、对话框、标记全部恢复。
6. 实测暂停时按动作键不会触发游戏行为。
7. 实测原生 PNG 与 2× RT 的输出，确认后处理没有丢失或重复。
8. 实测退出后时间恢复、UI 恢复、相机恢复，且没有多暂停一层。

## 原版调试相机能不能借（2026-12-04，1.20.50）

结论：**代码层借不到，功能清单可以借。**

- `Camera` 面板（`debugmenu 14`）的五项是 `デバッグカメラモード / 位置コントロール / 回転コントロール / キャラを追従 / キャラ入力を無効化`，加 `ON/OFF`。
- 宿主脚本不在正式包里：`Assembly-CSharp.dll` 与 `Assembly-CSharp-firstpass.dll` 都搜不到 `OnDecideMode` / `OnDecideOnOff` / `OnDecidePositionControl` / `OnDecideConfigTarget_DebugCamera` 这些方法。`debugbind` 看到的也是 `?.OnDecideMode`——`GetPersistentTarget` 为空引用。点击只有 `OnFocus` 那一半生效，所以只变高亮。
- 名字最接近的 `Mm24f.Core.FreeCamera` 是第三人称跟随器（`CinemachineVirtualCamera` + `_offsetY/_offsetZ/_gapX/_colliderRadius/_minX/_maxX/_angleX/_angleY` + `Recenter/SetAngle/SetDeltaAngle`），不是自由飞行调试相机；拍照模式反而要 disable 它，否则它继续写主相机。
- 所以“位置控制 / 旋转控制 / 隐藏角色输入”这几项只能自己实现；原版唯一可用的是它列出的能力边界，用来对齐需求。

## 1.20.50：焦段 / 自由平移 / 隐藏自身

| 操作 | 键 | 实现 |
| --- | --- | --- |
| 旋转 | 右键拖动 | `Input.GetAxisRaw("Mouse X/Y") × 2.5`，俯仰夹 ±85° |
| 距离 | 滚轮 | 半径夹 0.5–40 m，`SphereCastNonAlloc` 防穿墙 |
| 焦段 | `Q` / `E` | FOV 15°–90°，30°/s，直接写 `_cam.fieldOfView` |
| 平移 | `WASD` + `Space`/`LeftControl` | 沿相机 forward/right 与世界上下推 `_orbitOffset`，基础速度 `clamp(半径×0.8, 3, 20)` m/s，Shift ×8 但**封顶 80 m/s** |
| 复位 | `R` | 偏移清零、FOV 还原进入值、半径还原、角度回目标背后 |
| 隐藏自身 | `H` | `_following` 下 `Renderer` 与 `Light` 一起 `enabled = false`；只切组件不动 GameObject，退出全还原 |
| 读数 | 面板 | 实时显示半径、焦段、**相机高度 Y 与 X/Z 坐标**（每帧读 `_cam.transform.position`） |

实测（2026-12-04，`Z01_map`，`CHASSIS_TYPE10_005`）：

- `Q` 按住 1.6 s：焦段 35°→15°，战车占比明显放大，长焦压缩感成立。
- `W` 1 s：机位前推约 7 m，构图从整车远景变车头近景。首版速度按 `半径×1.2` 算到 25 m/s，一按就飞过车顶，已降到 `×0.35`。
- `H`：车体与车灯地面光斑同时消失；只关 Renderer 时灯斑还在，所以必须连 `Light` 一起关。再按一次恢复。
- `R`：回到进入时的轨道位置与焦段，`已离开目标` 标记消失。
- 读数：进入时面板显示 `高度 16.0 m · 位置 335.7, 687.9`；`Space` 按 1 s 后 `高度 23.1 m`（≈7 m/s），X/Z 不变，出现 `已离开目标`。
- 加速：`Shift+W` 1 s 位移约 56 m（`335.7, 687.9` → `327.3, 632.5`），即 ×8 生效。
- 速度定稿（两轮试速后）：基础 `clamp(半径×0.8, 3, 20)`，半径 20.2 时 16 m/s，`W` 1 s 位移 16.2 m（`335.7, 687.9` → `333.3, 671.9`）；`Shift+W` 封顶 80 m/s，1 s 位移约 80 m（→ `321.2, 592.9`）。首版 7 m/s 太慢、25 m/s 又会一按冲出场景，16/80 这组是实测后定的。
- 退出：Renderer/Light 全部还原，HUD、时间、控制锁回到进入前（`暂停计数 1→0`、`控制锁 相机 1/1 → 0/0`）。

## 不做什么


- 不改战斗逻辑
- 不碰存档
- 不做角色生成/换装
- 不做联机
- MVP 不做景深、滤镜、透明底

## 参考

- `docs\roadmap.md` 第 6.5 节
- `src\AgentBridge\AgentBridge.cs` 的 `Shot()` 与 `WaitForEndOfFrame` 调用处
- `docs\plugin-center-registry.md`
- `docs\assembly-members.txt` 中 `Mm24f.Core.CamController`、`FreeCamera`、`TimeManager`、`Mm24f.UI.PerspectiveCanvas`、`ScreenOverlayCanvas`、`MainMenu.Photograph3D`
