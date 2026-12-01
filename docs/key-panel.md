# 键位面板（KeyPanel）v4.0.0 — 3 槽键帽 + 全局字号 + 方向拆分 + 可选方向 + 存盘 / 恢复预设 + 适用对象 + 固定槽序 + 未绑定提示 + 调试导航

游戏外的 WinForms 窗口，连 `AgentBridge` 的 7391 端口读键位/改键（`bindings` / `rkeys` / `rebind` / `unbind` / `resetkey` / `savekeys` / `clearkeys`）。7392 按键快照端口已在 v3.9.2 整段删除（详见「按键动态反馈」节）。

窗口宽度 = 屏幕物理宽（`GetSystemMetrics(0)` 与 `Screen.Bounds` 取大），高度按 7 行键帽自然推算，贴在工作区左上角。2560×1440 上默认 140% 字号时是 2560×1346 客户区，7 行键帽全部可见；屏幕比这矮就压高度，宽度不动。窗口是普通窗口，**不置顶**。

## 启动

```
C:\My\Modding Projects\Metal Max Xeno Reborn Modding\tools\KeyPanel.exe
```

游戏得先起（7391 在线），否则右上角状态显示「未连接」，之后每 4 秒自动重试。

## 数据刷新策略

不轮询键位，只有两个时机读一次游戏：启动连上时、点「刷新」。

## 顶部

按钮从左到右排在右侧：「A-」「140%」「A+」「未绑定 N」「刷新」「恢复预设」「切回游戏」。最右是「切回游戏」把游戏窗口拉回前台，「刷新」重读一次键位，**「恢复预设」把全部键位还原成游戏预设并删掉自定义存盘**（v3.8），**「未绑定 N」点开列出没有任何键的功能**（v3.9.1），中间的百分比标签显示当前字号。左上是标题 + 「41 个 Action / 68 个键」计数，连接状态文字右对齐贴在 A- 左边。

底部两行：状态行（悬停时按 `[1] [2] [3]` 列出该键的槽，并提示「左键改功能 / 右键恢复默认」；空闲显示说明）、说明行（颜色/＋/⇧ 图例）。

## 调试导航（v3.9.4，v4.0.0 起唯一的调试入口）

底栏右侧一个「调试导航」按钮（原本旁边的「调试面板」热键窗在 v4.0.0 整体删除），开的是独立小窗 `DebugNavForm` —— **全程不开游戏键盘**，只点鼠标：

| 区域 | 内容 | 发什么命令 |
| --- | --- | --- |
| 左两列 | 20 个面板（`#index` + 19 个 `DebugXxxMenu`） | `debugmenu <面板>` |
| ↑ / ← ↓ → | 走光标 | `nav up/down/left/right` |
| 确认 / 取消 | 等价手柄 A / B | `nav decide` / `nav cancel` |
| 进入 / 返回 | 进子列表 / 退回上级 | `nav into` / `nav back` |
| 索引 / tab◀ tab▶ | 开总索引、在索引里前后切 tab | `debugmenu index` / `debugtab prev|next` |
| 全部关闭 / 刷新 | 收整根、重读光标位置 | `debugmenu` / `nav state` |

底部状态行显示当前光标，路径只留末两段（`…/PcMasterList/DebugMenuItem(Clone)`），没目标时变橙色。

和游戏内热键的关系：v4.0.0 起插件**不再绑任何游戏内热键**（F3–F12 那套连同 `mmxr_debugkeys.txt` 一起删了）。原来的毛病有两层——面板打开时光标还指着正式菜单，方向键/确认两边同时生效；更根本的是 F 键走 `Input`，调试面板和玩家菜单共用同一份输入，怎么修都有窗口期。现在整条路径不碰 `Input`：开面板发 `debugmenu`，走光标发 `nav`（直接调 `MenuCursor` 的 `Move` / 事件），插件侧 `Show()` 还会 `FocusPanel` 把光标搬进面板第一项。

截图核对：`KeyPanel.exe --shot out.png --debugnav` 打开导航窗；`--navpick Party` 顺带模拟点「パーティ編成」那个按钮（走真实 Click 处理）。

