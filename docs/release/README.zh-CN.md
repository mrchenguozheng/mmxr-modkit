# MMXR — 《重装机兵 Xeno：重生》插件包

面向 **METAL MAX Xeno Reborn**（Steam 版，1.0.x）的 BepInEx 5 插件合集：25 个插件、26 个 dll（含共享库 `MMXR.Shared.dll`）。

**不替换&#x20;**`Assembly-CSharp.dll`：所有改动都是运行时 Harmony 补丁，游戏本体文件一个字节都不动，卸载就是删 dll。

## 这是什么

给原版补它缺的那部分：信息显示（血条、距离、小地图标记）、拍照模式、队友战车跟随、鼠标视角、按键提示，以及一套不改游戏文件就能调数值的平衡覆盖表（SE 减重、弹仓、价格）。

因为全部走运行时补丁，它和只换贴图 / 模型的资源型 mod 能共存；和整文件替换 `Assembly-CSharp.dll` 的 mod 不能共存，见下面的兼容性。

## 包里有什么

包根是注入代理与启动器，`BepInEx\` 下是运行时、插件和唯一自带内容的配置：



```
Metal Max Xeno Reborn\
├─ winhttp.dll                 UnityDoorstop 注入代理
├─ .doorstop_version           Doorstop 版本标记
├─ doorstop_config.ini         指向 BepInEx\core
├─ MMXR Launcher.exe           启动器（用法见安装第 2 步，别跳过）
├─ MMXR-Launcher.ahk           启动器源码（AHK v2，和 exe 二选一）
├─ README.md / README.zh-CN.md 包内说明：英日韩（由 README.en.md 改名而来）/ 中文
└─ BepInEx\
   ├─ core\                    BepInEx 运行时（版本见下表）
   ├─ plugins\                 25 个插件 + MMXR.Shared.dll
   └─ config\mmxr_overrides.txt  470 条平衡规则
