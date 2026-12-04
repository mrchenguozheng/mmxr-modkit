# AgentBridge 通信协议 v1

进程内插件 `AgentBridge.dll` 与外部脚本之间的约定。传输走本机 TCP，内容有两种模式：**文本行**（手工调试、兼容旧脚本）与 **JSON**（结构化，推荐给自动化）。

## 1. 传输层

| 项 | 约定 |
|---|---|
| 监听地址 | `127.0.0.1:7391`（仅回环，不对外暴露）；`127.0.0.1:7392` 曾专供按键反馈，v3.9.2 连同服务代码一并删除 |
| 传输 | TCP，短连接：一个请求一条连接，回完即断 |
| 编码 | UTF-8，无 BOM |
| 帧结束 | 请求体末尾必须跟 `<<<END>>>`，插件收到该标记才开始执行 |
| 并发连接 | 最多 2 条同时在线（`MaxConn = 2`）。`accept` 之后要拿一个连接槽，等 2 秒还拿不到就关连接，日志 warn `tcp: 连接已满 2 条，拒收一条`；客户端只会读到 EOF |
| 并发请求 | 同一时刻只允许 1 条请求在途（`_inFlight`）。第二条在 `_busy` 上排队最多 15 秒，仍占用则回 `busy`；两人同时投递撞到窗口时回 `busy: another request in flight`，不会互相顶掉回包 |
| 单批超时 | 默认 120 秒，超时回 `timeout`（命令副作用可能已部分执行） |

`<<<END>>>` 是**帧分隔**而不是业务内容，JSON 模式与文本模式都必须带。

## 2. 模式判定

请求体（去掉 `<<<END>>>` 与首尾空白）第一个非空字符：

- `{` → JSON 模式，响应也是 JSON
- 其它 → 文本行模式，响应是纯文本（与旧行为一致）

JSON 模式不输出 `=== run ===` / `=== done ===` 这类横幅，`results` 只装命令本身的输出；`;` 不做换行替换，命令之间一律用 `commands` 数组分隔。

## 3. JSON 请求

```json
{
  "v": 1,
  "id": "caller-defined-任何字符串，原样回传",
  "timeout_ms": 120000,
  "commands": [
    { "cmd": "state" },
    { "cmd": "wait", "sec": 0.8 },
    { "cmd": "click", "x": 960, "y": 878 },
    { "cmd": "shot", "name": "after_click" }
  ]
}
```

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `v` | int | 否 | 期望协议版本，目前只有 `1`；缺省按 1 处理 |
| `id` | string | 否 | 原样回传，用于对齐请求与响应 |
| `timeout_ms` | int | 否 | 覆盖默认 120 秒超时 |
| `stream` | bool | 否 | `true` 时回包改成 NDJSON 事件流，见第 5.1 节 |
| `commands` | array | 是 | 顺序执行的命令列表，元素见第 4 节 |

命令按数组顺序串行执行；**单条失败不中断整批**，逐条带 `ok`。

## 4. 命令表