## 全局字号（v3.3）

所有文字只有一个来源：`Ui` 静态类（`src\KeyPanel\KeyPanel.cs` 顶部）。

| 项 | 值 |
| --- | --- |
| 基准档位 | `HeadPx=19`（标题）/ `BodyPx=16`（状态行、列表、按钮）/ `SmallPx=13`（说明行、连接状态）|
| 缩放系数 | `K = scale / 100`，语义档位统一乘 K |
| 默认 | `scale=140` |
| 范围 | 80 ~ 220，步进 10 |
| 存放 | `bridge\panel.ini` 的 `scale=<int>`，启动时 `Ui.Load()` 读，改一次就落盘 |

- `Ui.P(px)` 用于所有尺寸与坐标，`Ui.F(px, style)` / `Ui.Body()` / `Ui.Small()` / `Ui.Head()` 用于所有字体——界面里没有第二处硬编码字号。
- 点「A+」/「A-」：`NudgeFont` → `ApplyFonts()`（全部控件字体重建）→ 按 `NeedHeight(宽)` 重设 `ClientSize` → `LayoutAll()` 重排 → `KeyboardView.ForceFonts()` 立即重算键帽字号 → 状态行提示并存盘。高度到工作区上限就不再长（`NeedHeight` 里 clamp），再往上只在键帽内部放大。
- 键帽字号在主字号基础上另加两道顶：副字 ≤ `keyH×0.19`、主字 ≤ `keyH×0.30`，避免 200% 时溢出键帽。
- 未用键（小方块）只写键名，测量超宽时依次退到 `0.78×` / `0.62×` 两档小字号，保证 `PageDown`、`Shift` 这类长名字不被省略号切掉。
- 「选择功能」弹窗不缩放地跟着走：窗口 `640×760`、列表行高 `Ui.P(30)`、按钮 `Ui.P(34)` 全部按 K。标题栏是**自绘**的（`FormBorderStyle.None` + `OnPaint` 画 `Ui.P(46)` 高的标题条），因为系统 caption 用的是固定小字、和面板字号无法统一；标题条上按住左键可拖动（`ReleaseCapture` + `WM_NCLBUTTONDOWN/HTCAPTION`），右上角是自绘 `×` 关闭按钮，Esc 同样关闭。

## 仿键盘

7 行 18 单位宽：Esc + F1–F13 + PrtSc/ScrLk/Pause；数字行 + 退格；Tab + QWERTY + `[ ] \`；Caps + ASDF + `; '` + 回车；Shift + ZXCVBNM + `, . /`；Ctrl/Alt/空格/Alt/Ctrl/Menu；方向键 + Home/End/PgUp/PgDn/Ins/Del。右侧小键盘 7/8/9、4/5/6、1/2/3、0（宽 3 单位）。

`PadX=14 / PadY=12 / Gap=4 / Units=18`，键高 = min(可用行高, 单位宽×1.15)，垂直居中；命中与绘制共用同一套 `KeyCap.Box`。

**键帽尺寸**（v3.4 起一律等大，不再按「有没有绑功能」缩放）：

- 每个键帽严格按物理键盘的 `W`（单位数）占位，行高统一 `_keyH`——同一排的 1 单位键尺寸完全相同，整块键盘横平竖直。
- 大键（Tab 1.5 / Caps 1.75 / 退格 2 / 回车 2.25 / 左右 Shift 2.25 与 1.75 / 空格 6.5 / 小键盘 0 = 3）保留物理比例，这是唯一与 1 单位键不同的地方。
- 没绑功能的键照样满格，只写键名（居中大字）；绑了功能的分「键名区 + 3 槽」。
- 每个键的功能短名**一行一个**写清楚（`⇧镜头` / `⇧瞄准` / `移动` / `光标` 四行就四行）；键帽装不下就把最后一行缩成 `+n`。
- 字号随键帽自动、再乘全局系数 `Ui.K`：主字 `clamp(keyH×0.235, 17, 34) × K`，副字 `clamp(keyH×0.130, 12, 19) × K`，并各加一道顶（副字 ≤ `keyH×0.19`、主字 ≤ `keyH×0.30`）免得放大后溢出键帽。

