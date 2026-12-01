# Agent Bridge：让 Agent 直接看和操作游戏

外部模拟键鼠进不了游戏进程（UIPI / 完整性级别拦死，`SendKeys`、`keybd_event`、`computer_use` 的 `press` 全部实测无效）。所以改成在**进程内**开一条命令通道：外部发命令，插件在自己的 `Update` 里执行，截图也从 Unity 侧直接抓。

## 两条通道

| 通道 | 用法 | 适合 |
|---|---|---|
| TCP（推荐） | `tools\bridge.ps1 "state;shot a"` | 一次拿完整回包，多行不会截断，不用等文件落盘 |
| 文件（兼容） | 写 `bridge\cmd.txt` → 读 `bridge\out.txt` | 手工调试、没有脚本环境时 |

TCP 协议：插件在 `127.0.0.1:7391` 监听，客户端连上后发送「命令文本 + `<<<END>>>`」，插件把整批命令在主线程跑完，一条连接回一段完整输出就关闭。多行命令直接换行分隔（`bridge.ps1` 里用 `;` 代替换行）。启动时 `LogOutput.log` 会出现 `tcp bridge listening 127.0.0.1:7391`。

请求体首字符是 `{` 时按 JSON 走，回包也是 JSON；加 `"stream": true` 则改成 NDJSON，每条命令跑完立刻推一行事件（`begin` / `result` / `end`），客户端可以读到一半就断开、剩余命令随即中止。`shot` 加 `b64:true` 会连图片一起回（默认 jpeg，约 190 KB）。完整的请求/响应字段、命令表、错误码见 **`docs/bridge-protocol.md`**（schema v1）。

```
PS> .\tools\bridge.ps1 "state;shot t_tcp"
=== run 19:40:06 ===
cursor current: Canvas/TitleMain/Title/StartPlate [PRESS ANY BUTTON]
shot C:\...\bridge\shots\t_tcp.png (1280x720)
=== done ===
```

## 组成

| 组件 | 路径 | 作用 |
|---|---|---|
| 插件 | `src/AgentBridge/` → `BepInEx\plugins\AgentBridge.dll` | 命令轮询、TCP 监听、截图、EventSystem 派发、反射调 MenuCursor |
| TCP 客户端 | `tools\bridge.ps1` | 发命令、收整段输出 |
| 命令队列（兼容） | `bridge\cmd.txt` | 一行一条，执行前整体读走并清空 |
| 结果回读（兼容） | `bridge\out.txt` | 每条命令的执行结果，带时间戳分隔 |
| 截图 | `bridge\shots\<name>.png` | 尺寸跟随当前渲染分辨率，已做上下翻转修正 |

## 命令

| 命令 | 说明 |
|---|---|
| `shot <name>` | 截当前帧到 `shots\<name>.png` |
| `click <x> <y>` | 屏幕像素坐标（左上原点），进程内走 `EventSystem.RaycastAll` + `ExecuteEvents.pointer*/pointerClick` |
| `cursor up\|down\|left\|right\|decide\|cancel` | 直接驱动 `MenuCursor`，等价手柄方向键 / A / B |
| `state` | 当前光标、四向目标、可见按钮提示文案 |
| `rects` | 每个可见 `MenuCursorTarget` 的屏幕中心与尺寸，用来定点坐标 |
| `gbox` | `ButtonGuide_Right` 下各按钮的矩形，用来定位 Confirm / Return |
| `panels` | 列出带 `MenuCursorTarget` 的可见面板及数量 |
| `invoke <Type> <Method>` | 反射调无参方法，通用逃生口 |
| `wait <sec>` | 队列内等待，避开点击防抖的 0.35 秒锁 |
| `say <text>` | 打标记，方便在 `out.txt` 里切段 |
| `keys` | 单帧快照：`anyKeyDown` / `down` / `held`（原 `presses` 随 7392 一并删除） |
| `bindings` | 40 个 action 的键位（静态表） |
| `rkeys` | 运行时 Rewired map 实际键位（68 条，含 pole / mod） |
| `setkey` / `rebind` / `unbind` | 覆盖 / 追加 / 解除单键（`rebind`/`unbind` 可选第三段方向） |
| `defaults` / `resetkeys` | 默认快照 / 恢复默认 |
| `resetkey` | 只把一个键恢复成默认 |
| `savekeys` / `clearkeys` | 当前键位全量写盘 / 删掉存盘文件 |

### 读取场景与控件

