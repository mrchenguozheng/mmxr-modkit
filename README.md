# MMXR Modkit

《METAL MAX Xeno Reborn / 重装机兵 Xeno：重生》的 BepInEx 5 插件合集：**25 个插件、26 个 dll**（含共享库 `MMXR.Shared.dll`）。

三条硬承诺：

- 所有改动都是运行时 Harmony 补丁，**不替换 `Assembly-CSharp.dll`**，不动游戏目录里的原文件，不写存档；
- 卸载就是把 dll 删掉，配置留着也不会被读；
- 不需要单独装 BepInEx，包里自带运行时与注入代理（版本见下表）。

英文 / 日本語 / 한국어 说明见 [docs/release/README.en.md](docs/release/README.en.md)；打包时它会被改名成包根的 `README.md`。

## 这是什么

给《重装机兵 Xeno：重生》补原版缺的那部分：信息显示（血条、距离、小地图标记）、拍照模式、队友战车跟随、鼠标视角、按键提示，以及一套不改游戏文件就能调数值的平衡覆盖表（SE 减重、弹仓、价格）。

实现方式是 BepInEx 5 + Harmony：插件在游戏加载完成后给具体方法打运行时补丁，不碰 `Assembly-CSharp.dll`、不重打包资源、不改存档。因此它和只换贴图 / 模型的资源型 mod 能共存；和整文件替换 `Assembly-CSharp.dll` 的 mod 不能共存，那类做法会正好改掉本包要打补丁的方法。

游戏本身不会再有官方更新，插件按当前版本（Steam 1.0.x）的确定结构实现，不做运行期兼容探测。

## 包里有什么

```
Metal Max Xeno Reborn\
├─ winhttp.dll                 UnityDoorstop 注入代理（版本见下表）
├─ .doorstop_version           Doorstop 版本标记，缺了代理拒绝工作
├─ doorstop_config.ini         指向 BepInEx\core；ignore_disable_switch = true
├─ MMXR Launcher.exe           启动器（AHK 编译，自带运行时；用法见安装第 3 步，别跳过）
├─ MMXR-Launcher.ahk           启动器源码（AHK v2；装了 AutoHotkey 可直接跑这个，和 exe 二选一）
├─ README.md / README.zh-CN.md 包内说明：英日韩（由 README.en.md 改名而来）/ 中文
├─ CHANGELOG.md                版本记录
├─ LICENSE / THIRD-PARTY-NOTICES.txt
└─ BepInEx\
   ├─ core\                    BepInEx x64 运行时（12 个 dll，版本见下表）
   ├─ plugins\                 25 个插件 + MMXR.Shared.dll（共 26 个 dll）
   └─ config\mmxr_overrides.txt  包内唯一自带内容的配置（470 条平衡规则）
```

### 插件

25 个正式件。`MMXR.Shared.dll` 是共享库（F1 面板、快捷键、日志、服务注册表都在这），不单独算插件。

