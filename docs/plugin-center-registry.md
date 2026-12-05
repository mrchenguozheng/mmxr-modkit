# 插件身份登记表

GUID 是 BepInEx 的插件身份，不是功能描述。所有 guid 都是 `mmxr.` + 8 位十六进制，由「哈希源名」的 SHA-256 前 4 字节算出（`SHA256("mmxr.xxx")[0..3]`，小写十六进制）。

表里有两个名字，性质不同：

* **哈希源名**：当年算哈希用的那串字。guid 算出后它只剩归档价值，不再参与任何逻辑，也不用于算新 guid。
* **当前代号**：给人看的标签，跟着插件实际范围走。改名不影响 guid、依赖键、Harmony id、配置文件名。

规则：

1. **guid 只加不改**。一个 guid 一旦发布就永久绑定它当时的范围；显示名、代号、用途、键位、区域都可以改，guid 不改。

2. **guid 永不复用**。插件下线就保留这一行，标 “已停用”，不让新插件捡旧哈希。

3. **占不占 F1 一览，看有没有用户可操作的动作。** 有键位或多态的插件照常 `Register`，被动但用户能看见效果的写 `RegisterPassive`；纯 Harmony 补丁件（如成就：只补第 43 条、没有任何开关）只 `MxDeps.Provide` 声明身份与用途，**不登记一览**，免得占一行灰字干扰阅读。跨插件共用的数据不占一览的插件行，走 `MxService`（`Provide / Demand / Release / Active`），在面板末尾的 “MMXR 服务” 区块里显示 `服务名 ← 消费者` 与 “启用/跳过”。

3. **代号随便改**。改代号零成本：只更新本表与 `MxId` 注释，不动常量值。发现含义又偏了就直接换，不必再“冻结”。

4. **拆分出新哈希**。功能拆开时，老插件保留原有范围（或缩到某个子范围），拆出去的部分申请新行、新哈希；不把老 guid 转给新插件。新插件的哈希源名直接用新代号（如 `mmxr.party`）。

5. 代码里不写 guid 字面量，一律引用 `MMXR.Shared.MxId` 里的常量；新插件先在 `MxId` 里加常量，再回本表登记。

6. 哈希源名算完不再改——改了会算出另一个 guid，等于换身份；它不承担语义，语义全在代号与用途里。

| guid            | 哈希源名（归档）               | 当前代号          | 显示名               | 范围                                                     | 状态        |
| --------------- | ---------------------- | ------------- | ----------------- | ------------------------------------------------------ | --------- |
| `mmxr.a0eb60f1` | `mmxr.shared`          | `center`      | MMXR 插件中心         | 全屏一页的快捷键一览（F1 开/关）；其它快捷键仅在 F1 打开时响应                                  | 现行        |
| `mmxr.f5e95443` | `mmxr.party` | `teamvehiclefollow` | MMXR 队友战车跟随 | 队友战车编队跟随（步行队员交还原版跟随）、F9 诊断（F10 CSV 遥测仅开发构建，原 `vehicle` 的主体） | 现行 |
| `mmxr.b592e24a` | `mmxr.combat` | `combat` | MMXR 战斗改造 | 主动 SE 连射、迎击互保；数值靠 Master Overrides（可选依赖），被动生效 | 现行 |
| `mmxr.429809f7` | `mmxr.aggro` | `aggro` | MMXR 警戒 | 警戒视距按等级与威胁缩放、F8 冻结警戒值、`mmxr-aggro.json` 调参（并入原 `noaggro`） | 现行 |
| `mmxr.fa34ce80` | `mmxr.dlc` | `dlc` | MMXR DLC 闸门 | 按存档标记关闭 DLC 内容闸门，被动生效 | 现行 |
| `mmxr.5a3c01d1` | `mmxr.vehicle` | `squad` | MMXR 队伍与战斗 | （1.18.0 起拆成 party / combat / aggro / dlc） | 已停用 |
| `mmxr.8840434f` | `mmxr.battle` | `noaggro` | MMXR 警戒抑制 | （1.18.0 起并入 aggro） | 已停用 |
| `mmxr.d1f98001` | `mmxr.hud`             | `unitinfo`    | MMXR 信息界面         | 敌人信息卡、常驻距离、准星瞄准距离、小地图实心 / 敌人标记 / 队友箭头、属性图标             | 现行        |
| `mmxr.39fc28ca` | `mmxr.keyhud`          | `keypanel`    | MMXR 按键提示         | 按住 F2 显示当前情境的原版键位；MMXR 插件键见 F1                                         | 现行        |
| `mmxr.d0093929` | `mmxr.debugoverlay`    | `logview`     | MMXR 日志回看         | 只收 MMXR 自己的日志、缓存硬上限、F6 回看与导出                        | 现行        |
| `mmxr.9a853c71` | `mmxr.lights`          | `headlamp`    | MMXR 车灯           | 战车车灯三档照射距离（关 / 更远 / 更亮，F11），独立灯，不受昼夜影响                | 现行        |
| `mmxr.25fc5485` | `mmxr.loot`            | `loottier`    | MMXR 产出星级         | 掉落 / 制造 / 商店产出按概率抬星（默认 30/10/5/2 %，封顶 ★5）                                       | 现行        |
| `mmxr.cbf55d9d` | `mmxr.turretfollow`    | `turretfollow` | MMXR 炮塔跟随       | 玩家战车自由视角下主炮底座跟随相机水平朝向；机枪随底座机械联动，不做独立旋转                         | 现行        |
| `mmxr.1b6ea1f5` | `mmxr.photomode`       | `photomode`    | MMXR 拍照模式       | 独立拍照模式：暂停、接管主相机、轨道机位、隐藏游戏 UI、原生分辨率 PNG                         | 现行        |
| `mmxr.ebeb2fad` | `mmxr.treasure`        | `pickupglow`  | MMXR 宝箱光效         | 只给离玩家最近的道具箱挂原版发光（FX\_MAP\_Treasure\_Scrap\_01 预制体），资源点不处理 | 现行        |
| `mmxr.21de58b0` | `mmxr.portrait`        | `portrait`    | MMXR 立绘           | 新档视觉模式 + `portraits\skin.ini` 贴图替换                     | 现行        |
| `mmxr.18d942d0` | `mmxr.trophy`          | `achievements` | MMXR 成就           | 补齐原版永远不解锁的第 43 条成就（ACH\_METAL\_TO\_THE\_MAX，Steam 卡 42/43） | 现行        |
| `mmxr.715a173d` | `mmxr.masteroverrides` | `mastertables` | Master Overrides  | 按 `mmxr_overrides.txt` 改写 MasterData 表；SE 连射 / 迎击的数值前提 | 现行        |
| `mmxr.5482681a` | `mmxr.langfix`         | `langfix`     | MMXR 语言修复       | 阻止 FULL 区域每次启动强制切英文，保留 `save_data10` 已保存的语言；纯补丁，不进一览 | 现行 |
| `mmxr.b3764b64` | `mmxr.agentbridge`     | `devcmd`      | DEV_AgentBridge   | 进程内命令通道（截图、点击、状态、UI dump）                              | 开发工具，不进一览 |
| `mmxr.7d054ae5` | `mmxr.bootskip`        | `bootskip`    | MMXR 开机跳过       | 跳过厂商启动画面（正式件，`BootSkip.dll`）                              | 纯补丁，不进一览 |
| `mmxr.158d4649` | `mmxr.debugmenu`       | `debugmenu`   | DEV_DebugMenuLoader | 加载原版调试菜单（由 `DEV_AgentBridge` 反射调用）                      | 开发工具，不进一览 |
| `mmxr.f100d864` | `mmxr.fov`             | `fov`         | MMXR 视野         | 第三人称相机 FOV 两档（舒适 / 原版，F6，键位条第 6 格），运动模糊强制关（`mmxr-tuning.json` 的 `FovComfortMul`） | 现行 |

