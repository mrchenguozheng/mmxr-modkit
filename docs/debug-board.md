# MMXR 调试台（DebugBoard）

游戏外的一个独立窗口，点按钮就等于在游戏里按了调试菜单对应的那一项，但**游戏里不会弹出任何菜单**——面板全程 inactive。窗口只有 950×620，跟着游戏一起开着就行。

```
C:\My\Modding Projects\Metal Max Xeno Reborn Modding\tools\DebugBoard.exe
```

前提：游戏里已经装上 `DebugMenuLoader 0.11.1` + `AgentBridge`（7391 端口）。工具本身不碰游戏文件，纯 TCP 客户端。

## 它是怎么"不显示也能执行"的

调试面板的每个功能方法本身不依赖界面——`DebugItemMenu.OnDecideGetAllHumanWeapon()` 只是遍历 `MasterManager` 一个个 `AddItemIntoInventory`，`DebugTimeMenu.OnDecide_12hours()` 只是算个时间戳。面板的 GameObject 常驻在 DebugMenu 场景里（平时 inactive），`FindPanel` 按层级就能拿到组件，反射一调就完事。

所以分工是：

- `call <面板>.<方法> [参数]` —— 直接调面板方法，界面零变化
- `gfx` —— 后处理开关单独走这条路，直接改 `PostProcessingVolume` 的 profile
- 少数必须读"当前选中项"或吃 UI 参数的方法没法直调（见下）

协议仍是一问一答的文本通道：发 `命令 + "\n<<<END>>>"`，读到对端关闭。和 `tools\bridge.ps1` 完全一致，一条命令一个连接，所以窗口里连续点几个按钮不会互相顶掉回包。

## 页面

**常用**

- 金钱：数字框 + 「加金钱」→ `call CharaFunc.OnDecideMoney <n>`
- 时间：标题行常显游戏内当前时刻（`time` 的回报原样贴在这，含"第 N 天"和一天折算的真实分钟）。下面三排——0:00 / 6:00 / 12:00 / 18:00 四档快跳、-1时 / -10分 / +10分 / +1时 步进、小时与分钟数字框 + 「跳到」。步进走 `time add`，数字框按回车等同点「跳到」，数字框在每次刷新时自动回填当前时刻
- 批量：6 个「全部获得」（人間武器 / 人間防具 / 人間其他 / クルマ武器 / エンジン / 特性チップ）。点下去先弹确认框——标题「批量发放确认」，正文写明这一类共多少件、会一次性塞满背包，默认焦点落在「否」，回车不会误发；选「是」才发 `call Item.OnDecideGetAll*`。取消时日志记一条 `[确认] 已取消：<按钮名>`，桥那边不会收到任何命令
- 需要先选中角色：经验数字框 + 「加经验」「全员回复」两颗按钮。启动和每次点完都用 `caps` 探测，没选过角色时按钮是灰的，底下那行小字直接写出原因。

**道具**

- 物品树（三级，1284 条全在里头）：类别 → 分类 → 条目。一级是六张表（人間武器 153 / 人間防具 140 / 人間其他 249 / クルマ武器 573 / エンジン 101 / 特性チップ 68，括号里是条数）；二级是该表 `_type`（武器是游戏自己的武器种类枚举，`0_ナイフ` / `1_刀` / `2_長物`…，去掉数字前缀显示；防具是 HEAD/BODY/ARM/FOOT/ACCE；引擎是 `_engineTrait`；芯片是 `_useTiming`）；三级是条目，显示为「中文名 ｜ ID」
- 展开一个分类时同级其它分类自动收起（手风琴），并把所属类别拉回视野顶部，一棵 240 高的窄树也能一直看清自己在哪一类
- 点条目就回填：ItemID 框、类型下拉、右侧说明区三处一起跟上，类型按那条记录所属的表自动切。说明区是「名称 + 价格 / 数值摘要 / 繁体中文描述」三行，没写描述的条目标「（这条没有说明文本）」
- 搜索框（实时过滤）：关键字按空格拆，多个词取交集，ID 片段、中文名、日文名、英文名、分类、数值摘要、说明正文都能搜。命中后树只留命中的类别和分类，括号变成「命中/总数」，并自动全展开；「搜索」按钮读的是输入框的**原生文本**（不依赖 TextChanged 事件），粘贴进去也能生效
- 发放：右侧「发放」→ `call Item.OnDecide<类型> <id>`（方法名是 private，反射照样能调）。手填/粘贴 ID 也行，下拉可以手动改类型