| `cmd` | JSON 字段 | 等价的文本写法 | 说明 |
|---|---|---|---|
| `shot` | `name` (string), `b64` (bool), `jpg` (bool), `png` (bool) | `shot <name>` | 截图到 `bridge\shots\<name>.png`（或 `.jpg`），`data` 回路径与尺寸；`b64` 见第 5.2 节 |
| `click` | `x`, `y` (int) | `click <x> <y>` | 屏幕像素坐标，左上原点；`data` 回命中的 UI 路径 |
| `cursor` | `dir` (string) | `cursor <dir>` | `up`/`down`/`left`/`right`/`decide`/`cancel`/`state`，驱动 `MenuCursor` |
| `state` | — | `state` | 当前光标、四向目标、可见提示条文案 |
| `panels` | — | `panels` | 带 `MenuCursorTarget` 的可见面板清单 |
| `rects` | — | `rects` | 每个可见 target 的屏幕中心与尺寸 |
| `gbox` | — | `gbox` | `ButtonGuide_Right` 下各按钮矩形 |
| `scene` | — | `scene` | 已加载场景与根对象 |
| `tree` | `name`, `max`, `prefix` | `tree <name> [max] [prefix]` | 层级 dump 到 `bridge\dumps\<name>.txt` |
| `ui` | `name`, `max`, `prefix` | `ui <name> [max] [prefix]` | 只 dump 带 UI 组件（Button/Image/TMP）的节点 |
| `sub` | `name`, `max`, `prefix` | `sub <name> [max] [prefix]` | `tree` 的别名 |
| `texts` | `name`, `prefix` | `texts <name> [prefix]` | 非空 TMP 文本 + 坐标 + 路径 |
| `tex` | `name` (string), `prefix` (string) | `tex <name> <pathPrefix>` | 把该子树下所有 `Image` 的 sprite 贴图落成 PNG 到 `bridge\dumps\<name>\`（走 RenderTexture，贴图不可读也能拿），并回贴图名/尺寸/`sprite.rect` |
| `find` | `kw` (string) | `find <kw>` | 名字模糊匹配，最多 800 条 || `invoke` | `type`, `method` | `invoke <Type> <Method>` | 反射调用；参数全为可选时按默认值补参 |
| `keys` | — | `keys` | 当前帧 `Input` 层哪些 KeyCode 按下/刚按下（`down=[] held=[]`） |
| `bindings` | — | `bindings` | 从 Rewired `UserData.keyboardMaps` dump 键盘绑定表（action ↔ 键位） |
| `rkeys` | — | `rkeys` | dump **运行时** keyboard map（`Player.controllers.maps.GetAllMaps(Keyboard)`），逐条输出 action / key / pole / enabled |
| `jkeys` | — | `jkeys` | dump 运行时 **joystick** map（`GetAllMaps(Joystick)`）；没插手柄时通常 `0 entries` |
| `jdev` | — | `jdev` | 列出当前连着的摇杆：`joysticks=N`，每个带 id / name / hw / axes / buttons，非零轴与按下的键一并输出 |
| `jmaps` | — | `jmaps` | dump `UserData.players[*].*joystickMaps` 模板（配置层，与设备无关）；元素为空说明 build 里没配手柄 action |
| `axes` | `name` 可空 | `axes` / `axes Horizontal Vertical` | 读 legacy `UnityEngine.Input.GetAxisRaw(name)`，不给参数时读 Horizontal / Vertical / Mouse X / Mouse Y / Fire1 / Jump |
| `cams` | — | `cams` | 列出场上所有 `Camera`：name / activeInHierarchy / enabled / depth / fov / pos / 是否 main |
| `debugbind` | `n` (int) | `debugbind <行号>` | dump 当前调试面板第 N 行的事件绑定：`OnDecide` / `OnCancel` / `OnFocus` 各自的目标对象与方法名；目标显示 `?` 即空引用 |
| `rebind` | `name`=Action 名、`text`=KeyCode，可选 `Positive`/`Negative` | `rebind <Action> <Key> [Positive\|Negative]` | 给 action **追加**一个键；若该键已被别的 action 占用会追加一行 `rebind conflict:`；同 action+key+pole 已存在时跳过并输出 `already exists` |
| `unbind` | `name`=Action 名、`text`=KeyCode，可选 `Positive`/`Negative` | `unbind <Action> <Key> [Positive\|Negative]` | 删掉 action 上的某个键（该版本 `ActionElementMap` 无公开 `elementMapId`，实现为整组删+重建其余键；重建保留原 `pole` 与 `modifierKeyFlags`）。带方向时只删该方向那一条 |
| `setkey` | `name`=Action 名、`text`=KeyCode | `setkey <Action> <Key>` | **覆盖**语义：清空该 action 全部键，只挂这一个 |
| `defaults` | — | `defaults` | 回吐游戏默认键位快照（首次运行时自动采样写入 `mmxr_keys_defaults.txt`） |
| `resetkeys` | `text`=Action 名，可空 | `resetkeys` / `resetkeys <Action>` | 按默认快照重建键位（可恢复轴的正负方向）；不带参数 = 全部 41 个 action |
| `resetkey` | `text`=KeyCode | `resetkey <Key>` | **只恢复这一个键**：按快照补回该键应有的 action，删掉该键上快照里没有的绑定；其它键（含 `modifierKeyFlags`）原样不动 |
| `savekeys` | — | `savekeys` | 把当前运行时键盘 map **全量**写进 `mmxr_keys.txt`（`<Action> = <Key> <Pole> <Mod>`），重启后照此重建 |
| `clearkeys` | — | `clearkeys` | 删掉 `mmxr_keys.txt`，下次启动不再套用任何自定义键位 |
| `wait` | `sec` (float) | `wait <sec>` | 批次内等待，用于避开点击防抖锁 |
| `say` | `text` (string) | `say <text>` | 打标记，原样进 `text` |

`name` 缺省时由 `cmd` 决定（`tree`→`tree`、`ui`→`ui`、`texts`→`texts`）。

## 5. JSON 响应

```json
{
  "v": 1,
  "id": "caller-defined",
  "ok": true,
  "elapsed_ms": 412,
  "results": [
    { "cmd": "state", "ok": true, "text": "cursor current: ...", "data": null },
    { "cmd": "click", "ok": true, "text": "click 960,878 -> ...(2 hits)", "data": { "path": "Canvas/TitleMain/Title/StartPlate/MMXR_Hit", "hit_count": 2 } },
    { "cmd": "shot",  "ok": true, "text": "shot ...(1280x720)", "data": { "path": "C:\\...\\shots\\after_click.png", "width": 1280, "height": 720 } }
  ],
  "error": null
}
```

| 字段 | 类型 | 说明 |
|---|---|---|
| `v` | int | 固定 `1` |
| `id` | string \| null | 请求里的 `id` 原样回传 |
| `ok` | bool | 整批是否全部成功（任一条 `ok=false` 则本批 `false`） |
| `elapsed_ms` | int | 从执行开始到回包的毫秒数 |
| `results` | array | 与请求 `commands` 一一对应，顺序一致 |
| `error` | object \| null | 整批级错误（`busy`/`timeout`/`bad_request`），此时 `results` 可能为空 |

单个 result：

| 字段 | 类型 | 说明 |
|---|---|---|
| `cmd` | string | 请求里的命令名 |
| `ok` | bool | 该条是否执行成功 |
| `text` | string | 与文本模式完全一致的输出行，便于人读与日志对齐 |
| `data` | object \| null | 结构化结果，目前只有 `shot` 与 `click` 提供，其余为 `null` |
| `error` | object \| null | 失败时为 `{ "code": "...", "message": "..." }` |

`data` 结构：

| 命令 | `data` |
|---|---|
| `shot` | `{ "path": string, "width": int, "height": int }`；`b64:true` 时再加 `img_b64` 与 `mime` |
| `click` | `{ "path": string, "hit_count": int }`；没有命中时 `ok=false`、`code=NO_HIT` |

### 5.1 流式模式（`stream: true`）

整批等待的毛病是：一批里只要有 `wait`，前面几条的结果也要等到最后才拿到。加 `"stream": true` 后回包变成 **NDJSON**（一行一个事件），每条命令跑完立刻推出去。

```
{"ev":"begin","v":1,"id":"s1","count":4}
{"ev":"result","i":0,"cmd":"state","ok":true,"text":"...","data":null,"error":null}
{"ev":"result","i":1,"cmd":"wait","ok":true,"text":"wait done","data":null,"error":null}
{"ev":"result","i":2,"cmd":"shot","ok":true,"text":"...","data":{...},"error":null}
{"ev":"end","ok":true,"elapsed_ms":2162,"count":4}
```

| 事件 | 字段 |
|---|---|
| `begin` | `v`、`id`、`count`（本批命令数） |
| `result` | 与整批响应里的单个 result 完全同构，额外加 `i`（序号，从 0 起） |
| `end` | `ok`（整批结果）、`elapsed_ms`、`count`（实际执行条数）、`aborted`（客户端提前断开时出现） |

- 客户端可以读到想要的 `end` 就关连接。
- 客户端中途断开后，服务端在下一次写事件时（用非阻塞 `Poll` 探 FIN）发现断链，**立即中止剩余命令**，未开始的不再执行。
- `wait` 只产生 `wait done` 这一条结果，等待期间不会有心跳事件；这段时间内客户端读不到东西是正常的。
- 超时：服务端补一行 `{"ev":"end","ok":false,"error":{"code":"TIMEOUT",...}}`。
- 流式与文本模式无关，文本模式没有流式。

### 5.2 截图内嵌（`b64: true`）

```
{"cmd":"shot","name":"now","b64":true}
```

`data` 里会多出 `img_b64`（base64）与 `mime`：

```json
{"path":"...\\shots\\now.jpg","width":1280,"height":720,
 "img_b64":"/9j/4AAQ...","mime":"image/jpeg"}