**跟随窗口缩放**：`KeyPanelForm.OnResize` → `LayoutAll()` 重排顶栏/键盘/状态行；`KeyboardView.OnResize` → `Recalc()` 按新宽高重算单位宽、键高、字号与每键文字行数。窗口可自由拖拽，键盘始终铺满剩余空间。

## 3 槽改键（v3.2）

一个键帽内部分成「键名 + 3 条等高槽带」：槽 = 该键上的 Action，**带方向的轴类动作排在前面**（v3.7，其余保持 `rkeys` 原顺序），空槽画 `＋`。这样 A 键第一块是「左移」、第二块才是「光标←」，方向一眼能看到。

- **左键点某块** → 弹 `ActionPickerForm`（自绘大字标题栏、搜索框、按功能分组排序的 Action 列表、`现在` 标记）。选中即 `unbind <旧Action> <Key> <旧pole>` + `rebind <新Action> <Key> <pole>`；点「清空这块」只做 `unbind`。轴类动作要选具体方向，见下面「指定方向（v3.7）」。旧插件不认第三段参数时自动退回两参数的老命令。
- **右键点某块** → 确认后 `resetkey <Key>`：只把这个键按默认快照重建（其它键的绑定和 `modifierKeyFlags` 原样保留）。旧插件没有这条命令时自动退化成 `resetkeys <Action>`（会重排该功能的所有键）。
- 同一个 Action 已经在该键上时拒绝重复添加；一个键超过 3 个 Action（例如方向键 4 个）时，只有前 3 个进槽，状态行标注「第 4 个，不在槽里」。
- 命中判定 `SlotAt(c,p)`：键名区返回 `-1`（不触发），空键整块可点。

**坐标注意**：`PostMessage` 的 `lParam` 会被系统按调用进程的 DPI 感知做虚拟化。PowerShell（DPI-unaware）向面板发点击时，坐标要按物理值 ÷ 1.5 传；面板自身收到的仍是物理像素。

键帽染色：

- **每条槽 = 该槽 Action 所属功能组的颜色**（9 组：移动 / 光标 / 镜头·瞄准 / 确认·取消 / 菜单 / 载具 / 战斗 / 调试 / 其他），底色是该色的 24% 暗调、边框 55%。
- **一个键被多组共用**：三条槽各染各的组色（不再有旧的分段色条）。
- **空槽**：暗灰 `38,38,43` + `＋`，点它就能加功能。
- **没有任何 Action 用到的键**：暗灰、只写键名（尺寸和有功能的键一样大）。
- **悬停**：该槽底色提亮、描金色边，状态行列出整个键的清单。

**同功能联动（v3.6：连方向一起比）**：鼠标停在某一块上时，别的键上同一个 Action **同一个方向**的块才会亮——

- 那个 Action 在那个键上、方向相同、也排进了槽 → **那一块**同时提亮＋金边（比鼠标所指的略淡：混白 18% vs 30%，边框 1px vs 2px）。
- 那个 Action 在那个键上、方向相同、但排不进前 3 个槽（方向键就是 4 个 Action）→ **整块键帽**描 2.4px 金边并轻微提亮，等于告诉「这个键也干这个功能，只是没块位显示」。

停在 `W` 的「上移」时，`↑` 的「上移」块和 `↑` 键一起亮，`S` / `↓` 的「下移」**不亮**——上移和下移算两个功能。

键帽文字：键名区在最上面一行，三条槽各写自己的功能名（v3.6 起轴类动作连方向一起写），装不下就依次退到 0.78× / 0.62× 小字号，不给省略号。

### 方向拆分（v3.6）

原来是「上下移动」四个字贴在一个键上，看不出这个键是往上还是往下。现在按 `rkeys` 每行的 `pole=` 分开写：

