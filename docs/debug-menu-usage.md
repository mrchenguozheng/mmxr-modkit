# 原版调试菜单使用说明

面向「已经装好 `DebugMenuLoader` 插件、想把原版那 19 个调试面板用起来」的操作手册。

面板清单与各面板能力见 `original-debug-tools.md`；插件侧的打开机制见 `debugmenu.md`。这一份只讲**怎么做**。

## 一、前置条件



1. 游戏已经**进入存档**。标题画面下没有 UI 上下文，任何面板都开不出来。

2. `BepInEx\plugins` 里有 `DEV_DebugMenuLoader.dll`（正式部署时为开发件，`deploy.ps1 -Dev` 会带上）。

3. 外部操作走 `tools\bridge.ps1`（TCP 7391 通道），所有命令都是纯文本。

## 二、三种操作方式，按场景选



| 方式      | 命令                                               | 特点               | 什么时候用        |
| ------- | ------------------------------------------------ | ---------------- | ------------ |
| 面板 + 光标 | `debugmenu <序号>` 再用方向键 / J/H                     | 看得见界面，和开发者当年操作一致 | 第一次探索、需要看屏确认 |
| 面板 + 直点 | `debugmenu <序号>` → `debugrows` → `debugact <行号>` | 不用碰键盘，脚本化        | 批量、远程、自动化    |
| 不开面板直调  | `call <面板>.<方法> [参数]`                            | 屏幕完全没反应，最快       | 已知要执行哪个功能    |

`call` 只对「不依赖面板当前焦点」的方法有效：读 `MasterManager` / `GameManager` 的可以，读 `_currentPcEntity` 这种焦点字段的不行（面板没开时字段是 null，会 `NullReferenceException`）。

## 三、通用操作规则



* **打开**：`debugmenu <序号>`，序号 1\~19，见下表；也可以写名字（`debugmenu item`，大小写不敏感）。

* **等一拍**：面板打开到能取到行内容约需 **1.2\~1.5 s**，太快 `debugrows` 会返回空。

* **看这一层有什么**：`debugrows`。行号是**运行时序号**，会随进入 / 返回变化，绝不能写死。

* **确认某一行**：`debugact <行号>`，等价于把光标移过去按 J。

* **关闭**：再发一次 `debugmenu <同一个面板>`；或 `debugmenu` 无参（有关掉关、没开则开 SystemMenu）。

* **游戏内手动操作**：方向键移动光标、`J` / `Space` 确认、`H` / `Esc` 返回上一层。面板沿用游戏自己的 `MenuCursor`，不需要额外接管输入。

* **返回上一层**：手动按 `H`/`Esc`；远程用 `cursor cancel`（或 `nav back`）。

* **层级结构**：多数面板是「左列常驻分类 + 右侧子列表」，所以进入子层后 `debugrows` 会把**分类行和子列表行一起列出来**，行号会整体变长。

* **F1 快捷键面板不会自动让位**：调试面板和插件面板可以同时显示，重叠时先 `F1` 收掉再看。

## 四、19 个面板速查



| #  | 命令             | 面板                 | 主要用途                  |
| -- | -------------- | ------------------ | --------------------- |
| 1  | `debugmenu 1`  | Chara              | 把任意角色模板加进队伍           |
| 2  | `debugmenu 2`  | Party              | 编队                    |
| 3  | `debugmenu 3`  | Item               | 领物品（六类）               |
| 4  | `debugmenu 4`  | HumanWeapon        | 给 PC 换手持武器            |
| 5  | `debugmenu 5`  | HumanProtector     | 给 PC 换防具 / 饰品         |
| 6  | `debugmenu 6`  | Vehicle            | 直接拿车                  |
| 7  | `debugmenu 7`  | VehicleRemodel     | 改 hall 槽（炮 / 机枪 / SE） |
| 8  | `debugmenu 8`  | VehicleWeapon      | 车载武器 / 引擎 / 芯片        |
| 9  | `debugmenu 9`  | Skill              | 学技能                   |
| 10 | `debugmenu 10` | Flag               | 改计数 / 任务旗标            |
| 11 | `debugmenu 11` | CharaFunc          | 经验 / 金钱 / HP / 乘降     |
| 12 | `debugmenu 12` | Scene              | 传送                    |
| 13 | `debugmenu 13` | Graphic            | 后处理开关                 |
| 14 | `debugmenu 14` | Camera             | 自由调试相机                |
| 15 | `debugmenu 15` | Viewer             | 现场检查器 / 刷怪            |
| 16 | `debugmenu 16` | TestRun            | 测试开关（多数无效）            |
| 17 | `debugmenu 17` | Time               | 跳时点                   |
| 18 | `debugmenu 18` | SystemMenu         | 调试版系统菜单               |
| 19 | `debugmenu 19` | BrokenVehicleCheck | 一键全破                  |

