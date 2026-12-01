# DebugMenu 激活（0.10.0）

## 用法

只有一个入口：AgentBridge 的 7391 命令通道（不额外开端口），或者 KeyPanel 的「调试导航」窗替你发这些命令。

**0.10.0 起插件不绑任何游戏内热键**。0.9.6–0.9.9 那套 F3–F12 + `mmxr_debugkeys.txt` + `debugkeys` 命令整体删掉了：热键在 `Input` 层面注入，和玩家的正式菜单共用同一套输入，实战里会串键；打再多的补丁也只是把窗口期缩小，不如彻底不给。开面板一律从游戏外发 `debugmenu`。

索引页打开后不是静态目录：按 `MainTab Next`（默认 K）或 `MainTab Prev`（默认 L）切 tab 时，对应面板会被点亮显示，光标落到该面板第一项。游戏自己只切 tab 高亮、不激活面板（`MenuTab.OnOpen` 调的是面板的 `Open()`，面板节点仍是 inactive），这一步是插件补的：监听 `MenuTabGroup._currentIndex` 变化，再走一遍「父链 SetActive + 面板 Open」。

### 桥命令

| 命令 | 作用 |
|---|---|
| `debugmenu` | 无参 → 总索引或面板开着就关掉，没有就开 `SystemMenu` |
| `debugmenu <名>` | 按名打开单个调试面板，`item` / `Item` / `DebugItemMenu` 都能命中；已开着同一个则关闭 |
| `debugmenu <序号>` | 按序号指定，顺序同 `debugpanels`（`debugmenu 3` = Item） |
| `debugmenu index` | 打开/关闭调试总索引（也认 `#`） |
| `debugmenu ?` | 等价于 `debugpanels` |
| `debugtab <序号>` | 切到索引第 N 个 tab 并显示对应面板；索引没开时自动先加载场景再开 |
| `debugtab next` / `prev` | 相对当前 tab 前后各切一格 |
| `debugtabs` | 结构 dump：19 个 tab 各自 `OnOpen` 绑了谁、`MenuTabGroup` 的键与当前索引 |
| `debugpanels` | 列出全部面板，`序号=名`，当前打开的那个带 `*`，总索引开着时末尾有 `\| index*` |
| `debugprobe` | 体检用：场景列表 + 所有 `Debug*` 组件落在哪个场景、是否 active、父节点是谁 |
| `debugrows [面板] [数量]` | 列当前（或指定）面板里所有可点的行，1 起编号，`[>` 表示这行能进子列表 |
| `debugact <行号>` | 对当前面板第 N 行执行一次「确认」，等同选中后按确认 |
| `visual [on\|off\|toggle]` | 立绘原版 / odanon 新绘切换（0.11.1，见下文单独一节） |
| `export [目录]` | 导两套立绘 PNG（0.11.1） |
| `time [set HH[:MM] \| add ±N]` | 读 / 改游戏内时钟（0.11.1） |
| `nav <方向>` | 游戏外驱动光标：`up` `down` `left` `right` `decide` `cancel` `into` `back`，`nav` 无参 = `state` |

`nav` 与 `cursor` 的区别：两者都直接调 `MenuCursor`（不注入按键），`cursor` 是 AgentBridge 自己的实现、还会顺带 dump 引导文字；`nav` 在插件里实现，返回值只有一行「A -> B」，适合 KeyPanel 反复点。

**为什么不注入按键**：注入的键（`Input` 层面）会被游戏所有 UI 一起消费——调试面板开着、正式菜单也开着时，一次方向键两边都动，就是"输入串到正常菜单"。所以游戏外操作一律走 `nav` / `debugmenu`，它们只碰 `MenuCursor` 与面板节点。

0.9.9 还补了一件事：**面板打开后主动把光标搬进面板**。原来 `Show()` 只 SetActive + `host.Open()`，`MenuCursor._current` 还指着玩家自己的菜单（主菜单状态页等），这时方向键、确认操作的是那套 UI。现在 `Show()` 末尾调 `FocusPanel(panel)`：在面板子树里找第一个 `activeInHierarchy` 的 `MenuCursorTarget`，`ResetCurrent` 过去。日志里能看到 `Open() ok: Item ... cursor=focused HumanWeapon`。