## 拆分时的取号方式

例如把「队伍与战斗」拆成四块，各自用新代号算哈希并登记（示意，实际以 `MxId` 里新增的常量为准）：

| 新代号            | 显示名         | 从原插件带走的东西                                              |
| ------------- | ----------- | ------------------------------------------------------ |
| `party`  | MMXR 队伍跟随   | FollowStatePatch、DrivePatches、F9（F10 仅开发构建）       |
| `combat` | MMXR 战斗改造   | SeVolley、TeamIntercept（Require `MxId.MasterOverrides`） |
| `aggro`  | MMXR 警戒     | AggroRange + 现 `noaggro` 的 F8 冻结                        |
| `dlc`    | MMXR DLC 闸门 | DlcSaveGate                                            |

**已执行（1.18.0）**：`mmxr.5a3c01d1`（哈希源名 `mmxr.vehicle`）整体退役、标“已停用”保留，哈希不复用；原 `mmxr.8840434f`（`noaggro`）并入 `aggro` 同样退役。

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

* 2026-12-02：初版。原短名 guid（`mmxr.vehicle` 等）全部换成哈希；`mmxr.portrait.cfg` 由 deploy 改名为 `mmxr.21de58b0.cfg` 以保住立绘设置。新增 `Master Overrides` 行并让 `队伍与战斗` 对它声明可选依赖。

* 2026-12-02（续）：解除「冻结」提法。哈希源名降为归档字段，新增可自由改的「当前代号」列（`vehicle → squad`、`battle → noaggro`、`hud → unitinfo`、`keyhud → keypanel`、`debugoverlay → logview`、`lights → headlamp`、`loot → loottier`、`treasure → pickupglow`、`trophy → platinum`、`masteroverrides → mastertables`、`shared → center`）。guid 全部不变。
* 2026-12-02（续二）：三个插件换短名，`MMXR.Trophy → MMXR.Achievements`、`MMXR.Party → MMXR.VehicleFollow`、`MMXR.Treasure → MMXR.ChestGlow`；dll/工程/命名空间同步，guid 与哈希源名不动（`mmxr.trophy` / `mmxr.party` / `mmxr.treasure`），代号更新为 `achievements` / `teamfollow` / `chestglow`。
* 2026-12-02（续三）：两个代号再按语义收紧——`teamfollow → teamvehiclefollow`（点明"战车"）、`chestglow → pickupglow`（覆盖箱子与资源点，同原 `pickupglow`）；dll 名 `MMXR.VehicleFollow` / `MMXR.ChestGlow`，guid 仍为 `mmxr.party` / `mmxr.treasure`。