按键不写在各插件行里，全部集中在下面的[快捷键](#快捷键)，那张表由源码里的注册调用生成。

**玩法与伙伴**

| 插件 | 做什么 |
|---|---|
| 队友战车跟随 `MMXR.VehicleFollow.dll` | 队友驾驶的战车不再一脱战就躲进地形，按玩家车头方向一字纵队跟随；步行队员走原版跟随。步行时 20 m 内按 Interact 即可上车。停距等参数在 `mmxr-tuning.json` |
| 战斗改造 `MMXR.Combat.dll` | 主动 SE 连射、队伍迎击互保。数值前提由 Master Overrides 提供（可选依赖），被动生效 |
| 警戒 `MMXR.AggroRange.dll` | 敌人发现距离按等级与威胁缩放，曲线在 `mmxr-aggro.json`；可临时抑制敌人警戒 |
| DLC 闸门 `MMXR.DlcGate.dll` | 按存档标记关掉 DLC 内容闸门，DLC 拥有标记不一致时也能读档 |
| 产出星级 `MMXR.RarityBoost.dll` | 掉落 / 制造 / 商店产出按概率抬星：+1/+2/+3/+4 依次 30% / 10% / 5% / 2%，单件封顶 ★5 |
| 宝箱光效 `MMXR.ChestGlow.dll` | 只给离玩家最近的道具箱挂原版发光预制体（`FX_MAP_Treasure_Scrap_01`），资源点不处理 |
| 炮塔跟随 `MMXR.TurretFollow.dll` | 自由视角下主炮底座跟随相机水平朝向，机枪随底座机械联动，不做独立旋转 |
| 战车电台 `MMXR.VehicleRadio.dll` | 乘车时停掉地图 BGM、改放点唱机曲子；下车、进战斗、换场景立刻交还原版 |
| Master Overrides `MasterOverrides.dll` | 按 `BepInEx\config\mmxr_overrides.txt` 改写 MasterData 表，不重打包 |

**界面与操作**

| 插件 | 做什么 |
|---|---|
| 信息界面 `MMXR.Hud.dll` | 敌人信息卡、常驻距离、准星瞄准距离、小地图实心 / 敌人标记 / 队友箭头、属性图标、原生按钮条上补 8 格插件键位 |
| 改造菜单排序 `MMXR.CustomSort.dll` | 改造兵器四页（大砲 / 機銃 / SE / エンジン）用 Y 键切的排序档位各自记住，重开菜单或换页签回到上次那档；档位下标在该插件 cfg 的 `[排序记忆]` 段 |
| 按键提示 `KeyHints.dll` | 当前情境的原版键位图，并进 F1 面板顶部一起显示 |
| 日志回看 `LogView.dll` | 只收 MMXR 自己的日志，缓存有硬上限，可回看与导出文本 |
| 拍照模式 `MMXR.PhotoMode.dll` | 暂停游戏、接管主相机、轨道机位、隐藏 UI，存原生分辨率 PNG |
| 鼠标视角 `MMXR.FreeLook.dll` | 普通游玩时把鼠标位移补进自由视角相机（原版这条线只认方向键），灵敏度在 `mmxr-tuning.json` |
| 视野 `MMXR.Fov.dll` | 第三人称相机 FOV 两档（舒适 / 原版），运动模糊强制关 |

拍照模式内的操作：鼠标转向、滚轮变焦、Q/E 变焦、WASD 平移机位、Space / Ctrl 升降、Shift ×8、R 复位机位、H 隐藏己方（人 + 车）；快门与时间轴是注册键，见下表。

**画面与氛围**

| 插件 | 做什么 |
|---|---|
| 车灯 `MMXR.Headlamp.dll` | 三档照射距离（原版 / 更远 / 远光），另挂一套独立灯，不受昼夜开关影响 |
| 立绘 `MMXR.Portrait.dll` | 新档默认用織田 non 新绘立绘，老存档不动；原版开关只在难度解锁后出现，普通档用 `mmxr.portrait.cfg` 的 `ForceOdanon=false` 回原版 |
| 标题转台 `MMXR.TitleCamera.dll` | 标题画面让战车与角色整体缓慢自转，相机不动。参数在 `mmxr-tuning.json` 的 `TitleCam*` |
| 标题曲 `MMXR.TitleBgm.dll` | 标题画面轮播点唱机的 24 首 BGM（探针式记录，不改行为） |

**启动、后台与修复**

| 插件 | 做什么 |
|---|---|
| 开机跳过 `BootSkip.dll` | 跳过厂商 Logo / 片头，约 9 秒进标题。纯补丁，可单 dll 独立安装 |
| 语言修复 `MMXR.LanguageFix.dll` | 阻止 FULL 区域每次启动强制切英文，保留 `save_data10` 里已保存的语言 |
| 成就 `MMXR.Achievements.dll` | 补上原版永远收不到的第 43 条成就（`ACH_METAL_TO_THE_MAX`），Steam 不再卡 42/43 |
| 后台限帧 `MMXR.BackgroundFps.dll` | 窗口失焦 / 最小化时压帧率（默认 20，下限 10），回前台还原；游戏时钟按真实时间积分，不受影响 |
| 后台输入隔离 `MMXR.BackgroundInput.dll` | 非前台时不给 Rewired 输入模块喂输入，避免切窗口后标题选单被键盘点掉 |

### 平衡覆盖表

包内 `mmxr_overrides.txt` 的 470 条规则分六类：迎击 SE 无限弹 9 件、迎击 SE 减重 ×0.6 9 件、迎击 SE 耐久绝对值 18 件、车辆 SE 减重 ×0.55 141 件、SE 弹仓 ×1.5 141 件、SE 价格 ×0.3 152 件；另有一节「迎击 SE 命中率」保持原版不覆盖（0 条）。敌方哪些弹药能被迎击一律按原版，不动；删掉文件即全部回原版。

### 配置文件

全部在 `BepInEx\config\`，按需生成、带默认值，删掉哪个就重置哪部分。

| 文件 | 管什么 |
|---|---|
| `mmxr_overrides.txt` | MasterData 改写规则，包内唯一自带内容的配置，470 条平衡规则 |
| `mmxr-tuning.json` | 全局手感与界面数字：`MouseLook*`、`FovComfortMul`、`TitleCam*`、`NativeStopDist`、F1 面板行高与缩进 |
| `mmxr-aggro.json` | 警戒视距曲线 |
| `mmxr-intercept.json` | 队伍迎击 |
| `mmxr.<短名>.cfg` | 各插件自己的 BepInEx 配置：开关、键位、数值 |

## 怎么安装

### 前置

- Windows 64 位，Steam 版游戏（1.0.x）
- **不需要单独装 BepInEx**：包里自带 BepInEx（x64 / Mono 运行时）和注入代理 `winhttp.dll`
- 环境必须是 BepInEx 5。6.x 或 IL2CPP 版会在启动时被直接拒绝，不会半加载地跑

随包运行时版本：

<!-- versions:begin 由 versions.json 生成，勿手改：python tools/mxxr.py gen-docs -->
| 项 | 版本 |
| --- | --- |
| BepInEx（随包，x64 / Mono） | 5.4.23.6 |
| UnityDoorstop（随包） | 4.6.0 |
| 可用的 BepInEx | 5.4.23.x（5.4.23.2 起） |

<!-- versions:end -->


### 三步

1. 完全退出游戏，包括托盘里的 `MMXR Launcher`。
2. 把压缩包解压到**游戏根目录**，覆盖同名文件。路径形如 `...\steamapps\common\Metal Max Xeno Reborn\`（Steam 库里右键游戏 → 管理 → 浏览本地文件）。
3. 用包根的 `MMXR Launcher.exe` 启动游戏（它自己会拉起 Steam 版），不要从 Steam 直接点「开始游戏」。

不用改配置、不用备份游戏文件。插件注入跟从哪启动没关系，但鼠标映射只有 launcher 给：不经过它，中键开指令菜单、左键确认、右键取消、滚轮翻列表、按住 W/S 补 O/P 当油门刹车就全都没有，菜单点选还得回键盘，操作跟原版一样别扭。

### 确认生效

日志在 `%USERPROFILE%\AppData\LocalLow\KADOKAWA GAMES\METAL MAX Xeno Reborn\Player.log`，里面应有一行：

```
插件声明 完成：共 24 个插件，共享库 MMXR.Shared X.Y.Z（构建 X.Y.Z+<sha>）
```

行里写 24 是因为 `BootSkip` 不引用共享库、不参与声明；dll 仍是 26 个。

`X.Y.Z` 是你的包版本（包文件名与 Release tag 上写着的那个号）。

`BootSkip` 不引用共享库、要能单独发包，所以不计入这 24 个。进游戏按 **F1**，出现整屏插件一览就说明全部就绪。

### 已经装过 BepInEx

只解压 `BepInEx\plugins\` 里的 dll，**不要**覆盖 `BepInEx\core` 和根目录的 `winhttp.dll`。

### 之前用 winhttp 装法的

本包用根目录的 `winhttp.dll` 注入。如果游戏根还留着别的注入代理（比如以前试过的 `version.dll`），两条注入链不要同时存在，删掉旧的那条，只留 `winhttp.dll`。

### 启动器（必装）

`MMXR Launcher.exe` 用 `steam://rungameid/1637230` 拉起游戏，然后常驻托盘，把游戏没绑的鼠标键转发成键盘：

| 鼠标 | 转发成 | 作用 |
|---|---|---|
| 中键 | I | 指令菜单 |
| 左键 | 空格 | 互动 / 确认 |
| 右键 | H | 取消 |
| 滚轮上 / 下 | ↑ / ↓ | 菜单与列表上下 |
| 按住 W / S | 同时按住 O / P | 开车加速 / 刹车（走路仍是 W/S） |

只在游戏窗口位于前台时转发，切出去不会往游戏里塞键。退出游戏时它停掉转发并弹一次框问下一步：退出脚本、重新启动游戏，或留在托盘等下次启动自动接上。托盘菜单里也有「退出」。删掉这个 exe 插件照常工作，但鼠标就只剩插件补的那条视角，点选、滚轮、油门刹车全回键盘——这个包要的“操作顺手”有一半在这个 exe 里。

包根还有一份未编译的 `MMXR-Launcher.ahk`（AHK v2 脚本）：装过 AutoHotkey 的可以直接双击它，被杀软拦 exe 时用这个绕过，也方便自己改键位。两个二选一，别同时开。

### 卸载

- 只卸插件：删掉 `BepInEx\plugins\` 里下列 26 个文件。
- 整包卸掉：删 `BepInEx\`、根目录的 `winhttp.dll`、`.doorstop_version`、`doorstop_config.ini`、`MMXR Launcher.exe`。

`BepInEx\config` 里的配置可以留着，插件不在就没人读。

```
MMXR.Shared.dll           MMXR.VehicleFollow.dll    MMXR.Combat.dll
MMXR.AggroRange.dll       MMXR.DlcGate.dll          MMXR.Hud.dll
MMXR.Headlamp.dll         MMXR.RarityBoost.dll      MMXR.TurretFollow.dll
MMXR.CustomSort.dll       MMXR.PhotoMode.dll        MMXR.ChestGlow.dll
MMXR.Portrait.dll         MMXR.Achievements.dll     MasterOverrides.dll
BootSkip.dll              KeyHints.dll              LogView.dll
MMXR.LanguageFix.dll      MMXR.FreeLook.dll         MMXR.TitleBgm.dll
MMXR.TitleCamera.dll      MMXR.Fov.dll              MMXR.BackgroundFps.dll
MMXR.BackgroundInput.dll  MMXR.VehicleRadio.dll
```

## 安装后怎么用

按场景写，默认键位。所有键都能在 `BepInEx\config` 里改，改完看 F1 面板上写的那一组就是当前生效的。

### 刚进游戏先按 F1

F1 打开整屏的「快捷键」面板，再按一次收起，内容多时翻页。面板分几段：游戏原生键位图、这个包里全部插件与它们占用的键、日志这类维护项。每行左边是 `[开]` 或 `[关]`，右边是当前档位名和键位。

底部写着「Ctrl 组合的维护键：需面板开着才响应」的那几项，平时按不到，避免在游戏里误触。

### 战斗中随手切

| 按什么 | 会怎样 |
|---|---|
| F2 | 敌人信息四档：`距离`（默认，只给准星目标标距离）→ `不显示` → `信息卡`（原生敌人面板加血条，条上不写数字）→ `全部`（血条再带「当前 / 上限」） |
| F3 | 小地图三档：`原版`（半透明）→ `实心` → `隐藏` |
| F4 | 车灯三档：`原版`（交给游戏按昼夜开关）→ `更远` → `远光` |
| F6 | 视野两档：`舒适`（视野放大，默认）/ `原版`；运动模糊始终关着 |
| F7 / F8 | 电台下一首 / 开关，只在乘车时有效 |

切完立即生效，不用重开场景。当前档位名直接写在游戏原生按钮条上。

### 拍照

F5 进出拍照模式，F9 拍一张（原生分辨率 PNG，存到 `BepInEx\photos`）。

进去以后屏幕下方常驻一块提示，列的就是这一次能用的操作：鼠标转机位、滚轮缩放、Q/E 变焦、WASD 平移、Space / Ctrl 升降、按住 Shift 速度 ×8、R 复位机位、H 隐藏己方（人和车，再按恢复）、用 `[` `]` 或 PageUp / PageDown 把游戏时间前后挪一档（不跨天，画面光影跟着变）。

按 F5 没反应时看提示行最上面那句：写着「游戏指令菜单开着」「系统菜单开着」「玩家控制被锁（对话/演出中）」时，先把对应界面关掉。

### 开车与队友

- 队友战车按你的车头方向成一字纵队跟着走，没有键，被动生效；停距在 `mmxr-tuning.json` 的 `NativeStopDist`。
- 步行时靠近队友的车（约 20 m 内）按交互键上车。
- 自由视角下主炮底座跟着镜头水平转，机枪随底座联动，同样没有键。

### 想让鼠标在游戏里干活

包里的鼠标插件只补自由视角，点选不归它管。包根的 `MMXR Launcher.exe` 把没绑的鼠标键转成键盘：中键 = 指令菜单，左键 = 互动 / 确认（合成界面也用它），右键 = 取消，滚轮 = 菜单上下，按住 W / S 时补按 O / P 当油门刹车。对照表见上面[启动器（必装）](#启动器必装)。这个 exe 不是可选项——没有它，点菜单、翻列表、开车加减速都得回键盘，跟原版一样别扭。

### 商店与改造菜单的排序

改造兵器四页（大砲 / 機銃 / SE / エンジン）用 Y 键切的排序档位，`MMXR 改造菜单排序` 会各自记住，重开菜单或换页签回来还是上次那档。档位下标存在该插件自己的 cfg（`[排序记忆]` 段的 `cannon` / `machinegun` / `se` / `engine`，0 起），想固定某一档直接改这里。

### 改数值

`BepInEx\config\mmxr_overrides.txt` 是包里唯一自带内容的配置，改完重启游戏才生效——它只在启动时读一次。删掉这个文件就是全原版数值。

### 装上就生效、不用操作的功能

队友战车跟随、战斗改造（SE 连射与队伍迎击）、警戒、DLC 闸门、产出星级、宝箱光效、炮塔跟随、车灯（含另挂的一套独立灯）、立绘、标题转台、标题曲、开机跳过、语言修复、成就补全、后台限帧、后台输入隔离。这些没有键位，也没有档位，F1 面板里只占一行说明。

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
| PageUp | 时间后退 | MMXR 拍照模式 |
| PageDown | 时间前进 | MMXR 拍照模式 |
<!-- hotkey-table:end -->

全部可改：每个插件在 `BepInEx\config\mmxr.<短名>.cfg` 里存自己的键位（如 `mmxr.hud.cfg`、`mmxr.radio.cfg`），F1 面板显示当前生效的那一组。

`mmxr_keys.txt` / `mmxr_keys_defaults.txt` 是**游戏原生键位**（Rewired 自定义键位与默认快照），和上面这张表无关。

## 界面上写的是什么

这一节把插件往屏幕上写的字逐条列出来。认字之外，也方便拿截图对照着看。

### F1 面板

| 屏幕上写的 | 在哪 | 意思 |
|---|---|---|
| `快捷键` | 面板标题 | 这是插件总览，不是游戏菜单 |
| `快捷键 F1 收起` | 标题右侧 | 再按一次 F1 关掉面板 |
| `原版按键` | 面板顶部一段 | 这一段是游戏自己的键位图，不是插件加的 |
| `琥珀色键需按住 Shift` | 键位图段边角 | 图里琥珀色的格子要按住 Shift 组合按 |
| `[开]` / `[关]` | 开关型条目行首 | 这一项现在开着还是关着 |
| `Ctrl 组合的维护键：需面板开着才响应` | 面板底部 | 维护类按键只在面板打开时有效 |
| `MMXR 信息界面`、`MMXR 车灯` 之类 | 各行名称 | 插件的显示名，和 `plugins.json` 里的登记一一对应 |

键位图里把动作名翻成中文写，例如 `加速` `刹车` `前进` `后退` `右转` `左转` `炮塔左转` `炮塔右转` `镜头左` `镜头右` `镜头上` `镜头下` `镜头回中` `交互` `乘降菜单` `行动菜单` `主菜单` `系统菜单` `换人` `逃跑开关`；键名也换中文，`空格` 是 Space，`回车` 是 Return。图右侧的状态标签是 `战车` 或 `步行`，战斗时下面多一行 `战斗中`。

### 游戏原生按钮条

HUD 插件会往游戏原生的按钮条里加 8 格：`快捷键` `敌人信息` `小地图` `车灯` `拍照模式` `视野` `电台切歌` `电台开关`。每格右侧跟着当前档位名，和上面「怎么用」表里的名字一致：

| 档位名 | 属于 | 含义 |
|---|---|---|
| `距离` / `不显示` / `信息卡` / `全部` | 敌人信息 | F2 四档 |
| `原版` / `实心` / `隐藏` | 小地图 | F3 三档 |
| `原版` / `更远` / `远光` | 车灯 | F4 三档 |
| `舒适` / `原版` | 视野 | F6 两档 |
| `[开]` / `[关]` | 电台 | F8 开关 |

### 敌人信息卡上插件加的部分

游戏原生面板不动，插件只加三处：

| 屏幕上写的 | 位置 | 意思 |
|---|---|---|
| `物` `火` `电` `音` `冷` `光` | 耐性行 | 六个属性名的单字缩写 |
| `吸` / `抗` / `弱` + 数字，如 `电弱-100` | 耐性行数值 | `吸` = ≥100，打上去回血；正数 = 抗性减伤；负数 = 弱点加伤 |
| 橙色 `迎` | 面板右下角 | 这个敌人至少有一个招式能被迎击 |
| 血条与 `当前 / 上限` | 面板下沿 | 插件补的血条；数字只在 F2 第 4 档显示 |

### 拍照模式的提示行

进入后底部常驻，原文顺序大致是：

```
移动鼠标旋转   ·   滚轮缩放   ·   Q/E 变焦
WASD 平移   ·   Space/Ctrl 升降   ·   Shift ×8
R 复位机位   ·   H 隐藏己方（人 + 车）
时间 06:00   ·   档 1/4   ·   [ ] / PgUp·PgDn 换档
半径 12.0 m   ·   焦段 55°
高度 3.0 m   ·   位置 ...
已保存：xxx.png
```

`档 1/4` 是四档时间里的第几档；后面几行依次是机位半径与焦段、机位高度与位置、最近一次的存图文件名。

状态提示写成 `拍照模式：…`，拒绝进入时那半句是：

- `游戏指令菜单开着，先选一个指令关掉`
- `系统菜单开着，先关掉`
- `玩家控制被锁（对话/演出中），此时拍照会拍进过场状态`
- `改不了时间：GameManager 不在（还在标题页？）`

### 小地图与距离

这两处不放文字：小地图上是敌人与队友的三角标记，距离是纯数字（米）。

## 兼容性

- **不改存档**：只读不写；无联网、无遥测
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