## 五、逐面板操作

### 1 Chara — 加角色进队伍

实测第一层 13 人：`PC000`\~`PC006`、`DC001`、`PC009`\~`PC011`、`NC002`。



```
debugmenu 1
debugrows                    → 13 行角色
debugact 8                   → DC001：不存在就 Create + JoinHuman(不加入战斗成员)
```



* 只会「补建」：角色已经存在时不重复建，所以重复点没有副作用。

* `addBattleMember: false` 表示进了队伍名单但不占战斗位，需要在 Party 面板或编队里再安排。

* 想加谁就点谁；`DC001` / `NC002` 这类是敌方或路人模板，正常流程拿不到。

### 2 Party — 编队



```
debugmenu 2
debugrows                    → 当前队伍成员
debugact <行号>               → 把该 PC 编入队伍
```

### 3 Item — 领物品（最常用）

结构：**六类分类 → 子列表**。

第一层（实测）：`1 人間武器 / 2 人間防具 / 3 人間その他アイテム / 4 クルマ武器 / 5 エンジン / 6 特性チップ`。

进入「人間武器」后（实测 29 行）：



* `7 GetAllWeapons` = **一次领全部人类武器**

* `8` 起是按动作类型分组的条目：`パンチ` / `キック` / `バズーカ(RPG-7)` / `ナイフ（突き）` / `刀（斬る）` …，选中后进具体武器列表再逐件领

推荐用法（免点界面）：



```
.\tools\bridge.ps1 "call Item.OnDecideGetAllHumanWeapon"
.\tools\bridge.ps1 "call Item.OnDecideGetAllHumanProtector"
.\tools\bridge.ps1 "call Item.OnDecideGetAllHumanItemOther"
.\tools\bridge.ps1 "call Item.OnDecideGetAllVehicleWeapon"
.\tools\bridge.ps1 "call Item.OnDecideGetAllVehicleEngine"
.\tools\bridge.ps1 "call Item.OnDecideGetAllVehicleTraitChip"
```

六条一次把全表领完。注意会**真的往背包塞几百件**，不要在正式存档里随手执行。

### 4 / 5 HumanWeapon、HumanProtector — 换装备



```
debugmenu 4
debugrows           → 1 行 PC000 + 武器槽若干（NONE 表示空）
debugact 1          → 选中该 PC，刷新出武器列表
debugrows           → 再点具体武器
```



* HumanProtector 是六个槽：`HEAD / BODY / ARM / FOOT / ACCE1 / ACCE2`，另有 `OnDecideUnEquip` 一键全脱。

* 改的是当场装备，不消耗背包物品。

### 6 Vehicle — 直接拿车

第一层 10 台底盘：`TYPE10 / BUGGY / MAUS / TYPE22 / PLT / BISONTE / T30 / ROMMEL / WOLF / NOBUS`。

点一台就 `VehicleEntity.Create`，`MAUS`、`T30`、`ROMMEL`、`WOLF`、`NOBUS` 这些是正常流程极难拿到的。

### 7 VehicleRemodel — 改 hall

第一层：车 + `HALL_1:CANNON`、`HALL_2:MACHINE_GUN`、`HALL_3:SE`、`HALL_4:NONE`、`HALL_5:NONE`。

选槽 → 选类型，绕过改装素材条件。

### 8 VehicleWeapon — 车载装备

第一层：车 + `WEAPON0..4`、`ENGINE1`、`ENGINE2`（`NONE(NotDoubleEngine)` 表示该底盘不支持双引擎）、`TRAIT_CHIP1`。

逐槽替换，武器 / 引擎 / 芯片各自从全表挑。

### 9 Skill — 学技能

第一层：PC + **51 个技能**（`增強神經`、`狙擊`、`復仇之獄焰`、`復仇之絕對零度`…）。

选 PC → 选技能。重复点同一技能没有额外效果。

### 10 Flag — 改旗标

第一层三个模式：



| 模式         | 进去以后                                                   |
| ---------- | ------------------------------------------------------ |
| フラグカウント    | flag 计数表，逐条改值                                          |
| クエストフラグ    | 任务列表 → `ActiveQuest` / `ReleaseFlag` / `ClearFlag` 三种位 |
| フラグ設定値パターン | 预设值模式，整组套用                                             |

