# 插件中心接口 schema（MMXR 1.17.3）

插件中心是 `MMXR.Shared.dll` 暴露的一组静态接口，负责三件事：统一发键位、统一发屏幕位置、统一收日志。任何 MMXR 插件（或外部插件）只引用 `MMXR.Shared`，不引用彼此的 dll、不自己维护 UI 坐标，就能接进来。

五类声明：



| 类别 | 接口                                                  | 解决的问题                        |
| -- | --------------------------------------------------- | ---------------------------- |
| 按键 | `MxHotkey.Register / Pressed / SetState / Describe` | 谁用哪个键，冲突自动改派                 |
| 区域 | `MxLayout.Place / SetVisible`                       | 面板画在哪：格子 + 锚点，不推开，后登记的直接叠在上面 |
| 日志 | `MxDiag.Log / Set / Clear / Snapshot*`              | 插件只发数据，回看面板（F6）负责画           |
| 闸门 | `MxUiGate.SetProbe / Hidden`                        | 读图、场景切换时所有常驻 UI 一起收掉         |
| 依赖 | `MxDeps.Provide / Require / RequireShared`          | 谁依赖谁、要求什么版本，启动时统一核对          |

## 1. 按键声明



```
KeyCode actual = MxHotkey.Register(
    plugin,       // string，与 BepInPlugin 的插件名一致，如 "MMXR 信息界面"
    id,           // string，<当前代号>.<动作>，如 "unitinfo.minimap"
    label,        // string，面板上显示的中文名，如 "信息卡开关"
    defaultKey,   // KeyCode，想要的裸功能键
    ctrl,          // bool，是否必须按住 Ctrl
    hint);        // string|null，鼠标悬浮说明（当前面板不画，留档）
```



| 字段           | 类型      | 约束                                                                         |
| ------------ | ------- | -------------------------------------------------------------------------- |
| `plugin`     | string  | 非空，同一插件的所有声明必须一致；面板按它分组                                                    |
| `id`         | string  | 非空，`<当前代号>.<动作>`（如 `unitinfo.minimap`、`noaggro.freeze`）；同一插件内唯一，且跨插件也必须唯一——`Pressed` / `SetState` / `Cycle` / `StateIndex` / `Describe` 只按 id 查表、不认插件，撞了会互相覆盖（中心会记 `快捷键 id 冲突` 警告）。id 不落盘、不进配置文件名，改名零成本 |
| `label`      | string  | 非空，建议 2–6 个汉字                                                              |
| `defaultKey` | KeyCode | 只能是功能键（F1–F11）或字母键；不接受鼠标、摇杆                                                |
| `ctrl`       | bool    | 默认 false；组合键只做 Ctrl，不做 Ctrl+Shift 叠加                                       |
| `hint`       | string? | 可空，供后续 UI 使用                                                               |

**分配规则**（`AssignFree`）：



1. 先登记者优先，`MxHotkey` 自己最先登记 `MMXR|overlay`，固定占 F1。

2. 想要的键被占时，按 `默认键 → F1..F11 裸键 → Ctrl+F1..F11 → Shift+F1..F11` 找第一个空位，并写一条警告日志 `快捷键冲突：… 改派 …`。

3. 全部占满才退回想要的键，并记错误日志（不抛异常）。

4. 登记结果只存内存，**不落盘**；每次启动按默认值 + 登记顺序重算，所以顺序变了键位可能跟着变。

**状态**（给面板上色）：



```
MxHotkey.SetState(id, on);   // 开关注册：上电时和每次切换后各调一次
```

有状态的条目在面板上显示 `[开] / [关]`（绿 / 灰），一次性动作（诊断、遥测）为白色无标记。

**多态**（不止开 / 关）：插件自己声明档位，不用在外部另算枚举。



```
MxHotkey.RegisterCycle(plugin, id, label,
    new string[] { "不显示", "仅距离", "全部" },  // 各档显示名，2..N 档
    defaultKey, ctrl, hint);
int mode = MxHotkey.Cycle(id);   // 按一次往下走一档，到末尾回到 0，返回新档位
MxHotkey.SetState(id, mode);     // 上电时上报初始档位
```

面板显示 `[档位名] 动作名`（第 0 档灰、其余绿），`StateIndex(id)` 可随时读当前档位；档位数与名字完全由插件声明，中心不认任何具体业务枚举。

