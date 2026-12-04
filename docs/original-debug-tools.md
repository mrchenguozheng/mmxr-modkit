# 原版调试菜单与调试功能清单（2026-12-04 实测）

对象是零售版自带的 `DebugMenu` 体系：**19 个调试面板 + 若干散落在场景里的调试组件 + 一套 legacy 输入入口**。
零售版默认没有任何入口能打开它们，这份清单是把它们整理出来，说明各自能干什么、哪些还活着。

数据来源：`bridge\decomp_all\Mm24f.DebugMenu\*`（方法名/逻辑）+ 游戏内 `debugrows` 实抓的顶层行文本（`bridge\dumps\debugrows_all.txt`）。

## 一、入口层：三条路，只有一条通

| 入口 | 键 | 状态 | 说明 |
|---|---|---|---|
| `OnDebug` → `DebugLog` / `DebugMenu` | F2 + C / V | **死** | `MenuController.Update` 走 legacy `Input.GetButton`，`InputManager.asset` 里没有这三根轴（512 条轴已逐条核对） |
| `DEBUG_HIGH_SPEED` | — | **死** | Rewired 表里有 action，全程序集 0 引用 |
| `DebugMenu` 场景（Addressables 短 key `DebugMenu`） | — | **活** | 真身挂在 `DontDestroyOnLoad` 下 `[DebugMenu] / DebugMenu / MenuContent / <面板>`，需逐级 SetActive 激活父链再调面板 `Open()`；由 `DebugMenuLoader` 插件反射完成 |

场景加载后 `SceneManager` 里 `roots=0` 是正常现象，对象全在 DontDestroyOnLoad。

## 二、19 个面板

序号即 `debugmenu <序号>`；「顶层实测」是打开后 `debugrows` 抓到的第一层行。

| # | 对象 | 组件 | 顶层实测 | 能干什么 |
|---|---|---|---|---|
| 1 | Chara | `DebugCharaMenu` | PC000…NC002 共 13 人 | 按 `PcMaster` 全表建人：选中一台机器里不存在的角色就 `HumanEntity.Create` + `JoinHuman(addBattleMember:false)`，**连 DC001 / NC002 这类非我方模板也能进队伍** |
| 2 | Party | `DebugPartyMenu` | PC000 ×2 | 编队，把已有 PC 塞进队伍列表 |
| 3 | Item | `DebugItemMenu` | 人間武器 / 人間防具 / 人間その他アイテム / クルマ武器 / エンジン / 特性チップ | 六类物品，每类都有「全部获得」和逐件领取（第二层会刷出该类的全部 id） |
| 4 | HumanWeapon | `DebugHumanWeaponMenu` | PC000 + NONE / 两把武器槽 | 给指定 PC 换手持武器，`NONE` = 卸下 |
| 5 | HumanProtector | `DebugHumanProtectorMenu` | PC000 + 六个槽（HEAD / BODY / ARM / FOOT / ACCE1 / ACCE2） | 给指定 PC 换防具与饰品，另有 `OnDecideUnEquip` 一键全脱 |
| 6 | Vehicle | `DebugVehicleMenu` | 10 台底盘：TYPE10 / BUGGY / MAUS / TYPE22 / PLT / BISONTE / T30 / ROMMEL / WOLF / NOBUS | 按 `Chassis` 全表直接拿车（含正常流程拿不到的 MAUS / T30 / ROMMEL / WOLF / NOBUS） |
| 7 | VehicleRemodel | `DebugVehicleRemodelMenu` | 车 + HALL_1..5（CANNON / MACHINE_GUN / SE / NONE） | 改车的五个 hall 槽类型，等于跳过改装条件 |
| 8 | VehicleWeapon | `DebugVehicleEquipmentMenu` | 车 + WEAPON0-4 / ENGINE1-2 / TRAIT_CHIP1 | 车载武器、双引擎、特性芯片逐槽替换 |
| 9 | Skill | `DebugSkillMenu` | PC000 + 51 个技能 | 给 PC 逐个学技能（含「復仇之獄焰」「復仇之絕對零度」这类后期技能） |
| 10 | Flag | `DebugFlagMenu` | フラグカウント / クエストフラグ / フラグ設定値パターン | 三种改法：flag 计数表直接改值；quest flag 进子层设 `ActiveQuest` / `ReleaseFlag` / `ClearFlag`；还有预设值模式 |
| 11 | CharaFunc | `DebugCharaFuncMenu` | PC000 Lv7… + 乗車 / 経験値 100~1000000 / 1000000G / HP回復 | 单人功用：上下车、加经验（六档）、加钱、回满 HP |
| 12 | Scene | `DebugSceneMenu` | デバッグ / Zone / UT / ダンジョン / イベント | 按地图类型列出传送点，确认后 `MapJumpManager.Jump(点对象名, 显示文本)` 直接传送 |
| 13 | Graphic | `DebugGraphicMenu` | AmbientOcclusion / Bloom / DepthOfField / MotionBlur / Antialiasing + Enabled 行 | 后处理开关（这份 volume profile 实际只有 4 个效果，AA 单独走 `RefreshAntiAliasingMode`） |
| 14 | Camera | 无组件（场景绑 UnityEvent） | 三列：設定項目 `デバッグカメラ` / UI 一覧 `デバッグカメラモード・位置コントロール・回転コントロール・キャラを追従・キャラ入力を無効化` / 表示可否 `ON・OFF` | 调试相机的**配置面板**（选对象 → 选属性 → 置开关）。设计意图是脱离角色、手动定位转向、跟随角色、禁用角色输入；实测在常规存档地图里点它不驱动任何相机（见 `debug-menu-usage.md` 第 14 节） |
| 15 | Viewer | `DebugViewerMenu` | PC1 / PC2 / PC3 / DOG / Enemy / Difficulty | 现场检查器：选目标后能改它的装备、经验、载具武器/引擎/芯片，还能 `OnDecideEnemySpawner` 刷指定敌人 |
| 16 | TestRun | 无组件 | 39 行（见下） | 测试运行开关组，分三块：行为开关 / 伤害计算 UI 一览 / 表示可否 ON-OFF |
| 17 | Time | `DebugTimeMenu` | 0:00 / 6:00 / 12:00 / 18:00 | 把游戏内时钟推到四个时点之一（只往前推，走 `TimeUtils.TimeSpecification`） |
| 18 | SystemMenu | `DebugSystemMenu` | ReturnToGame / SaveGame / LoadGame / Tutorials / Option / Language / QuitGame | **调试版系统菜单**：存取档、教程、完整设置（消息速度/难度/生存模式/分辨率/亮度/BGM/SE/Voice/语言）、退出。不是物品那批面板 |
| 19 | BrokenVehicleCheck | `DebugBrokenVehicleCheck` | 全車破損/中破/大破、全車武器破損/中破/大破、全エンジン破損/中破/大破 | 9 个一键破坏按钮，用来验证破损表现与修理流程 |