tab 序号与面板名一一对应（`debugtabs` 实测）：1 Chara、2 Party、3 Item、4 HumanWeapon、5 HumanProtector、6 Vehicle、7 VehicleRemodel、8 VehicleEquipment→`VehicleWeapon`、9 CharaFunc、10 Skill、11 Flag、12 Scene、13 Graphic、14 Camera（OnOpen 的第二个 target 是空的）、15 Viewer、16 TestRun（同 Camera）、17 Time、18 SystemMenu、19 BrokenVehicleCheck。

实测（2026-11-29，Z01 读档进游戏后，0.10.0）：

```
debugmenu item -> debugmenu: opening item
nav state     -> [DebugMenu]/DebugMenu/MenuContent/Item/root/ItemType/ViewPort/ItemType/HumanWeapon
debugkeys     -> unknown cmd: debugkeys
```

切换与关闭都正常：`debugmenu scene` → `Open() ok: Scene`，`debugmenu time` → `Open() ok: Time`，再发一次 `debugmenu time` → `debug panel closed (Time)`。

0.9.x 阶段验过的热键行为（F4 开索引、F5 Item、F6 Chara…）在 0.10.0 已整体移除：`Update()` 里只剩索引 tab 联动，一个 `Input.GetKeyDown` 都没有，`mmxr_debugkeys.txt` 也从 config 目录删掉。

## 从游戏外直接执行某个功能（0.10.0）

面板里每一行都是一个 `MenuCursorTarget`，它的业务逻辑全挂在 `OnDecide` 这个 `UnityEvent<MenuCursorTarget>` 上（`DebugItemMenu.OnDecideHumanWeapon`、`DebugTimeMenu.OnDecide_12hours` 之类）。所以"从外部调用功能"不需要反射面板的内部方法，只要**找到那一行、把光标设过去、Invoke 它的 `OnDecide`**——游戏自己会做校验、刷新列表、播音效，效果和手动点完全一样。

```
debugmenu item          -> opening item
debugrows               -> rows Item 共 6 行 / 1 人間武器 2 人間防具 … 6 特性チップ
debugact 1              -> debugact: 1 人間武器 -> 已确认
debugrows               -> rows Item 共 31 行（多了 GetAllWeapons + 各武器动作类型）
debugact 8              -> debugact: 8 パンチ -> 已确认
debugrows               -> 30 Unarmed / 31 Manly Punch Dummy（子列表被刷新出来）
```

状态变化也能读回，`Graphic` 面板是最好验的例子：

```
$ debugrows      -> 1 AmbientOcclusion … 5 Antialiasing  6 Enabled: true
$ debugact 6     -> debugact: 6 Enabled: false -> 已确认
$ debugrows      -> 6 Enabled: false
```

行号是**运行时**的，随选择层级变化（Item 一层 6 行、二层 31 行），所以流程固定是"先 `debugrows` 看这层有什么，再 `debugact <号>`"，不能写死索引。要批量给物品，Item 面板第二层第 7 行 `GetAllWeapons` 就是原生的"全部"入口，一次 `debugact 7` 即可。

`debugact` 要求面板已经可见（`VisiblePanel()`），所以前面要跟一条 `debugmenu <面板>`；另外 `ResetCurrent` 在光标动画进行中（`_semaphore >= 1`）会抛 `InvalidProgramException`，命令会返回「设光标失败…等一拍再发」，隔半秒重发即可。

## 不进 UI 直接调功能（0.11.0）

`debugact` 得先把面板点亮再点行，屏幕上会看见菜单。真正"从游戏外调功能、游戏里什么都不显示"的另一条路是 `call`：按 `面板.方法 [参数…]` 直接反射到面板组件上四级方法，**面板保持 inactive**，看不出任何界面变化。