**被动生效**（根本不需要按键的插件）：只是声明 "我在跑"，不占键位。



```
MxHotkey.RegisterPassive(plugin, id, label, hint);
```

一览里显示 `[被动] 名字` + `—`（白色），`Pressed` 对它永远 false；启动日志记 `被动生效 MMXR 掉落品质 · 掉落（不占键位）`。当前 掉落品质 / 宝箱光效 / 立绘 / 奖杯 / Master Overrides 五个静默插件都这样声明。车灯已改为 F11 三档动作，不再走被动声明。

**读取**：



```
if (MxHotkey.Pressed(id)) { /* 这一帧按下了 */ }   // 读一次即清，Update 里用
string key = MxHotkey.Describe(id);                 // "F3"、冲突改派后的实际键
```

`Pressed` 只允许在 `Update` 调用；`OnGUI` 里读会拿到已被消费掉的 false。

## 2. 区域声明

屏幕切成九块，枚举 `MxRegion`：



```
TopLeft      TopCenter      TopRight
MiddleLeft   Center         MiddleRight
BottomLeft   BottomCenter   BottomRight
```



```
Rect slot = MxLayout.Place(
    plugin,                     // string，与快捷键声明同一命名
    id,                         // string，该面板稳定 id，如 "panel"
    MxRegion.TopLeft,           // 区域：九宫格之一
    new Vector2(w, h),          // 期望尺寸，屏幕像素；可每帧变
    MxAnchor.TopLeft,           // 锚点：严格贴该格子的边/角，省略时按区域给默认角
    new Vector2(8f, 8f));       // 偏移：插件自己给的 inset，中心不再额外留白

MxLayout.SetVisible(plugin, id, false);   // 面板不画时必须调，位置不再参与绘制
```



| 字段              | 类型       | 约束                                               |
| --------------- | -------- | ------------------------------------------------ |
| `plugin` / `id` | string   | 组成唯一 key，重复调用视为更新同一块占位                           |
| `region`        | MxRegion | 九选一                                              |
| `size`          | Vector2  | 非负；每帧可改，排版会重算                                    |
| `anchor`        | MxAnchor | 严格贴在本格子的哪个角 / 边：九选一，省略时按区域默认（上排左上、中排左中、下排左下）     |
| `offset`        | Vector2  | 插件自己要求的 inset，屏幕像素、朝格子内部为正；省略为 (0,0)，即面板边与格子边界重合 |

**排版规则**：屏幕三等分，格子边界就是屏幕边界，中心不留任何边距；锚点严格贴边，`ax=0` 贴左、`ax=1` 贴右、`0.5` 居中，面板的边与格子边界重合，`offset` 才往里让（朝格子内部为正，贴右 / 贴下时反号）。同格不同锚点自然错开，同格同锚点完全重合；只做「挡在屏幕外」的 `Mathf.Clamp`，不做任何避让。**不推开**：重合时按登记先后决定前后 —— 后登记的 `GUI.depth` 更负，画在上面。

**约定**：`OnGUI` 里先 `Place` 再按返回的 `Rect` 画；隐藏分支里必须 `SetVisible(false)`。错开靠锚点、留白靠 `offset`，都由插件自己声明，中心不让位也不加边距；宽度仍由插件自己算。

## 3. 日志声明



```
MxDiag.Log("一次性事件");                  // 推荐显示秒数默认 8 秒
MxDiag.Log("短提示", 3f);                  // 自己声明；小数向上取整，夹到 1..8
MxDiag.Set("pv/123", "每帧刷新的状态");    // 同 key 覆盖，默认 5 秒
MxDiag.Clear("pv/123");
MxDiag.ClearAll();
```



