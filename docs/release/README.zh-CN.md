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

它只在你把游戏窗口切到前台时转发，切出去不会往游戏里塞键；游戏退出后它留在托盘里，下次启动自动接着转发，托盘菜单里有「退出」。
从 Steam 直接启动游戏也一样能玩，只是没有上面这几个鼠标映射——不想多一个常驻进程的话，删掉这个 exe 就行。

## 卸载

把 `BepInEx\plugins\` 里下面这些文件删掉即可（配置留在 `BepInEx\config` 不影响，插件不在就没人读）：

<!-- dll-list:begin 由 plugins.json 生成，勿手改：python tools\mxxr.py gen-docs -->
```
MMXR.VehicleFollow.dll    MMXR.Combat.dll           MMXR.AggroRange.dll       MMXR.DlcGate.dll
MMXR.Hud.dll              MMXR.Headlamp.dll         MMXR.RarityBoost.dll      MMXR.TurretFollow.dll
MMXR.PhotoMode.dll        MMXR.ChestGlow.dll        MMXR.Portrait.dll         MMXR.Achievements.dll
MasterOverrides.dll       BootSkip.dll              KeyHints.dll              LogView.dll
MMXR.LanguageFix.dll      MMXR.FreeLook.dll         MMXR.TitleBgm.dll         MMXR.TitleCamera.dll
MMXR.Fov.dll              MMXR.BackgroundFps.dll    MMXR.BackgroundInput.dll  MMXR.VehicleRadio.dll
```
<!-- dll-list:end -->

`BepInEx\config` 里的配置可以留着，插件不在就没人读它们。

## 按键

| 键 | 作用 |
|---|---|
| F1 | 全屏插件一览 / 状态面板（再按一次收起） |
| F2 | 当前情境下的按键提示 |
| F3 | 单位信息切换：不显示 → 仅距离 → 距离 + 血量 |
| F5 | 小地图实心底色 |
| F6 | 调试历史（缓存日志，最新在最下方） |
| F8 | 警戒抑制开关（敌人不再主动发现你） |
| F9 | 队友战车跟随诊断 |

其余快捷键（F3/F5/F6/F8/F9）只在 F1 一览打开时响应，收起后一律不触发。键位可在 `BepInEx\config\mmxr_keys.txt` 里改，`mmxr_keys_defaults.txt` 是默认表；
两个文件都删掉即恢复默认。

## 功能

- **开机跳过（BootSkip）**：跳过厂商 Logo / 片头，约 9 秒进标题。
- **队友战车跟随（MMXR.VehicleFollow）**：队友驾驶的战车不再一脱离战斗就躲进地形，按玩家车头方向一字纵队跟着走；步行队员交还原版跟随。默认停距 4.5 m（`mmxr-tuning.json` 的 `NativeStopDist`，原版 3）。F9 跟随诊断。
- **战斗改造（MMXR.Combat）**：SE 连射、队伍迎击行为，可用 `mmxr-se.json` / `mmxr-intercept.json` 调。包内自带 `mmxr_overrides.txt`（204 条平衡规则）：9 件迎击 SE 命中率 18~65 → 45~90、弹药归零、减重 ×0.6、耐久抬到 338~1350；141 件车辆 SE 减重 ×0.55；18 种原本拦不了的敌方招式开放迎击。删文件即全部回原版。
- **警戒（MMXR.AggroRange）**：按等级调敌人发现距离，F8 冻结警戒。
- **信息界面（MMXR.Hud）**：敌人血条、小地图敌我图标、目标距离标签、单位信息切换。
- **产出星级（MMXR.RarityBoost）**：掉落 / 制造 / 商店的产出按概率抬星：+1/+2/+3/+4 依次 30%/10%/5%/2%，单件最多到 ★5，概率可在 mmxr-tuning.json 改。
- **宝箱光效（MMXR.ChestGlow）**：只给离玩家最近的道具箱挂原版发光效果（实例化 `FX_MAP_Treasure_Scrap_01` 预制体），资源点不处理，不改原资源文件。
- **车灯（MMXR.Headlamp）**：战车车灯三档（关 / 更远 / 更亮），F11 循环；另挂一套独立的灯，跟原版昼夜开关无关，白天也亮。
- **立绘（MMXR.Portrait）**：新档默认用原版（織田 non）立绘套，游戏内视觉模式设置项照旧可改；老存档按自己的值显示。不动任何 bundle。
- **成就（MMXR.Achievements）**：补上原版永远收不到的第 43 条成就（Steam 一直卡在 42/43）。只补这一条，不碰其他成就、不改存档其他字段。
- **DLC 闸门（MMXR.DlcGate）**：DLC 拥有标记不一致时仍能读档。
- **Master Overrides**：用 `BepInEx\config\mmxr_overrides.txt` 改 MasterData 表，一行一条规则，不用重打包。
- **按键提示（KeyHints）**：按住 F2 显示当前情境的原版键位；MMXR 各插件的快捷键见 F1。
- **日志回看（LogView）**：F6 回看 MMXR 自己的日志，缓存有硬上限，可导出文本。

## 配置文件（`BepInEx\config`）

`mmxr_overrides.txt`、`mmxr-tuning.json`、`mmxr-aggro.json`、`mmxr-se.json`、
`mmxr-intercept.json`、`mmxr_keys.txt`、`mmxr_keys_defaults.txt`。都是按需生成、
带默认值；删掉哪个就重置哪部分。其中 `mmxr_overrides.txt` 是包内唯一自带内容的
一个（204 条平衡规则：迎击命中率 / 无限弹 / 减重 / 耐久 + 141 件 SE 减重 + 18 种敌弹可迎击），
删掉即回到原版数值。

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
插件声明 完成：共 13 个插件，共享库 MMXR.Shared 1.19.0（构建 1.19.0+<sha>）
```

没有这一行说明 dll 没被加载（目录放错、BepInEx 版本不对、或旧版残留造成 GUID 冲突）。
反馈问题时附上这一行和 `Player.log` 前 30 行即可。

## 声明

玩家自制，与 KADOKAWA Games / PQube 无关；包内不含任何游戏资源。
代码许可 MIT，见 `LICENSE`。