| Action | Positive（正向） | Negative（负向） | 说明 |
| --- | --- | --- | --- |
| `Move Vertical` | `上移` | `下移` | W / ↑ 是上移，S / ↓ 是下移 |
| `Move Horizontal` | `右移` | `左移` | D / → 右移，A / ← 左移 |
| `Camera Vertical` | `镜头上` | `镜头下` | 小键盘 8 / 2 同 |
| `Camera Horizontal` | `镜头左` | `镜头右` | ← 是正向左转，→ 是负向右转，**和移动的左右定义相反** |
| `Aim Vertical` | `瞄准上` | `瞄准下` | Shift + ↑ / ↓ |
| `Aim Horizontal` | `瞄准左` | `瞄准右` | Shift + ← / → |

成对的按钮类动作本来就有各自的名字，用短名表区分：`光标↑/↓/←/→`、`镜头拉近/拉远`、`炮塔左转/右转`、`上一页/下一页`、`载具加速/刹车`。

**选择器条目（v3.6 重做，v3.7 轴类两行，v3.8 加适用对象）**：一行四列，左到右是功能名（中文）、一句话说明（这个功能在游戏里干什么）、**适用对象**、类型栏。轴类动作拆成「正向」「负向」两行，功能名直接写具体方向（`左移` / `右移`、`上移` / `下移`、`镜头左` / `镜头右`…），类型栏写「轴 · 正向」或「轴 · 负向」；按钮类仍是「按钮」。互斥项整行压暗，类型栏换成红字「⛔ 与第 N 块冲突」并禁止确定。标题行右侧写「现在：左移」，当前那一行行首加绿边。中文名、说明、对象、英文 Action 名都能被搜索框匹配（搜「战车」「摄像机」会滤出该组）。

| 列 | 内容示例 |
| --- | --- |
| 功能名 | `右移`、`左移`、`上移`、`下移`、`光标↑`、`确认(键盘)`、`镜头回中(旧)` |
| 说明 | `角色左右平移的轴`、`菜单里往上移一格`、`瞄准时把镜头推近` |
| 适用对象 | `人`、`人 · 菜单`、`人 · 战车`、`战车`、`菜单`、`系统`、`摄像机` |
| 类型 | `轴 · 正向`、`轴 · 负向`、`按钮`、`⛔ 与第 2 块冲突` |

适用对象的划分（`Palette.ActorOf`）：

| 对象 | Action |
| --- | --- |
| 人 | `Move Vertical`、`Move Horizontal`、`Walk`、`Crouch`、`Interact`、`Runaway` |
| 人 · 菜单 | `Decide`、`Keyboard Decide`、`Cancel`、`Keyboard Cancel`（对话里是确认，菜单里也是确认） |
| 人 · 战车 | `RideMenu`（上车 / 下车，人和车都算） |
| 战车 | `Vehicle Accel`、`Vehicle Brake`、`Turret Rotate L`、`Turret Rotate R` |
| 菜单 | `Cursor Up/Down/Left/Right`、`MainTab Prev/Next`、`Menu`、`ActionMenu`、`ActionMenuInformation`、`Function1`、`Function2`、`CharaChange` |
| 系统 | `OpenMainMenu`、`OpenSystemMenu`、`DebugMenu`、`DebugLog`、`DEBUG_HIGH_SPEED`、`OnDebug` |
| 摄像机 | `Camera Vertical/Horizontal`、`Camera Recenter`、`CameraReCenter`、`Aim Vertical/Horizontal`、`Aim ZoomIn`、`Aim ZoomOut` |

### 指定方向（v3.7）

以前插件 `rebind` 只会绑 `Positive`，所以面板最多只能把「上移 / 右移」搬到别的键，「下移 / 左移」搬不动。现在：

- 插件 `rebind <Action> <Key> [Positive|Negative]`、`unbind <Action> <Key> [Positive|Negative]` 都接受第三段方向；不写默认 `Positive`。
- 面板选择器把轴类动作拆成两行，点哪行就绑哪个方向，槽上写的也是那个方向的名字。
- 带方向的 `unbind` 只删「这个键 + 这个方向」那一条，同一 Action 在别处的绑定原样保留。

