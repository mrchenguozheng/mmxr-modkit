# 插件身份登记表

GUID 是 BepInEx 的插件身份，不是功能描述；这套东西不用哈希，guid 就是**有含义的短名**：`mmxr.` + 一个能读出用途的词（`mmxr.hud`、`mmxr.photomode`、`mmxr.fov`）。日志里的 `插件 已声明：MMXR 视野 1.21.0（mmxr.fov）`、配置文件名 `mmxr.fov.cfg`、依赖声明里的 guid，看到的就是这个名字本身，不用再对照一张哈希表。

规则：

1. **短名一旦发布就当场是身份**。显示名、用途、键位、范围都可以改；改短名等于换身份，会牵动依赖、Harmony id、`BepInEx\config\mmxr.<短名>.cfg` 文件名，要改就得连配置一起迁移。

2. **guid 永不复用**。插件下线就保留这一行，标 “已停用”，新插件另起一个短名。

3. **占不占 F1 一览，看有没有用户可操作的动作。** 有键位或多态的插件照常 `Register`，被动但用户能看见效果的写 `RegisterPassive`；纯 Harmony 补丁件（如成就：只补第 43 条、没有任何开关）只 `MxDeps.Provide` 声明身份与用途，**不登记一览**，免得占一行灰字干扰阅读。跨插件共用的数据不占一览的插件行，走 `MxService`（`Provide / Demand / Release / Active`），在面板末尾的 “MMXR 服务” 区块里显示 `服务名 ← 消费者` 与 “启用/跳过”。

4. **拆分就是新短名**。功能拆开时，老插件保留原有范围（或缩到某个子范围），拆出去的部分申请新行、新短名（如 `mmxr.vehicle` → `mmxr.party` / `mmxr.combat` / `mmxr.aggro` / `mmxr.dlc`），不把老 guid 转给新插件。

5. 代码里不写 guid 字面量，一律引用 `MMXR.Shared.MxId` 里的常量；新插件先在 `MxId` 里加常量，再回本表登记。短名只用小写字母、数字，不带点号与连字符。

本表只写身份与功能范围，**不写键位与档位名**：键位以源码里的 `MxHotkey.Register*` 为唯一事实源，汇总表由 `python tools\mxxr.py gen-docs` 生成到根 README 与发行说明。