```

- `b64:true` 时默认出 **jpeg（质量 85）**，1280x720 实测约 190 KB（base64 后 250 KB）；PNG 同尺寸实测 1.56 MB（base64 后 2.08 MB），所以内嵌默认不用 PNG。
- 要 PNG 就显式加 `"png":true`；单独要 jpeg 文件（不内嵌）用 `"jpg":true`，落盘后缀随之变成 `.jpg`。
- 文件仍然照常落盘，`img_b64` 只是把同一份数据再塞进回包。

### 5.3 运行时改键（`rebind` / `unbind` / `setkey`）

三条命令改的都是 **Rewired 运行时 map**，不是 `UserData` 资产，进程退出即失效。

```
rebind Decide F              # 追加：Decide 现在是 J + F
unbind Decide F              # 撤掉单键：回到 J
setkey Decide F              # 覆盖：Decide 只剩 F

rebind Move Horizontal G Negative   # 轴类：把「左移」挂到 G（不写第三段默认 Positive）
unbind Move Horizontal G Negative   # 只撤 G 上的负向，A / ← 等其它负向绑定不动
```

- 第三段 `Positive|Negative` 只对轴类（Rewired `Axis`）有意义；按钮类写了也会照建，但取值恒定，等于没写。
- 目标永远作用于 `GetAllMaps(ControllerType.Keyboard)` 返回的全部 map（本作实测只有 1 个，`categoryId=0`、`layoutId=0`，68 条绑定）。
- `rebind` 不会自动去冲突：键已被别的 action 占着时只追加一行 `rebind conflict: <Key> also bound to action=3 action=9`，绑不绑由调用方决定。同一个 action + key + pole 已经存在时直接跳过，输出 `already exists`（避免 Rewired 里出现两条一样的映射）。
- 本版本 `Rewired.ActionElementMap` 没有公开的 `elementMapId`，所以 `unbind` 无法精确删单条 —— 实现是「先 `DeleteElementMapsWithAction` 清空该 action，再把除目标键外的其余键按原 key/pole/`modifierKeyFlags` 重建」，条数与语义不变，`elementMapId` 会重新分配。带 `pole` 时只跳过多出来的那一条（`keyCode == Key && axisContribution == pole`），其余方向照旧重建。修饰键必须照抄原值，否则方向键上的 `⇧镜头/⇧瞄准` 会被抹成无修饰。
- 附带副作用：`ButtonGuide` 那排提示条图标是文本/贴图，不会跟着 map 变。

**持久化**：把覆盖表写到 `BepInEx\config\mmxr_keys.txt`，插件启动后等 Rewired 就绪（`Player.controllers.maps` 可读）再自动逐行套用一次，语义同 `setkey`。

```
# 每行： <Action> = <KeyCode> <Positive|Negative> <修饰键，多个用 + 连>
# 同一 Action 多行 = 该功能的整组键（先清空再按这些行重建）
Move Vertical = W Positive None
Move Vertical = S Negative None
Camera Vertical = UpArrow Positive LeftShift+RightShift
```

旧写法 `Decide F`（两个词、无方向）仍然认，按 `Positive + None` 处理。`mod` 允许带空格（`LeftShift, RightShift`），解析时取到行尾。

- `savekeys`：把**当前运行时 map 全量**写成上面的格式（含方向与 `modifierKeyFlags`）。键位面板每次改键后都会发这条，所以重启后与退出前一致。
- `clearkeys`：删掉 `mmxr_keys.txt`。要「整体回游戏预设」必须 `resetkeys` + `clearkeys` 两步：只 reset 不删文件，下次启动又会被文件覆盖回去。

日志会打 `key overrides applied=N failed=...`，失败原因逐条列出（`action not found` / `unknown KeyCode` / `badmod`）。

### 5.4 重置为游戏默认（`defaults` / `resetkeys` / `resetkey`）

插件第一次能读到 Rewired map（此时还没套用任何覆盖）时，会把整份 map 采样写到 `BepInEx\config\mmxr_keys_defaults.txt` —— 那就是游戏默认键位，含 `pole` 方向与 `mod`（方向键的 `LeftShift, RightShift` 就是从这里来的）。

```
action=3 name=Move Vertical key=UpArrow pole=Positive mod=None
action=1 name=Camera Vertical key=UpArrow pole=Positive mod=LeftShift, RightShift
```

`defaults` 原样回吐这份快照；`resetkeys` 按它重建：

```
resetkeys               # 清空全部 41 个 action，按默认重挂 68 条
resetkeys Walk          # 只重置 Walk → P + Keypad9
```

```
resetkeys: 41 action(s) cleared, 67 key(s) restored
```

`resetkey <Key>` 是单键版本，只动这一个键：

```
resetkey UpArrow        # 这个键回到「移动/光标/⇧镜头/⇧瞄准」四个默认绑定
```

```
resetkey UpArrow: 4 action(s) rebuilt, 8 binding(s) on this key
```

要点：

- 重建用 `CreateElementMap(actionId, pole, key, modifier)`，所以轴类能恢复 `Negative` 那一侧，不会只剩正向。
- `resetkey` 的实现：对该键涉及的每个 action，先读它当前全部绑定（key / pole / `modifierKeyFlags`），滤掉目标键，再把快照里该 action 在目标键上的绑定补回去，最后整组删+重建。**别的键连同修饰键原样保留**，所以不会像 `resetkeys <Action>` 那样把 `Camera Vertical` 在 `↓`/`Keypad8` 上的 Shift 抹掉。
- 不带参数的 `resetkeys` 会先清空**全部** action（包括 `DEBUG_HIGH_SPEED` / `CameraReCenter` 这类一个键都没有的），因此用户后加的键也会一并消失。单键改动用 `resetkey`。
- 快照只在文件不存在时生成。想重新采样（比如游戏版本变了），删掉 `mmxr_keys_defaults.txt` 再启动一次游戏。
- 重置不会自动改 `mmxr_keys.txt`；要连配置一起清，由调用方处理（键位面板点「重置为默认」时会顺手清空覆盖表）。

### 5.5 按键反馈（独立端口 7392，v3.9.2 已移除）

> **当前状态：不存在。** `PressPort`、`PressFeedbackEnabled`、`ScanPresses`、`BuildPressSnapshot`、`StartPressServer`、`ServePress` 和 `presses` 命令已从源码删除，7392 不监听（连上去是 connection refused），7391 上也不再接受 `presses`。要按键状态只能用 `keys`（单帧）。

原实现（仅留档）：高频只读的「游戏里按了什么键」不走 7391，单独开 `127.0.0.1:7392`：

| 项 | 约定 |
|---|---|
| 请求 | 内容随意（面板发 `presses`），只要带 `<<<END>>>` |
| 响应 | 一份只读快照 + `<<<END>>>`，不看 `_busy`、不占命令通道 |

```
press key=W age=198
held=W
```

- 插件主线程每帧扫 `Input.GetKeyDown`（KeyCode 0–320：字母、数字、F1–F15、方向键、小键盘），记下按下时刻；每 80 ms 生成一份快照字符串，后台线程只读这份字符串。
- `press` 行保留 1.2 秒内的按键，`age` 是「按下已过多少毫秒」；`held` 是当前按住的键（逗号分隔）。
- 为什么当时必须分端口：7391 用 `_inject` 单槽 + `_doneEvt` 单事件投递，两条连接并发时会互相顶掉——实测 `bindings` 被高频 `presses` 覆盖，回包串成了 `held=`。
- 现在那个根因也补上了：`_inFlight` 让同一时刻只有一条请求在途，`MaxConn=2` 让第三条连接直接断，所以不会再出现两个客户端互抢单槽。

## 6. 错误码

| `code` | 出现位置 | 含义 |
|---|---|---|
| `BAD_REQUEST` | 整批 `error` | JSON 解析失败或缺 `commands` |
| `BUSY` | 整批 `error` | 上一批还没跑完，等待 15 秒后仍占用 |
| `TIMEOUT` | 整批 `error` | 超过 `timeout_ms`（默认 120 秒） |
| `UNKNOWN_CMD` | 单条 `error` | 命令名不在第 4 节表里 |
| `BAD_ARGS` | 单条 `error` | 参数缺失或类型不对（如 `click` 少坐标） |
| `NO_HIT` | 单条 `error` | `click` 没有命中任何 UI |
| `NOT_FOUND` | 单条 `error` | `invoke` 找不到类型/方法/实例，或 dump 找不到节点 |
| `EXCEPTION` | 单条 `error` | 执行过程中抛异常，`message` 带类型名 |

## 7. 版本与兼容

- `v` 目前只有 `1`；服务端忽略未知字段，客户端应容忍响应里出现新字段。
- 新增命令只加新 `cmd`，不改已有语义。
- `text` 字段保持与文本模式逐字一致，因此文本模式的解析脚本可以直接沿用。
- 文本模式继续受支持，不会因为 JSON 化而改变。

## 8. 客户端示例

PowerShell（内置客户端脚本，`-Json` 走 JSON 模式，`-Stream` 逐行打印事件）：

```
PS> .\tools\bridge.ps1 -Json '{"commands":[{"cmd":"state"},{"cmd":"shot","name":"a"}]}'
PS> .\tools\bridge.ps1 -Stream '{"stream":true,"commands":[{"cmd":"state"},{"cmd":"wait","sec":2},{"cmd":"shot","name":"a"}]}'
```

等价的最小客户端：

```powershell
$c = New-Object Net.Sockets.TcpClient('127.0.0.1', 7391)
$s = $c.GetStream()
$b = [Text.Encoding]::UTF8.GetBytes($json + "`n<<<END>>>")
$s.Write($b, 0, $b.Length)
# 读到对端关闭为止，整段就是响应 JSON
```