| 字段               | 类型                 | 约束                                                                                                  |
| ---------------- | ------------------ | --------------------------------------------------------------------------------------------------- |
| 文本               | string             | 非空；硬上限 `TextLimit = 200` 字，超出在入缓存前截到 199 字并补「…」（`Log` 与 `Set` 两条路径都截），缓存与快照里都不会出现超长字符串；显示端再按屏幕宽度截一次 |
| `seconds`        | float（写入）→ int（存储） | 推荐显示秒数。小数向上取整；夹到 `[1, 8]`，`SecondsMin = 1`、`SecondsHardMax = 8`                                     |
| 负数 / 0 / NaN / ∞ | —                  | 一律按 1 秒处理，并写一条 `MxDiag 推荐秒数 … 低于下限` 警告日志；任何情况下时长都不会是负数或 0                                           |
| 收到时刻             | float              | 每条写入时记下 `Time.unscaledTime`，快照里同时给 `Received`（收到时刻）与 `Age`（now − Received）                          |
| 序号               | int                | 写入时由数据层分配，本进程内从 1 自增（`MxLogLine.Seq`），环形覆盖不会重置、不会回头；回看视图就用它当行首，不随时间变化                               |
| key              | string             | 常驻行的唯一键，建议 `域/实体Id`，如 `pv/ent-123`                                                                  |
| 容量               | —                  | 固定容量、循环覆盖：一次性行 `LogCapacity = 32`（满了挤掉最旧的一条），常驻行 `PinCapacity = 16` 个 key（满了挤掉最早登记的）。不按时间删条目        |

**BepInEx 日志也会进缓存。** `MxHotkeyHost.Start` 里挂一个 `ILogListener`，把源名以 `MMXR` 开头的日志行（`[I]`/`[W]`/`[E]`/`[D]` 前缀 + 原文）也写进 `MxDiag`，所以启动期的插件清单、依赖核对、键位分配全都能在 F6 里翻到，不必去开 `Player.log`。调用点自己又显式 `MxDiag.Log` 了同一句时，按「同文本 0.6 秒内」去重，只留一条。别的插件和引擎日志不掺进来。

**数据层只负责存、规整秒数、记收到时刻、分配序号，不负责过期。** 显示端用 `SnapshotPins(now)` / `SnapshotLogs(now)` 拿到 `{Text, Seconds, Received, Age, Seq}` 后自己决定怎么画。现在常驻显示端已全部取消（F7 实时面板删除），唯一显示端是 F6 回看面板：不按秒数隐藏，只在主动打开时出现。`MxDiag.Count` 是缓存行数。

**屏幕平时不留日志**：F7 实时面板已删除，唯一的显示端是 F6「调试历史」，它把缓存里还留着的日志倒出来（行首是日志层分配的自增序号 #1、#2…，不随时间变化），不受推荐秒数限制，主动打开才出现、再按一次 F6 即整块消失。缓存是固定 32 条的环形缓冲，回看时把缓存里的条目全部画出（不截条数）。单条文本有两道字数限制：日志层 `MxDiag.TextLimit = 200` 在入缓存前就截断并补省略号（缓存里不会出现超长字符串，`SnapshotLogs` 拿到的每条最多 200 字），显示端再按屏幕可用宽度（屏宽减两侧各 14）逐字实测截断、末尾同样补省略号，所以再长的日志在屏幕上也只占一行宽的框；高度随条数增长（1080p 下 33 行仍装得下）；更久的历史只存在于 `Player.log`，屏幕上一律不残留。

启动一次（1.17.3）缓存里就是 30 条：`[I] 调试历史 已接管 MMXR 日志…` → 十条 `依赖 OK` → `依赖检查 完成：声明 10 条，不满足 0 条` → 十条 `插件 已声明：… — 用途` → `插件声明 完成：共 11 个插件` → `MMXR 1.17.3 就绪` → 各插件自己的启动行。

约定：只在主线程（Update / OnGUI / 协程）调用；内部加锁但 `Time.unscaledTime` 是主线程 API。

## 4. 闸门声明



```
MxUiGate.SetProbe(() => 是否正在读图/切换场景);   // 全进程只装一次，由 HUD 插件注入
bool hidden = MxUiGate.Hidden;                    // 常驻面板 OnGUI 开头查一次
```

判据由注入方决定（当前是 `Singleton<LoadingPanel>.Instance` 是否激活）。查不到探针时一律返回 `false`，不会误伤常驻 UI。每个常驻面板在 `MxUiGate.Hidden` 为真时，除了不画，还要 `MxLayout.SetVisible(false)`。

## 5. 依赖声明



```
// 依赖方：在 Awake 里声明，所有插件 Awake 跑完后统一核对一次
MxDeps.RequireShared("MMXR 信息界面", MxDeps.MinApiVersion);            // 依赖共享库
MxDeps.Require("MMXR 信息界面", MxId.Battle, "1.16.0");                // 依赖另一个插件
MxDeps.Require("MMXR 信息界面", MxId.RarityBoost, "1.16.0", optional: true);  // 可选：缺了只警告

// 被依赖方：可选，不写时共享库自动登记自己
MxDeps.Provide(MxId.Battle, "MMXR 警戒抑制", Info.Metadata.Version.ToString());
```