```
call Time.OnDecide_6hours            -> DebugTimeMenu.OnDecide_6hours -> ok
call CharaFunc.OnDecideMoney 50000   -> DebugCharaFuncMenu.OnDecideMoney -> ok
call Item.OnDecideGetAllHumanProtector -> DebugItemMenu.OnDecideGetAllHumanProtector -> ok
```

参数按目标签转：`string` 原样、`int/float/long` 数字、`bool` 认 `1/true/on/yes`、枚举按名字、`null` / `-` 传空。返回非 void 会把返回值接在 `-> ok` 后面。方法抛异常时不吞，会回 `抛了 XxxException: 消息`。

能不能直调，取决于方法读不读面板里"当前选中的东西"：

| 类型 | 例子 | 直调 |
|---|---|---|
| 只读 MasterManager / GameManager | `Item.OnDecideGetAll*`、`CharaFunc.OnDecideMoney`、`Time.OnDecide_*` | 可以，面板不开也行 |
| 读 `_currentPcEntity` 等焦点字段，还会回写列表文本 | `CharaFunc.OnDecideExp`、`CharaFunc.OnDecideRecover` | 不行，面板没开时字段是空的 → `NullReferenceException` |
| 参数吃 UI 元素（`Transform` / `MenuCursorTarget`） | `Graphic.OnDecideBloom_Enabled`、`Item.OnDecideType` | 不行，得先有那行 UI 才能传 |
| 吃实体对象 | `Chara.OnDecidePcMaster`、`Party.OnDecidePcEntity`、`Vehicle.OnDecideChassisMaster` | 不行，参数不是基本类型 |

对第三类（后处理开关）另给了 `gfx`，直接改 `PostProcessingVolume` 的 profile，连面板字段都不用：

```
gfx                 -> 列 profile 里实际挂着的效果和开关（这份 profile 只有 4 个）
gfx Bloom off       -> gfx: Bloom -> false
gfx Bloom toggle
gfx aa smaa         -> gfx: Antialiasing -> SMAA
```

两个坑：`PostProcessVolume.profile` 是**属性**不是字段，用只读字段的 helper 会拿到 null（初版就踩了）；`DebugGraphicMenu` 的 `_bloom` 等字段是 `Open()` 时才从 profile 取出来的，面板不开就全是 null，所以 `gfx` 绕开面板直接读 volume。

进游戏后 Loader 会自己把 `DebugMenu` 场景预热一次（面板仍然全 inactive），这样 `call` / `gfx` / `debugrows` 不用先 `debugmenu` 一次才有人应答。

## 立绘切换与资源导出（0.11.1）

```
visual              -> visual: odanon 新绘  (VisualFlag=true, 重绘 9 张)
visual off          -> visual: 原版立绘  (VisualFlag=false, 重绘 9 张)
visual toggle       -> 取反
visual on           -> 一律切到 odanon 新绘
export              -> 报可见 Sprite 总数 + 每张立绘的 rect/tex/textureRect/packed/isReadable
export <目录>       -> 写 <目录>\old、<目录>\new 两个子目录 + <目录>\_atlas 整图；无参只列清单
```

- `visual` 写的是 `GameManager.saveData._config_visualFlag`（调 `ConfigVisualFlag(bool)`），绕开 Option 页"通关（难度解锁）后才放出这一行"的门控。写完顺手重绘：遍历所有 `Image`，把 sprite 名按 `_odanon` 增删后缀重新取图（先在已加载 `Sprite` 里按名字找，找不到再挨个 `SpriteAtlas.GetSprite`），主菜单 / 状态页 / 对话里正在显示的当场换掉。
- `export` 走 `Resources.FindObjectsOfTypeAll<Sprite>`，只导**已经加载进内存**的那批（先进主菜单或角色界面才有）。立绘纹理都是不可读的，只能 `Graphics.Blit` 到 `RenderTexture` 再 `ReadPixels`；**y 必须按 `tex.height - y - h` 翻过来**，直接拿 `textureRect.y` 读会切到图集里另一块（初版就是这么错的，导出的图是两张立绘叠在一起）。


## 时钟：`time`（0.11.1）