| guid（= 短名） | 显示名 | 范围 | 状态 |
| --- | --- | --- | --- |
| `mmxr.shared` | MMXR 插件中心 | 全屏的快捷键一览与插件状态（F1 开 / 关，内容多时翻页）；维护类快捷键只在面板打开时响应 | 现行 |
| `mmxr.party` | MMXR 队友战车跟随 | 队友战车编队跟随（步行队员交还原版跟随）；跟随诊断与 CSV 遥测仅开发构建（原 `vehicle` 的主体） | 现行 |
| `mmxr.combat` | MMXR 战斗改造 | 主动 SE 连射、迎击互保；数值靠 Master Overrides（可选依赖），被动生效 | 现行 |
| `mmxr.aggro` | MMXR 警戒 | 警戒视距按等级与威胁缩放、可临时抑制警戒、`mmxr-aggro.json` 调参（并入原 `noaggro`） | 现行 |
| `mmxr.dlc` | MMXR DLC 闸门 | 按存档标记关闭 DLC 内容闸门，被动生效 | 现行 |
| `mmxr.vehicle` | MMXR 队伍与战斗 | （1.18.0 起拆成 party / combat / aggro / dlc） | 已停用 |
| `mmxr.battle` | MMXR 警戒抑制 | （1.18.0 起并入 aggro） | 已停用 |
| `mmxr.hud` | MMXR 信息界面 | 敌人信息卡、常驻距离、准星瞄准距离、小地图实心 / 敌人标记 / 队友箭头、属性图标 | 现行 |
| `mmxr.keyhints` | MMXR 按键提示 | 当前情境的原版键位图并进 F1 面板顶部；MMXR 插件键也在 F1 | 现行 |
| `mmxr.logview` | MMXR 日志回看 | 只收 MMXR 自己的日志、缓存硬上限、回看与导出 | 现行 |
| `mmxr.lights` | MMXR 车灯 | 战车车灯三档照射距离（原版 / 更远 / 远光），独立灯，不受昼夜影响 | 现行 |
| `mmxr.loot` | MMXR 产出星级 | 掉落 / 制造 / 商店产出按概率抬星（默认 30/10/5/2 %，封顶 ★5） | 现行 |
| `mmxr.turret` | MMXR 炮塔跟随 | 玩家战车自由视角下主炮底座跟随相机水平朝向；机枪随底座机械联动，不做独立旋转 | 现行 |
| `mmxr.photomode` | MMXR 拍照模式 | 独立拍照模式：暂停、接管主相机、轨道机位、隐藏游戏 UI、原生分辨率 PNG | 现行 |
| `mmxr.chestglow` | MMXR 宝箱光效 | 只给离玩家最近的道具箱挂原版发光（FX\_MAP\_Treasure\_Scrap\_01 预制体），资源点不处理 | 现行 |
| `mmxr.portrait` | MMXR 立绘 | 新档视觉模式置成織田non（`SaveData.NewGame` Postfix），游戏内设置项照旧可改 | 现行 |
| `mmxr.achievements` | MMXR 成就 | 补齐原版永远不解锁的第 43 条成就（ACH\_METAL\_TO\_THE\_MAX，Steam 卡 42/43） | 现行 |
| `mmxr.masteroverrides` | Master Overrides | 按 `mmxr_overrides.txt` 改写 MasterData 表；SE 连射 / 迎击的数值前提 | 现行 |
| `mmxr.langfix` | MMXR 语言修复 | 阻止 FULL 区域每次启动强制切英文，保留 `save_data10` 已保存的语言；纯补丁，不进一览 | 现行 |
| `mmxr.agentbridge` | DEV_AgentBridge | 进程内命令通道（截图、点击、状态、UI dump） | 开发工具，不进一览 |
| `mmxr.bootskip` | MMXR 开机跳过 | 跳过厂商启动画面（正式件，`BootSkip.dll`） | 纯补丁，不进一览 |
| `mmxr.debugmenu` | DEV_DebugMenuLoader | 加载原版调试菜单（由 `DEV_AgentBridge` 反射调用） | 开发工具，不进一览 |
| `mmxr.fov` | MMXR 视野 | 第三人称相机 FOV 两档（舒适 / 原版），运动模糊强制关（`mmxr-tuning.json` 的 `FovComfortMul`） | 现行 |
| `mmxr.bgfps` | MMXR 后台限帧 | 窗口失焦/最小化时压帧率（默认 20，下限 10），回前台还原；游戏时钟按真实时间积分，不受影响 | 现行 |
| `mmxr.bginput` | MMXR 后台输入隔离 | 非前台时不给 `RewiredStandaloneInputModule` 喂输入，避免切窗口后标题选单被键盘点掉 | 现行 |
| `mmxr.freelook` | MMXR 鼠标视角 | 普通游玩时把鼠标位移补进自由视角相机（原版这条线只认方向键），`mmxr-tuning.json` 的 `MouseLook` / `MouseLookSens` 调参 | 现行 |
| `mmxr.radio` | MMXR 战车电台 | 乘车时停掉 `BGM_Maps`、改放点唱机曲子；下车、进战斗、换场景立刻交还原版 BGM | 现行 |
| `mmxr.titlecamera` | MMXR 标题转台 | 标题画面让战车与角色整体缓慢自转、相机不动，`mmxr-tuning.json` 的 `TitleCam` / `TitleCamDegPerSec` / `TitleCamPivotY` | 现行 |
| `mmxr.titlebgm` | MMXR 标题曲 | 只记录标题场景自己发出的 Wwise 事件名，不改任何行为；探针，不进一览 | 开发工具，不进一览 |

## 拆分时的取号方式

例如把「队伍与战斗」拆成四块，各自取新短名并登记（示意，实际以 `MxId` 里新增的常量为准）：