| 字段           | 类型      | 约束                                                                    |
| ------------ | ------- | --------------------------------------------------------------------- |
| `plugin`     | string  | 依赖方的插件名，与 `MxHotkey.Register` 的 `plugin` 一致                           |
| `depGuid`    | string  | 被依赖方的 guid，必须引用 `MxId.*` 常量，不写字面量；共享库为 `MxId.Shared`（`mmxr.shared`） |
| `minVersion` | string? | 最低版本，点分数字逐段比较；为空表示只要存在即可                                              |
| `optional`   | bool    | 默认 false；可选项缺失只记 Warning，不影响判定                                        |

**guid 是身份，不是描述。** 格式固定 `mmxr.` + 小写短名（只含小写字母与数字），短名要能读出用途，例如 `mmxr.hud`、`mmxr.photomode`、`mmxr.fov`；日志、`BepInEx\config\mmxr.<短名>.cfg` 文件名、依赖声明里看到的都是这个名字本身。短名一经发布就当场是身份：显示名、用途、键位、范围随便改，短名不改；要改就得连配置文件名一起迁移。规则：已有 guid 永不重定义、永不复用；功能拆分给新插件新短名（`mmxr.vehicle` → `mmxr.party` / `mmxr.combat` / `mmxr.aggro` / `mmxr.dlc`），老插件保留自己的范围；代码里不出现 guid 字面量，一律引用 `MMXR.Shared.MxId` 里的常量。

**每个插件都要&#x20;**`Provide`**&#x20;自己**（guid + 插件名 + 版本 + 用途），既是让别人能 `Require`，也是向中心申明 “我在、我是什么版本、我干什么”：



```
MxDeps.Provide(MxId.Hud, "MMXR 信息界面", Info.Metadata.Version.ToString(), "信息卡、距离、小地图与属性图标");
```

用途是第四参，一句话说清这个插件干什么：F1 一览在每个分组标题下用灰字打出来给玩家看，启动日志也拼在 `插件 已声明` 行尾（`… （mmxr.hud） — 信息卡、距离、小地图与属性图标`）。重复 `Provide` 不写用途时沿用上一次的，不会被抹掉。

版本取 `Info.Metadata.Version`（即 `[BepInPlugin]` 第三段）。源码里写 `MxVersion.Value`，常量由 `Directory.Build.props` 的 `<MxxrVersion>` 生成，正式件与 Shared 的 csproj 都继承同一个批次号，所以声明出来的版本一定等于实际投放的 dll 版本。静默插件（掉落品质 / 宝箱光效 / 立绘 / 奖杯 / Master Overrides）同样 `Provide`，它们在启动日志里和 UI 插件一样有名字与版本。

**核对时机与结果**：`MxHotkeyHost.Start` 里（所有插件的 `Awake` 都跑完之后）调一次 `VerifyAll`；`Provide` 晚到会触发重跑。每条逐行打日志：



* 满足：`依赖 OK：MMXR 信息界面 ← MMXR.Shared 1.17.3（要求 ≥ 1.16.0）`；

* 缺失：`依赖缺失：…（未注册提供方）`，硬依赖记 Error 并同时抛一条 `MxDiag.Log` 到回看面板；

* 版本过低：`依赖版本过低：… 需要 X ≥ 1.16.0，实际 1.15.9`，同上；

* 收尾：`依赖检查 完成：声明 N 条，不满足 M 条`，随后逐行打 `插件 已声明：MMXR 信息界面 1.17.3（mmxr.hud）` 与 `插件声明 完成：共 11 个插件，共享库 MMXR.Shared 1.17.3`。

插件一旦加载出来就收不回去 —— 这套机制负责**说清楚**缺了什么，不负责卸载或降级。共享库版本取 `MMXR.Shared` 程序集的 `Version`（deploy.ps1 会把它钉成本次发布号），插件声明要求的最低版本一律用 `MxDeps.MinApiVersion` 常量，不写字面量（否则会被 deploy 的版本钉正则误改）。