数据源是 `tools\items.tsv`（9 列：kind / id / 中文名 / 日文名 / 英文名 / 价格 / 数值摘要 / 说明 / 分类），由 `tools\gen-items.ps1` 从 `out\masterdata\item*.json` 生成，重跑一次就同步。exe 从自身目录按相对路径读这个文件，缺文件时计数栏会提示去跑脚本。

> 「全部获得」那 6 个按钮只在「常用」页保留一份，道具页不再重复。

**画面**

4 个后处理勾选（Bloom / DepthOfField / AmbientOcclusion / MotionBlur）+ 抗锯齿下拉（None/FXAA/SMAA/TAA），「应用」逐条发 `gfx <效果> on|off`，「读当前状态」解析 `gfx` 的输出回填勾选。

> 这份 profile 实际只挂了 4 个效果。Graphic 面板里另外三行（AutoExposure / ColorGrading / ScreenSpaceReflections）在这份 profile 里是空的，`InitializeElement` 会把它们从列表里删掉，所以没有对应按钮。

右边「角色立绘」组：

- 「原版立绘」/「odanon 新绘」→ `visual off|on`，写的是当前存档的 `_config_visualFlag`，不经过 Option 页那道"通关才放出"的门控
- 「导出两套 PNG」→ `export <目录>`，把已加载的两套立绘切图写到 `out\portraits\`（`old\` / `new\` 两个子目录，另有 `_atlas\` 整图）
- 标题下面那行实时显示 `visual` 的回报（`VisualFlag=true/false`、这次换了几张）

## 立绘两套是怎么切的

游戏里角色立绘有原版和 `_odanon` 新绘两套资源（`BustUp_PCxxx_00` / `BustUp_PCxxx_00_odanon`，主菜单和状态页是 `xxx_status` / `xxx_status_odanon`，狗只有一套）。名字由 `UiUtils.GetCharactorSpriteName` 拼后缀，条件是 `GameManager.Instance.VisualFlag`。

而 UI 上的入口绑在难度档上：`Option → GamePlay` 里 `_cursorVisual` 只在 `systemSaveData._selectMaxDifficulty != NORMAL` 时显示，这个值只有通关时 `GameCleared`（PlayMaker 动作）调的 `GameClearUpdate()` 才会 +1。所以"通关后才能换"是这么来的。

`visual` 直接调 `GameManager.ConfigVisualFlag(bool)` 并顺手重绘：遍历所有 `Image`，把 sprite 名按 `_odanon` 增删后重新取图（先按名字在已加载 Sprite 里找，找不到再挨个 `SpriteAtlas.GetSprite`）。主菜单、状态页、对话里正在显示的都会立刻换。

## 调时间为什么用 `time` 而不是那四个按钮

游戏内 `SECONDS_IN_DAY` = 900 秒，即**一天只有 15 分钟真实时长**。DebugTime 面板的 `OnDecide_0/6/12/18hours` 走的是 `TimeUtils.TimeSpecification`，只会**往前推**：目标时刻已经过去就绕到次日，想退回昨晚只能等一整天。所以按钮组不是直调那四个方法，而是走 `time`：

- `time set HH[:MM]` —— 仍然用 `TimeSpecification`，保持和面板一致的语义（只往前推，越过零点即次日）
- `time add ±N` —— 直接改 `SaveData._currentTime`（`public double` 字段），**可以回拨**

单位是**游戏内分钟**，不是真实分钟：`_currentTime` 加的是 `N × 900/1440` 秒。这一条是踩出来的——按真实分钟加，"+1时" 会一次跳四个游戏日（60 真实分钟 = 4 天），数字完全没法看。

UI 就按这个语义摆：快跳给四个最常用的作息点，步进给"挪一点看看"的微调，数字框给精确落到某个时刻。

**系统**

语言日/英（`call SystemMenu.OnDecideJapanese|English`）、打开/关闭调试菜单、退出到标题（带确认框）、19 tab 索引页。

**命令**

一个输入框直发任意 bridge 命令，带历史阅读价值：`call` / `gfx` / `debugrows` / `nav` / `state` 都能贴。

## 直调不了的那几项

| 方法 | 为什么不行 | 替代 |
|---|---|---|
| `Graphic.OnDecide*_Enabled` | 参数是那行的 `Transform`，用它在 UI 上写字 | 用 `gfx`，不需要 UI |
| `Chara.OnDecidePcMaster`、`Party.OnDecidePcEntity`、`Vehicle.OnDecideChassisMaster`、`HumanProtector.OnDecideHead` 等 | 参数是实体对象或 Master `Param`，不是基本类型 | 走 `debugact` |
| `Flag.OnDecideMethod_*`、`Scene.OnDecideMapPoint` | 参数是列表 `Transform` / 地图点 `Transform` | 走 `debugact` |
| `CharaFunc.OnDecideExp`、`OnDecideRecover` | 无参，但内部读 `_currentPcEntity` | **选一次就能用**：`debugmenu charafunc` 打开面板、光标停在某个角色上，`_currentPcEntity` 就有了；之后面板关掉，字段也不会被清，`call` 照样成功（实测关面板后 `call CharaFunc.OnDecideExp 100` → ok） |

窗口里对最后一项做了探测，没选过角色时按钮置灰并写明原因。

## 调用前先探测：`caps`

点下去只收到 `NullReferenceException` 很难受，所以加了一条只读探测命令，**不执行任何东西，只回答"现在能不能调"**：

```
caps                                  -> 列全部 OnDecide 入口和状态
caps CharaFunc.OnDecideExp            -> caps CharaFunc.OnDecideExp: blocked  _currentPcEntity 是空的 — 开一次 debugmenu CharaFunc …
caps CharaFunc.OnDecideMoney          -> caps CharaFunc.OnDecideMoney: ready
caps Graphic.OnDecideBloom_Enabled    -> caps Graphic.OnDecideBloom_Enabled: needs-param  Transform enabled（直调传不进去，走 debugact）
```

三种状态：

| 状态 | 含义 |
|---|---|
| `ready` | 参数都是基本类型、依赖字段也齐，直接 `call` 就行 |
| `blocked` | 参数没问题，但内部依赖的字段是空的，先按提示补前置 |
| `needs-param` | 参数是 `Transform` / 实体 / `Param`，声明里就决定了直调传不进去 |

判定是纯静态 + 一次字段读取：参数逐个看是不是 `string/bool/int/long/float/double/枚举`；再对照一张"哪些方法依赖哪个字段"的小表（目前登记了 `_currentPcEntity`，够覆盖 CharaFunc 那两项）。不做"试调用一次看抛不抛"——那会把物品真的发出去。

`caps` 全表在当前版本上 118 行，其中 ready 约 60 项（Item 的全部获得、单件发放、Time 四档、SystemMenu 语言/退出、BrokenVehicleCheck 那批全坏检查都在里面）。

## 启动时自检

窗口在 `Load` 时自动发一次 `state`，日志里出现 `=== run HH:MM:SS ===` / `=== done ===` 就说明端口通了。显示 `connect failed` 就是游戏没开或插件没加载。

## 编译

```
csc /target:winexe /codepage:65001 /optimize /out:"tools\DebugBoard.exe" "src\DebugBoard\DebugBoard.cs"
```

C# 5 语法（`csc.exe` 4.0.30319 只到 C# 5），不要写字符串插值、`?.`、`nameof`。字段不能在 `BuildXxx()` 里赋 readonly。

## 和其它工具的关系

- `KeyPanel.exe`：按键重绑 + 调试面板导航（方向/确认/取消），需要面板可见的场景用它
- `DebugBoard.exe`：功能直调，不需要面板可见
- `tools\bridge.ps1`：命令行调试，所有命令都从这里发

三者共用同一个 7391 端口，`AgentBridge` 侧限制 2 条连接、1 条命令在途，不要同时点两个工具。