注意 `Camera Horizontal` / `Aim Horizontal` 的正负和移动的左右是**反的**：正向是左转，负向是右转（小键盘 4 / 6 同理）。所以「左移」在 A、`↑` 键上；「镜头左」在 ← 键上是 Positive。

方向键这种 4 个 Action 的键，槽位只放前 3 个，但同一 Action 的两个方向**不会同键共存**（互斥拦截）。

### 存盘与恢复（v3.8）

运行时改键只在当前游戏进程有效，重启就没了。v3.8 起：

- **改完自动存盘**：每次 `rebind` / `unbind` / 清空 / 单键恢复之后，面板自动发 `savekeys`，插件把当前运行时 map **全量**写进 `BepInEx\config\mmxr_keys.txt`（含方向 `Positive/Negative` 和 `Shift` 修饰键）。下次启动游戏时插件照这份文件重建，键位与退出前一模一样。
- **「恢复预设」按钮**（右上，`↑` 字号按钮左边）：确认后先 `resetkeys`（按首次运行采样的默认快照重建全部 41 个 Action），再 `clearkeys`（删掉 `mmxr_keys.txt`）。两步都做完才算回到游戏预设——只 reset 不删文件的话，下次启动又被文件覆盖回去。
- **右键某块**：`resetkey <Key>` 只把这个键恢复成默认，然后同样自动存盘。其它键（包括方向键上的 `Shift` 修饰）不动。

文件格式（面板不给人手改的余地，但留着方便排查）：

```
# <Action> = <KeyCode> <Positive|Negative> <修饰键，多个用 + 连>
Move Vertical = W Positive None
Move Vertical = S Negative None
Camera Vertical = UpArrow Positive LeftShift+RightShift
```

同一 Action 多行 = 该功能的整组键，重放时**先清空该 Action 再一次挂上**，所以改不出重复绑定。旧格式 `Decide F`（只有两个词、无方向）仍然认，按 `Positive + None` 处理。

`resetkey` 那套重建逻辑顺带修掉一个老 bug：`mmxr_keys_defaults.txt` 里 `mod=LeftShift, RightShift` 自带空格，原来按空格切字段只吃到 `LeftShift,` → `Enum.Parse` 失败 → 一律回落 `None`，于是 `resetkeys` / `resetkey` 会把方向键上的 `⇧镜头 / ⇧瞄准` 抹成无修饰。现在 mod 取到行尾，恢复后仍是 `mod=LeftShift, RightShift`。

### 槽位顺序固定（v3.9）

同一键上放多块时，位置不再依赖 `rkeys` 的返回顺序（`resetkeys` 先清空 41 个 Action 再按默认快照重建，返回顺序会变，老版面板于是整屏重排）。现在由 `Palette.SlotRanks` 一张固定优先级表决定，同分再用 Action 名字典序兜底，结果完全确定：

```
移动 0–3 → 摄像机 4–5 → 瞄准 8–9 → 光标 12–15 → 确认 20 → 取消 24
→ 交互 28 → 切页 34 → 镜头缩放 40 → 炮塔 44 → 载具 48 → 上下车 52
→ 功能键 60 → 行动菜单 64 → 菜单开关 68 → 换人/蹲/逃跑 72
→ 镜头回中 80 → 调试 90 …
```

没进表的 Action 一律 rank=200，按名字排。效果：`恢复预设`、重启、刷新之后，A 上永远是「左移、光标←」，↑ 上永远是「上移、镜头↑、瞄准↑」，位置不会跳。

### 未绑定功能提示（v3.9.1）

面板读的是插件 `bindings`（41 个 Action 全量）＋ `rkeys`（有键的那些），两者差集就是「一个键都没挂」的功能。当前这份键位表里剩 2 个：`高速移动`（DEBUG_HIGH_SPEED）、`镜头回中(旧)`（CameraReCenter，和 61 号 Camera Recenter 是两个 action，61 号才有 R 键）。`蹲下`（Crouch）落在 N、`菜单`（Menu）落在 M，这两个是游戏自身给的默认键，插件重启重放后仍在。

