# MMXR — 《重装机兵 Xeno：重生》插件包

面向 **METAL MAX Xeno Reborn**（Steam 版，1.0.x）的 BepInEx 5 插件合集。
24 个插件、25 个 dll（含共享库 `MMXR.Shared.dll`）。**不替换 `Assembly-CSharp.dll`**：所有改动都是运行时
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
- **战斗改造（MMXR.Combat）**：主炮打完后追加一件主动 SE（复用原版 `RashAttack`，只搭 1 件，机枪与 SE 行动不搭车），战斗开始与结束时回满 SE 弹——这两项是固定行为，没有配置开关；队伍迎击可用 `mmxr-intercept.json` 调。包内自带 `mmxr_overrides.txt`（488 条平衡规则）：9 件迎击 SE 弹药归零、减重 ×0.6、耐久抬到 338–1350；141 件车辆 SE 减重 ×0.55、141 件弹仓 ×1.5、152 件价格 ×0.6；迎击 SE 命中率保持原版 18–65；18 种原本拦不了的敌方招式开放迎击。删文件即全部回原版。
- **警戒（MMXR.AggroRange）**：按等级调敌人发现距离，可临时抑制敌人警戒。
- **信息界面（MMXR.Hud）**：敌人血条、小地图敌我图标、目标距离标签、敌人信息三档切换。
- **产出星级（MMXR.RarityBoost）**：掉落 / 制造 / 商店的产出按概率抬星：+1/+2/+3/+4 依次 30%/10%/5%/2%，单件最多到 ★5，概率可在 mmxr-tuning.json 改。
- **宝箱光效（MMXR.ChestGlow）**：只给离玩家最近的道具箱挂原版发光效果（实例化 `FX_MAP_Treasure_Scrap_01` 预制体），资源点不处理，不改原资源文件。
- **车灯（MMXR.Headlamp）**：战车车灯三档（原版 / 更远 / 远光）；另挂一套独立的灯，跟原版昼夜开关无关，白天也亮。
- **立绘（MMXR.Portrait）**：新档默认用原版（織田 non）立绘套，游戏内视觉模式设置项照旧可改；老存档按自己的值显示。不动任何 bundle。
- **成就（MMXR.Achievements）**：补上原版永远收不到的第 43 条成就（Steam 一直卡在 42/43）。只补这一条，不碰其他成就、不改存档其他字段。
- **DLC 闸门（MMXR.DlcGate）**：DLC 拥有标记不一致时仍能读档。
- **Master Overrides**：用 `BepInEx\config\mmxr_overrides.txt` 改 MasterData 表，一行一条规则，不用重打包。
- **按键提示（KeyHints）**：当前情境的原版键位图并进 F1 面板顶部；MMXR 各插件的快捷键也在 F1。
- **日志回看（LogView）**：回看 MMXR 自己的日志，缓存有硬上限，可导出文本。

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
插件声明 完成：共 23 个插件，共享库 MMXR.Shared X.Y.Z（构建 X.Y.Z+<sha>）
```

没有这一行说明 dll 没被加载（目录放错、BepInEx 版本不对、或旧版残留造成 GUID 冲突）。
反馈问题时附上这一行和 `Player.log` 前 30 行即可。

## 声明

玩家自制，与 KADOKAWA Games / PQube 无关；包内不含任何游戏资源。
代码许可 MIT，见 `LICENSE`。