这是**最容易把存档玩坏**的面板：任务旗标乱改会出现任务卡死或剧情跳段。用之前先备份存档。

### 11 CharaFunc — 单人功用

第一层（实测）：`PC000 Lv7 Exp315 HP355/867`（带 `[>` 表示可进子列表）、`乗車`、`経験値100入手`、`…1000`、`…10000`、`…100000`、`…1000000`、`1000000G入手`、`HP回復`。



* 经验 / 金钱是**点一次加一次**，没有确认框。

* 最省事的加钱：`call CharaFunc.OnDecideMoney 50000`（直接给 5 万，不刷界面）。

### 12 Scene — 传送

第一层五类：`デバッグ / Zone / UT / ダンジョン / イベント`。

选分类 → 出该类的传送点列表 → 确认后 `MapJumpManager.Jump(点名, 显示文本)` 立即换图。



* 会直接改队伍所在位置，**不要在任务中间随手跳**。

* `デバッグ` 分类进的大概率是专用的全解锁调试地图。

### 13 Graphic — 后处理

第一层：`AmbientOcclusion / Bloom / DepthOfField / MotionBlur / Antialiasing` + 一行 `Enabled: true`。

点效果行 → 切开关。`Antialiasing` 是模式枚举（`RefreshAntiAliasingMode`）。

也可以完全不开面板：



```
.\tools\bridge.ps1 "gfx"                # 列当前 profile 挂着的效果
.\tools\bridge.ps1 "gfx Bloom off"
.\tools\bridge.ps1 "gfx Bloom toggle"
.\tools\bridge.ps1 "gfx aa smaa"
```

### 14 Camera — 调试相机（配置面板，常规场景里不生效）

三列，不是一张平铺的开关表：

| 列 | 内容 | 作用 |
| --- | --- | --- |
| 設定項目 | `デバッグカメラ`（只有这一项） | 选择要配置的相机对象 |
| UI 一覧 | `デバッグカメラモード` / `位置コントロール` / `回転コントロール` / `キャラを追従` / `キャラ入力を無効化` | 该相机的 5 个属性 |
| 表示可否 | `ON` / `OFF` | 给**当前选中的属性**置开关 |

节点路径：`[DebugMenu]/DebugMenu/MenuContent/Camera/root/{ConfigTarget, DebugCamera, OnOff}`。

**实测（2026-12-04，Z01_map）**：

* 点「デバッグカメラ」→ 只变高亮，画面和相机都不动。

* 把 `デバッグカメラモード` / `位置コントロール` / `回転コントロール` 逐个选中再点 `ON` → 仍然零变化，相机还挂在第三人称战车后。

* 把 17 个 MMXR 插件全部移出 `BepInEx\plugins`、只留 `DEV_AgentBridge` + `DEV_DebugMenuLoader` + `MMXR.Shared` 重测：结果完全一致，这一轮进程活了 4 分半也没退出。

**为什么点了没反应（`debugbind` 取证，2026-12-04）**：把每一行的事件绑定 dump 出来，方法名都在，但宿主对象是空引用。

```
bind Camera #1 [デバッグカメラ]
  OnDecide = ?.OnDecideConfigTarget_DebugCamera;
  OnFocus  = DebugCamera.OnFocusProc;?.OnFocusCommon;
bind Camera #2 [デバッグカメラモード]
  OnDecide = ?.OnDecideMode;
bind Camera #7 [ON]
  OnDecide = ?.OnDecideOnOff;
```

`?` 表示 `GetPersistentTarget(i)` 拿不到对象。`OnFocus` 那半截 `DebugCamera.OnFocusProc` 是有效的（节点自己），所以高亮会变；`OnDecide` 全指向一个不存在的宿主，点击时 Unity 直接跳过。这就是“只改高亮”的机制性解释，不是插件干扰。

所以这一列是**“配相机”而不是“切相机”**：开关走预制体 UnityEvent，被操作的对象只在 Debug 场景里有；在正式存档地图里点它，除了高亮不会有任何事。要真正观察调试相机，得先进 `MmSystem/Debug/...` 那套调试场景。

`キャラ入力を無効化` 在载具状态下**不拦载具**：点开它之后按 `O`（`Vehicle Accel`）1.4 s，战车照样往前开（`bridge\shots\blk0_s.jpg` / `blk1_s.jpg`）。步行状态下点它是否拦人形角色，没有单独测。所以它不能替代 `CamController` / `GameManager` 那套控制锁。

拍照需求不要接这套，用 MMXR 拍照模式（`F7` 进、`F12` 拍）。

### 15 Viewer — 现场检查器 / 刷怪