- 右上按钮常显「未绑定 N」：N>0 时橙字可点，N=0 时灰掉禁用；每次 `Reload` 后重算。
- 点开是一张清单：每行「中文短名 · 适用对象」，下一行小字写说明；`高速移动` 那行额外标红「游戏代码里没有消费方，绑了也不生效」（见 `action-audit.md`）。
- 怎么绑：关掉清单 → 在键盘上点某个键的「＋」空槽 → 选择器里挑这个功能。
- 顺手提醒：面板画的是**标准 104 键**，笔记本 / 小配列上没有 Home/End/PgUp 那一排时，绑在那些键上的功能等于按不到。默认键位现在不再依赖那一排：`OnDebug` 独占 `F2`（v3.9.1 曾经 `End`+`F2` 并存，v3.9.2 按要求删掉 `End` 分支，不保留旧键盘的兜底），`Runaway` 只有 `H`。

### 互斥不许同键（v3.6）

点槽选功能时，如果新选的功能和这个键上已有的某一块互斥（方向相反，或一确认一取消），直接拒绝并说明是哪一块：

```
不行：这块要放的「下移」和这个键上第 1 块的「上移」是互斥的。
方向相反或一确认一取消的功能不能放在同一个键上，先把那一块清掉或换成别的。
```

判定的互斥关系：`Cursor Up ↔ Cursor Down`、`Cursor Left ↔ Cursor Right`、`Aim ZoomIn ↔ Aim ZoomOut`、`Turret Rotate L ↔ Turret Rotate R`、`MainTab Prev ↔ MainTab Next`、`Vehicle Accel ↔ Vehicle Brake`，以及**确认/取消两组两两互斥**（`Decide`、`Keyboard Decide` 都算确认，`Cancel`、`Keyboard Cancel` 都算取消）。同一个轴 Action 的正负本来就不可能共存于一个键（插件按 action 去重，面板也有「这个键上已经有它了」的拦截），所以再加的只是这一层按钮类方向的互斥。游戏默认键位本身满足这条：K / Keypad1 是 `下一页 + 镜头拉远 + 炮塔左转`，L / Keypad3 是 `上一页 + 镜头拉近 + 炮塔右转`，H 是 `取消 + 逃跑`，J 是 `确认 + 交互`，Space 是 `交互 + 确认(键盘)`。

| 旧短名 | 现在 |
| --- | --- |
| 移动 | `上移` / `下移` / `左移` / `右移`（v3.6 按 pole 分开；无 pole 时回落 `上下移动` / `左右移动`）|
| 光标 | `光标↑` / `光标↓` / `光标←` / `光标→` |
| 镜头 | `镜头上` / `镜头下` / `镜头左` / `镜头右`；`镜头拉近` / `镜头拉远`（ZoomIn/Out）；`镜头回中` |
| 瞄准 | `瞄准上` / `瞄准下` / `瞄准左` / `瞄准右` |
| 切页 | `上一页` / `下一页` |
| 缩放 / 炮塔 | `炮塔左转` / `炮塔右转` |
| 功能 | `功能1` / `功能2` |
| 载具 | `载具加速` / `载具刹车` / `乘降菜单` |
| 调试 | `调试菜单` / `调试日志` / `调试开关` / `高速移动` |
| 确认·取消 | `确认` / `确认(键盘)` / `取消` / `取消(键盘)` |

颜色不变，还是按 Action 所属组；改的只是这几个字写得能分清方向。

## ⇧ 标记：需要按住 Shift 的键

游戏默认里方向键的 Camera / Aim 四轴都是 `Shift + 方向键`，不按 Shift 时方向键走的是 Cursor / 菜单光标。所以这四个方向键的副文字会带 `⇧` 前缀，并且**排在副文字最前面**（`⇧镜头+3`），提醒这个键的单按行为跟按住 Shift 的行为不一样。

数据来源：插件 `rkeys` 输出每行带 `mod=`（`modifierKeyFlags`），面板正则 `action=(\d+)\s+key=(\S+)\s+pole=(\S+)\s+mod=(.*?)\s+enabled=(\w+)` 解析；`mod` 非 `None` 的进 `_shiftNeeded`。

