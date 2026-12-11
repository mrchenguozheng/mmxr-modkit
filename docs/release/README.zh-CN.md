# MMXR — 《重装机兵 Xeno：重生》插件包

面向 **METAL MAX Xeno Reborn**（Steam 版，1.0.x）的 BepInEx 5 插件合集。
25 个插件、26 个 dll（含共享库 `MMXR.Shared.dll`）。**不替换 `Assembly-CSharp.dll`**：所有改动都是运行时
Harmony 补丁，游戏本体文件一个字节都不动，卸载就是删 dll。

## 前置

- Windows 64 位
- Steam 版游戏
- **不需要单独装 BepInEx**：包里已经带了 BepInEx 5.4.23（x64 / Mono）和注入代理
  - 启动器与插件都按 BepInEx 5.4 编译，6.x / IL2CPP 环境会被直接拒绝加载，不会半死不活地跑。

## 安装

1. 把压缩包**解压到游戏根目录**（`...\Metal Max Xeno Reborn\`），覆盖同名文件。
2. 双击包根的 `MMXR Launcher.exe`，或直接从 Steam 启动游戏。

已经自己装过 BepInEx 的，只解压 `BepInEx\plugins\` 里的 dll 就行，别覆盖 `BepInEx\core` 和根目录的 `version.dll`。

注入走根目录的 `version.dll`（UnityDoorstop 4.3.0）。如果之前用的是 `winhttp.dll` 那套旧装法，两条注入链不要同时留：删掉 `winhttp.dll`，只留 `version.dll`。

不需要改配置、不需要备份游戏文件。从 Steam 库点「开始游戏」也会生效。

## 启动器（可选）

包里根目录有一个 **`MMXR Launcher.exe`**，双击它进游戏，它顺手把游戏没绑的鼠标键接上：

| 鼠标 | 转发成 | 作用 |
|---|---|---|
| 中键 | I | 指令菜单 |
| 左键 | 空格 | 互动 / 确认 |
| 右键 | H | 取消 |
| 滚轮上/下 | ↑ / ↓ | 菜单与列表上下 |
| 按住 W / S | 同时按住 O / P | 开车加速 / 刹车（走路仍然是 W/S） |

它只在你把游戏窗口切到前台时转发，切出去不会往游戏里塞键；游戏退出时停掉转发并弹一次框：退出脚本、重新启动游戏，或留在托盘等下次启动自动接上。托盘菜单里也有「退出」。
从 Steam 直接启动游戏也一样能玩，只是没有上面这几个鼠标映射——不想多一个常驻进程的话，删掉这个 exe 就行。

启动时它不强依赖 Steam：Steam 客户端在跑就走 Steam（成就、DLC、更新照常），没开就直接跑同目录的游戏主程序，起不来再回退 `steam://`。

包根另有一份未编译的 **`MMXR-Launcher.ahk`**（AHK v2 脚本）：装过 AutoHotkey 的可以直接双击它，被杀软拦下 exe 时用这个绕过，也方便自己改键位。exe 与 .ahk 二选一，别同时开。

## 卸载