| 新代号            | 显示名         | 从原插件带走的东西                                              |
| `party`  | MMXR 队伍跟随   | FollowStatePatch、DrivePatches、诊断与遥测（仅开发构建）       |
| `combat` | MMXR 战斗改造   | SeVolley、TeamIntercept（Require `MxId.MasterOverrides`） |
| `aggro`  | MMXR 警戒     | AggroRange + 现 `noaggro` 的警戒冻结                        |
| `dlc`    | MMXR DLC 闸门 | DlcSaveGate                                            |

**已执行（1.18.0）**：`mmxr.vehicle` 整体退役、标“已停用”保留，短名不复用；原 `mmxr.battle`（`noaggro`）并入 `aggro` 同样退役。

## 快捷键动作 id

`MxHotkey.Register/RegisterCycle/RegisterPassive` 的 `id` 是运行时查找键：`Pressed` / `SetState` / `Cycle` / `StateIndex` / `Describe` 只按 id 查表，不认插件。它不落盘、不进配置文件名、不参与 F1 排序键，所以和代号一样**随时可改**，只要同一插件内唯一、并且跨插件也不撞。

命名规则：`<当前代号>.<动作>`。被动插件同样带代号，不再一律叫 `passive`——之前五个被动插件全用 `"passive"`，`Find(id)` 会命中第一个，属于潜在串号。

| 旧 id | 新 id | 归属 |
| --- | --- | --- |
| `debug.history` | `logview.history` | MMXR 日志回看 |
| `battle.noaggro` | `noaggro.freeze` → `aggro.freeze` | MMXR 警戒（1.18.0 起） |
| `hud.info` | `unitinfo.mode` | MMXR 信息界面（三档） |
| `hud.minimap` | `unitinfo.minimap` | MMXR 信息界面 |
| `keyhud.panel` | `keypanel.panel` | MMXR 按键提示 |
| `veh.diag` | `squad.diag` → `party.diag` | MMXR 队伍跟随（1.18.0 起） |
| `veh.telemetry` | `squad.telemetry` → `party.telemetry` | MMXR 队伍跟随（1.18.0 起） |
| `overlay` | `center.panel` | 插件中心（F1） |
| `passive` | `headlamp.passive` / `loottier.passive` / `portrait.passive` / `pickupglow.passive` / `platinum.passive` / `mastertables.passive` | 六个被动插件各自独立 |

中心现在会在登记时检查 id 是否已被别的插件占用，撞了就记 `快捷键 id 冲突：… 已被「…」占用，「…」再用会让状态互相覆盖`。

## 变更记录

* 2026-12-02：初版。原短名 guid（`mmxr.vehicle` 等）全部换成哈希；`mmxr.portrait.cfg` 由 deploy 改名为 `mmxr.portrait.cfg` 以保住立绘设置。新增 `Master Overrides` 行并让 `队伍与战斗` 对它声明可选依赖。

* 2026-12-02（续）：解除「冻结」提法。哈希源名降为归档字段，新增可自由改的「当前代号」列（`vehicle → squad`、`battle → noaggro`、`hud → unitinfo`、`keyhud → keypanel`、`debugoverlay → logview`、`lights → headlamp`、`loot → loottier`、`treasure → pickupglow`、`trophy → platinum`、`masteroverrides → mastertables`、`shared → center`）。guid 全部不变。
* 2026-12-02（续二）：三个插件换短名，`MMXR.Trophy → MMXR.Achievements`、`MMXR.Party → MMXR.VehicleFollow`、`MMXR.Treasure → MMXR.ChestGlow`；dll/工程/命名空间同步，guid 与哈希源名不动（`mmxr.trophy` / `mmxr.party` / `mmxr.treasure`），代号更新为 `achievements` / `teamfollow` / `chestglow`。
* 2026-12-02（续三）：两个代号再按语义收紧——`teamfollow → teamvehiclefollow`（点明"战车"）、`chestglow → pickupglow`（覆盖箱子与资源点，同原 `pickupglow`）；dll 名 `MMXR.VehicleFollow` / `MMXR.ChestGlow`，guid 仍为 `mmxr.party` / `mmxr.treasure`。