小键盘 8/2/4/6 是没有修饰的同一组镜头轴，想不按 Shift 转镜头就用小键盘。

## 按键动态反馈（v3.9.2 起移除）

这套「游戏里按键 → 键帽高亮」反馈整段删掉了，代码和端口都不在：没有可用性提升，反而要占一个高频端口、每帧扫 0–320 个 KeyCode。

- 插件侧：`PressPort`(7392)、`PressFeedbackEnabled`、`ScanPresses`、`BuildPressSnapshot`、`StartPressServer`、`ServePress` 与 `presses` 命令全部删除。插件 `Update` 不再扫键，7392 不再监听（连上去是 connection refused，不是拒绝回包）。
- 面板侧：`_pump`、`_poller`、`_pressQ`、`PressFeedback` 常量，以及 `KeyboardView` 的 `Pulse`/`SetHeld`/`Animating`、`_flashAt`/`_held` 和绘制里的「按住提亮」「340 ms 金色衰减」分支全部删除。
- 要恢复只能从 git 历史（或 `.old*` 的 DLL）拿回，没有开关了。

原实现留档：游戏里按任意键，键帽正按时提亮 + 白边 3 px + 下沉 2 px，刚按过金边 340 ms 衰减；插件每帧 `Input.GetKeyDown` 记录「键 + 时刻」，每 ≥80 ms 出一份

```
press key=W age=198
held=W
```

面板按 `age` 反推按下时刻去重。端口单开是因为 7391 是 `_inject` 单槽 + `_doneEvt` 单事件，两条连接并发会互相覆盖。

## 后端命令（面板不暴露，命令行仍可用）

| 动作 | 命令 |
|---|---|
| 读键位 | `bindings` + `rkeys` |
| 覆盖绑键 | `setkey <Action> <Key>` |
| 追加绑键 | `rebind <Action> <Key> [Positive\|Negative]` |
| 解除 | `unbind <Action> <Key> [Positive\|Negative]` |
| 全部重置默认 | `resetkeys` |
| 单个重置默认 | `resetkeys <Action>` |
| 只重置一个键 | `resetkey <Key>` |
| 存盘（全量写 `mmxr_keys.txt`） | `savekeys` |
| 删掉存盘文件 | `clearkeys` |
| 看默认快照 | `defaults` |

`unbind` 的实现是「清空该 Action 全部键 → 按原 key/pole/mod 重建除目标外的其余键」，因为本版 `ActionElementMap` 没有公开 `elementMapId`。

## 默认键位快照

插件第一次读到 Rewired map（还没套任何覆盖）时整份采样写进 `BepInEx\config\mmxr_keys_defaults.txt`，每行 `action=<id> name=<Action> key=<Key> pole=<Pole> mod=<ModifierKeyFlags> enabled=<bool>`，当前 68 条。`resetkeys` 按快照重建，`mod` 一并还原（曾经漏掉 mod 会把方向键的 Shift 抹掉）。

快照按这台机器的键盘改过三处，与运行时逐行一致（`resetkeys` 前后 `rkeys` 集合完全相同）：
- `OnDebug` 只有 `F2`：原 `End` 在 v3.9.2 删掉，不留旧键盘兜底。
- `Runaway` 只有 `H`：`End` 同样删掉。
- 补上游戏自己加的 `Crouch=N`、`Menu=M`，否则「恢复预设」会把这两个键抹掉、未绑定数从 2 跳回 4。

想重新采样：删掉该文件再启动游戏一次（采样会带你当前的所有绑定）。

## 限制

1. 改键只改运行期 Rewired map；要跨重启保留靠 `savekeys` 写 `mmxr_keys.txt`（面板每次改完自动发），要彻底回预设靠「恢复预设」= `resetkeys` + `clearkeys`。
2. **游戏内提示条图标不跟着变**。右下角 J / H 图标是本地化文本 + 贴图，和 map 无联动。
3. **必须游戏在跑**，面板没有离线查看。

## 源码与编译