```
time                 -> time: 第 29 天 17:45  （一天 15 分钟真实时长）
time add 60          -> time add 60m -> 第 29 天 18:45
time add -60         -> time add -60m -> 第 29 天 17:45
time set 6:30        -> time set 06:30 -> 第 30 天 06:30
```

- 方法名在 Loader 里叫 `Clock`（不能叫 `Time`，会和 `UnityEngine.Time` 撞），bridge 侧命令是 `time`。
- 读：`GameManager.CurrentTime` = `Const OFFSET_DATETIME + saveData._currentTime`，`DescribeClock` 按 `SECONDS_IN_DAY` 拆出"第 N 天"和 `HH:MM`。
- `set`：走原生的 `TimeUtils.TimeSpecification(h, m, s)`，语义和面板那四个 `OnDecide_*hours` 一样——**只往前推**，目标时刻已过去就落到次日。
- `add`：直接加 `saveData._currentTime`（`public double` 字段，单位是游戏内秒），所以**可以回拨**。参数是**游戏内分钟**，换算 `N × SECONDS_IN_DAY / 1440`；一天 900 秒，按真实分钟算的话 `+60` 会一次跳过四个游戏日。
- 没有走 `ProgressCurrentTime(int)`（它取整数秒，反复调用会累积取整误差），直接改字段能保住小数部分。

## 场景与对象落在哪（关键结论）

`SceneManager` 里 `DebugMenu` 场景 `roots=0`，`GetRootGameObjects()` 是空的——所以任何"从场景根往下找 MenuContent"的写法都拿不到东西，`SceneManager.GetSceneByName("DebugMenu")` 命中的是空壳。

真身在 `DontDestroyOnLoad` 场景里：

```
DebugItemMenu  go=Item          scene=DontDestroyOnLoad valid=True active=False parent=MenuContent
DebugMenu      go=DebugMenu     scene=DontDestroyOnLoad valid=True active=True  parent=[DebugMenu]
```

即整棵树挂在根 GameObject `[DebugMenu]` 下，`[DebugMenu] / DebugMenu / MenuContent / <面板名>`，`MenuContent` 下平铺 18 个面板对象。识别方式必须用**根节点名**（`[DebugMenu]` 含 `DebugMenu` 子串）+ `Resources.FindObjectsOfTypeAll`，不能看 `gameObject.scene.name`。

## 对象形状

18 个面板 GameObject（`MenuContent` 直属子节点）：

| 对象名 | 组件 |
|---|---|
| Chara | DebugCharaMenu |
| Party | DebugPartyMenu |
| Item | DebugItemMenu |
| HumanWeapon | DebugHumanWeaponMenu |
| HumanProtector | DebugHumanProtectorMenu |
| Vehicle | DebugVehicleMenu |
| VehicleRemodel | DebugVehicleRemodelMenu |
| VehicleWeapon | DebugVehicleEquipmentMenu |
| Skill | DebugSkillMenu |
| Flag | DebugFlagMenu |
| CharaFunc | DebugCharaFuncMenu |
| Scene | DebugSceneMenu |
| Graphic | DebugGraphicMenu |
| Camera | 无组件 |
| Viewer | DebugViewerMenu |
| TestRun | 无组件 |
| Time | DebugTimeMenu |
| SystemMenu | DebugSystemMenu |
| BrokenVehicleCheck | DebugBrokenVehicleCheck |

19 个调试类都继承 `Mm24f.Core.Singleton<T>`，各有一个无参 `Open()`；`Open()` 内部只把自己第一个子节点 `SetActive(true)`。

## 打开一个面板的正确步骤

1. `Addressables.LoadSceneAsync("DebugMenu", LoadSceneMode.Additive)`（短 key；长的 `MmSystem/Debug/DebugMenu/Scenes/DebugMenu` 抛 `InvalidKeyException`）。场景加载后对象在 `DontDestroyOnLoad`，`roots=0` 属正常。
2. 从面板对象向上逐级 `SetActive(true)` 直到 `[DebugMenu]`。**父链激活是决定成败的一步**：只把面板自己点亮，上层还关着，整块 Canvas 不渲染。
3. 同级面板全部 `SetActive(false)`（激活父链会顺手点亮兄弟节点）。
4. 反射调宿主的无参 `Open()`。