把 `BepInEx\plugins\` 里下面这些文件删掉即可（配置留在 `BepInEx\config` 不影响，插件不在就没人读）：

<!-- dll-list:begin 由 plugins.json 生成，勿手改：python tools\mxxr.py gen-docs -->
```
MMXR.VehicleFollow.dll    MMXR.Combat.dll           MMXR.AggroRange.dll       MMXR.DlcGate.dll
MMXR.Hud.dll              MMXR.Headlamp.dll         MMXR.RarityBoost.dll      MMXR.CustomSort.dll
MMXR.TurretFollow.dll     MMXR.PhotoMode.dll        MMXR.ChestGlow.dll        MMXR.Portrait.dll
MMXR.Achievements.dll     MasterOverrides.dll       BootSkip.dll              KeyHints.dll
LogView.dll               MMXR.LanguageFix.dll      MMXR.FreeLook.dll         MMXR.TitleBgm.dll
MMXR.TitleCamera.dll      MMXR.Fov.dll              MMXR.BackgroundFps.dll    MMXR.BackgroundInput.dll
MMXR.VehicleRadio.dll
```
<!-- dll-list:end -->

`BepInEx\config` 里的配置可以留着，插件不在就没人读它们。

## 按键

这张表按源码里 `MxHotkey.Register*` 的注册生成。标「仅 F1 面板打开时」的两条属于维护类快捷键，平时按不到。

<!-- hotkey-table:begin 由 src 的 MxHotkey.Register* 生成，勿手改：python tools\mxxr.py gen-docs -->
| 键 | 作用 | 插件 |
| --- | --- | --- |
| F1 | 插件一览（开 / 关；内容多时翻页） | MMXR 插件中心 |
| F2 | 敌人信息：距离 / 不显示 / 信息卡 / 全部 | MMXR 信息界面 |
| F3 | 小地图：原版 / 实心 / 隐藏 | MMXR 信息界面 |
| F4 | 车灯：原版 / 更远 / 远光 | MMXR 车灯 |
| F5 | 拍照模式 | MMXR 拍照模式 |
| F6 | 视野：舒适 / 原版 | MMXR 视野 |
| F7 | 电台切歌 | MMXR 战车电台 |
| F8 | 电台开关 | MMXR 战车电台 |
| Ctrl+F8 | 回看最近日志（仅 F1 面板打开时） | MMXR 日志回看 |
| F9 | 拍一张 | MMXR 拍照模式 |
| Ctrl+F9 | 导出日志（仅 F1 面板打开时） | MMXR 日志回看 |
| Ctrl+F10 | 警戒抑制 | MMXR 警戒 |
| PageUp | 时间后退 | MMXR 拍照模式 |
| PageDown | 时间前进 | MMXR 拍照模式 |
<!-- hotkey-table:end -->

键位可在 `BepInEx\config\mmxr.<短名>.cfg` 里改（例如 `mmxr.hud.cfg`），F1 面板显示当前生效的一组；删掉对应文件即恢复默认。

## 功能

- **开机跳过（BootSkip）**：跳过厂商 Logo / 片头，约 9 秒进标题。
- **队友战车跟随（MMXR.VehicleFollow）**：队友驾驶的战车不再一脱离战斗就躲进地形，按玩家车头方向一字纵队跟着走；步行队员交还原版跟随。默认停距 4.5 m（`mmxr-tuning.json` 的 `NativeStopDist`，原版 3）。
- **战斗改造（MMXR.Combat）**：主炮打完后追加一件主动 SE（复用原版 `RashAttack`，只搭 1 件，机枪与 SE 行动不搭车），战斗开始与结束时回满 SE 弹——这两项是固定行为，没有配置开关；队伍迎击可用 `mmxr-intercept.json` 调。包内自带 `mmxr_overrides.txt`（488 条平衡规则）：9 件迎击 SE 弹药归零、减重 ×0.6、耐久抬到 338–1350；141 件车辆 SE 减重 ×0.55、141 件弹仓 ×1.5、152 件价格 ×0.3；迎击 SE 命中率保持原版 18–65；18 种原本拦不了的敌方招式开放迎击。删文件即全部回原版。
- **警戒（MMXR.AggroRange）**：按等级调敌人发现距离，可临时抑制敌人警戒。
- **信息界面（MMXR.Hud）**：敌人血条、小地图敌我图标、目标距离标签、敌人信息四档切换（距离 / 不显示 / 信息卡 / 全部）。
- **产出星级（MMXR.RarityBoost）**：掉落 / 制造 / 商店的产出按概率抬星：+1/+2/+3/+4 依次 30%/10%/5%/2%，单件最多到 ★5，概率可在 mmxr-tuning.json 改。
- **宝箱光效（MMXR.ChestGlow）**：只给离玩家最近的道具箱挂原版发光效果（实例化 `FX_MAP_Treasure_Scrap_01` 预制体），资源点不处理，不改原资源文件。
- **车灯（MMXR.Headlamp）**：战车车灯三档（原版 / 更远 / 远光）；另挂一套独立的灯，跟原版昼夜开关无关，白天也亮。
- **立绘（MMXR.Portrait）**：新档默认用原版（織田 non）立绘套，游戏内视觉模式设置项照旧可改；老存档按自己的值显示。不动任何 bundle。
- **成就（MMXR.Achievements）**：补上原版永远收不到的第 43 条成就（Steam 一直卡在 42/43）。只补这一条，不碰其他成就、不改存档其他字段。
- **DLC 闸门（MMXR.DlcGate）**：DLC 拥有标记不一致时仍能读档。
- **Master Overrides**：用 `BepInEx\config\mmxr_overrides.txt` 改 MasterData 表，一行一条规则，不用重打包。
- **按键提示（KeyHints）**：当前情境的原版键位图并进 F1 面板顶部；MMXR 各插件的快捷键也在 F1。
- **日志回看（LogView）**：回看 MMXR 自己的日志，缓存有硬上限，可导出文本。
- **改造菜单排序（MMXR.CustomSort）**：改造兵器四页（大砲 / 機銃 / SE / エンジン）用 Y 键切的排序档位各自记住，重开菜单或换页签回到上次那档。
- **拍照模式（MMXR.PhotoMode）**：暂停并接管主相机，轨道机位、隐藏 UI，F9 输出原生分辨率 PNG 到 `BepInEx\photos`。
- **鼠标视角（MMXR.FreeLook）**：普通游玩时把鼠标位移补进自由视角相机，灵敏度在 `mmxr-tuning.json`。
- **视野（MMXR.Fov）**：第三人称 FOV 两档（舒适 / 原版），运动模糊强制关。
- **标题转台（MMXR.TitleCamera）**：标题画面让战车与角色整体缓慢自转，参数在 `mmxr-tuning.json` 的 `TitleCam*`。
- **标题曲（MMXR.TitleBgm）**：标题画面轮播点唱机的 24 首 BGM。
- **战车电台（MMXR.VehicleRadio）**：乘车时停掉地图 BGM、改放点唱机曲子，下车 / 进战斗 / 换场景交还原版；F7 切歌、F8 开关。
- **后台限帧（MMXR.BackgroundFps）**：窗口失焦 / 最小化时压帧率（默认 20，下限 10），回前台还原，游戏时钟不受影响。
- **后台输入隔离（MMXR.BackgroundInput）**：非前台时不给 Rewired 输入模块喂输入，避免切窗口后标题选单被键盘点掉。
- **语言修复（MMXR.LanguageFix）**：阻止 FULL 区域每次启动强制切英文，保留存档里已保存的语言。

## 怎么用

默认键位，改键在 `BepInEx\config\mmxr.<短名>.cfg`，F1 面板上写的就是当前生效的那一组。

- **先按 F1**：打开整屏插件总览（面板标题写着「快捷键」），再按 F1 收起，内容多时翻页。每行左边是 `[开]` / `[关]`，右边是当前档位名和键位。底部「日志 / 诊断 / 遥测：需面板开着才响应；其余随时可按」——那几项维护键平时按不到。
- **战斗里**：F2 敌人信息四档（`距离` / `不显示` / `信息卡` / `全部`），F3 小地图三档（`原版` / `实心` / `隐藏`），F4 车灯三档（`原版` / `更远` / `远光`），F6 视野两档（`舒适` / `原版`），Ctrl+F10 警戒抑制。切完立即生效，不用重开场景。
- **拍照**：F5 进出，F9 拍一张，存到 `BepInEx\photos`（原生分辨率 PNG）。进去后屏幕下方常驻一块提示，列的是这次能用的操作：鼠标转机位、滚轮缩放、Q/E 变焦、WASD 平移、Space / Ctrl 升降、Shift ×8、R 复位机位、H 隐藏己方（人和车）、`[` `]` 或 PageUp / PageDown 挪游戏时间档（不跨天）。按 F5 没反应时看提示行：写着指令菜单开着、系统菜单开着、玩家控制被锁（对话/演出中），把对应界面关掉再来。
- **开车与队友**：队友战车按你的车头方向一字纵队跟随，没有键；步行靠近队友的车（约 20 m 内）按交互键上车；自由视角下主炮底座跟随镜头水平转，机枪随底座联动。想让鼠标在游戏里点选，用包根的启动器（见上面「启动器（可选）」）。
- **商店与改造**：改造兵器四页（大砲 / 機銃 / SE / エンジン）用 Y 键切的排序档位各自记住，重开菜单或换页签回到上次那档；档位下标在该插件 cfg 的 `[排序记忆]` 段（`cannon` / `machinegun` / `se` / `engine`，0 起）。
- **改数值**：`mmxr_overrides.txt` 改完要重启游戏才生效（只在启动时读一次），删掉即全原版。
- **装上就生效、不用操作**：队友跟随、战斗改造、警戒、DLC 闸门、产出星级、宝箱光效、炮塔跟随、车灯补光、立绘、标题转台与标题曲、开机跳过、语言修复、成就补全、后台限帧、后台输入隔离。

## 界面上写的是什么

**F1 面板**：标题 `快捷键`，右上 `快捷键 F1 收起`；顶部一段 `原版按键` 是游戏自己的键位图（动作名翻成中文：`加速` `刹车` `前进` `后退` `右转` `左转` `炮塔左转` `炮塔右转` `镜头左` `镜头右` `镜头上` `镜头下` `镜头回中` `交互` `乘降菜单` `行动菜单` `主菜单` `系统菜单` `换人` `逃跑开关`；键名也换中文，`空格` 是 Space、`回车` 是 Return；右侧状态 `战车` 或 `步行`，战斗中多一行 `战斗中`），琥珀色格子要按住 Shift；开关型行首 `[开]` / `[关]`。

**游戏原生按钮条**多 8 格：`快捷键` `敌人信息` `小地图` `车灯` `拍照模式` `视野` `电台切歌` `电台开关`。每格右侧跟当前档位名，即上面那几组名字（`距离`/`不显示`/`信息卡`/`全部`、`原版`/`实心`/`隐藏`、`原版`/`更远`/`远光`、`舒适`/`原版`、电台 `[开]`/`[关]`）。

**敌人信息卡**上插件只加三处：耐性行属性写单字 `物` `火` `电` `音` `冷` `光`，数值前缀 `吸`（≥100，打上去回血）/ `抗`（正数，减伤）/ `弱`（负数，加伤），例如 `电弱-100`；右下角橙色 `迎` 表示这个敌人至少有一个招式能被迎击；面板下沿是插件补的血条，`当前 / 上限` 数字只在 F2 第 4 档显示。

**拍照提示块**原文大致是：

```
移动鼠标旋转   ·   滚轮缩放   ·   Q/E 变焦
WASD 平移   ·   Space/Ctrl 升降   ·   Shift ×8
R 复位机位   ·   H 隐藏己方（人 + 车）
时间 06:00   ·   档 1/4   ·   [ ] / PgUp·PgDn 换档
半径 12.0 m   ·   焦段 55°
高度 3.0 m   ·   位置 ...
已保存：xxx.png
```

状态提示写成 `拍照模式：…`，拒绝进入时是 `游戏指令菜单开着，先选一个指令关掉` / `系统菜单开着，先关掉` / `玩家控制被锁（对话/演出中），此时拍照会拍进过场状态` 之一。

小地图与距离不放文字：小地图上是敌我三角标记，距离是纯数字（米）。

## 配置文件（`BepInEx\config`）

`mmxr_overrides.txt`、`mmxr-tuning.json`、`mmxr-aggro.json`、
`mmxr-intercept.json`、`mmxr_keys.txt`、`mmxr_keys_defaults.txt`。都是按需生成、
带默认值；删掉哪个就重置哪部分。其中 `mmxr_overrides.txt` 和 `mmxr_keys_defaults.txt`
是包内自带内容的两份：前者 488 条平衡规则（无限弹 / 减重 / 耐久 + 141 件 SE 减重 + 141 件 SE 弹仓 + 152 件 SE 价格 + 18 种敌弹可迎击），
删掉即回到原版数值；后者是原版键位快照，F1 面板顶部那块按键图只认这个文件，
删掉后那一块就不显示（不会自己长回来，从包里重新解压一份即可）。

## 兼容性

- **不改存档**：只读不写，无反作弊、不联网、不写遥测（CSV 遥测只存在于开发构建）。
- 与只替换贴图 / 模型的资源型 mod 可以共存。
- **与替换 `Assembly-CSharp.dll` 的 mod 冲突**（例如 Nexus 上的
  "Easy to change illustrations"、"Endless Hell Mod"）：那类做法整文件覆盖托管程序集，
  正好改掉本包要打补丁的方法，同装大概率补丁失配或行为翻倍。两种方式只选一种。

## 已知问题

- `LOOT 补丁暂挂 PatchShopBuyWindow: HarmonyException IL Compile Error`：这个版本上
  一条商店补丁被跳过，其余全部生效，无害。
- 小地图上的队友载具图标逻辑已实现，但手头没有带队友车的存档，尚未实证。

## 排查

日志在 `%USERPROFILE%\AppData\LocalLow\KADOKAWA GAMES\METAL MAX Xeno Reborn\Player.log`。
本包会打一行构建指纹：

```
插件声明 完成：共 24 个插件，共享库 MMXR.Shared X.Y.Z（构建 X.Y.Z+<sha>）
```

没有这一行说明 dll 没被加载（目录放错、BepInEx 版本不对、或旧版残留造成 GUID 冲突）。
反馈问题时附上这一行和 `Player.log` 前 30 行即可。

## 声明

玩家自制，与 KADOKAWA Games / PQube 无关；包内不含任何游戏资源。
代码许可 MIT，见 `LICENSE`。