```
src\KeyPanel\KeyPanel.cs
tools\KeyPanel.exe.manifest        （dpiAware）

C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /codepage:65001 /optimize ^
  /win32manifest:"tools\KeyPanel.exe.manifest" ^
  /out:"tools\KeyPanel.exe" "src\KeyPanel\KeyPanel.cs"
```

C# 5 编译器：不能用字符串插值、`out var`、本地函数、元组、表达式体成员。

`tools\grab.exe <out.png>`：自带的 DPI 感知整屏截图小工具（PowerShell 是 DPI-unaware，`CopyFromScreen` 抓不全 2560×1440）。

## 结构

- `Ui`：全局字号唯一来源（`Scale`/`K`/`S`/`P`/`F`/`Body`/`Small`/`Head`/`Load`/`Save`/`Nudge`），`bridge\panel.ini` 存 `scale=`。
- `Core.SendPort(cmd, port, timeout)`：一次 TCP 往返。
- `Palette`：9 组名称、颜色、`Icons`、`Short`（Action→短名）、`ActorOf`（适用对象）、`SlotRankOf`（v3.9 固定槽序）。
- `KbLayout.Build()`：键位表。
- `KeyboardView`：自绘键帽；`SetBinds(keyToActions, shiftNeeded, poles)`、`SlotsOf`（每键前 3 个 Action）、`SlotRects`（键名区 + 3 槽带几何）、`SlotAt`（命中第几槽）、`ActionAt` / `HoverSlot` / `HasActionOutOfSlots`（同功能联动）、`SyncFonts`/`ForceFonts`（键帽字号乘 `Ui.K`）；鼠标进入/离开触发 `KeyHovered` 事件，点槽触发 `SlotClicked` / `SlotRightClicked`。
- `ActionPickerForm`：功能选择弹窗（自绘标题条 + 搜索 + 分组排序 + 现在标记 + 清空该块）。
- `DebugNavForm`：调试导航窗（v3.9.4）。`Panels` 是 20 行固定槽序（v4.0.0 从删掉的 `DebugKeysForm` 挪过来），面板按钮 + 方向/确认/取消/进入/返回 + 索引/tab，全部经 `Core.Send` 发 `debugmenu` / `nav` / `debugtab`；`SimClickPanel` 供截图核对。
- `KeyPanelForm`：布局、`Reload(quiet)`、`ParseActions`、`ParseKeys`、`OnKeyHovered`、`OnSlotClicked`、`OnSlotRightClicked`、`RunCommand`、`ApplyFonts`、`NeedHeight`、`NudgeFont`、`LayoutAll`、`BackToGame`、`ShowDebugNav`、`ForceDebugNav`（截图钩子）。

## 排错

- 面板宽度不对：看 `bridge\panel.log` 的 `layout: w=… need=… wa=… bounds=… sys=… scale=…`。`w` 应等于 `sys`（物理宽）。若 `wa` 比 `sys` 小，说明进程没拿到 DPI 感知（`Main` 里先 `SetProcessDpiAwarenessContext(-4)` 再 `SetProcessDPIAware()`）。
- 字号调过要回退：删 `bridge\panel.ini` 或用「A-」；每次点击都会写日志 `font 140% client=2560x1346`。
- 想核对悬停联动又不想动鼠标：`KeyPanel.exe --shot out.png W:1` 会在截图前强制把「W 第 2 块」置为悬停态（`--shot out.png <x> <y>` 则是把真实光标挪到那个物理坐标）。要核对选择器里的互斥禁用，加 `--pick K:2`：截图前自动点开「K 第 3 块」的选择器（slot 从 0 数）；第三段是预填的搜索词，例如 `--pick H:1:确认` 直接把确认组的行筛出来。要看「未绑定」清单，加 `--unbound`。
- 方向键没显示 ⇧：说明 `rkeys` 行里没有 `mod=`，多半是快照/插件是旧版。
- 键帽不跟着亮：功能已在 v3.9.2 整段删除，不是关掉开关。
- 核对调试导航窗：`KeyPanel.exe --shot out.png --debugnav` 直接打开那个小窗再截图；加 `--navpick Party` 顺带模拟点「パーティ編成」按钮（走真实 Click 处理）。

