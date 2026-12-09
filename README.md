# MMXR Modkit

《METAL MAX Xeno Reborn / 重装机兵 Xeno：重生》的 BepInEx 5 插件合集：**24 个插件、25 个 dll**（含共享库 `MMXR.Shared.dll`）。

所有改动都是运行时 Harmony 补丁：**不替换 `Assembly-CSharp.dll`，不动游戏目录里的任何原文件，不写存档**。卸载就是把 dll 删掉。

英文说明见 [docs/release/README.en.md](docs/release/README.en.md)（发布包里是 `README.md`）。

## 安装

### 前置

- Windows 64 位，Steam 版游戏（1.0.x）
- **不需要单独装 BepInEx**：包里自带 BepInEx 5.4.23.2（x64 / Mono 运行时）和注入代理 `version.dll`
- 环境必须是 BepInEx 5。6.x 或 IL2CPP 版会在启动时被直接拒绝，不会半加载地跑

### 三步

1. 完全退出游戏，包括托盘里的 `MMXR Launcher`。
2. 把压缩包解压到**游戏根目录**，覆盖同名文件。路径形如 `...\steamapps\common\Metal Max Xeno Reborn\`（Steam 库里右键游戏 → 管理 → 浏览本地文件）。
3. 从 Steam 启动游戏，或双击包根的 `MMXR Launcher.exe`。

不用改配置、不用备份游戏文件；从 Steam 点「开始游戏」一样会注入。

### 确认生效

日志在 `%USERPROFILE%\AppData\LocalLow\KADOKAWA GAMES\METAL MAX Xeno Reborn\Player.log`，里面应有一行：

```
插件声明 完成：共 23 个插件，共享库 MMXR.Shared X.Y.Z（构建 X.Y.Z+<sha>）
```

`X.Y.Z` 是你的包版本（包文件名与 Release tag 上写着的那个号）。

`BootSkip` 不引用共享库、要能单独发包，所以不计入这 23 个。进游戏按 **F1**，出现整屏插件一览就说明全部就绪。

### 已经装过 BepInEx

只解压 `BepInEx\plugins\` 里的 dll，**不要**覆盖 `BepInEx\core` 和根目录的 `version.dll`。

### 之前用 winhttp 装法的

两条注入链不能同时留：删掉 `winhttp.dll`，只留 `version.dll`。

### 启动器（可选）

`MMXR Launcher.exe` 用 `steam://rungameid/1637230` 拉起游戏，然后常驻托盘，把游戏没绑的鼠标键转发成键盘：

| 鼠标 | 转发成 | 作用 |
|---|---|---|
| 中键 | I | 指令菜单 |
| 左键 | 空格 | 互动 / 确认 |
| 右键 | H | 取消 |
| 滚轮上 / 下 | ↑ / ↓ | 菜单与列表上下 |
| 按住 W / S | 同时按住 O / P | 开车加速 / 刹车（走路仍是 W/S） |

只在游戏窗口位于前台时转发，切出去不会往游戏里塞键。退出游戏时它停掉转发并弹一次框问下一步：退出脚本、重新启动游戏，或留在托盘等下次启动自动接上。托盘菜单里也有「退出」。不想多一个常驻进程就删掉这个 exe，插件照常工作。

包根还有一份未编译的 `MMXR-Launcher.ahk`（AHK v2 脚本）：装过 AutoHotkey 的可以直接双击它，被杀软拦 exe 时用这个绕过，也方便自己改键位。两个二选一，别同时开。

### 卸载

- 只卸插件：删掉 `BepInEx\plugins\` 里下列 25 个文件。
- 整包卸掉：删 `BepInEx\`、根目录的 `version.dll`、`.doorstop_version`、`doorstop_config.ini`、`MMXR Launcher.exe`。

`BepInEx\config` 里的配置可以留着，插件不在就没人读。

```
MMXR.Shared.dll           MMXR.VehicleFollow.dll    MMXR.Combat.dll
MMXR.AggroRange.dll       MMXR.DlcGate.dll          MMXR.Hud.dll
MMXR.Headlamp.dll         MMXR.RarityBoost.dll      MMXR.TurretFollow.dll
MMXR.PhotoMode.dll        MMXR.ChestGlow.dll        MMXR.Portrait.dll
MMXR.Achievements.dll     MasterOverrides.dll       BootSkip.dll
KeyHints.dll              LogView.dll               MMXR.LanguageFix.dll
MMXR.FreeLook.dll         MMXR.TitleBgm.dll         MMXR.TitleCamera.dll
MMXR.Fov.dll              MMXR.BackgroundFps.dll    MMXR.BackgroundInput.dll
MMXR.VehicleRadio.dll
```

## 包里有什么

```
Metal Max Xeno Reborn\
├─ version.dll                 UnityDoorstop 4.3.0 注入代理
├─ .doorstop_version           Doorstop 版本标记，缺了代理拒绝工作
├─ doorstop_config.ini         指向 BepInEx\core；ignore_disable_switch = true
├─ MMXR Launcher.exe           可选启动器（AHK 编译，自带运行时）
├─ README.md / README.zh-CN.md 英文 / 中文说明
├─ CHANGELOG.md                版本记录
├─ LICENSE / THIRD-PARTY-NOTICES.txt
└─ BepInEx\
   ├─ core\                    BepInEx 5.4.23.2 x64 运行时（12 个 dll）
   ├─ plugins\                 24 个插件 + MMXR.Shared.dll
   └─ config\mmxr_overrides.txt  包内唯一自带内容的配置（204 条平衡规则）