| 命令 | 说明 |
|---|---|
| `scene` | 已加载场景清单与根对象名，直接写在 `out.txt` |
| `tree <name> [maxNodes] [prefix]` | 全场景层级 dump；给了 `prefix` 就从该节点往下走，不再扫全场景 |
| `ui <name> [maxNodes] [prefix]` | 只 dump 可见 Canvas 子树，含常驻 HUD；带 `prefix` 时等同 `tree` |
| `texts <name> [prefix]` | 所有非空 TMP 文本 + 屏幕坐标 + 路径，`prefix` 按路径过滤 |
| `find <keyword>` | 按名字模糊匹配，输出路径与 active 状态，最多 800 条 |

### 调试菜单

| 命令 | 说明 |
|---|---|
| `debugmenu` | 无参：总索引或面板开着就关掉，没有就开 `SystemMenu` |
| `debugmenu <名>` | 按名打开单个调试面板（`item` / `Item` / `DebugItemMenu` 均可），已开着则关闭 |
| `debugmenu <序号>` | 按 `debugpanels` 的序号指定（`debugmenu 3` = Item） |
| `debugmenu index` | 打开/关闭 19 项 tab 的调试总索引（也认 `#`） |
| `debugmenu ?` | 等价于 `debugpanels` |
| `debugtab <序号>` | 切到索引第 N 个 tab 并显示对应面板，`debugtab next` / `prev` 相对切一格 |
| `debugtabs` | 结构 dump：19 个 tab 各自的 `OnOpen` 绑定、`MenuTabGroup` 的键与当前索引 |
| `debugpanels` | 列出 18 个面板，`序号=名`，当前打开的带 `*`，总索引开着时末尾追加 `\| index*` |
| `debugprobe` | 场景列表 + 每个 `Debug*` 组件所在场景 / active / 父节点，排查用 |
| `debugrows [面板] [数量]` | 列面板里所有可点的行，1 起编号，`[>` 标记能进子列表 |
| `debugact <行号>` | 对当前面板第 N 行执行「确认」（Invoke 该行 `OnDecide`），等同选中后按确认 |
| `call <面板>.<方法> [参数…]` | 直接调面板方法，面板不显示；参数按签名转 string/int/float/bool/枚举 |
| `gfx [效果 on\|off\|toggle]` / `gfx aa <none\|fxaa\|smaa\|taa>` | 直接改后处理，绕开 Graphic 面板 |
| `caps [面板.方法]` | 只读探测：ready / blocked（缺字段）/ needs-param（参数传不进），不真调 |
| `visual [on\|off\|toggle]` | 立绘原版 / odanon 新绘切换，写存档开关并立刻重绘当前界面 |
| `export [目录]` | 导两套立绘 PNG；无参只列清单（名字 + rect + textureRect + packed） |
| `time [set HH[:MM] \| add ±N]` | 读/改游戏内时钟；`set` 只往前推（越过零点跳到次日），`add` 加减**游戏内分钟**、可回拨 |
| `nav <方向>` | 游戏外驱动光标：`up` `down` `left` `right` `decide` `cancel` `into` `back`，无参 = `state`。直接调 `MenuCursor`，不注入按键 |

0.10.0 起插件**不绑任何游戏内热键**：以前 F3–F12 那套连同 `mmxr_debugkeys.txt`、`debugkeys` 命令一并删除（`debugkeys` 现在回 `unknown cmd`），开面板只用上面这些命令。

三个命令都走反射调 `MMXR.DebugMenu.Loader` 的静态入口，两个插件之间没有编译期依赖。面板树的实际位置是 `DontDestroyOnLoad` 里的 `[DebugMenu]/DebugMenu/MenuContent/<名>`，`DebugMenu` 场景本身 `roots=0`，详见 `debugmenu.md`。

`prefix` 不用写全路径，给一个前缀即可，取最短匹配的那个节点当根。实测体积差：

| 命令 | 输出 |
|---|---|
| `tree whole`（全场景 3000 节点） | 111 KB |
| `tree menu Canvas/TitleMain/Main` | 7.3 KB |
| `tree one Canvas/TitleMain/Option/Option_Main/List/Camera` | 308 B |

dump 每行格式：

```
   节点名 [inactive] @屏幕x,屏幕y 宽x高 {组件类型列表} text=[文本内容]
```

`@` 后面的坐标是左上原点，可以直接喂给 `click`；`[inactive]` 表示 `activeSelf` 为 false；组件列表会跳过 Transform / RectTransform。

## 踩过的坑