## 已实测的可用性

`debugmenu item` → 光标自动落在 `Item/root/ItemType/ViewPort/ItemType/HumanWeapon`，`cursor down` + `cursor decide` 进入 `Item/root/ItemList/ViewPort/ItemList/`，出现「アイテム一覧」列表（Emergency hood / Survival helmet / Cargo beret / Fire helmet / Dustroof balaclava / Goggles…）。左栏「アイテム種類」六类：人間武器 / 人間防具 / 人間その他アイテム / クルマ武器 / エンジン / 特性チップ。

面板沿用游戏自己的光标系统，所以 bridge 的 `cursor current|up|down|decide|cancel` 直接可用，不需要额外接管按键。

## 已知问题

- 文字重影（日文字形与中文回退叠印），调试菜单本身没做本地化，功能不受影响，纯观感。
- 标题画面下开不出来（没有游戏内 UI 上下文），必须进游戏之后。
- `DebugSystemMenu` 是调试版「游戏系统菜单」（ReturnToGame / SaveGame / LoadGame / Tutorials / Option / Language / QuitGame），不是物品/传送那一批面板，两者不要混称。

## 游戏自己关掉面板时（ESC / B 键）

面板开着的时候按 ESC（或手柄 B），是游戏自己把面板收掉，插件收不到任何回调。如果插件记着"我开着"的布尔量，下一次 `debugmenu item` 会被判成"关闭动作"，表现就是**面板关了之后再也打不开，得连发两次**。

所以 0.9.2 起不存"开没开"这个状态，每次都以面板在屏幕上是否可见为真值（`IsVisible` 用 `activeInHierarchy`，面板自己 inactive 也算不可见）：

- `debugmenu <名>`：目标面板可见 → 关；不可见 → 开。ESC 之后一条命令就能重新打开。
- `debugmenu` 无参：任意面板可见 → 关它；都不可见 → 开 `SystemMenu`。
- `debugpanels` 的 `*` 也按同一判据打，不会出现"星号还在但面板已经没了"。
- 对已经关掉的面板再调一次游戏的 `Close()` 会抛 `NullReferenceException`，这是游戏侧行为，现在只在可见时才发 close，正常流程不会碰到。

验证方式（不需要按键）：`invoke Mm24f.DebugMenu.DebugItemMenu Close` 让游戏侧关掉面板 → `debugpanels` 星号消失 → `debugmenu item` 返回 `opening` 并重新显示，日志 `Open() ok: Item ... visible=True`。

## 关闭面板要顺手把光标交回游戏

游戏的 `MenuCursor` 会一直指着调试面板里的 `MenuCursorTarget`，面板一关那个目标就不可见了，方向键和确认全被吃掉，人站在那儿动不了。所以 `CloseNow` 结束前调一次 `MenuCursor::ResetCurrent(null)`（IL 里确认过：传 null 会清 `_current` 并清 `MenuCursorHistory`，`_semaphore >= 1` 时会抛 `InvalidProgramException`，用 try/catch 兜住）。

实测：关闭后 `cursor current` 变成 `cursor -> no current target`，重新 `debugmenu item` 时游戏自己把光标放回 `Item/root/ItemType/...`，反复开关、切换都不留残留。

ESC 由游戏自己关面板时它自己会复位光标，这条路径不需要插件插手。


## 早期踩坑（仍有效）

- `HumanEntity` 不是 `UnityEngine.Object` 派生类，对它调 `FindObjectsOfType` 会抛异常并打断整个 `Update`。
- 读档不触发 `SceneManager.sceneLoaded`，靠场景名变化判断"进游戏"。
- 启动期场景会经过 `AppInitializer / Title / Empty` 过渡，只排除 `Title` 会在过渡阶段误触发。
- inactive 实例只能用 `Resources.FindObjectsOfTypeAll` 找，`FindObjectOfType` 返回 null。