第一层：`PC1 / PC2 / PC3 / DOG / Enemy / Difficulty`。



* 选 PC：改它的装备、经验、载具武器 / 引擎 / 芯片。

* 选 `Enemy`：`OnDecideEnemySpawner` 在场景里刷指定敌人，`OnDecideEnemy` 选中具体敌人。

* 刷出来的敌人会真的进入战斗，检查完记得处理掉。

### 16 TestRun — 测试开关（多数无效）

39 行分成三块：



* **行为开关**：`UI表示` / `敵警戒モード` / `パーティメンバーAI` / `ダメージ無効化` / `バトル待ち時間スキップ` / `エネミー行動` / `エネミー初期HP=1` / `PCターン無効化` / `ダメージ計算のランダム幅を0固定`

* **伤害计算 UI 一览**：`フィールドコマンド` / `行動1~6回` / `警戒度メーター` / `射線` / `行数`

* **表示可否**：一组 `ON` / `OFF`

**这些开关名在&#x20;**`Assembly-CSharp`**&#x20;里没有任何消费字段**，实测点 `ダメージ無効化`、`Graphy` 都没有可见反应。当它是一块留着的界面，不要指望改战斗规则。

### 17 Time — 跳时点

第一层四个时点：`0:00 / 6:00 / 12:00 / 18:00`，点一次推一次。

更灵活的方式：



```
.\tools\bridge.ps1 "time"                 # 读当前时间
.\tools\bridge.ps1 "time set 06:30"       # 只往前推，过了就落次日
.\tools\bridge.ps1 "time add 120"         # 游戏内分钟，可回拨
```

一天 = 15 分钟真实时间，`add 60` 会跳过 4 个游戏日，别手滑。

### 18 SystemMenu — 调试版系统菜单

第一层：`ReturnToGame / SaveGame / LoadGame / Tutorials / Option / Language / QuitGame`。

`Option` 下面是完整设置：消息速度、难度、生存模式、分辨率、亮度、BGM/SE/Voice 音量。`Language` 有日 / 英两项。

这是**调试面板版的系统菜单实现**，和游戏正式暂停菜单不是同一套；用它存读档一样会写真实存档位。

### 19 BrokenVehicleCheck — 一键全破

第一层 9 行：`全車破損 / 全車中破 / 全車大破`、`全車武器破損 / 中破 / 大破`、`全エンジン破損 / 中破 / 大破`。

点一下全队所有车 / 武器 / 引擎统一变成对应破损等级，用来验证破损外观、修理流程、拖车逻辑。

**破坏是写进实体状态的**，点完记得读档或修回来。

## 六、危险操作清单

按「会不会留下痕迹」排序，执行前先想一下：



| 操作                    | 风险                       |
| --------------------- | ------------------------ |
| Item 的六个 `GetAll*`    | 背包塞几百件，存档体积和整理成本都会爆      |
| Flag 面板               | 任务旗标错乱 → 任务卡死 / 剧情跳段，最难修 |
| Scene 传送              | 任务进行中跳图可能跳过触发点           |
| BrokenVehicleCheck    | 全队车况归零                   |
| SystemMenu 的 SaveGame | 会覆盖真实存档位                 |
| CharaFunc 的加钱 / 加经验   | 数值溢出、等级跳变                |

唯一安全的用法：**用完不存档、直接读档或退游戏**。想长期保留改动的，先把 `%USERPROFILE%\AppData\LocalLow\KADOKAWA GAMES\METAL MAX Xeno Reborn\` 下的存档备份一份。

## 七、常见问题



| 现象                                    | 原因 / 处理                                       |
| ------------------------------------- | --------------------------------------------- |
| `debugmenu` 返回 `opening` 但屏幕没变化       | 面板已被 ESC 关掉过一次；连发两次，或先 `debugpanels` 看 `*` 在哪 |
| `debugrows` 返回空                       | 面板还没渲染完，等 0.5 s 重发；确认已经进存档                    |
| `debugact` 说「设光标失败… 等一拍再发」            | `MenuCursor` 正在播移动动画，隔 0.5 s 重发即可             |
| 文字重影、日文和中文叠在一起                        | 面板没有本地化，字形回退导致，功能不受影响                         |
| 关掉面板后角色动不了                            | 游戏自己复位光标失败；再开一次面板再关，或按 `F1` 开关一次              |
| `call Xxx` 抛 `NullReferenceException` | 该方法依赖面板焦点字段，必须先 `debugmenu` 点亮面板              |
| 面板和 F1 快捷键面板叠在一起                      | 按 `F1` 收掉插件面板                                 |