1. **截图上下颠倒**：`ScreenCapture.CaptureScreenshotIntoRenderTexture` 写出的像素相对 RT 坐标是反的，必须 `Graphics.Blit(rt, rt2, (1,-1), (0,1))` 翻一次，否则整张图是倒的。
2. **多行命令只执行第一行**：外部 `Set-Content`/`>` 写文件是流式的，插件在同一帧读到的是半截。两处都改：外部写 `cmd.tmp` 再 `Move-Item` 原子替换；插件侧发现 mtime 变化后等 150ms 不再变化才读。
3. **多条 click 连续执行第二条失效**：ClickGate 有 0.35 秒全局锁，队列里必须用 `wait` 隔开。
4. **`gbox` 里 GuideHit 宽度为 0**：`Button_XX` 内部有 LayoutGroup，会把新加的子物体压成 0 尺寸，必须给子物体加 `LayoutElement.ignoreLayout = true`。
5. **`anchoredPosition = 0` 不等于居中**：LayoutGroup 会连锚点一起拧，改用 `rt.position = parent.TransformPoint(parent.rect.center)` 按世界中心摆。

## 配合 HudClick 的现状

点击目标不再用原厂文案的 RectTransform，而是每个菜单项自建一块 `MMXR_Hit`：

- 高度取 `|本项目 - 相邻项目| - 6`，上限 130 —— 原厂文案矩形高 145、行距只有 90，直接拿它当命中区会让相邻两项重叠 55px（实测点 Options 那次命中了 Select Language）。
- 原文案的 `raycastTarget` 置 false，避免旧矩形继续抢 raycast。

右下角提示条同理，在 `Button_XX` 下挂 `MMXR_GuideHit`（原按钮尺寸 +8/+34），语义靠 `Text_Content` 的本地化文案判断（`Confirm` / `Return` / `決定` / `戻る` / `キャンセル`），图标层 `ButtonIcon` 下的 A/B 字样不参与判定。

进面板后 `MenuCursor.Current` 不会跟着鼠标点击走（点击直接调 `OnDecide`、绕过了 `MenuCursor`），所以每 30 帧做一次校正：`Current` 为空或已隐藏时，取当前面板最靠上的项 `ResetCurrent`。这一步是 Confirm 提示条能用的前提。

HudClick 的 `Update` 现在有前置门控：每 30 帧查一次 `GameObject.Find("TitleMain")`，不在标题菜单这一层就整帧 `return`。原因是进游戏之后界面全是对象池复用的，继续每 30 帧全量扫 `MenuCursorTarget` 再给新冒出来的 UI 加 `HudButton`/`Image`/`LayoutElement`，组件和子物体会无限堆积。门控加上之后，进游戏后 `LogOutput.log` 不再出现任何 `hud scan` / `hitbox` 行，帧率也不受影响。

### 提示条键位对照（实机确认）

| 屏幕提示条 | 手柄 | 键盘 | 语义 | 点击后执行 |
|---|---|---|---|---|
| A | A | **H** | Return / 返回 / もどる / 返回 | `ConfirmCurrent(true)` 取消、退回上一层 |
| B | B | **J** | Confirm / 確定 / 決定 | `ConfirmCurrent(false)` 确认当前项 |

上下移动：`W` 与 `↑` 等价、`S` 与 `↓` 等价，游戏原生就吃两套，插件不拦截。

## 运行时改键（rebind / unbind / setkey）

游戏用 Rewired（`Rewired_Core.dll`，1.1.27.2.U2019），本作 40 个在用 action 的实际键位在运行时 `Player.controllers.maps.GetAllMaps(ControllerType.Keyboard)` 里，只有 1 个 keyboard map（68 条绑定）。`ActionElementMap.keyCode` 有公开 setter，`ControllerMap` 有 `CreateElementMap` / `DeleteElementMapsWithAction`，所以整条改键链路进程内可写。

```
.\tools\bridge.ps1 "rkeys"              # dump 运行时 map（每行 action / key / pole / mod / enabled）
.\tools\bridge.ps1 "rebind Decide F"    # 追加 F（保留 J）
.\tools\bridge.ps1 "unbind Decide F"    # 撤掉 F
.\tools\bridge.ps1 "setkey Decide F"    # 覆盖：只剩 F

.\tools\bridge.ps1 "rebind Move Horizontal G Negative"   # 轴类把「左移」挂到 G
.\tools\bridge.ps1 "unbind Move Horizontal G Negative"   # 只撤 G 的负向
```

`rebind` / `unbind` 的第三段 `Positive|Negative` 只对轴类有意义，不写默认 `Positive`；同 action+key+pole 已存在时 `rebind` 直接跳过（`already exists`），带方向的 `unbind` 只删那一条。

三个坑：