```

### 插件清单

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

### 功能一览

顺序按 “第一眼能看见的 → 要专门去看的 → 后台修 bug 的” 排，括号里是插件名。

**鼠标与键位**



* **鼠标视角（MMXR.FreeLook）**：普通游玩时把鼠标位移补进自由视角相机，灵敏度在 `mmxr-tuning.json`。

* **视野（MMXR.Fov）**：F6 两档（舒适把竖直 FOV 从 35° 开到 50.75° / 原版），两档都强制关掉运动模糊。

**界面上看到的信息**



* **信息界面（MMXR.Hud）**：敌人信息卡（名字 / 血条 / 五项耐性 / 距离档）、常驻距离标签、准星测距、小地图敌我图标、属性图标、原生按钮条多 8 格。F2 四档：距离 / 不显示 / 信息卡 / 全部，血量数字只在最后一档。

**面板、日志与菜单**



* **插件中心（MMXR.Shared）**：不是插件 ——F1 面板布局、键位注册、日志缓存、服务登记；其余 24 个插件都引用它，缺了直接加载失败。

* **按键提示（KeyHints）**：当前情境的原版键位图并进 F1 面板顶部。

* **日志回看（LogView）**：只缓存 MMXR 自己的日志（有硬上限），Ctrl+F8 回看、Ctrl+F9 导出。

* **改造菜单排序（MMXR.CustomSort）**：改造兵器四页用 Y 键切的排序档位各自记住，重开菜单或换页签回到上次那档。

**拍照模式**



* **拍照模式（MMXR.PhotoMode）**：F5 暂停并接管主相机，轨道机位；F9 输出原生分辨率 PNG 到 `BepInEx\photos`；PgUp / PgDn 挪游戏内时间档，不跨日。

**队友与战斗**



* **队友战车跟随（MMXR.VehicleFollow）**：队友战车按玩家车头方向一字纵队跟随，默认停距 4.5 m（`mmxr-tuning.json` 的 `NativeStopDist`，原版 3）；步行队员交还原版跟随。

* **战斗改造（MMXR.Combat）**：主炮打完后追加一件打得出去的主动 SE，战斗开始与结束时回满 SE 弹；全队互保迎击，参数在 `mmxr-intercept.json`。

* **炮塔跟随（MMXR.TurretFollow）**：自由视角下主炮底座跟随相机水平朝向，机枪随底座联动，不做独立旋转。

* **警戒（MMXR.AggroRange）**：只看 “这只怪对你有多威胁”，不看等级 ——`q = max(敌方血量, 敌方攻击) / 我方耐久`，弱杂兵视距缩到 65%（步行）/ 45%（坐车），和你一样硬的照旧；空中单位和已在战斗中的不缩。

**数值、掉落与外观**



* **Master Overrides**：用 `BepInEx\config\mmxr_overrides.txt` 改 MasterData，一行一条规则，不用重打包。

* **产出星级（MMXR.RarityBoost）**：掉落 / 制造 / 商店产出按概率抬星：+1/+2/+3/+4 依次 30%/10%/5%/2%，单件最多 ★5。

* **宝箱光效（MMXR.ChestGlow）**：只给离玩家最近的道具箱挂原版发光效果，资源点不处理。

* **车灯（MMXR.Headlamp）**：战车车灯三档（原版 / 更远 / 远光）；另挂一套独立的灯，跟昼夜开关无关。

* **立绘（MMXR.Portrait）**：新档默认用織田 non 新绘立绘，老存档按自己保存的值。原版那个开关绑在难度解锁上（通关后才出现），普通难度的档在游戏里没有这一项，想留原版立绘就把 `mmxr.portrait.cfg` 里的 `ForceOdanon` 改成 `false`。

* **标题转台（MMXR.TitleCamera）**：标题画面让战车与角色整体缓慢自转，相机不动，参数在 `mmxr-tuning.json` 的 `TitleCam*`。

* **标题曲（MMXR.TitleBgm）**：标题画面轮播点唱机的 24 首 BGM。

* **战车电台（MMXR.VehicleRadio）**：乘车时停掉地图 BGM、改放点唱机曲子，下车 / 进战斗 / 换场景交还原版；F7 切歌、F8 开关。

**启动、后台与修复**



* **语言修复（MMXR.LanguageFix）**：阻止 FULL 区域每次启动强制切英文，存档里已保存的语言保持不变。

* **成就（MMXR.Achievements）**：补上原版永远收不到的第 43 条成就（Steam 一直卡在 42/43）。

* **DLC 闸门（MMXR.DlcGate）**：按存档自己的 DLC 标记判定，拥有标记不一致时仍能读档；是读档兼容，不解锁 DLC 内容。

* **后台限帧（MMXR.BackgroundFps）**：窗口失焦 / 最小化时压到 20 帧（下限 10），回前台还原；游戏内时钟按真实时间积分，计时与昼夜不漂。

* **后台输入隔离（MMXR.BackgroundInput）**：非前台时不给 Rewired 输入模块喂输入，切窗口不会把标题选单点掉。

* **开机跳过（BootSkip）**：跳过厂商 Logo / 片头，约 9 秒进标题；唯一不依赖 `MMXR.Shared` 的插件，可以单独扔进 `plugins` 用。

### 平衡覆盖表

包内 `mmxr_overrides.txt` 的 470 条规则分六类：迎击 SE 无限弹 9 件、迎击 SE 减重 ×0.6 9 件、迎击 SE 耐久绝对值 18 件、车辆 SE 减重 ×0.55 141 件、SE 弹仓 ×1.5 141 件、SE 价格 ×0.3 152 件；「迎击 SE 命中率」一节保持原版不覆盖。敌方哪些弹药能被迎击一律按原版，不动；删掉文件即全部回原版。

## 怎么安装

随包运行时版本：

<!-- versions:begin 由 versions.json 生成，勿手改：python tools/mxxr.py gen-docs -->
| 项 | 版本 |
| --- | --- |
| BepInEx（随包，x64 / Mono） | 5.4.23.6 |
| UnityDoorstop（随包） | 4.6.0 |
| 可用的 BepInEx | 5.4.23.x（5.4.23.2 起） |

<!-- versions:end -->




1. 把压缩包**解压到游戏根目录**（`...\Metal Max Xeno Reborn\`），覆盖同名文件。

2. 双击包根的 `MMXR Launcher.exe` 启动游戏（它会拉起 Steam 版）。别直接从 Steam 点「开始游戏」：插件照样加载，但鼠标映射没有，点菜单、翻列表、油门刹车全回键盘，手感跟原版差不多。

已经自己装过 BepInEx 的，只解压 `BepInEx\plugins\` 里的 dll 就行，别覆盖 `BepInEx\core` 和根目录的 `winhttp.dll`。

注入走根目录的 `winhttp.dll`（UnityDoorstop）。如果游戏根还留着别的注入代理（比如以前试过的 `version.dll`），两条注入链不要同时存在：删掉旧的那条，只留 `winhttp.dll`。

不需要改配置、不需要备份游戏文件。

### 确认生效

日志在 `%USERPROFILE%\AppData\LocalLow\KADOKAWA GAMES\METAL MAX Xeno Reborn\Player.log`，里面应有一行：



```
插件声明 完成：共 24 个插件，共享库 MMXR.Shared X.Y.Z（构建 X.Y.Z+<sha>）
```

行里写 24 是因为 `BootSkip` 不引用共享库、不参与声明；dll 仍是 26 个。

没有这一行说明 dll 没被加载（目录放错、BepInEx 版本不对、或旧版残留造成 GUID 冲突）。进游戏按 F1 出现整屏插件一览，也说明全部就绪。

### 启动器（必装）

包根的 `MMXR Launcher.exe` 就是进游戏的入口，双击它，它顺手把游戏没绑的鼠标键接上：



| 鼠标       | 转发成        | 作用                   |
| -------- | ---------- | -------------------- |
| 中键       | I          | 指令菜单                 |
| 左键       | 空格         | 互动 / 确认              |
| 右键       | H          | 取消                   |
| 滚轮上 / 下  | ↑ / ↓      | 菜单与列表上下              |
| 按住 W / S | 同时按住 O / P | 开车加速 / 刹车（走路仍然是 W/S） |

只在前台转发，切出去不会往游戏里塞键；游戏退出时停掉转发并弹一次框：退出脚本、重新启动游戏，或留在托盘等下次启动。托盘菜单里也有「退出」。从 Steam 直接启动也能玩，但这几个鼠标映射就没了 —— 这个 exe 别省。

包根另有未编译的 `MMXR-Launcher.ahk`：装过 AutoHotkey 的可直接双击，被杀软拦 exe 时用它绕过，也方便改键位。exe 与 .ahk 二选一。

### 卸载

把 `BepInEx\plugins\` 里上面列出的 dll 全删掉即可。`BepInEx\config` 里的配置可以留着，插件不在就没人读。

## 安装后怎么用

默认键位，改键在 `BepInEx\config\mmxr.<短名>.cfg`，F1 面板上写的就是当前生效的那一组。



* **先按 F1**：打开整屏插件总览（面板标题写着「快捷键」），再按 F1 收起，内容多时翻页。每行左边是 `[开]` / `[关]`，右边是当前档位名和键位。

* **切换档位**：F2 / F3 / F4 / F6 各自循环几档，档位名与键位见下面的表；切完立即生效。

* **拍照**：F5 进出，F9 拍一张，存到 `BepInEx\photos`。进去后底部提示列出可用操作：鼠标转机位、滚轮缩放、Q/E 变焦、WASD 平移、Space / Ctrl 升降、Shift ×8、R 复位、H 隐藏己方、`[` `]` 或 PgUp / PgDn 挪时间档。

* **开车与队友**：队友车一字纵队跟随，没有键；步行靠近队友的车（约 20 m 内）按交互键上车。想让鼠标在游戏里点选，就得用包根的启动器，这也是它必装的原因。

* **商店与改造**：改造兵器四页（大砲 / 機銃 / SE / エンジン）用 Y 键切的排序档位各自记住，重开菜单或换页签回到上次那档；下标在该插件 cfg 的 `[排序记忆]` 段。

* **改数值**：`mmxr_overrides.txt` 改完要重启游戏才生效（只在启动时读一次），删掉即全原版。

* **装上就生效、不用操作**：队友跟随、战斗改造、警戒、DLC 闸门、产出星级、宝箱光效、炮塔跟随、车灯补光、立绘、标题转台与标题曲、开机跳过、语言修复、成就补全、后台限帧、后台输入隔离。

### 快捷键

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

标「仅 F1 面板打开时」的两条属于维护类，平时按不到。

### 界面上写的是什么

界面文字全是中文，跟游戏语言无关，也没有做英文版。这不是没翻：插件界面是插件自己画的 IMGUI，卡片和标签都是定宽、按中文字符串量出来的，换成英文或日文，字宽一变就溢出卡片或截断；把原版 HUD 改成别的语言更重 —— 每个控件的实际宽度、截断点、按钮间距都要在跑起来的游戏里逐个量，按像素数或字体度量估算不成立。这份工没做，所以不宣称别的语言。还有一个更直白的原因：作者是中国人，英文和日文都不熟 —— 自己写只会写出没人能担保的措辞，机器翻译的菜单比一份一致的中文界面更难看。

要对照的话：`[开]` / `[关]` 是开关，`迎` 表示这个敌人有招式能被迎击，`吸` / `抗` / `弱` 是吸收 / 抗性 / 弱点，`舒适` / `原版` 是视野两档；键位名与文件名仍是拉丁字符（`F1`、`mmxr-tuning.json`），照这份文档就能操作。

**F1 面板**：标题 `快捷键`，右上 `快捷键 F1 收起`；顶部一段 `原版按键` 是游戏自己的键位图（动作名翻成中文：`加速` `刹车` `前进` `后退` `右转` `左转` `炮塔左转` `炮塔右转` `镜头左` `镜头右` `镜头上` `镜头下` `镜头回中` `交互` `乘降菜单` `行动菜单` `主菜单` `系统菜单` `换人` `逃跑开关`；`空格` 是 Space、`回车` 是 Return；状态标签 `战车` / `步行`，战斗中多一行 `战斗中`），琥珀色格子要按住 Shift；开关型行首 `[开]` / `[关]`。

**游戏原生按钮条**多 8 格：`快捷键` `敌人信息` `小地图` `车灯` `拍照模式` `视野` `电台切歌` `电台开关`，每格右侧跟当前档位名。

**敌人信息卡**上插件只加三处：耐性行属性写单字 `物` `火` `电` `音` `冷` `光`，数值前缀 `吸`（≥100，打上去回血）/ `抗`（正数，减伤）/ `弱`（负数，加伤），例如 `电弱-100`；右下角橙色 `迎` 表示这个敌人有招式能被迎击；面板下沿是插件补的血条，`当前 / 上限` 数字只在 F2 第 4 档显示。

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

## 配置文件（`BepInEx\config`）

`mmxr_overrides.txt`、`mmxr-tuning.json`、`mmxr-aggro.json`、`mmxr-intercept.json`、`mmxr_keys.txt`、`mmxr_keys_defaults.txt`。都是按需生成、带默认值；删掉哪个就重置哪部分。

其中 `mmxr_overrides.txt` 和 `mmxr_keys_defaults.txt` 是包内自带内容的两份：前者 470 条平衡规则，删掉即回到原版数值；后者是原版键位快照，F1 面板顶部那块按键图只认这个文件，删掉后那一块就不显示（从包里重新解压一份即可）。

## 兼容性



* **BepInEx**：按下面这张表的版本编写并实测，包内就是这一版。同一 5.4.23 系列里其它补丁的程序集一样能加载：没有强签名绑定，插件用到的 BepInEx / 0Harmony 成员一个没少；随包的注入器也在这条链上验过。

* **不改存档**：只读不写，无反作弊、不联网、不写遥测。

* 与只替换贴图 / 模型的资源型 mod 可以共存。

* **与替换&#x20;**`Assembly-CSharp.dll`**&#x20;的 mod 冲突**（例如 Nexus 上的 "Easy to change illustrations"、"Endless Hell Mod"）：那类做法整文件覆盖托管程序集，正好改掉本包要打补丁的方法，同装大概率补丁失配或行为翻倍。两种方式只选一种。

## 已知问题



* 某条商店补丁在这个版本上被跳过（日志里 `HarmonyException / IL Compile Error`），其余全部生效，无害。

* 小地图上的队友载具图标逻辑已实现，但手头没有带队友车的存档，尚未实证。

## 排查

日志里没有「插件声明 完成」那行 → dll 没被加载：核对解压位置、BepInEx 版本、`BepInEx\plugins` 里有没有旧的重复 guid。F1 没反应时另外确认没同时留着 `winhttp.dll`。

改了键不生效 → `mmxr.<短名>.cfg` 里该键被别的插件占了，日志会打「快捷键冲突 … 已改派」。

反馈问题时附上那行构建指纹和 `Player.log` 前 30 行。

## 声明

玩家自制，与 KADOKAWA Games / PQube 无关；包内不含任何游戏资源。代码许可 MIT，见 `LICENSE`。

英文、日文、韩文三份说明是由中文原文经 AI 翻译的；界面本身只有中文，所以翻译只影响说明文字，不影响游戏内看到的东西。译文有别扭的地方，指出来就改。
