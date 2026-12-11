# 插件效果清单（逐个实机核对）

核对基准：1.20.46，Steam 1637230，游戏内（`Z01_map`，存档「自動保存」），分辨率 2560×1406。
每一项都标了「证据」——`log` 指 `Player.log` 原文，`shot` 指 `bridge\shots\` 下的截图。

## 一、有键位的插件（7 个）

> 键位已按 1.20.103 重排（F1–F8 裸键 + Ctrl 层排障键）：本表的键列是 1.20.46 的历史值，当前以 `docs\native-keybar.md` 的「键位总表」为准。

| 显示名 | 代号 | 键（实机） | 按下去发生什么 |
| --- | --- | --- | --- |
| MMXR 快捷键 | `center` | **F1** | 右上角 1180 宽面板：顶部「原版按键」区块（按 `mmxr_keys_defaults.txt` 的绑定逐键自绘：对齐网格键盘 + 每颗可用键标功能名，随步行/战车/战斗换词），下面是两列插件速查表；再按 F1 收起。它是其它键的总闸：收起时只有 F1 与 F6 响应 |
| MMXR 拍照模式 | `photomode` | **F7** 进/退<br>**F12** 拍 | 暂停游戏、接管主相机、隐藏全部 UI；右键拖动转机位、滚轮拉距离、**Q/E 焦段 15°–90°**、**WASD 平移 + Space/Ctrl 升降（Shift ×8 加速）**、**R 复位机位**、**H 隐藏自身（Renderer + Light 一起关，车灯投影也不会留在画面）**；面板实时显示半径/焦段与相机**高度、X/Z 坐标**；F12 落 PNG 到 `BepInEx\photos\MMXR_<日期>_<时间>.png`（2560×1406，非 PNG 缩放） |
| MMXR 车灯 | `headlamp` | **F11** | 三档循环：关 → 更遠 → 更亮。**不改原版那两盏 Spot**，而是在 `__LIGHT_00/01` 定位点上另挂一套自己的灯（`mmxr_lamp`，不进 `_spotlights` 列表），所以跟昼夜、下车、剧情旗标全都无关，白天也亮（见下） |
| MMXR 警戒 | `aggro` | —（无玩家键） | 两件事。① 被动：警戒视距按“这只怪对你有多威胁”缩放——`q = max(敌方血量, 敌方攻击) / 我方耐久`（步行取 `HpMax`，战车取底盘 SP），`m = 1 − K·(1 − q)`，步行 `K=0.35`、战车 `K=0.55`，下限 0.08；只看视距这一关，视野角 / 出生点领土 / 射线遮挡照旧，空中单位（`DefenceType` 飛行）与已在战斗中的敌人不缩放。旋钮在 `mmxr-aggro.json`（`AggroScale` / `AggroThreatWalk` / `AggroThreatVeh`）。② 警戒抑制（`Ctrl+F10` 开/关，敌人只站岗不追不打）只在 `MMXR_DEVTOOLS` 开发构建里存在，正式包不含此功能与键位 |
| MMXR 信息界面 | `unitinfo` | **F3** 资讯显示<br>**F5** 小地图 | F3 在「全部 / 不显示」之间切（敌人信息卡、常驻距离、准星瞄准距离一起走）；F5 在「實心 / 隱藏」之间切小地图。右下小地图的敌人红点、队友箭头、车辆图标同属这一组 |
| MMXR 日志回看 | `logview` | **F6** 开关<br>**F2** 导出 | F6 打开整屏日志列表（缓存 32 条硬上限，序号 + 原文）；F2 把缓存写成 `BepInEx\config\MMXR-logs.txt`。F6 是唯一在 F1 收起时也能按的键 |
| MMXR 按键提示 | `keypanel` | **无（并入 F1）** | 原「按住 F4」的键位图已并进 F1 面板顶部，不再单独占键；该项仅作为配置里的被动登记保留 |

键位归 BepInEx 配置管：每个插件自己的 `BepInEx\config\mmxr.xxxxxxxx.cfg` 里有一个 `[快捷键]` 段，项名就是上表的代号（`center.panel`、`headlamp.mode`、`unitinfo.mode`、`logview.history`、`logview.export`、`keypanel.panel`、`aggro.freeze`、`photomode.toggle`、`photomode.shot`、`party.diag`、`party.telemetry`），值写 `KeyboardShortcut`（`F11`、`LeftControl + F2`，`None` 表示不绑）。改完重启生效。

**分两层**（1.20.46 起）：介入层（车灯、信息显示、小地图、警戒抑制、拍照模式、拍照）标了 `SetAlways`，**F1 收起也能直接按**；维护层（日志回看、导出日志、跟随诊断、CSV 遥测）**必须 F1 面板开着才响应**。

**车灯独立灯**（1.20.49 起）：1.20.47/1.20.48 走的是「劫持 `VehicleBehavior.UpdateSpotlight`，档位非 0 时强行开原版灯」，虽然白天能亮，但等于接管了原版的状态机。现在改为**完全另起一套**：从 `_spotlightPrefab` 实例化两盏灯挂到 `__LIGHT_00/01`，名字 `mmxr_lamp`，**不**加进 `_spotlights`，所以 `TurnOnSpotlight` / `TurnOffSpotlight` / `requestOff` / `F_FORCE_FLASHLIGHT_OFF` 都碰不到它。晚上两套灯叠在一起（原版那点亮度影响可忽略）。
- 档位：「关」=`enabled=false`（画面退回原版）；「更遠」= range ×2.5、亮度沿用 prefab；「更亮」= range ×2、亮度 ×3.5。倍数走 `mmxr-tuning.json` 的 `VehLamp*`，基准值取 prefab 原件而不是场上实例，避免复用旧灯时反复放大。
- 每 2 s 扫描一次玩家车（`FindObjectsOfType` 不便宜），换车时清表重建；建灯失败 0.5 s 重试；档位不变不重写灯属性。

表里的 F2 是**默认值撞车后的改派结果**：`logview.export` 默认 F7 已被拍照模式占 —— 首次启动会把改派值直接写回 cfg，所以配置文件和面板显示的是同一个键，不会再出现"cfg 写 F7、实际按 F2"的对不上。`keypanel.panel` 在 1.20.43 之后已不读（F4 并入 F1），cfg 里残留的 `= F4` 是孤儿项，删掉不影响任何行为。

## 二、被动插件（9 个，无键位，常驻生效）

| 显示名 | 代号 | 效果 | 本次实机证据 |
| --- | --- | --- | --- |
| MMXR 炮塔跟随 | `turretfollow` | 自由视角下主炮底座跟随相机水平朝向；机枪随底座机械联动，不做独立旋转 | 已挂载，被动登记 |
| MMXR 战斗改造 | `combat` | 主动 SE 连射、迎击互保；数值由 Master Overrides 提供 | 已加载，依赖 Master Overrides 满足 |
| Master Overrides | `mastertables` | 按 `mmxr_overrides.txt` 改写 MasterData 表 | 本次改写 `itemVehicleWeapon` 多条 `_weight` |
| MMXR 宝箱光效 | `pickupglow` | 只给离玩家最近的道具箱挂原版发光预制体 | 在册宝箱 47 只，最近 `OBJ_BOX_Z01_0290`（190.5 m），光效实例 1、粒子系统 2 |
| MMXR 产出星级 | `loottier` | 掉落 / 制造 / 商店产出按概率抬星，+1/+2/+3/+4 = 30/10/5/2 %，封顶 ★5 | 已启用；本次未发生产出，无触发记录 |
| MMXR 立绘 | `portrait` | 只改新档出厂值：`GameManager.InitializeAsNewGame` 返回后把视觉模式变量置成織田non（游戏内设置项照旧可改）。贴图替换已剥离到 `src\_parked\portrait-replace\` | 新档视觉 = 織田non（普通、困难/生存同一写点；困难档待实机复核）；无套件目录、无贴图补丁 |
| MMXR 成就 | `achievements` | 补齐原版永远不解锁的第 43 条 `ACH_METAL_TO_THE_MAX`（其余 42 条齐了才结算） | 已加载 |
| MMXR DLC 闸门 | `dlc` | 按存档里的 DLC 标记放行内容；授权失效不锁档 | 补丁 `ok=1 暂挂=0` |
| MMXR 语言修复 | `langfix` | 阻止 FULL 区域每次启动强制切英文，保留 `save_data10` 的语言 | `保留存档语言 CHN（跳过 FULL 强制 ENG）` |

## 三、不占 F1 一览的件（4 个）

| 显示名 | 代号 | 说明 |
| --- | --- | --- |
| MMXR 开机跳过 | `bootskip` | 跳过厂商 Logo；纯补丁 |
| DEV_AgentBridge | `devcmd` | 进程内命令通道（截图 / 点击 / 状态 / UI dump），开发用 |
| DEV_DebugMenuLoader | `debugmenu` | 加载原版调试菜单，由 AgentBridge 反射调用 |
| MMXR.Shared | `center` | 共享库：一览面板、热键表、服务表、主题、原版资产传递口 |

## 四、本次核对中发现并修掉的问题

1. **F1 一览在游戏内弹不出来**（最严重，等于整个插件面板不可用）。
   - 画布 `sortingOrder` 500，在标题页能看见，进游戏被 HUD 的 Overlay 画布盖满 → 提至 30000。
   - 面板一直等 `MxNativeUi.LabelFont`，而游戏内键位条没有递外观，等待分支直接 `Hide()` → 加兜底取字库（优先 `UDShinGo*`，否则取场上 `characterTable` 最多的一套）。
2. **「MMXR 炮塔跟随」组名显示成 `mmxr.turret`**：`RegisterPassive` 的第一个参数传了 guid 常量而不是中文名。
3. **三张全屏面板互相叠**：F1 一览、F6 日志、按住 F4 的按键提示都画左上角。
   - `SuppressPanel` 改为带占用者的集合，最后一个放开才恢复；只收显示，不改 F1 开合状态。
   - 拍照模式拆出 `FreezeKeys`，拍照时冻结全部插件键；日志回看只压面板、键照常轮询。
   - `logview.history` 标 `Always`，F1 收起也能按 F6。

## 五、仍然存在的限制

- F1 收起时，除了 F1 与 F6，其它插件键一律不响应。这是既定设计（防误触），代价是「想看按键提示得先开 F1」。
- 按键提示面板自带半透明底，压在敌人信息卡上时能透出底下的字。
- 「立绘」只保留新档默认画风，没有套件替换能力（贴图替换已归档，见 `src\_parked\portrait-replace\README.md`）。
- 「产出星级」与「成就」都依赖实际游戏行为（掉落、42 条成就），本次无法在存档里直接造出证据。

## 六、已记录、明确不修复的副作用

### 拍照模式换时间会顺手解锁「存活 50 天」（`MMXR_15351IUP`）

- 机制：`GameManager.Update` 每帧判 `if (SurvivedDay >= 50) UnlockTrophy("MMXR_15351IUP")`（`Mm24f.Core\GameManager.cs` L754），`SurvivedDay = floor(_currentTime / SecondsInFullDay)`。
- 触发路径：拍照模式的 25 档（进入时刻 + 24 整点）里，凡是要跨天的档位都靠原版 `TimeUtils.TimeSpecification` 补一整天推进。若当前是第 49 天，一次换档就能把 `SurvivedDay` 顶到 50，那一帧成就即解锁，写进 `_saveData._unlockedTrophies`。
- 退出拍照只还原 `_currentTime`，不还原成就名单，所以这条会留在存档里（并可能被 `SteamStatsAndAchievements` 同步到 Steam）。
- **明确不修复**：想过在进出拍照时对 `_unlockedTrophies` 做快照 + 回滚，代码写过一版（1.20.99 内部试做，1.20.100 已全部删除），结论是不采用——回滚别人的成就名单等于插件去滚动成就，比副作用本身更糟：一旦 Steam 已收到解锁，回滚只会造成存档与平台状态不一致，而且「哪些成就该算」不该由取景功能替玩家判断。
- 现状：插件侧除了还原时钟，不动任何成就数据；要规避就自己别在第 49 天用换档（或换档后不跨天）。