1. **本版本 `ActionElementMap` 没有公开的 `elementMapId`**，`DeleteElementMap(int)` 拿不到 id。`unbind` 只能整组清空再按原 key/pole 重建其余键（条数、语义不变，id 重排）。
2. **Rewired 未初始化时调 `ReInput.players` 直接 NRE**（启动最初几百毫秒），`PlayerMaps()` 已整体 try/catch 当成「未就绪」，命令回 `NOT_FOUND`。
3. **提示条图标不会跟着变**：`ButtonGuide` 里那排 A/B 文案是本地化文本 + 贴图，改 map 之后键位提示仍是旧的。

**持久化**：`BepInEx\config\mmxr_keys.txt` 每行 `<Action> = <Key> <Pole> <Mod>`（`#` 注释，同一 Action 多行 = 整组键），插件在 `Update` 里每 0.5 秒试着套用，直到 `Player.controllers.maps` 可读，成功后写一次 `key overrides applied=N failed=...` 就不再重试。旧写法 `<Action> <Key>` 仍认（Positive + None），仓库内底本在 `keys\mmxr_keys.txt`。

- `savekeys`：面板改完键自动发，把当前 map 全量写盘（含 `pole` 与 `modifierKeyFlags`），重启后与退出前一致。
- `clearkeys`：删掉该文件。整体回预设 = `resetkeys` + `clearkeys`。
- `mod` 在快照里写作 `LeftShift, RightShift`（自带空格），解析必须取到行尾；早期按空格切字段会只读到 `LeftShift,` → 解析失败 → 方向键的 `⇧镜头 / ⇧瞄准` 被抹成 `None`。

### 默认快照与重置（defaults / resetkeys）

第一次读到 map 时（还没套覆盖）整份采样写到 `BepInEx\config\mmxr_keys_defaults.txt`，每行 `action=<id> name=<Action> key=<Key> pole=<Positive|Negative>`，当前快照 68 条；`defaults` 回吐它，`resetkeys [Action]` 按它重建（带 pole，所以轴的负向能回来）。

```
.\tools\bridge.ps1 "defaults"           # 看快照
.\tools\bridge.ps1 "resetkeys Walk"     # 单个恢复
.\tools\bridge.ps1 "resetkeys"          # 全部 41 action / 68 键
```

抓不到 maps 时**不置 `_keysApplied`**，下一帧再试——否则「config 不存在就提前 return」会让快照永远写不出来。

### 按键反馈（presses / 7392，v3.9.2 已移除）

> **当前状态：代码已删除。** `PressPort`、`PressFeedbackEnabled`、`ScanPresses`、`BuildPressSnapshot`、`StartPressServer`、`ServePress` 与 `presses` 命令都不在源码里了；`Update` 不再扫键，7392 不监听，7391 也不认 `presses`。要看当前按键只有 `keys`。

原实现：`Update` 每帧扫 `Input.GetKeyDown`（0–320），记「键名 + 时刻」；每 80 ms 生成一份快照，独立端口 **7392** 只读回它：

```
press key=W age=198
held=W
```

面板（KeyPanel）曾用后台线程 60 ms 拉一次做键帽闪烁。高频轮询必须走 7392：7391 是 `_inject` 单槽 + `_doneEvt` 单事件，两条连接并运动会互相顶掉（实测 `bindings` 回包被串成 `held=`）。


`Button_00` / `Button_01` 是**跨面板复用**的同一个对象：主菜单时两者都是「Confirm + B」，切到選擇語言后 `Button_00` 被改写成「Return + A」，繁中下又变成「確定」、日文下「決定」。所以动作不能在挂 hit 的时候固化，统一记 `guide_auto`，点击那一刻才读 `ButtonIcon` 里的字母：A → 取消，B → 确认，读不到字母再退回文案匹配（`ConfirmWords` / `CancelWords`）。日志会打 `guide auto: A(H) -> cancel` / `guide auto: B(J) -> confirm`。

实测（1280x720 一屏）：語言選擇面板点 A 中心 1140,656 → 退回標題選單；点 B 中心 1226,656 → 确认并应用语言。`ButtonGuide_Right` 下两个 hit 的中心会随分辨率缩放（1920 下 1635/1813 → 1280 下 1140/1226），坐标要用 `gbox` 现查，不能写死。

## 实测链路

一次命令队列走通三层：

```
click 960 878   -> Canvas/TitleMain/Title/StartPlate/MMXR_Hit
click 960 555   -> Canvas/TitleMain/Main/List/Option/MMXR_Hit
click 1810 984  -> Canvas/TitleMain/ButtonGuide_Right/Layout/Button_01/MMXR_GuideHit
                  cursor current: Option_Display/List/Setting_Resolution
```

即 PRESS ANY BUTTON → 主菜单 Options → Options 子菜单 Display → 点右下 Confirm 触发当前项确认，全程无需真实鼠标。