**禁止成环**：`VerifyAll` 里还会建一张有向图（`插件名 → 自身 guid` 定位起点，`Require` 的 `depGuid` 作边），DFS 找 “回到当前递归栈” 的边。成环（包括 `Require` 自己）按硬错误处理，计入 “不满足” 条数，并同时写 `MxLog.E` 与一条 `MxDiag.Log`，形如 `依赖成环：MMXR 警戒抑制 → MMXR 警戒抑制`。当前结构是两层（共享库不声明任何依赖、各插件只依赖 `MxId.Shared`，另有一条可选边指向 `MxId.MasterOverrides`），天然不可能成环；查环是为将来插件之间互相依赖（例如 HUD 依赖 Vehicle 的数据接口）时兜底。

## 6. 生命周期



1. `Awake`：`Require/Provide` 依赖声明 → `Register` 全部键位 → `SetState` 上报初值 →（可选）`SetProbe`。

2. `Update`：`Pressed(id)` 消费按键 → 改状态 → `SetState(id, on)`。

3. `OnGUI`（只处理 `EventType.Repaint`）：查 `MxUiGate.Hidden` → `Place` → 画。

4. 销毁：不必注销快捷键（内存随进程结束），但隐藏面板要 `SetVisible(false)`。

## 7. 命名与 id 规范



* `plugin` 必须等于 `[BepInPlugin]` 的名字，面板分组名与日志里的前缀都靠它对齐。

* `id` 域内唯一，点分小写：功能域 + 动作，如 `hud.card`、`battle.noaggro`、`keyhud.panel`、`debug.panel`。

* 面板的 `id` 固定用 `panel`，一个插件如果有多个面板，用 `panel.info`、`panel.log` 区分。

* 常驻日志 key 用 `域/实体`，避免和别的插件撞。

## 8. 当前登记清单（1.17.3）



| 键   | 插件         | id               | 显示名    | 类型                                 |
| --- | ---------- | ---------------- | ------ | ---------------------------------- |
| F1  | MMXR       | `overlay`        | 快捷键面板  | 开关（面板自身）                           |
| F2  | MMXR 按键提示  | `keyhud.panel`   | 按键提示面板 | 开关，默认关                             |
| F3  | MMXR 信息界面  | `hud.info`       | 信息显示   | 多态三档：不显示 → 仅距离 → 全部（信息卡 + 距离），默认全部 |
| F5  | MMXR 信息界面  | `hud.minimap`    | 小地图实心  | 开关                                 |
| F6  | MMXR 日志回看  | `debug.history`  | 调试历史   | 开关，回看缓存                            |
| F8  | MMXR 警戒抑制  | `battle.noaggro` | 警戒抑制   | 开关                                 |
| F9  | MMXR 队伍与战斗 | `veh.diag`       | 跟随诊断   | 一次性                                |
| F10 | MMXR 队伍与战斗 | `veh.telemetry`  | CSV 遥测 | 一次性                                |

被动（`RegisterPassive`，不占键位）：MMXR 掉落品质・掉落、MMXR 宝箱光效・宝藏、MMXR 立绘・立绘、MMXR 奖杯・奖杯、Master Overrides・改表。车灯是 F11 三档动作（关 / 更远 / 更亮，独立灯）。`[开]快捷键面板`、`[开]小地图实心`、`[关]调试历史`、`[关]警戒抑制` 等仍按开关上色。

区域占位：`MMXR|panel` 左上・左上锚 偏移 (8,8)；`MMXR 按键提示|panel` 左上・左上锚 偏移 (8,8)（与快捷键一览重合，打开时压在上面）；`MMXR 日志回看|panel` 左下・左下锚 偏移 (14, 屏高 ×7.5%)，底边抬到原版底部系统按键提示之上。

日志来源：`MMXR 队伍与战斗` 的跟随事件与跟随状态（`MxDiag.Log`、`MxDiag.Set("pv/<实体Id>")`）、`MMXR 警戒抑制` 的警戒抑制开关事件（`MxDiag.Log`）。

依赖声明现状（12 条：11 个插件各一条指向共享库，外加队伍与战斗 → Master Overrides 一条可选项）： `Provide` 自己（`guid` / 插件名 / 版本），再 `MxDeps.RequireShared(插件名, MxDeps.MinApiVersion)`。



版本一律写批次号 `X.Y.Z`：正式件与共享库共用 `Directory.Build.props` 里的 `<MxxrVersion>` 同一个号，具体数字看那次发布，表里不钉死。