```

## 插件

24 个正式件。`MMXR.Shared.dll` 是共享库（F1 面板、快捷键、日志、服务注册表都在这），不单独算插件。

按键不写在各插件行里——全部集中在下面的[快捷键表](#快捷键)，那张表由源码里的注册调用生成。

### 玩法与伙伴

| 插件 | 做什么 |
|---|---|
| 队友战车跟随 `MMXR.VehicleFollow.dll` | 队友驾驶的战车不再一脱战就躲进地形，按玩家车头方向一字纵队跟随；步行队员走原版跟随。步行时 20 m 内按 Interact 即可上车。停距、上车半径等参数在 `mmxr-tuning.json` |
| 战斗改造 `MMXR.Combat.dll` | 主动 SE 连射、队伍迎击互保。数值前提由 Master Overrides 提供（可选依赖），被动生效 |
| 警戒 `MMXR.AggroRange.dll` | 敌人发现距离按等级与威胁缩放，曲线在 `mmxr-aggro.json`；可临时抑制敌人警戒 |
| DLC 闸门 `MMXR.DlcGate.dll` | 按存档标记关掉 DLC 内容闸门，DLC 拥有标记不一致时也能读档 |
| 产出星级 `MMXR.RarityBoost.dll` | 掉落 / 制造 / 商店产出按概率抬星：+1/+2/+3/+4 依次 30% / 10% / 5% / 2%，单件封顶 ★5 |
| 宝箱光效 `MMXR.ChestGlow.dll` | 只给离玩家最近的道具箱挂原版发光预制体（`FX_MAP_Treasure_Scrap_01`），资源点不处理 |
| 炮塔跟随 `MMXR.TurretFollow.dll` | 自由视角下主炮底座跟随相机水平朝向，机枪随底座机械联动，不做独立旋转 |
| 战车电台 `MMXR.VehicleRadio.dll` | 乘车时停掉地图 BGM、改放点唱机曲子；下车、进战斗、换场景立刻交还原版 |
| Master Overrides `MasterOverrides.dll` | 按 `BepInEx\config\mmxr_overrides.txt` 改写 MasterData 表，不重打包 |

包内 `mmxr_overrides.txt` 的 204 条规则分三块：9 件迎击 SE 命中率 18–65 → 45–90、弹药归零、减重 ×0.6、耐久抬到 338–1350；141 件车辆 SE 减重 ×0.55；18 种原本拦不了的敌方招式开放迎击。删掉文件即全部回原版。

### 界面与操作

| 插件 | 做什么 |
|---|---|
| 信息界面 `MMXR.Hud.dll` | 敌人信息卡、常驻距离、准星瞄准距离、小地图实心 / 敌人标记 / 队友箭头、属性图标 |
| 按键提示 `KeyHints.dll` | 当前情境的原版键位图，并进 F1 面板顶部一起显示 |
| 日志回看 `LogView.dll` | 只收 MMXR 自己的日志，缓存有硬上限，可回看与导出文本 |
| 拍照模式 `MMXR.PhotoMode.dll` | 暂停游戏、接管主相机、轨道机位、隐藏 UI，存原生分辨率 PNG |
| 鼠标视角 `MMXR.FreeLook.dll` | 普通游玩时把鼠标位移补进自由视角相机（原版这条线只认方向键），灵敏度在 `mmxr-tuning.json` |
| 视野 `MMXR.Fov.dll` | 第三人称相机 FOV 两档（舒适 / 原版），运动模糊强制关 |

拍照模式内的操作：鼠标转向、滚轮变焦、WASD 平移机位、Space / Ctrl 升降、R 复位机位、H 隐藏己方（人 + 车）；快门与时间轴是注册键，见下表。

### 画面与氛围

| 插件 | 做什么 |
|---|---|
| 车灯 `MMXR.Headlamp.dll` | 三档照射距离（原版 / 更远 / 远光），另挂一套独立灯，不受昼夜开关影响 |
| 立绘 `MMXR.Portrait.dll` | 新档视觉模式置成織田 non，游戏内设置项照旧可改；老存档按自己的值显示 |
| 标题转台 `MMXR.TitleCamera.dll` | 标题画面让战车与角色整体缓慢自转，相机不动。参数在 `mmxr-tuning.json` 的 `TitleCam*` |
| 标题曲 `MMXR.TitleBgm.dll` | 只记录标题场景自己发出的 Wwise 事件名，不改任何行为（探针） |

### 启动、后台与修复

| 插件 | 做什么 |
|---|---|
| 开机跳过 `BootSkip.dll` | 跳过厂商 Logo / 片头，约 9 秒进标题。纯补丁，可单 dll 独立安装 |
| 语言修复 `MMXR.LanguageFix.dll` | 阻止 FULL 区域每次启动强制切英文，保留 `save_data10` 里已保存的语言 |
| 成就 `MMXR.Achievements.dll` | 补上原版永远收不到的第 43 条成就（`ACH_METAL_TO_THE_MAX`），Steam 不再卡 42/43 |
| 后台限帧 `MMXR.BackgroundFps.dll` | 窗口失焦 / 最小化时压帧率（默认 20，下限 10），回前台还原；游戏时钟按真实时间积分，不受影响 |
| 后台输入隔离 `MMXR.BackgroundInput.dll` | 非前台时不给 Rewired 输入模块喂输入，避免切窗口后标题选单被键盘点掉 |

## 快捷键

这张表按源码里 `MxHotkey.Register*` 的注册生成，不手写；标「仅 F1 面板打开时」的两条属于维护类，平时按不到，防游戏里误触。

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

全部可改：每个插件在 `BepInEx\config\mmxr.<短名>.cfg` 里存自己的键位（如 `mmxr.hud.cfg`、`mmxr.radio.cfg`），F1 面板显示当前生效的那一组。

`mmxr_keys.txt` / `mmxr_keys_defaults.txt` 是**游戏原生键位**（Rewired 自定义键位与默认快照），和上面这张表无关。

## 配置

全部在 `BepInEx\config\`，按需生成、带默认值，删掉哪个就重置哪部分。

| 文件 | 管什么 |
|---|---|
| `mmxr_overrides.txt` | MasterData 改写规则，包内唯一自带内容的配置，204 条平衡规则 |
| `mmxr-tuning.json` | 全局手感与界面数字：`MouseLook*`、`FovComfortMul`、`TitleCam*`、`NativeStopDist`、F1 面板行高与缩进 |
| `mmxr-aggro.json` | 警戒视距曲线 |
| `mmxr-se.json` | SE 连射 |
| `mmxr-intercept.json` | 队伍迎击 |
| `mmxr.<短名>.cfg` | 各插件自己的 BepInEx 配置：开关、键位、数值 |

## 兼容性

- **不改存档**：只读不写；无联网、无遥测（CSV 遥测只存在于开发构建）
- 与只替换贴图 / 模型的资源型 mod 共存
- **与替换 `Assembly-CSharp.dll` 的 mod 冲突**：那类做法整文件覆盖托管程序集，正好改掉本包要打补丁的方法，同装大概率补丁失配或行为翻倍。两种方式只选一种

## 出问题

1. 日志里没有那行「插件声明 完成」→ dll 没被加载：核对解压位置、BepInEx 版本、`BepInEx\plugins` 里有没有旧的重复 guid
2. F1 没反应 → 同上；另外确认没同时留着 `winhttp.dll`
3. 改了键不生效 → `mmxr.<短名>.cfg` 里该键被别的插件占了，日志会打「快捷键冲突 … 已改派」
4. 日志里出现 `HarmonyException` / `IL Compile Error` → 某个补丁与该游戏版本的方法体不匹配，该条跳过，其余照常生效，记下补丁名反馈即可

反馈问题时附上那行构建指纹和 `Player.log` 前 30 行。

## 从源码构建

开发环境、构建与部署脚本、CI、发布流程见 [CONTRIBUTING.md](CONTRIBUTING.md)；用 AI 编码代理改这个仓库的，看 [AGENTS.md](AGENTS.md)。插件身份与 guid 登记表在 [docs/plugin-center-registry.md](docs/plugin-center-registry.md)，版本历史在 [CHANGELOG.md](CHANGELOG.md)。

## 许可

代码 MIT，见 `LICENSE`。包内不含任何游戏资源；本项目为玩家自制，与 KADOKAWA Games、PQube 无关，METAL MAX 及相关商标归其各自所有者。