### TestRun（#16）的三块

顶层 39 行按列切开是：

- **行为开关**：UI 表示 / 敵警戒モード / パーティメンバー AI / ダメージ無効化 / バトル待ち時間スキップ / エネミー行動 / エネミー初期 HP=1 / PC ターン無効化 / ダメージ計算のランダム幅を 0 固定
- **伤害计算 UI 一览**：フィールドコマンド / 行動 1~6 回 / 警戒度メーター / 射線 / 行数
- **表示可否**：一组 ON / OFF 单选

注意：这些开关名在 `Assembly-CSharp` 里**搜不到任何消费字段**（`Invincible` / `FirstHp` / `BattleWaitSkip` 之类全无），逻辑只可能挂在预制体的 UnityEvent 上。实测点「ダメージ無効化」「Graphy」都没有任何可见反应，按「界面在、逻辑待定」看待，不要当可用作弊项。

## 三、场景里的零散调试组件（不在菜单里）

| 组件 | 位置 | 作用 |
|---|---|---|
| `DebugEffectViewer` | `Mm24f.DebugMenu`，`FieldController` 子类 | **进入调试场景时的全解锁初始化器**：把所有角色的 `HumanEntity` 建好、所有人类武器/道具进背包、每台底盘各建一辆 `<ChassisId>_DEBUG` 车、所有车载武器/引擎/芯片进背包 |
| `DebugEnemySpawner` | `Mm24f.Map`，`SpawnerBase` 子类 | 挂在调试场景里的刷怪点：向下打射线落到地面，`Spawn(_enemyId, point)`，`STATIC` 模式进场景就刷，另有 `SpawnEnemies()` 供菜单调用 |
| `DebugSpawner` | `Mm24f`（根命名空间） | 更简单的刷怪：`GameManager` 初始化后按 `_entityId`/`_enemyId` 立即实例化一只 |
| `DebugLabel` | 全局 | 把 UI 标签贴到 3D 坐标上的小工具（`WorldToScreenPoint` + offset），开发者给场景物体打标注用 |
| `Mm24f.Debugging.Logger` | 全局单例 | 屏幕日志层，被 `DebugLog` 键切显隐（该键是死的）；`Logger` 对象本身可被插件 `GameObject.SetActive` 控制 |

`DebugEffectViewer` + `DebugEnemySpawner` 说明原版确实留了一张**专用调试地图**：进图即全物品全车辆，站桩刷怪。这张图不在正常流程里，`Scene` 面板的「デバッグ」分类跳到的大概就是它。

## 四、怎么用（插件侧）

```powershell
.\tools\bridge.ps1 "debugpanels"          # 19 个面板清单
.\tools\bridge.ps1 "debugmenu 3"          # 打开 Item（序号同本表）
.\tools\bridge.ps1 "debugrows"            # 列出当前层所有可点行
.\tools\bridge.ps1 "debugact 4"           # 点第 4 行 = 与该面板里手动确认等价
.\tools\bridge.ps1 "call Time.OnDecide_6hours"                       # 不开面板直接调
.\tools\bridge.ps1 "call CharaFunc.OnDecideMoney 50000"
.\tools\bridge.ps1 "call Item.OnDecideGetAllHumanProtector"
```

`debugact` 的行号是运行时序号，必须先 `debugrows` 看这一层有什么；面板打开约需 1.2~1.5 s 才能 `debugrows` 到内容。
`call` 只能用于不依赖面板焦点的四级方法（详见 `debugmenu.md`）。

## 五、已知问题

- 调试面板没有本地化，日文字形与中文回退字体叠印，文字重影，功能不受影响。
- 标题画面下开不出来，必须进存档之后。
- 面板被 ESC 关掉时插件收不到回调，`debugmenu` 以「面板当前是否可见」为真值，连发一次即可重开。
- `Camera` / `TestRun` 两个面板没有对应组件类，行逻辑全在预制体 UnityEvent 上，插件只能点亮界面、无法解释每行的实际绑定。