| 插件名              | guid            | 版本     | 用途（同时也是实际内容）                  |
| ---------------- | --------------- | ------ | ----------------------------- |
| MMXR 队伍与战斗       | `mmxr.vehicle` | X.Y.Z | 队友跟随、警戒缩放、SE 连射与迎击            |
| MMXR 警戒抑制        | `mmxr.battle` | X.Y.Z | 敌人警戒值冻结，方便潜行与测试               |
| MMXR 信息界面        | `mmxr.hud` | X.Y.Z | 信息卡、距离、小地图与属性图标               |
| MMXR 按键提示        | `mmxr.keyhints` | X.Y.Z | 键鼠可用按键提示面板                    |
| MMXR 日志回看        | `mmxr.logview` | X.Y.Z | 日志缓存、F6 回看、接管 MMXR 日志         |
| MMXR 车灯          | `mmxr.lights` | X.Y.Z | 战车车灯三档（关 / 更远 / 更亮）        |
| MMXR 掉落品质        | `mmxr.loot` | X.Y.Z | 掉落、制造、商店强制最高星级                |
| MMXR 宝箱光效        | `mmxr.chestglow` | X.Y.Z | 宝箱与资源点的光效提示                   |
| MMXR 立绘          | `mmxr.portrait` | X.Y.Z | 立绘套装切换与贴图替换                   |
| MMXR 奖杯          | `mmxr.achievements` | X.Y.Z | 补齐原版缺失的白金奖杯                   |
| Master Overrides | `mmxr.masteroverrides` | X.Y.Z  | 按配置改写 MasterData 表（战斗改造的数值前提） |
| 共享库              | `mmxr.shared` | X.Y.Z | 快捷键、区域、日志、依赖与用途声明             |

## 9. 序列化形式（供 dump / 校验）

运行时的声明可以按下面的形状导出成一个 JSON，字段与上面三张表一一对应；`docs/plugin-center.schema.json` 是同一份结构的 JSON Schema。



```
{
  "plugin": "MMXR 信息界面",
  "guid": "mmxr.hud",
  "version": "X.Y.Z",
  "hotkeys": [
    { "id": "hud.info", "label": "信息显示", "default": "F3", "ctrl": false, "kind": "toggle", "state": true },
    
  ],
  "panels": [
    { "id": "panel", "region": "TopLeft", "anchor": "TopLeft", "offset": [8, 8], "width": 184, "height": 196, "visible": true }
  ],
  "diag": [
    { "kind": "pin", "key": "pv/top", "seconds": 5 },
    { "kind": "log", "key": "vehicle", "seconds": 8 }
  ],
  "depends": [
    { "guid": "mmxr.shared", "min": "1.16.0", "optional": false }
  ]
}
```

## 10. 不变量



1. 任何键位、区域、日志绑定都不写磁盘，配置目录里不存在插件中心的文件。

2. 组合键只允许 `Ctrl+` 与 `Shift+`，不允许两者叠加。

3. 面板只画，不拦输入事件；`OnGUI` 里不做 `BeginArea` 拦截、不处理鼠标。

4. 写日志的插件不引用显示端 dll；显示端不引用任何写日志的插件。

5. 加载期（`MxUiGate.Hidden`）不出现任何 MMXR 常驻 UI。

6. 日志推荐秒数统一向上取整并夹到 `[1, 8]` 整数；负数按 1 秒处理并告警。数据层不按时间删条目，只看固定容量（`LogCapacity = 32` 条日志、`PinCapacity = 16` 个常驻 key，循环覆盖），每条记录收到时刻 `Received`，显示时长由显示端自己实现。

7. 每个插件都要在 `Awake` 里声明自己对共享库的最低版本；不允许引用彼此的 dll 却不声明。依赖只在启动时核对一次（晚到的 `Provide` 触发重跑），不卸载、不降级，缺依赖必须留下 Error 日志与一条回看面板日志。

8. 每个插件都必须 `Provide` 自己的 guid、插件名与版本，版本取 `Info.Metadata.Version`（`[BepInPlugin]` 第三段）。源码里写 `MxVersion.Value`，它来自 `Directory.Build.props` 的 `<MxxrVersion>`，正式件与 Shared 共用同一个批次号，声明版本 ≡ 投放版本。