## 1.21.65

### 改：运行时版本收口到 `versions.json`

- BepInEx 与 UnityDoorstop 的补丁号原先散在三份 README、Nexus 正文、两份第三方声明、排障笔记、发布流程、`build.yml` 与 `pack.ps1` 里，升一次必漏一处。现在只有仓库根的 `versions.json` 写数字（`bepinex` / `bepinex_series` / `bepinex_min` / `doorstop` / `release_asset`）。
- `gen-docs` 重写三份 README 的版本表，并把其余文档里的补丁号机械替换成当前值；最低可用版本是兼容性断言，原样保留。
- `guard` 新增 G9：文档里任何不等于当前版与最低版的补丁号、以及 CI / `pack.ps1` 里写死的版本都会报错。
- `build.yml` 的下载 tag 与缓存 key 改读 `versions.json`；`pack.ps1` 拿运行时 `BepInEx.dll` 的 ProductVersion 与 `.doorstop_version` 和它比对，对不上直接停。
- 顺手清掉两处已经过时的说法：README 的 `winhttp.dll` 行与 `bepinex-notes` 的注入链路还写着 UnityDoorstop 4.3.0；Nexus 里「5.4.23.6 换了新注入器」改成「比 5.4.23.2 新」，不再随补丁号漂移。
- `docs/release-process.md` 补「换 BepInEx 版本」四步。

## 1.21.64

### 改：BepInEx 从 5.4.23.2 升到 5.4.23.6

- 随包的运行时换成 `BepInEx_win_x64_5.4.23.6.zip`：core 仍是 12 个 dll、文件名不变，注入代理 `winhttp.dll` 换成新版，`UnityDoorstop` 从 4.3.0 升到 4.6.0（`.doorstop_version` 随之 4.6.0）。
- 实机验证跑的就是 4.6.0 这条注入链：24 个插件全部声明完成、`rules loaded: 470`、日志无 Error / Fatal / Exception。
- `pack.ps1` 不再把 Doorstop 版本写死成 4.3.0，改成读运行时根的 `.doorstop_version` 并校验格式，换包时不会漏。
- CI 两处缓存 key 与下载 tag 改到 `5.4.23.6`（未认证 API 限额不变，仍走 release 直链）。
- 文档口径统一成「BepInEx 5.4.23.x（x64），包内 5.4.23.6，实测 5.4.23.6」，并写明 5.4.23.2–.5 的程序集同样可加载；Nexus 正文、三语 README、第三方声明、发布流程与排障笔记同步。
- `MMXR.Shared` 的运行环境日志改报四段版本（`5.4.23.6` 而不是笼统的 `5.4.23`），BepInEx 把补丁号编在 AssemblyVersion 的 Revision 里，原来只取三段会把 .2 和 .6 报成同一个版本。
## 1.21.46 – 1.21.61

版本号不连续（只有部分版本打了 tag），这里不逐版记，只记主线，细节以 GitHub Release 页为准。

- **昼夜条**：小地图上那条时间条改了五六版（角标误判、圆心、遮罩矩形、按直径等比），最后 1.21.59 整体删掉，HUD 不再画。
- **启动器**：退出询问从系统弹框改自绘窗口，按钮上直接写动作；版式和默认焦点调了几轮，最终只留「退出启动器 / 重新启动游戏」。
- **战斗**：机枪迎击收口、主动 SE 主炮搭车（1.21.58）。
- **SE 数值**：价格整体压到原版 0.3（152 条）；覆盖表回落到 470 条，迎击命中率保持原版（518 行那版带命中率覆盖，已撤）。
- **敌方招式可迎击**：一度有 18 条 `enemyAct._interceptable` 被翻成 true，已整组删除。口径定为「哪些弹药能被迎击一律按原版」，覆盖表只动玩家可获得的装备。
- **警戒抑制转开发期**：`Ctrl+F10`「敌人只站岗不追不打」从正式包移出，改由 `MMXR_DEVTOOLS` 常量控制——热键注册、`UpdateCausionLevel` 前缀补丁、`LateUpdate` 清扫、日志串整块编掉，正式 dll 里搜不到「警戒抑制」也搜不到 `aggro.freeze`。`deploy.ps1 -Dev` 自动传 `-p:MMXRDevtools=1`，只有开发构建有这个键；视距缩放仍留在正式包。
- **商店排序记忆**：试过跨重启记忆，随即回退（动到了原版菜单字段），1.21.61 已移除。
- **文档**：三份 README 按「是什么 / 有什么 / 怎么装 / 怎么用」重写，英文版扩成英日韩；新增 GitHub Pages 落地页。

## 1.21.45

### 修：昼夜条取到 100×100 的小角标当小地图

日志实测 `昼夜条 定位 1670,830 100x100 屏幕 1920x1080`：候选里先撞上的不是地图本体。`m_MiniMapImage` 在游戏内是 inactive（被 activeInHierarchy 判断挡掉），于是退到 100×100 的角标节点，条就贴在那个小方块上方、仍在圆内。

- 候选节点不再要求 `activeInHierarchy`，只要求 RectTransform 存在（inactive 的节点 rect 依旧有效）。
- 三个候选（图节点 / 小地图根 / 显隐组节点）分别取矩形，**取合格者里宽度最大的**，小的角标、图标节点自然排后面。
- 日志从一行结果扩成候选全表：`昼夜条 候选 img=... root=... grp=... icon=... best=...`，组合变化才打。

## 1.21.44

### 改：昼夜条全部尺寸改按小地图直径等比缩放

1.21.43 只有条宽跟小地图走，条高（8）、上间距（18）、字号（11）都吃 `MxUi`（屏幕高 / 1080）。小地图若固定像素不随分辨率放大，4K 下条就会比地图粗一圈、字也偏大。

- 引入基准：小地图直径 240px 时上述值就是最终像素；实际按 `k = 实际直径 / 240` 等比换算条高、间距、刻度与游标外伸、字号、文字行高。
- 条顶再加一道 `2k` 的屏幕内 clamp，小地图贴顶时不至于画到画面外。

## 1.21.43

### 修：昼夜条落进小地图圆内、压住「北」

1.21.42 拿地图节点的矩形顶边当参照，游戏里 `m_MiniMapImage` 的上沿比地图圆顶低约 40px，条就画进了圆的上半圈，正好压住原版「N」。

- 圆心改用原版 `m_PlayerIcon`：它钉在地图中心、只做旋转，矩形中心就是圆心。
- 半径仍取地图矩形宽度的一半（实测 240），两者拼回一个标准圆，条底再抬 18 设计像素。
- 加一条定位日志：矩形变化时输出 `昼夜条 定位 x,y wxh 屏幕 WxH`，下次位置再偏可以直接照日志对。

## 1.21.42

### 修：昼夜条画到标题菜单、进游戏反而不见

1.21.41 用 `Singleton<MiniMapController>.Instance` 算位置。标题菜单背景里也有一份同名控制器（那个装饰用的大圆），它先 Awake、被 `DontDestroyOnLoad` 顶成单例，于是：

- 标题画面：拿到的是装饰圆，条按它的宽度铺开，横在菜单中间。
- 进游戏后：那份实例的图节点不参与 HUD，矩形取不到，条直接不画。

改法：

- 每秒扫一遍 `Resources.FindObjectsOfTypeAll<MiniMapController>()`，只认 `activeInHierarchy` 的实例。
- 矩形依次试 `m_MiniMapImage`、`m_MiniMap`、`m_canvasGroup` 所在节点，并做合理性过滤：近方形、宽度在屏高 6%~45%、落在屏幕右半且偏下。标题那只大圆直径远超上限，直接被筛掉。
- 增加进图判据 `GetLeaderHumanEntity() != null`，标题与读档期一律不画。

## 1.21.41

### 新增：小地图上方昼夜条

右下角小地图正上方常驻一条 24 小时时间带，条宽直接等于小地图的屏幕宽度，换分辨率、改小地图缩放都自动对齐。

- 时间口径：`GameManager.CurrentTimeOfDay`（0~1 覆盖一天），一天 = `SECONDS_IN_DAY` 900 现实秒 = 15 分钟；游标连续走，文字按 5 分钟取整（3.125 秒变一次）。
- 配色按光照曲线分段：0~5:31 夜、5:31~6:00 转晨、6:00~16:48 白昼、16:48~17:31 转暮、17:31~18:00 入夜，两个小刻度标出 06:00 日出与 18:00 日落。
- 条贴在小地图外接矩形顶边上方 18 设计像素，正好在原生「北」字之上；时间文字在条上方。
- 显隐跟原版 HUD 同一套判据：`IsUserControlLocked`、`TimeManager.InGameTime.IsStopped`、读图、拍照模式；另外 F3 小地图切到「隐藏」档时一起收。硬切换，无淡入淡出。

## 1.21.40

### 改：排序记忆改为关菜单时落盘，只写真的变过的值

原来按一次 Y 就 `ConfigFile.Save()` 一次，整份 `mmxr.sort.cfg` 重写一遍。现在按 Y 只改内存里的 `ConfigEntry`，落盘推迟到一次性节点。

- 落盘点：`WeaponCustomMenu.MenuEnd` 的 Postfix（退出改造菜单）与插件 `OnDestroy`（退出游戏 / BepInEx 卸载）各 flush 一次。
- 插件启动时用 `Saved[]` 记下 cfg 文件里当前的四页值；flush 时逐页比对，全部相同则不写盘，避免「按 Y 转一圈又回到原档」也落一次文件。
- 代价：在菜单里改完排序后进程被强杀，会丢掉这次会话的那一档；正常关菜单、切场景、退出都覆盖。

## 1.21.39

### 新增：MMXR 改造菜单排序（`mmxr.sort`）

改造兵器四页（大砲 / 機銃 / SE / エンジン）各自的排序档位现在会记住，换页签、退出重进、重启游戏都回到上次选的那一档。

- 四页各挂一个 `ListController`，档位是它的私有 `_sortCount`；原版每开一次菜单都重建档表，新实例从 0 档起，玩家的选择就丢了。
- 按 Y 换档时（`ListController.SortFactor` Postfix）把 `_sortCount` 写进插件自己的 cfg：`sort.cannon` / `sort.machinegun` / `sort.se` / `sort.engine`，值变化才落盘。
- 每页 `MakeXxxList` 装完档表后按 cfg 恢复：已在目标档就直接跳过，否则把 `_sortCount` 退一格再调原版 `SortFactor()`，让它自己自增、重排、刷新档名与列表，不复制排序逻辑。
- 档位下标按该页档表长度 clamp，档表日后改长度只会退回第一档，不会越界。
- 恢复走原版路径，`SortFactor` 自带那行 `Debug.LogWarning("Sorting:")` 只在真正需要恢复时才出现，默认档不碰。

## 1.21.38

### 修：补强、轻量化、撤销不再被算成升星

`WeaponCustomMenu.FocusMenu` 里除进阶强化外，其它改造项都用「原件 Clone + 同 id 再 Clone」做预览。这段预览也走 `StatusVehicleDescription.SetUpWeapon/SetUpEngine`，被插件按「改造链对比」处理：

- 原判定 `TargetStarForPair` 只查目标件在不在链上，不在链就吃 `current + 1` 兜底。补强 / 轻量化 / 撤销的目标件与原件是同一个 itemId，链外装备就会被白抬一星，预览里直接显示星数上去了。
- 现在加同件短路：`fromItemId == toItemId` 一律返回原星级；链外目标件与建图失败也改成「不升」，预览不再和实际各说各话。
- `PatchPreviewRarity` 再补一道 `itemEntity.ItemId == beforeItemEntity.ItemId` 的短路，双保险。
- `PatchResultPanelRarity` 只允许进阶强化（`CustomType.STRENGTHEN == 0`）同步星级。补强 / 轻量化 / 撤销这几条的 `_resultEntity` 就是车上的真装备本身（不是 Clone），之前只要 `LastForgeRarity` 有残留，就会把星级实际写到实物上；现在其它类型直接拦下并留一行日志。

## 1.21.37

### 改：F2 由三档改四档，血量数值单独一档

原来第 3 档「全部」同时给出面板血条与数值，想只看条不想看数字就没有中间档。现在拆开：第 3 档只画条与招式图标，第 4 档才在条上压数字。

- 档位变成 0 距离（默认）/ 1 不显示 / 2 信息卡（血条无数字）/ 3 全部（含血量数值），F2 循环取模改 4。
- 血条与敌人清单扫描的开关从 `Mode == 2` 改成 `Mode >= 2`，2、3 两档共用同一条条；数字那段用 `Mode >= 3` 单独圈起来。
- 距离标签仍是 `Mode != 1`，2、3 档都在。
- 档名与 F1 面板同步：「信息卡（血条无数字）」「全部（信息卡+距离+血量数值）」。

## 1.21.36

### 修：自动确认的回调包一次性，避免重复 Finish

`MessageWindow.ObservePageEject` 的协程在窗口关闭后不会被停（全工程没有 `StopCoroutine(_pageEjectObserver)`，只有它自己 break 时把字段置 null），它会一直攥着 `pageEjectCallback` 等下一次 `Decide`。原来直接把原回调交给我们延时调用，等于有两个触发源：玩家下一次按键会再调一次 `Finish()`，玩家手快在 1.2 秒内先按也会造成我们这次重复调用。

- `ShowMessage` 改挂 Prefix，用 `ref` 把回调包成一次性：同一份 guard 同时挡住窗口协程和我们的延时调用，谁先执行谁生效，后来者空过。
- 日志区分两种结果：真正由插件翻页打「自动确认」，被玩家抢先则打「空过」。

## 1.21.35

### 新增：区域切换的 Po-M 完全回复播报自动确认

`sys_0007_0010`（「檢查戰車以及機組員的戰鬥能力。開始執行完全回復程序。」）挂在 `level17` 的 PlayMaker `MessageShow` → `MessageClose` → 区域切换标题这条状态上，进入新地图时播一次，然后停在对话框等玩家按确认。现在只对这一条替玩家按，其余消息（含剧情 TALK）照原版等按键。

- 补丁挂 `MessageController.ShowMessage(msgId, pageEjectCallback)` 的 Postfix，msgId 命中才记下回调与到期时间，1.2 秒后由 `HudPlugin.Update` 驱动 `Tick()` 调用，等于走一次 `OnMessageEject → Finish()`。
- 语音 9.87 秒，翻页比语音快，播不完就被后续状态的关闭流程截断——这是明确接受的取舍。
- 没有引计时器/协程，只用一个 `Time.unscaledTime` 到期判断。

## 1.21.34

### 改：警戒范围缩放不再看角色等级

原来视距系数是「等级项 × 威胁项」：主角等级超过 `AggroLvFree` 后，每级按 `AggroLvPer` 往下缩。现在等级项整条去掉，只按威胁比缩放。

- 系数只剩 `m = 1 - K × (1 - q)`：q 由敌人血量、攻击与我的耐久比得出，杂兵缩、Boss 不缩。
- 删掉 `AggroLvFree`、`AggroLvPer`、`AggroMin` 三个配置项；旧的 `mmxr-aggro.json` 里留着这几项也不报错，只是不再读。
- 玩家侧扫描不再取等级，日志改成「状态 + 威胁K + 最弱怪视距」。

## 1.21.33

### 改：F2 三档顺序改为 距离 → 不显示 → 全部，默认距离

原来的顺序是「不显示 → 仅距离 → 全部」，启动落在第三档（全部）。

- 档位重排：0 距离、1 不显示、2 全部，启动用 0。
- 距离标签的显示条件从 `Mode >= 1` 改成 `Mode != 1`——距离档从第 2 位挪到第 1 位后，不能再用「大于等于」判断。
- 档名「仅距离」统一成「距离」，F1 面板与快捷键表同步。

## 1.21.32

### 工具：升版闭环收进 `mxxr.py`，补三个常用子命令

每次改插件都要手工走「改 props → gen-version → 编译 → deploy → 读 dll 字节校验 → 提交 → 打 tag」，`deploy.ps1` 改 props 那步还实测不生效。现在收成一条：

- `bump --version x.y.z [--msg] [--commit --tag --push] [--no-deploy]`：先自己写 `Directory.Build.props`（绕开 deploy 的缺陷），再 gen-version，再调 deploy（守卫+编译+投放），最后逐件校对。
- `dllver [--dev]`：列出投放目录每个 dll 的批次号，并标出其它版本残留。
- `where <词>`：反编译、插件源码、文档三处一起搜，带 `文件:行:内容`。
- `logtail`：只打到插件相关的日志行（启动声明、补丁账本、服务、告警、异常）。

`tools\README.md` 按用途给全部脚本做了索引，标明哪些是历史路径、哪些依赖 `DEV_AgentBridge`。`AGENTS.md` 的命令表同步改成 bump。

## 1.21.31

### 修：五根条第一次打开也显示成「火焰/電氣/音波/冰霜/光束」

同一根因的另一半：五条各自的 TMP 也挂了 `LocalizeText`，它 `Start` 里写的标签会盖掉 `SetGaugeFill` 后置写的「火弱-80」。所以同一只怪第一次打开面板看到的是属性名，第二次才看到数值。

现在写文字前统一调用 `StripLocalize`：先禁用再销毁，白名单外的组件一律不碰。

## 1.21.30

### 修：原版面板物理行显示成「光束」

原版 `SetGaugeFill` 从不给耐性条那行文字赋值，显示的是 prefab 上 `LocalizeText` 按 `_msgid` 写的静态标签（光束那行的 key 就是「光束」）。物理行是从第 5 行整体克隆的，`LocalizeText` 也被克隆过去，下一帧 `Start` 把算好的「物 12」覆盖回「光束」，于是光束图标下面多出一行重复的「光束」。

克隆后把行上的 `LocalizeText` 摘掉（先 `enabled = false` 再销毁，赶在它 `Start` 之前），只保留我们自己赋值的那个 TMP。

## 1.21.29

### 改：属性图标移到血条上方、用原版图标尺寸；血量数字压条并随填充变字色

上一版把图标挤在条下方 17 参考像素的小格里，比原版耐性图标小一圈。现在整条空白带重排成三行：图标行（529~561）→ 血条（562~583）→ 数字压在条内。

- 图标边长取原版耐性图标的实测尺寸（`_iconBlue[0]` 的 `rect`），不再写死 17；取不到才退回 30 参考像素。
- 血量数字从条上方的独立块改成压在条内、水平居中。
- 字色随填充翻转：`pct ≥ 0.5`（字心落在白色填充里）用深字 `(0.08,0.09,0.11)` 加淡白边；否则用亮字加黑边。两层描边各偏移 1px，避免字和条糊在一起。

## 1.21.28

### 改：招式属性挪到插件敌人面板的血条下方

1.21.27 把这一行画在了准星头顶那张自绘卡片上，位置错了。实际玩家看的是插件从原版复制到独立画布的那块敌人面板（`NativeEnemyInfoPanel`，带名字/描述/五条耐性/距离/状态/「迎」），血条是 `HudPlugin.DrawPanelHpBar` 补在它底部空白带里的。

现在属性图标改画在 `DrawPanelHpBar` 的 HP 条正下方：面板底部空白带剩 565~588 共 23 个参考像素，图标压到 17，水平居中，最多三个。坐标全部按面板实际屏幕矩形换算，分辨率与 `NativeEnemyPanelScale` 联动，不额外接缩放源。头顶卡片那一行已撤掉，卡片高度回到 1.21.26 的样子。

## 1.21.27

### 加：敌人头顶卡片标出招式属性

准星指着的那只怪，血条正下方多一行：把它配置里出现过的非物理招式属性画成原版图鉴图标（火/电/音/冷/光），最多三个，按招式表顺序去重，不写字、不带「攻」字。纯物理的怪（288 只里 142 只）这一行整行不占高度。

数据链是 `EnemyEntity.MasterData.EnemyActIds` 六个槽 → `MasterManager.EnemyActs.Find(id).AttackAttribute`，按 `EnemyId` 缓存一次。它标的是「这只怪配了哪些属性的招」，不是这一击会放什么：`actPattern` 在表里只是枚举名，没有可算的权重。

### 修：自绘卡片不跟分辨率缩放

原生界面走 `CanvasScaler`（参考 1920×1080），自绘的 IMGUI 卡片尺寸全是裸像素，4K 下相对缩水一半、720p 又偏大。`MMXR.Shared` 新增 `MxUi`：`Scale = Clamp(Screen.height/1080, 0.75, 2.5)`、`Px/Font` 两个换算入口。

`EnemyHpBar` 的卡片宽、条高、行高、图标、内边距、字号全部过一遍 `MxUi`，五个 `GUIStyle` 改成按当前 `Scale` 建、缩放变化就整批作废重建（原来只在 `null` 时建一次，换分辨率后字号永远停在旧值）。`TargetDistanceTag` 的字号改用同一个入口，行为不变。

## 1.21.26

### 修：进阶强化在短链上不升星、甚至跳星

`ForgeChain` 原来对短链（≤4 段）用的是「段位绝对星级」`min(4, k)`：改到链上第 k 段就一定是 k 星，不看这件武器自己现在几星。后果有两个方向：

- 掉到的高星原件：`VWID_M_7MM_VULCAN_MOD` 本来是 2★（`_rarity` 1），下一段目标星级 `Star(1, 2) = 1`，跟当前一样，改完还是 2★。`ENGINE_MOD_BEETLE` 同样。
- 直接改到末段：`ENGINE_GIGA_BULL` 只有 1★ 时改到 `ENGINE_OMEGA_BULL`（`WRID_4070`），`Star(2, 2) = 2`，日志就成了 1★ → 3★，跳了一级。

现在短链改成按「当前星级 + 1」算，`min(4, current + 1)`，每改一段必升一星。长链（>4 段，最长 6 段）保留按段位摊平的规则，避免前四段把 0~4 用完、末段没星可升。同名重造（目标件深度不比旧件深）一律不给星，防止反复用同名件 + 素材把星级滚满。

### 补：改造选择界面显示预计星级

`StatusVehicleDescription.SetUpWeapon/SetUpEngine` 的预览件是 Clone 出来的副本，`_rarity` 停在旧值，之前只有结果面板会同步。新增 `PatchPreviewRarity`，在 `beforeItemEntity` 非空时按同一套定星规则抬预览件星级并 `SetDirty()` 重算重量/攻击，按确定之前就能看到会升到几星。

## 1.21.25

### 修：战斗结束后 SE 弹药可能补不回来

原来只按「队伍成员 → `GetVehicle()` 否则 `GetLastVehicle()`」找车。队员在战斗里被打死会被踢下车，`OutVehicle()` 清 `_ridingVehicleId`，而 `DisAssociationVehicle()` 连 `_lastVehicleId` 一起清空，于是这台车在两条路径上都拿不到，它的 SE 战后停在 0 发，修好车、换人开也不会回来。日志里每场都是「车=2」而不是队伍的三台，就是这个漏项。

`SeVolley.ReloadAll` 现在两条来源：成员当前/最后乘坐的车，加上 `GetAllVehicleEntities()` 里本场景存在的全部自有车（`FindVehicleGameObject` 判在场），按 `EntityId` 去重。补弹改用 `GetAllWeapons(includeBroken: true)`，战斗里被打成大破的 SE 也补，修好后不是空仓。

## 1.21.24

### 警戒：空中单位不再参与视距缩放

`MMXR.AggroRange` 现在只压地面单位。`EnemyEntity.DefenceType` 直接读 `MasterData._defenceType`，值为「飛行」时 `Prefix` 直接放行，走原版视距。

此前 28 只飞行单位被同一个系数压着：原版视距 40~200 米（中位 100），Lv25、NORMAL、乘车时只剩 19~30 米，Ｂ５２アホウドリ 从 100 米掉到 17 米，从头顶飞过都看不见玩家。地面 260 只维持原样。

难度倍率（`AdjustEnemyParamByDifficulty`，HP ×1/×2/×3/×4/×5，攻击 ×1/×1.2/×1.5/×2/×3）只作用在威胁项；等级项从 Lv13 起触底 0.35，所以后期地面视距在五档难度里几乎一样（Lv25 乘车中位 17.5 米），差别只在飞行单位被压的程度。

### 敌人信息卡「迎」字补记

`MMXR.Hud` 克隆 `Information02/Text_Name` 得到 `MMXR_InterceptMark`，锚点居中，`anchoredPosition (167,-238)`、`sizeDelta 140×90`，橙色 `(1,0.62,0.15)`，字号两轮收小 48 → 32 → 21。只在原版 `Interceptable` 为真时显示，不读任何 mod 侧判断。

## 1.21.23

### 删掉整套弹型表：拦截范围改由原版字段决定

`PatchEnemyBulletInterceptable`（`EnemyBulletIntercept.cs`）在 `FX_BulletBehaviourBase.Initialize` 的 Prefix 里把原版未标可迎击的实体弹强行改成 true，再由 `BulletClassTable`（332 条）判 `Deny` 兜回来。范围收回原版后这两头已经互为空转，而且表外还有漏网：`FX_Bullet_Hit_Immediately` 这类瞬中弹体不是 `FX_ImmediateHitBulletBehaviour`，Prefix 挡不住，于是「咬、撞击、俯冲、斩击」被标成可迎击。

核对 130 条表外 effectId：28 条是原版可迎击导弹（原版字段本来就是 true，Prefix 对它们直接 return），102 条是 `FX_Bullet_Hit_Immediately` / `FX_EZ106_00_ShakeBody_Bullet_Dummy` 瞬中占位，真正有飞行段的实体弹 0 条。

删除：`EnemyBulletIntercept.cs`（含弹型探针）、`BulletClassTable.cs`（332 条表与生成器口径）、`docs/intercept-bullet-criteria.md`，以及 `TeamIntercept` 里的 `EffectIdOf`、`Candidates` 与 `PatchHumanOnFired` 两处 `SelfOnly` 判断（表中 `SelfOnly` 本就 0 条）、配置项 `EnemyBulletIntercept` / `EnemyBulletInterceptBeam`、`_logLeft` 常驻迎击日志、仅 Debug 的迎击候选诊断（`Probe`）。

现在范围只认原版 `FX_BulletBehaviourBase.Interceptable`：30 条实体弹可拦，普通炮击、机铳、咬、撞击、斩击、光束全部恢复拦不住。唯一增强仍是三车接力（`TeamGuard=1`、`MaxHelpers=2`）。Combat dll 37,888 B → 19,968 B，Debug 44,544 B → 22,016 B。

## 1.21.22

### 拦截范围补齐：16 条漏网的实体弹一律拒拦

1.21.20 只登记了 `大弾` 桶里的 121 条，漏了另一批：`enemyAct.json` 里 `_interceptable=0`、`_bulletType` 不是 `大弾`、分支链没有覆盖到，于是按「未登记 → `Normal`」原样放行。逐条核对 `battleEffect.json` 的 BULLET 资产后，这类共有 16 条真正有飞行弹体的招式，其中 4 条是 8~10 连发的齐射。

新增 `EXTRA_DENY` 名单，16 条全部归入 `LargeShellExtra` 拒拦：`EZ007_00_GRENADE`、`EZ057_00_MISSILE`、`EZ106_00_SCRAP` 与 `A/B/C` 三变体、`EZ143_00_MISSILE`、`EZ155_00_DESCENT`、`EZ166_00_FUSILLADE_MISSILE`、`EZ243_00_MISSILE`、`EZ315_00_ASROCK`、`EZ315_00_GYORAI`、`EZ542_00_BLADE`、`EZ551_00_METEOBOMB`、`EZ705_00_MISSILE`、`EZ829_00_SUISIDE`。原 `NONBODY_ALLOW` 名单（`EZ551_00_METEOBOMB`、`EZ705_00_MISSILE` 放行）随之删除，这两条走拒拦。

账目：332 = `LargeShell` 3 + `LargeShellExtra` 137 + `NoBody` 105 + `Beam` 43 + `SmallBullet` 31 + `NonAttack` 11 + `Variant` 2。校验器同步 `EXTRA_DENY`，0 漏登记 / 0 归类不一致 / 0 多余 / 0 重复。

运行时能拦的 effectId 回到 30 条：原版 `_interceptable=1` 的 31 条里，有实体弹体的 30 条全部可拦；第 31 条 `EZ166_00_MISSILE_SMOKE` 是无弹体的尾烟减益光环，不产生拦截机会。至此与原版范围一致，剩下的唯一增强是三车接力（`TeamGuard=1`、`MaxHelpers=2`）。

## 1.21.21

### 大破不再能迎击，回到原版

`LARGE_BROKEN` 的 SE 原本被放开：`PatchBrokenShotPossible` 让 `IsShotPossible()` 返回 true，`BrokenFactor=0.5` 再把命中率折半。SE 大破等于 SP 归零，车撑不了多久就得下车，这条没有保留意义。

删除：`BrokenFactor` 配置项与字段、`BrokenInterceptAllow`（3 s 放行窗口）、`PatchBrokenShotPossible`（`IsShotPossible` 的 Postfix）。`TryOne` 回到原版口径——`!IsShotPossible()` 就跳过这件武器，大破车不再参与掷骰。配置模板同步去掉 `"BrokenFactor": 0.5`，旧存档里的该键不再读取，留着无害。

至此命中率只由「自己 + `MaxHelpers` 台友车」决定；与 1.21.20 的范围调整合起来，行为等同原版的「只有导弹类和三招大弾可迎击、大破不能拦」，唯一保留的增强是三车接力。

## 1.21.20

### 迎击范围退回原版：只有 `_interceptable=1` 的招式可拦

上一版把实体大弾一律放行，实测范围远大于原版。`enemyAct.json` 里 `_interceptable=1` 的唯一 effectId 只有 31 条（27 条 `ミサイル` + 3 条大弾 + 1 条尾烟），而放行后新增的 71 条普通炮击，全是 `大弾`+`PHYSICAL`+`fireCount=1` 的 `CANNON`/`BOMB`（`EZ051/067/117/131/191/243/315/507/539/841_00_CANNON`、`EZ180_00_BOMB`、`EZ191_00_CANNONRUSH` 等），正是杂兵的主要输出。

叠加三车接力后：单发命中率 `1-(1-p)^3`，60 命中的 SE 从 60% 到 93.6%；招式池期望从约 18.6 条抬到约 96 条，约 5 倍。结果是对炮击型敌人，远程输出基本失去作用。

判据调整：`大弾` 桶里只有原版 `_interceptable=1` 的 3 条（`EZ295_00_NAPALM`、`EZ523_00_CANNON`、`EZ813_00_GRENADE`）留在 `LargeShell`，照常全队互保；其余 121 条新增 `LargeShellExtra`，一律拒拦。

账目：316 = `LargeShell` 3 + `LargeShellExtra` 121 + `NoBody` 105 + `Beam` 43 + `SmallBullet` 31 + `NonAttack` 11 + `Variant` 2。校验器同步口径，0 漏登记 / 0 归类不一致 / 0 多余 / 0 重复。

运行时真正能拦的 effectId 为 32 条：原版允许集 30 条 + `NONBODY_ALLOW` 2 条（`EZ551_00_METEOBOMB` 零伤害、`EZ705_00_MISSILE` 与 `EZ315_00_HEADMISSILE` 同弹体资源）。三车接力（`MaxHelpers=2`）与 `BrokenFactor=0.5` 保留不动，本次只收范围。

## 1.21.19

### 迎击判据：按弹型分配拦截权限，非实体弹一律不拦

`FX_BulletBehaviourBase.Initialize` 上一律放行有代价：全库 462 个唯一 effectId 里，真正由引擎飞行、存在拦截机会的只有 183 条 `FX_GuidedBulletBehaviour`。其余 140 条瞬中弹（`FX_ImmediateHitBulletBehaviour`，生成即结算）、29 条 `*_Dummy` 占位、27 条 `*_Line_*` 光束、83 条在 `battleEffect.json` 里没有 BULLET 定义，在引擎层面都没有可拦的飞行段。

新增 `BulletClassTable`，316 条入表，判据从硬到软：

1. **弹体资源类**：`battleEffect.json` 里 `_frameType=BULLET` 记录的 `_assetName`，`FX_Bullet_Hit_Immediately` → 瞬中，含 `_Dummy` → 占位，含 `_Line_` → 光束，其余 `*_Bullet_*` / `*_Missle_*` → Guided。映射用三条实测样本校准：`EZ055_00_SUICIDE` → `FX_ImmediateHitBulletBehaviour`、`EZ523_00_EYE_BEAM` → `FX_LaserBulletBehaviour`、`EZ507_00_CANNON` → `FX_GuidedBulletBehaviour`。
2. **弹型字段**：`_bulletType` 为 `非実体弾` 且无弹体定义排除。
3. **名字级**（只作用于 `大弾` 桶）：`ビーム/レーザー/波動砲` 判光束，`ガス/噴射/火炎/冷凍/冷気/溶解液/音波/電撃` 判非实体，`体当たり/変身/迎撃` 判非攻击。大弾桶 176 个 effectId 经名字规则与弹体定义分流 52 条，剩 124 条。

账目：316 = LargeShell 124 + NoBody 105 + Beam 43 + SmallBullet 31 + NonAttack 11 + Variant 2。生成器、表反解析、敌人 AI 字段复核三处结果一致，0 漏登记 / 0 归类不一致 / 0 多余 / 0 重复。

`EZ166_00_MISSILE_SMOKE` 单列：`_attack=0`、`_attackType=AT_ACC_DWN_M`、`_aimCount=0`，弹体是 `FX_Bullet_Hit_Immediately`，但原版 `_interceptable=1`。全库 22 条 `_DWN_` 减益里只有它一条 `int=1`，也只有它 `aimCount=0` + `CIRCLE_AREA`。判 `NoBody`，判据 `_attack==0 && "_DWN_" in _attackType && _aimCount==0`，全库只命中这一条。

两条 `非実体弾` 豁免保留：`EZ551_00_METEOBOMB` 弹体是 `FX_EZ551_00_Meteo_Bullet_00`（Guided 类）但 `_attack=0`；`EZ705_00_MISSILE` 弹体是 `FX_EZ315_00_HeadMissile_Missle_00`，与保护集里 `_interceptable=1` 的 `EZ315_00_HEADMISSILE` 完全同资源，`_attack=500`。前者零伤害，后者是实打实的导弹，都按实体弹放行。

### 大弾改全队互保，取消 `SelfOnly`

上一版让大弾只许被瞄准的那台车自己拦，机制上没有依据：72 条大弾与 35 条ミサイル的弹体全是 `FX_GuidedBulletBehaviour`，走同一个 `Intercepted()` override，`SelfOnly` 只是口径。代价是「被瞄准的车 SE 打空 / 大破 / 没装 SE 时必中，旁边有车看着」。

`Of()` 改为 `LargeShell → Normal`，表一条未动。命中概率从单车 `p` 提到 `1-(1-p)^n`，n 最多 3（自己 + `MaxHelpers=2`）：一门 60 命中的 SE 从 60% 提到 93.6%。嫌太容易拦该动 `MaxHelpers` / `BrokenFactor`，不按弹型开分支。

### 步战迎击（人間パトリオット）覆盖到实体弹

`HUMAN_PATRIOT` 技能挂 `BF_GEIGEKI_PG`，成功率固定 `SKILL_HUMAN_PATRIOT_ACCURACY = 50`，buff 持续 3/5/7/9/12 次行动，只读 `bullet.Interceptable`、不读武器。原版白名单只有 35 条，弹型过滤打开后覆盖到全部 Guided 实体弹。乘车状态走 `VehicleBattleBrain`，这个技能不生效。

### 探针与诊断日志改为 Debug 专用

`Probe`、`PatchLaserHitProbe`、`PatchInterceptStart`，以及逐条「敌方实弹标为可迎击」「拦截弹命中」日志全部包进 `#if DEBUG`。Release 配置模板不再生成 `Probe` 项，代码里也没有读取入口，恒为 0。两版体积 37,888 B / 44,544 B。

### 存档工具：7bit 长度前缀

`CommonSaveLoad.WriteFile` 是 `BinaryWriter.Write(string)` + `GZipStream`，字符串前有 7bit 长度前缀。旧产物 `save_data0.new` 记录 130787、实际 129143，差 1644 字节；`ReadString()` 读不满时 gzip 流里还剩数据，`ReadFile` 走未压缩分支也失败后直接 `File.Delete()`，存档被游戏删掉——这才是「只能开新游戏」的原因，不是游戏拒绝载入。

读取链本身没有任何哈希或长度校验：`Crypt.Decrypt`（AES-128-CBC，`PaddingMode.Zeros`）→ 裁 `[END]` 之后全部字节 → `JsonUtility.FromJson` → 内层 `base64→gzip→UTF-16LE→JSON`。补两个校验器：`scripts/verify_save.py` 查并行数组等长（flags 按新旧两格式取其一），`scripts/verify_container.py` 按游戏读取链完整 round-trip。当前 11 个槽日志全部 `Succeed to read compressed file` + `新フラグデータ移行済み`，无破損、无异常。

### 修：光束型迎击器拦不住弹 —— 原版出口被一道场景射线堵死

**现象**：迎击掷骰成功、拦截器弹体也确实生成，敌弹照旧飞到眼前结算伤害。三轮探针累计判定 31 次、协程 31 次、拦截器生成 18 次，`拦截弹命中` 一条都没有。

**代码链**：拦弹的 SE 特效走 `FX_LaserBulletBehaviour`。它的目标是「一发弹体」（`ReferenceHelper` 用 `findBrain:false` 取的，没有战斗大脑），`BattleCalculator` 生成不出有效伤害语句，`_damageStatements` 为空，`FX_BulletBehaviourBase.IsAllMiss()` 因此恒 true，`Growing()` 每次都进 else 分支：

```csharp
if (_laserLength >= magnitude) LostAndRelease();                        // ①
if (Physics.Raycast(transform.position, transform.forward,
                    out hitInfo, _laserLength + 0.5f, SceneCollisions)) // ②
    Hit(hitInfo.point, vector.normalized, miss: true, explosion: true); // ③
```

`Intercepted()` 写在 `Hit()` 末尾且无额外条件，所以唯一入口是 ② 那道射线。而 ② 的掩码 `SceneCollisions = FIELD_COLLISION | BULLET_COLLISION` 问的是「我正前方有没有挡路的东西」，激光射向的是空中弹体，射线沿途只有空气，③ 进不去，`Intercepted()` 永远没机会被调。

**判定为半成品而非设计**：`Hit()` 里那行 `Target.Object.GetComponent<FX_BulletBehaviourBase>().Intercepted()` 是作者主动写的，意图就是「激光打中弹体就作废它」；但触发条件挂在了场景射线上。佐证是原版 9 件 `RANGE_SHAPE_TYPE = INTERCEPT` 的武器全部 `_attack = 0`、`_bulletBehaviorName` 为空、`_interceptable = False`，「能不能真拦下」完全由 `_attackEffectId` 指向的美术资源行为类决定，逻辑层没有任何约束。触发率低（单件 31%）加上失败表现成「播个命中特效」，把这块长期藏住了。

1.21.17 那段记的「`FX_LaserBulletBehaviour` 没有 override `Intercepted()` 所以要自己打标记」，归因不准，真正的堵点在上面那条射线上。

**修法**：在 ① `LostAndRelease` 加 Prefix 兜底 —— 只要目标 GameObject 上确实是弹体就直接判废，跑在 ② 之前。`FX_GuidedBulletBehaviour.Intercepted()` 走 `Release()` + `Hit(intercepted: true)`，后者 `if (!intercepted && !_hit && Target.IsAlive) ApplyDamageStatements()` 判据会跳过伤害结算，弹体随即销毁。判据是「目标身上有没有弹体」，敌人打玩家的激光目标是车，不进这条逻辑，原版武器不受影响。挂 `InterceptKilled` 防重复判废。

**实测**：同一波齐射判定 13 次全成功、协程 13 次、拦截器生成 8 个、兜底作废 8 次，8/8。剩余 5 次是协程在 `WaitUntil` 里因弹体已被别人判掉而自行退出，不是拦截失败。兜底日志只在 `Target.Object` 非空时打得出来，而弹体一旦命中就销毁，所以这 8 条日志本身即证明作废发生在敌弹命中之前。

`Probe`（默认 0）与 `激光命中判定` 探针都受该开关控制，发布版默认静默。

## 1.21.18

### 立绘替换：新档的写点挪到 `GameManager.InitializeAsNewGame`，困难/生存开新档也生效

上一版把画风变量写在 `GameManager.SaveData.NewGame` 之后，普通难度下没问题，困难和生存开新档却是空的。不是资源找不到，是写进去的值随后被盖掉：新档会走 `SaveData.NewGame`（`_config_visualFlag = false`）再走 `PostInitializeSaveData(isNewGame: true)`，里面有一段 `if (isNewGame && systemSaveData._selectMaxDifficulty != NORMAL)` 会把画风重新设成 `GameConfig.setting_VisualMode`；而新游戏设置菜单的 `GameConfig.Start()` 是无条件先把这个字段置 `false` 的。于是只有普通难度能留下我们写的 `true`。

改法是把写点挪到 `GameManager.InitializeAsNewGame` 的 Postfix —— 标题直接开普通档、以及解锁难度后走 `_modeSelect` → `OnDecide` 这两条新档路径都会汇合到这里，写在这个返回点之后就不会再被上面那段覆盖。读取 `__instance.VisualFlag` 已是 `true` 时直接跳过，不重复写。老存档不追溯，仍是原来的画风。

### 警戒威胁值：去掉按主数据缓存，敌人血量与攻击每次实时读

威胁项的 q 由「敌人的血量、攻击」对「我的耐久」两个比值取大者决定，而这两个敌人侧的值带着难度倍率和 `AdjustEnemyParamByDeathMeter`。上一版把它们按 `MmEnemy.Param` 缓存进一张静态表，带来两处失真：

- 缓存键不含难度，值的乘数含难度。同一进程里从标题菜单换存档（不同难度）而不重启游戏，同型怪会沿用上一个存档的血攻倍率。
- 死亡计量系数在 0.9~1.0 之间随进度缓慢上涨，而缓存建好就不再更新，威胁值会一直停在第一次遇到该类怪时的水平，最大偏差 11%。

这两个值各只有两次乘法和一次 `ceil`，缓存没有省下任何值得计的时间，所以直接删掉 `_enemyPower` 与 `EnemyPower`，在 `Threat()` 里实时读 `ent.HpMax` / `ent.Attack`。删除后 `ConditionalWeakTable` 的依赖也一并去掉。难度倍率、死亡计量、`AggroThreatWalk` / `AggroThreatVeh` 的取值和玩家侧每秒重扫全部保持原样，高难度下杂兵照旧更难点掉。

## 1.21.17

### 改造升星：按改造链铺星级，一步到位和分两步结果一致

原版进阶强化只在 `rarity < 4` 时 +1 星，于是「一步到位」的直跳配方与分两步走到同一终点时少一星；引擎走同一个 `CreateExecute` 入口也被无条件 +1，而引擎星级会进 `VW_RARITY_n_ENGINE_COEFFICIENT` 影响载重与重量，不是纯外观收益。

- 运行时从 `WeaponRecipe` 现建改造链（`MaterialA → WeaponId`，同前缀才算边），标出每段的 `Depth` 与整链 `Length`，再按 `Star(k, len)` 算目标星级：链长 ≤ 4 每段 +1，更长的链线性铺到 4 星（`1 + round(3*(k-1)/(len-1))`，`AwayFromZero`）。首段和末段一定升。
- 最终星级取 `max(当前, 目标)`，只升不降。直跳配方与分两步到达同一终点时结果一致。实测武器 180 组三件套、引擎最长 6 段（`ENGINE_FRIEND` 系）。
- 合金改造（`ApplyModAlloyS/M/L`）刻意不接升星：它没有次数上限，接上等于用合金数量刷满星。
- 调参键 `ForgeUpRarity` 保留，默认 100（必升）；改低就是概率升。

### 新增：敌方实体弹药可以被迎击

原版 580 条敌人战技里只有 35 条标了 `_interceptable`，其余炮击、火箭、榴弹一律拦不住。新增 `src\MMXR.Combat\EnemyBulletIntercept.cs`，三个补丁：

- 弹体生成时判定：`noHit == false`、不是瞬中弹、不是（默认排除的）激光弹、目标是玩家队伍，就打上可迎击标记。
- 被拦截时：给弹体加拦截标记；非制导弹直接销毁并跳过原版后续逻辑。
- 结算前：带拦截标记的弹不再走 `ApplyDamageStatements`，不会残留伤害。

第二个补丁是必须的：`FX_LaserBulletBehaviour` 没有 override `Intercepted()`，继承的是 base 空方法，不补这段激光打上去只播特效、敌弹照旧结算。

配置 `BepInEx\config\mmxr-intercept.json` 新增 `EnemyBulletIntercept`（默认 1）与 `EnemyBulletInterceptBeam`（默认 0），关掉后者连敌方光束一起拦。

### 敌人信息面板：抗性条真正画出来

原版面板本来就有五根抗性条，但 `SetGaugeFill` 把值 clamp 到 `[-100, 0]`，正抗性全压成 0、条是空的；两个文字框从来没被赋过 `text`。结果是「抗性 150」和「抗性 0」的怪在面板上长得一模一样。

- 按绝对值画条长（`|抗性| / 100`），文字用「属性字 + 类别字 + 数值」：`火吸150` / `火抗30` / `火弱-45`，0 留空不写字。
- 不用颜色承载信息，填充长度只表示强度，换分辨率缩到 8 px 也读得出。
- 物理抗性不在原版五根条里，单独克隆一行挂在第五根下面；行距取第 4、5 根的世界坐标差，`CanvasScaler` 的缩放已含在差值里，任何分辨率都不错行。
- 弱点写成「弱」而不是「抗」：「抗」已被减伤占用，两者会读混。

### 修复：暴击打 100% 抗性的目标反而不出伤害

暴击分支不带 `damageWidth` 兜底，`num = 100` 时精确算出 0；普通命中反而还能啃掉约 3%，于是堆暴击在「抗性正好 100」的怪身上是反向收益。新增 `src\MMXR.Combat\CritZeroFix.cs`，只在「暴击 + 结果 0 + `damageWidth > 0` + 抗性不超过 100」时回填 `damageWidth`；吸收区（>100）不动，不会把回血改成掉血。

### 主动 SE：主炮和 SE 带一件机枪，机枪带全部 SE

原版一次行动只打一件武器（`AttackCoroutine` 只取 `actionInfo.data1`），第二件武器的边际价值是 0。之前已把「主炮 / 机枪带全部主动 SE」做进去，这次补上机枪跟随，并把「SE 触发 SE」「机枪触发机枪」交回原版芯片。

- 跟随规则：主炮 → 全部主动 SE + 1 件机枪；机枪 → 全部主动 SE；SE → 1 件机枪。「SE 触发 SE」留给 `SE_RUSH` 芯片，「机枪触发机枪」留给机枪连击芯片。
- 跟随机枪按孔位顺序取第一件 `MACHINE_GUN` 且能打的，不按攻击力挑。大破件本来就不在 `GetAllWeapons(includeBroken: false)` 里，会自动顺延。
- 新增配置 `MgFollow`（默认 1；0 关闭，2 以上按孔位取前几件）。跟随攻击与 SE 齐射混在同一次 `RashAttack` 里执行——`RashAttack` 逐件通用，混装安全，也不会把一次行动拆成两段。
- 防递归：齐射期间 `_volleyDepth > 0`，期间回到 `AttackCoroutine` 的攻击不再追加；只在协程 `finally` 里复位，不做超时兜底。

### 平衡：SE 弹仓 ×1.5、价格 ×0.6

`mmxr_overrides.txt` 新增两段：141 件非迎击 SE 的 `_magazine` 提到 `ceil(原值 × 1.5)`（中位 6 → 9），152 件 SE 的 `_price` 降到 `round(原值 × 0.6)`（中位 88,000 → 52,800）。

- 迎击 SE 的弹仓必须跳过：那 9 件已被前面一段改成 0（无限弹），这里写绝对值会把无限弹改回有限弹。
- 写绝对值而不是 `*1.5`：覆盖文件的整数换算走 `Math.Round`（银行家舍入），`3 × 1.5 = 4.5` 会落到 4，和「至少 +1」的意图冲突。
- 生成脚本 `scripts\gen_se_balance.py`，带 `apply` 参数重写这两段，重跑幂等。

伤害（`_attack`）与范围（`_rangeShapeType` / `_rangeSize`）一件没动。

### 文档与取数脚本

- 新增 `docs\intercept.md`（迎击八步链路、弹仓天花板、芯片倍率、可迎击面）、`docs\combat-attributes.md`（六属性分布、抗性公式、拿非琳样本）、`docs\forge-rarity.md`（链建图与星级阶梯）、`docs\se-weapons.md`（三类武器底子、跟随规则、弹仓价格）、`docs\data-extraction.md`（取数方法、bundle 三个坑、界面结构只能实测）。
- `docs\enemy-info-hud.md` 补「抗性条」一节与三条踩坑。
- `scripts\` 收进 5 个可重跑的取数脚本：`build_forge_steps.py`、`dump_bullet_speed.py`、`dump_forge_edges.py`、`probe_actioninfo.py`、`gen_se_balance.py`，`scripts\README.md` 逐条登记参数与产出。

## 1.21.16

### 修复：非战斗状态下远程偷袭，敌人 1~2 秒就脱战，同一只怪能反复偷袭

不在战斗状态时用主炮在视距外打中敌人，它当场进战，但一两秒后又自己退出战斗，于是同一只怪可以被无限次偷袭。原因在 `EnemyAiController.UpdateBattleState()`：它判断「还看不看得见玩家」用的就是 `IsInEyesightDistance`，而这个函数被 `MMXR.AggroRange` 按等级和威胁缩过视距，远处命中的一瞬间就被判成看不见，`_blinded` 攒满 `MasterData.SightlessKeepTime`（1~2 秒）后 `SetTarget(null)` 直接脱战。

- 战斗中的敌人不再缩视距：只要这只怪在 `BattleManager` 里注册、且没有挂起退出，`IsInEyesightDistance` 就跳过缩放、走游戏原版比较；等它真正脱战、从 `BattleManager` 注销之后才恢复缩放。原版视距够得着你，这仗就打到底；够不着，它仍旧放你走——脱战这条路没堵。
- 没进战斗的警戒阶段完全照旧，按等级与威胁缩视距的那套不受影响，潜行时不会被弱杂兵提前发现。
- 不做「记住被谁从多远打过」这类兜底：那种记忆会让敌人一路追到记忆过期，桥上的怪（死亡快递一类）会死追不放，比原版脱战更难缠。
- `BepInEx\config\mmxr-aggro.json` 保持原来 6 个键，本次没有新增配置项。

## 1.21.15

### 改动：敌人信息面板固定贴屏幕左上角，不再跟原版瞄准面板走

那块面板的位置原来拿原生瞄准面板的矩形当基准，再叠一个像素偏移。原生那块挂在屏幕左下，偏移又往下推 250，结果贴着屏幕左下发，和底部指令按钮行挤在一起；而且基准本身是绝对像素，换分辨率会跟着漂。

- 改成锚在画布左上角（anchor 0,1），边距按参考分辨率 1920×1080 写。CanvasScaler 走 ScaleWithScreenSize，换任何分辨率都按同一比例缩放。
- 对齐基准取 `Information02`（560×588，真正可见的那块），不是根对象那个 524×63——子节点是溢出画的，按根矩形算会偏。
- 边距可调：`BepInEx\config\mmxr-tuning.json` 的 `NativeEnemyPanelMarginX`（默认 24）/ `NativeEnemyPanelMarginY`（默认 30），Release 版改完重启游戏生效。旧键 `NativeEnemyPanelOffsetX/Y` 不再使用。

## 1.21.14

### 修复：主动 SE 的战后回弹会整场漏掉

- 原来的挂点是 `BattleManager.CheckBattleStateUpdate` 的 Postfix，用 `_wasInWar` 做边沿判断。`CleanUp`（地图跳转、切场景、回据点）会把 `IsInWar` 硬设 false，但它既不经过 `CheckBattleStateUpdate` 也不发 `OnBattleOut`，`_wasInWar` 就停在 true；下一场战斗开始被判成「本来就在战斗」，整场不补。
- 改挂三个明确时机：`OnBattleIn`（战斗开始）、`OnBattleOut`（战斗结束）、`CleanUp`（强制清理）。战斗开始那一帧玩家刚用车载武器或车体触发战斗，`_ridingVehicleId` 一定有值，这是最不容易漏的一侧。
- 取车改成 `GetVehicle() ?? GetLastVehicle()`，战斗结束那帧已经下车也能补到最后乘坐的那辆。
- 日志改成 `SE 回弹(战斗开始/战斗结束/强制清理) 车=X 件=Y`，三个时机至少出现一个；件数对不上就是那辆车没被算进队伍。

## 1.21.13

### 修复：不走 Steam 启动时插件全都不加载

- 症状：用启动器或直接双击 exe 启动，界面全是原版，`BepInEx\LogOutput.log` 不更新；而启动器的按键转发（F1 面板、鼠标视角那套热键）照常工作，容易误判成「插件只认 Steam」。
- 原因：Doorstop 注入成功后会把 `DOORSTOP_DISABLE=TRUE` 写进进程环境，防止重复注入。启动器这类常驻宿主一旦继承过这个环境，再拉起游戏时 Doorstop 读到就直接禁用；而包里的 `doorstop_config.ini` 一直是 `ignore_disable_switch = false`，不覆盖这个开关。
- 现在生成的配置改为 `ignore_disable_switch = true`，`pack.ps1` 校验该项为 true，回退即中止出包。
- 同一台机器直接双击启动验证：24 个插件加载，插件声明 23 个。
- `debug_enabled = false` 时 Doorstop 不写 `doorstop_*.log`，判断有没有注入要看 `BepInEx\LogOutput.log` 的时间戳。

### 打包

- 发布包不再包含 `CHANGELOG.md`，版本记录保留在仓库与 Release 页。

## 1.21.12

### 修复：F1 面板顶部的键位图在发布包里是空的

- `KeyHints` 只认 `BepInEx\config\mmxr_keys_defaults.txt`（原版键位快照），读不到就整块不画、也不报错；而写这份快照的代码原来只在开发件 `AgentBridge` 里，发布包从来没带过文件，玩家按 F1 只能看到表格。
- 包内现在自带一份 69 行的原版键位快照，`pack.ps1` 校验行数、关键绑定（`Move Vertical` / `Interact` / `Turret Rotate L/R`）以及不含本机路径。
- 实机确认：按 F1 后面板几何日志为「区块 177」，键位块正常绘制。
- 这个文件只在启动时读一次，删掉不会自动重建，需从包里重新解压一份。

## 1.21.11

### 构建：批次号收敛到 Directory.Build.props 一处

- 24 个正式件与 `MMXR.Shared` 的 csproj 不再写 `<Version>`，统一继承根 `Directory.Build.props` 的 `<MxxrVersion>`；开发件（AgentBridge / DebugMenuLoader）仍各自带 `<Version>`，不参与批次号。
- `[BepInPlugin]` 第三参改成 `MxVersion.Value`，常量由 `python tools\mxxr.py gen-version` 从 `<MxxrVersion>` 生成：`MMXR.Shared` 一份 `public`，`BootSkip` 一份 `internal`（它不引用 Shared）。
- 升版从"改 46 个文件"变成"改 1 个数字"：`deploy.ps1 -Version` 只改 props，再跑 `gen-version`。
- 文档不写死批次号：README 与两份发行说明去掉「当前版本 x.y.z」，日志样例与示例改成 `X.Y.Z` 占位；`check-docs` 改成反向检查，四份门面文档里出现当前 `<MxxrVersion>` 的字面值就 FAIL。
- 数字区间的波浪号统一换成 en dash（`18–65`）：成对的 `~` 在 markdown-it 系渲染器里会被当成删除线。
- 守卫 G7 换成"批次号单一事实源"：csproj 再写 `<Version>`、特性不写 `MxVersion.Value`、生成常量与 props 不一致，都 FAIL。
- 新增 `scripts\release.ps1 -Version X`：改批次号 → `gen-version` → `gen-docs` → `guard` → 本机全量编译 → 提交 → 打 tag → 推送，一条命令发版；`-NoPush` / `-SkipBuild` 可分段。
- `build.yml` 三处取版本改成读 `Directory.Build.props` 的 `<MxxrVersion>`。

### 启动器：退出时可重新启动游戏

- 游戏退出时原来问「要现在退出脚本吗？」（是/否），改成三选：退出脚本、重新启动游戏（走 Steam，最多等 3 分钟）、留在托盘等下次启动自动接上。
- 重启不阻塞脚本：只发 `steam://rungameid/1637230`，由每秒的进程检查在游戏起来时恢复转发；3 分钟没起来就提示超时，脚本留在托盘。
- 发布包根目录同时带一份未编译的 `MMXR-Launcher.ahk`（AHK v2）：exe 被杀软拦下时的退路，也方便玩家自己改键位；exe 与 .ahk 二选一。

### 启动器：不依赖 Steam 客户端

- 启动顺序：同目录找游戏主程序（名字含 `Xeno…Reborn` 的 exe，进程名与窗口匹配都跟着实际文件名走）→ Steam 客户端在跑就走 `steam://rungameid/1637230`（成就 / DLC / 更新照常）→ 没开就直接跑那个 exe，超时再回退 `steam://`。
- 退出后的「重新启动游戏」走同一套顺序，不再只认 Steam。
- 为别的发布渠道的安装位置考虑：解压到游戏根目录就有可用的主程序，没装 Steam 客户端也能被拉起来。

### 修复：F1 面板顶部的键位图在发布包里是空的

- 原因：`KeyHints` 只认 `BepInEx\config\mmxr_keys_defaults.txt`，读不到就整块不画；而写这份快照的代码只在开发件 `AgentBridge` 里，发布包从来没带过文件，玩家按 F1 只能看到表格。
- 包内现在自带一份 69 条的原版键位快照（`BepInEx\config\mmxr_keys_defaults.txt`），`pack.ps1` 校验行数、几条关键绑定（`Move Vertical` / `Interact` / `Turret Rotate L/R`）以及不含本机路径。
- 该文件只在启动时读一次，删掉后不会自己重建，需从包里重新解压一份。

## 1.21.10

### 队友战车跟随：上车兜底改成按 Interact 那一帧临时注入

- 1.21.9 的常驻注入（每 0.2 s 写 `ActionDetector.Handling`）会把检测器一直占住：原版 `OnTriggerEnter` 只在当前没有可交互目标时才接受新目标，半径内的道具、门、NPC 全被压掉，玩家捡不了东西也开不了门。
- 改成 Harmony Prefix 挂 `ActionDetector.Action`：只在玩家按 Interact、检测器没有目标、检测器属于步行玩家时，把 `BoardingReach`（默认 20 m）内最近的战车写进私有字段 `_handling`；同帧由原版 `Action()` 消费，结束时原版清空。玩家在车上、`HIDING` 车、非玩家检测器跳过。
- 文件：删除 `BoardingReach.cs`，新增 `BoardingInteract.cs`；`VehicleFollowPlugin` 不再调 Tick / Reset。
- 未实机：游戏目录 `BepInEx` 缺失，本轮只做到编译（0 警告 0 错误）与 `guard` / `check-docs` 通过。

## 1.21.9

> 未发布：tag 已删除，对应 draft 作废；这一版的上车判定实现已被 1.21.10 替换。

### 队友战车跟随：步行上车判定放宽到 20 m，玩家开车时也保持 FOLLOW

- 原版上车没有距离函数：角色身上的 `Mm24f.Interact.ActionDetector`（Collider 触发盒）碰到车上的 `ActionTarget` 才算够得着，按 Interact 再走车 FSM 的 `INTERACT` 事件。原版非战斗时队友车 HIDING，collider 全转 trigger 且每帧把位置写成玩家坐标，所以触发盒永远重叠；插件把车改成 FOLLOW 后车有真实位置、停在身后 15–18 m，才变成得走到车边。
- 新增 `src\MMXR.VehicleFollow\BoardingReach.cs`：玩家步行时每 0.2 s 把 `BoardingReach` 半径（默认 20 m，进 `mmxr-tuning.json`）内最近的战车反射写进 `ActionDetector.Handling`；原版已选中道具/门/NPC 时不抢，`HIDING` 车跳过，超半径、上车、检测器重建即清掉。按 Interact 仍走 `ActionDetector.Action → ActionTarget.Action → FSM`，与走到车边触发同一条路径。
- 撤掉 `DrivePatches` / `VehicleFollowPlugin` 里「玩家在车上回原版 HIDING」的两处判断：玩家开车时队友车继续 FOLLOW。
- `BoardingReach` 是新增 tuning key，已存在的 `mmxr-tuning.json` 不会自动补，要调就在文件里手加 `"BoardingReach": 20`。
- 未实机：本机游戏目录 `BepInEx` 缺失，本轮只做到编译（0 警告 0 错误）与 `guard` / `check-docs` 通过。

## 1.21.8

> 2026-12-06 重写过一次仓库历史（剔除游戏本体反编译材料），此前条目里出现的构建指纹 sha 已不对应现有提交，只作当日记录；版本号与实测数据不受影响。

### 仓库文档：README 面向玩家，开发内容移到 CONTRIBUTING

- 根 `README.md` 重写：安装三步与生效确认、包内结构与每个顶层文件的作用、24 个插件按玩法 / 界面 / 画面 / 启动修复四组列清单、快捷键总表、配置文件表、兼容性、排查。原「已定决策 1–17」「已完成」「下一步队列」不再留在玩家页。
- 快捷键按代码实际注册重写（F1 一览、F2/F3 信息界面、F4 车灯、F5 拍照、F6 视野、F7/F8 电台、Ctrl+F8/Ctrl+F9 日志、Ctrl+F10 警戒），发行文案里「F5 小地图 / F6 日志 / F8 警戒 / F9 诊断 / F11 车灯」那一版已过时；`F11`/`F12` 只在 `MMXR_DEVTOOLS` 构建注册，正式包没有。
- 新建 `CONTRIBUTING.md`：环境与布局、`deploy` / `verify` / `pack` 三条链路、`plugins.json` 清单驱动与守卫 G1–G8 的逐项含义、新增与下线插件的步骤、CI 两个 job 与缓存、签名桩的重建时机与两条纪律、设计约束、提交约定。
- 根目录补 `LICENSE`（此前只存在于 `docs\release\`，GitHub 仓库页识别不到 MIT）。
- `scripts\README.md` 里 `build-launcher.yml` 与「滚动下载 ahk-v2.zip」的描述同步成 `build.yml` + `tools\ahk2exe.lock.json`。
- 新增 `AGENTS.md`：给编码代理的先决条件、三条命令、清单与补丁账本等硬约束、生成块与键位单一事实源、常见坑与不做的事。

### 键位口径统一：表格由源码注册生成

- 车灯三档写错过一路：代码是「原版 / 更远 / 远光」，根 README 与发行文案写成「关 / 更远 / 更亮」，键号还停在旧版 F11（实际 F4）。同类错位还有 F5 小地图、F6 日志、F8 警戒、F9 诊断 —— 发行中英文与 NEXUS 用的都是 1.18 前后的旧表。
- `tools\mxxr.py` 新增热键提取：从 `MxHotkey.Register / RegisterCycle` 读插件名、动作名、键、Ctrl、档位数组（含 `string[] ModeNames` 这类常量）、`#if MMXR_DEVTOOLS` 区间（F11 / F12 不进正式表）与 `SetAlways` 分层（没标的标「仅 F1 面板打开时」）。`gen-docs` 同时重写 dll 块与 `<!-- hotkey-table -->` 块，`check-docs` 与守卫 G8 一并校验。
- 根 README 与发行中文说明的按键表改成生成块；插件表删掉「键」列，键位只在这一处说。英文说明与 NEXUS 不再列键位，改成「F1 面板看当前绑定」，默认表指到中文说明。
- `docs\plugin-center-registry.md` 加口径说明：本表不写键位与档位名。
- 源码注释里的旧键位一起改（Headlamp F7→F4、PhotoMode F7/F12→F5/F9、Aggro F8→Ctrl+F10、LogView F6→Ctrl+F8、VehicleFollow F9/F10→Ctrl+F11/Ctrl+F12、Hud 小地图 F5→F3）；F1 面板上两个词改成「回看最近日志」「拍一张」。
- 发行文案的数量与指纹示例同步：24 插件 / 25 dll，日志行示例 23 个声明 / 1.21.8。

### CI 在线编译插件：refs\managed 签名桩

此前 CI 只能编启动器——23 个插件的 csproj 引用游戏目录里的 `Assembly-CSharp.dll` 与 Unity 模块，那是原厂私有程序集，进不了公开仓库。现在把「编译期只需要签名」这件事做出来了。

- `tools\StubGen`（Mono.Cecil 0.11.6）：读原 dll，把每个方法体换成 `ldnull; throw`，删掉私有字段与私有方法，保留属性/事件的全部访问器。20 个程序集从 6,228,480 B 剥到 2,762,240 B（43.8%），其中 `Assembly-CSharp.dll` 3,400,192 → 1,432,064 B。
- `tools\gen-stubs.ps1`：按 csproj 的 `$(GameManaged)` 引用自动收集清单、一键重建，并把源文件与桩的 SHA256 写进 `refs\MANIFEST.txt`。
- 两处 Cecil 踩坑记下来了：① 属性的访问器一旦从 `Methods` 移除，`PropertyDefinition.GetMethod` 懒解析拿不到、整条属性写回时消失（`TMP_FontAsset.characterTable` 丢了导致 14 个工程全红）；② `Unity.Postprocessing.Runtime.dll` 的自定义特性构造会让 Cecil 写回抛「declared in another module」，改用 `--strip-attributes`。
- `build-launcher.yml` → `build.yml`，新增 `plugins` job：下载 BepInEx 5.4.23.2 release 取 `BepInEx\core` 当引用，再循环 `plugins.json` 全量 `dotnet build`。仍然不建 Release。
- 验证：27 个工程全部编译通过；另把 `GameDir` 指到不存在的路径、core 换成临时复制的副本，`MMXR.Shared / MMXR.Hud / AgentBridge / MMXR.Fov` 仍然编过，等价于 CI 的干净环境。

### CI 缓存

`launcher` job 本来就有 `out\ahk2exe` 的 cache，但存的是「AHK 便携包整个解压结果 + 下载的 zip」，十几 MB 只为了里面一个 base exe；新加的 `plugins` job 则每次现下 BepInEx。

- `actions/cache@v4` → `@v6`：v5 / v6 才是 node24 运行时，v4 仍是 node20。
- `build-launcher.ps1` 改成解压到临时目录，递归按文件名找到目标 exe、再用大小 + sha256 认人，只把这一个文件搬进 `out\ahk2exe`，临时目录与 zip 都删掉。缓存里最终只剩 `Ahk2Exe.exe`（995,328 B）与 `v2\AutoHotkey64.exe`（1,096,704 B），合计 2,092,032 B。
- `plugins` job 新增 `ext\bepinex` 缓存（key `bepinex-5.4.23.2-core-v1`），命中时「取 BepInEx 运行时」整步跳过，连 GitHub API 调用都省；后面单加一步校验 `BepInEx\core\BepInEx.dll` 在位，避免缓存残缺时静默走空。
- `.gitignore` 忽略 `ext/`。

### 发布流程：tag 触发 CI 出包，挂 draft Release

之前 Release 页只有 GitHub 自动生成的 source code 包，里面没有任何可加载的 dll；CI 的两个 artifact 只存在 run 里、90 天过期、匿名访客下载不到。

- `scripts\pack.ps1` 参数化：`-PluginsSource`（dll 来源，默认游戏部署目录）、`-RuntimeRoot`（运行时来源，默认游戏根）、`-SourceCommit`（指纹基准，给了就跳过 tag 与工作区检查）。本机不带这几个参数时行为与原来一致。
- 运行时根里 `version.dll` 与 `winhttp.dll` 二选一：本机沿用 `version.dll`，CI 用 BepInEx 官方包里的 `winhttp.dll`。
- `build.yml` 新增 `package` job：`needs: [plugins, launcher]`，只在 tag 推送时跑，`permissions: contents: write`，跑 `pack.ps1` 组完整 zip，再用 `gh release create --draft` 把 zip 与 sha256 挂上去。draft 玩家看不到，实机验证后手动 publish。
- 编译指纹从 `+ci` 改成 `+<短 sha>`，与 `pack.ps1` 的校验对齐；新增「tag 与 csproj 版本一致性」检查。
- `upload-artifact` v5 → v6、`download-artifact` 用 v7：两者的 v5 / v6 仍是 node20，v6 / v7 才是 node24。
- 本地实测（用现有部署 dll、以 CI 参数跑）：25 个 dll、core 12 个 dll、winhttp.dll、1.46 MB，zip 结构与本机包一致。

拍照模式按 H 之后，「已隐藏己方（人 4 · 车 2）」这条提示被挤在提示面板上沿，文字下半截被框边切掉。改成写进面板里，不再单开一条横幅。

### 根因

提示走的是 `DrawNotice()` 那条独立气泡：矩形 `h = 40`，y 直接取 `屏幕高 - PanelHeight() - 8 - 40`，紧贴在面板上沿贴一条。它和面板是两个矩形、两套留白，面板一旦因为行数变化（「已保存」那行出现、状态行宽度不同）挪动位置，气泡就被压在框边上，露出上半行。

### 改法

- 「隐藏了谁」不再单独成句：`BodyLines()` 里 `R 复位机位 · H …` 那一行按 `_selfHidden` 直接写状态——没藏时是 `H 隐藏己方（人 + 车）`，藏了之后变成 `H 显示己方（已藏 人 4 · 车 2）`。同一行既是操作说明也是当前状态。
- 其它临时提示（机位已复位、改时间失败）在拍照中并进面板当最后一行，走同一套 `lineH` 与行距，面板高度由 `BodyLines().Count` 自然 +1 行，不写死高度。
- `DrawNotice()` 加 `if (_active) return;`：独立气泡只管「没进拍照」时的屏幕底部提示（进不去的原因之类），那里没有面板，不会被裁。
- `ToggleSelf()` 里的两条 `ShowNotice` 删掉——状态已经在那一行显示，不必再弹一次。

### 实测

| 操作 | 面板第 3 行 | 其它 |
|---|---|---|
| 进拍照 | `R 复位机位 · H 隐藏己方（人 + 车）` | 无顶部横幅 |
| 按 H | `R 复位机位 · H 显示己方（已藏 人 4 · 车 2）` | 人车全隐，无裁切 |
| 再按 H | `R 复位机位 · H 隐藏己方（人 + 车）` | 人车回来 |
| 按 R | 同上 | 末行加 `机位已复位`，完整显示 |
| F5 退出 | — | 时钟还原 `07:14（日 33）→ 日 33 07:14`，血条/键位条/小地图/电台名全回 |

### 启动器：改名 + 编成 exe

`MMXR-MouseKeys.ahk` → `MMXR-Launcher.ahk`。它本来干两件事：游戏没跑就用 `steam://rungameid/1637230` 拉起来、然后一直挂着转发鼠标键；名字只写了后一半，玩家拿到不知道从哪儿进游戏。

- `scripts\build-launcher.ps1`：Ahk2Exe 把脚本编成 `dist\MMXR Launcher.exe`（1168 KB，base 是 `AutoHotkey64.exe`，运行时内嵌，玩家不用装 AHK）。版本资源 `1.21.8.0`、图标 `assets\launcher\MMXR-Launcher.ico`（由 `docs\release\icon.png` 转 256/64/48/32/16 五档）都写进 exe。
- `.github\workflows\build-launcher.yml`：tag `v*` 或手动触发，windows-latest 上按 `tools\ahk2exe.lock.json` 取 Ahk2Exe 与 AHK v2 便携包（`actions/cache` 缓存 `out/ahk2exe`，key 跟 lock 文件的 hash 走）→ 跑同一份 build-launcher.ps1 → 自检版本资源与"无本机路径" → 上传 artifact；tag 构建时附到 Release。

### 启动器依赖锁版本

原来 `build-launcher.ps1` 取的是 Ahk2Exe `releases/latest`，base 取 `autohotkey.com/download/ahk-v2.zip` 这个滚动地址——上游一发版，同一份 `MMXR-Launcher.ahk` 编出来的 exe 体积、清单、图标压缩结果都可能变。

- 新增 `tools\ahk2exe.lock.json`：固定 Ahk2Exe `1.1.37.02a2`（zip 462,208 B / `C29B8C3A…`）与 AutoHotkey `2.0.33`（zip 3,010,253 B / `6764462E…`），连解压后 exe 的 sha256 一起写死。
- `build-launcher.ps1` 只认 lock：先查本机安装（版本不是锁定的那版就跳过）、再查 `out\ahk2exe` 缓存、最后按 lock 的固定 URL 下载；zip 与解压后的 exe 各校验一次 sha256，不符直接 throw。`-Ahk2Exe` / `-Base` 手动指定也要过同一道校验。
- CI 去掉单独的下载步骤，改成 `actions/cache`：key 是 lock 文件的 hash，改 lock 才重新下载。
- 二进制仍不进仓库（`.gitignore` 的 `/out/`）。

实测：清空 `out\ahk2exe` 后跑，17.0 s 从 lock URL 下回 Ahk2Exe（zip 462,208 B → exe 995,328 B），校验通过；单独测 AHK v2 那项（zip 3,010,253 B，85 s）解压得 1,096,704 B、sha256 `B16D6E9A…` 一致。缓存命中时 base 直接取本机 `%LOCALAPPDATA%\Programs\AutoHotkey\v2\AutoHotkey64.exe`（sha256 与锁定版相同）。故意拿 `AutoHotkey32.exe` 当 `-Base` 时被拦下，退出码 1，报「与锁定版本不符（期望 2.0.33…）」。

顺带修了个 PowerShell 陷阱：`Resolve-Pinned` 里那句「没找到…按 lock 下载…」原先是裸字符串，会进函数输出流，把返回的 exe 路径拼成「提示 + 路径」，`& $Ahk2Exe` 于是报「术语 … 不是命令」。改成 `Write-Host`（写主机流，不参与返回值）。这个只在缓存为空时暴露，缓存命中的路径跑不出来。
- `pack.ps1` 加一节：exe 放发布包**根目录**（与 `BepInEx` 同级），并校验 `FileVersion` 必须等于 `<Version>.0`、二进制里不许出现本机路径。
- 发布 README 中英各加「启动器（可选）」：列出鼠标映射表，写明从 Steam 直接启动照样能玩，只是没有这几个键。

CI 只编 exe，不编 dll：所有 csproj 的引用都指向游戏目录（`Assembly-CSharp.dll`、`UnityEngine.*`），那些是游戏本体的私有程序集，不能进公开仓库。

### 修：托盘默认项指向了不存在的菜单项

`A_TrayMenu.Default := "退出"`，而实际 `Add` 的项名是 `"退出 / Exit"`。AHK v2 在赋值那一刻就校验项名，直接抛：

```
Error: Nonexistent menu item.
Specifically: 退出
```

这行在脚本顶部，异常之后整段都没执行——拉起 Steam、注册鼠标转发热键、`SetTimer(WatchGame)` 全部没跑，启动器只剩一个空进程。

- `Default` 改成与 `Add` 逐字一致的 `"退出 / Exit"`。
- 顺手把顺序理顺：标题项在顶、分隔线居中、退出项在最底（原来是退出在最顶、标题在最底）。

实测：用本机 AHK v2 运行时跑最小片段，旧写法在 `Default` 那行中断（写在它下面的 `FileAppend` 标记没输出），新写法正常走到结尾打出标记、退出码 0；`dist\MMXR Launcher.exe` 里已无旧写法字符串。

实测：双击 `dist\MMXR Launcher.exe` → 6 秒内进程 `MMXR Launcher` 起来、20 秒内 `METAL MAX Xeno Reborn` 被 Steam 拉起（pid 22836）；exe 二进制扫 `C:\My` / `C:\Users` / `steamapps` / `DEV_` 全部为 False。

### 鼠标视角：左右单独一档灵敏度

自由视角转视角太肉，主要卡在左右。原来左右上下共用一个 `MouseLookSens`（0.5），单位是「度 / Mouse X 轴值」——1 轴值约等于 10 个物理像素，所以 0.5 等于每 10 px 转 0.5°，甩半屏（约 500 个鼠标单位）只转 17°，看着就是手动了画面不动。

改法：

- 拆成 `MouseLookSensX`（左右，默认 **1.5**）和 `MouseLookSensY`（上下，默认 **0.6**）。
- 老键 `MouseLookSens` 保留，改作总乘数（默认 1），旧配置文件不会失效。
- 新增 `MouseLookLog`（0/1）：设 1 后每秒打一行实际位移与转角，调手感不用再靠猜。

1.5 的依据：1440p 下把鼠标从屏幕一侧推到另一侧约 180 轴值，×1.5 转 270°；上下 103 轴值 ×0.6 = 62°，正好走满 `FreeCamera` 的 ±60° 夹取范围。

实测（`MouseLookLog=1`，同上一个动作）：

| 版本 | 甩 500 鼠标单位 | 左右转角 |
|---|---|---|
| 旧（sens 0.5） | 30–36 轴值 | 15–18° |
| 新（sens 1.5） | 30.0 轴值 | **45.0°**（1 轴值 = 1.5°） |

`FreeCamera.SetDeltaAngle` 是纯加法（`_angleY += dy`，`_angleX` 夹 ±60），内部没有平滑或限速，所以灵敏度是多少、转过去就是多少，不存在插值追不上。

标定日志 `MouseLookLog` 只编进 Debug 构建（`deploy.ps1 -DebugBuild`）：字段、方法、调用点全在 `#if DEBUG` 里，Release 构建整段不编译。二进制对比：

| 配置 | MMXR.FreeLook.dll | 含 `FREELOOK 标定` | 含 `MouseLookLog` |
|---|---|---|---|
| Release | 8,192 B | False | False |
| Debug | 9,728 B | True | True |

另外在 `tools/verify-rules.json` 的 `log_forbid` 里钉了一条：正式日志里出现「FREELOOK 标定」直接判失败，防止以后有人把 `#if DEBUG` 拆了。

### 参数文件热读只在 Debug 构建

`BepInEx\config` 下几个 json 原先都是「每秒查一次 mtime，改完存盘一两秒内生效」，正式包里也带这套轮询：主线程每秒 `File.GetLastWriteTimeUtc` 若干次，玩家运行中改文件还会悄悄改掉行为。改成只有 Debug 构建保留热读，Release 首次读到就冻住。

涉及的读取器（都在各自 `Tick`/`Reload` 里拆 `#if DEBUG`）：

| 文件 | 位置 | 读的参数 |
|---|---|---|
| `MxTuning` | `MMXR.Shared\MxLog.cs` | `mmxr-tuning.json`（共享，各插件 `Get`） |
| `PatchUpdateFollowState.TickTuning` | `MMXR.VehicleFollow\FollowStatePatch.cs` | 同一份 `mmxr-tuning.json`（反射写跟随字段） |
| `SeVolley.Tick` | `MMXR.Combat\SeVolley.cs` | `mmxr-se.json` |
| `TeamIntercept.Tick` | `MMXR.Combat\TeamIntercept.cs` | `mmxr-intercept.json` |
| `AggroTuning.Tick` | `MMXR.AggroRange\AggroTuning.cs` | `mmxr-aggro.json` |

- Debug：`_stamp` / `_next` 字段与 mtime 比对整体编译进去，行为不变（1 s 节流热读）。
- Release：字段换成 `bool _loaded`，第一次调用读一遍就 `return`，之后不再碰磁盘；没有 `Time.unscaledTime`、没有 `File.GetLastWriteTimeUtc`。改 json 要重启游戏。

Release 首次运行没有配置文件时，`MxTuning` 会空手而回并记住「已读过」，而模板是 `PatchUpdateFollowState` 写的——顺序上 `MxTuning` 先跑就永远停在默认值。为此加 `MxTuning.Invalidate()`：Release 下把 `_loaded` 清回 false，写模板的一方补出文件后调一次，下一次 `Get` 就正常读入（这份调用只在 `#else` 分支里）。

二进制与反编译对比：

| 程序集 | Release | Debug | Release 含 `GetLastWriteTimeUtc` |
|---|---|---|---|
| MMXR.Shared.dll | 61,440 B | 66,560 B | False |
| MMXR.VehicleFollow.dll | 23,552 B | 25,088 B | False |
| MMXR.Combat.dll | 18,432 B | 20,480 B | False |
| MMXR.AggroRange.dll | 12,800 B | 13,824 B | False |

反编译各 Release 版的 `Reload` / `TickTuning` / `Tick`：开头一律 `if (_loaded) { return; } _loaded = true;`，其后 `File.Exists` + `File.ReadAllText`，类内 `GetLastWriteTimeUtc` 与 `unscaledTime` 出现次数均为 0。

### 队友车静止贴坡：姿态只剩一个写入者

读档后队友车在身边轻微摇晃。先排除「地面推车」：30 帧像素测量里背景质心极差 0.01 px（相机完全静止）、两车质心极差 <0.5 px，位置没在动；`spd=0`、`yaw`/`tilt` 恒定、`gap` 只在 10.3–10.5 m 慢漂。晃的是姿态，不是位移。

反编译对出两个 rotation 写入者在同一帧互拉：

- `VehicleAiInput.UpdateFollowState` 末尾 `transform.rotation = Quaternion.Lerp(transform.rotation, FromToRotation(up, normal) * AngleAxis(yaw), 0.05f)`；
- 本插件 Prefix 里 `t.rotation = Quaternion.Slerp(t.rotation, tilt * Euler(0, yaw, 0), Clamp01(10f * dt))`。

Prefix 先写、原版体后写，两个目标又不完全同源（原版 raycast 2 m、我们从 +2 m 向下 8 m），每帧先追 A 再被拉向 B，形成往复。玩家切主控到这台车时走 `MANUAL` 分支，两句都不执行，姿态只由 WheelCollider 解，所以不晃。

新增 `PhysicsTakeover` 三档开关（`mmxr-tuning.json`），在 15° 沙坡、静止贴车 10 m 的同一现场各采 40–60 条 0.5 s 间隔日志（`rot` 欧拉角 + `rb.angularVelocity`）：

| 档 | 做法 | 俯仰极差 | 横滚极差 | 偏航极差 |
|---|---|---|---|---|
| 0 | 双写（脚本 Slerp + 原版 Lerp），旧行为 | 1.52° | 2.09° | 0.31° |
| 1 | 纯物理：吞掉原版 `UpdateFollowState` + 脚本不写 rotation + 跳过 `StopWhileNoDriver` | 5.61° | 1.45° | 18.82°（自转 0.63°/s） |
| 2 | 单写入：保留原版体，只关脚本那句 Slerp | **0.01°** | **0.07°** | **0.24°** |

档 1 反证了「交给物理」不成立：`StopWhileNoDriver()` 里 `angularVelocity = Vector3.zero` 本来就是给空车的物理冻结，去掉后水平速度虽被每帧钉成 0，但 15° 坡的重力分量通过四个 WheelCollider 持续给力矩，车会在原地慢慢自转（30 s 转 18.8°）并俯仰爬行（5.6°）。空车静止在坡上需要的不是物理自由，是一个确定的姿态。

档 2 移动验证：按 O 加速后队友车 `spd` 0.4 → 4.6 → 4.8 m/s、`v` 0.44 → 4.60 → 4.80 与目标一致，`gap` 11.4 → 24.8 正常拉开；松油门后 `spd` 2.9 → 0 平滑衰减；停稳后 `rot` 极差 0.08°、角速度 0.000。

`NATIVE` 周期日志顺手补了五个现场字段：`kin`（isKinematic）、`v`（刚体水平速度）、`av`（agent 速度）、`dNP`（agent.nextPosition 与 transform 的水平差）、`rot`/`w`（欧拉角与角速度）。

### 新增：MMXR 后台限帧（`mmxr.bgfps`）

窗口失焦或最小化时把帧率压到配置值（默认 20，下限 10），回到前台原样还原；游戏时钟、物理、AI 不受影响。

**为什么可以只降渲染帧率**：`Mm24f.Core.TimeManager` 不用 `Time.deltaTime`，它每帧读 `Time.realtimeSinceStartup` 差分，`Mathf.Clamp(delta, 0, Time.maximumDeltaTime)` 之后喂 `SystemTime` / `InGameTime`。帧率只决定每帧步长，总积分速率恒等于真实时间——直到步长撞上 `maximumDeltaTime = 0.1`，也就是帧率低于 10。10 fps 时一帧正好要补 5 次 `FixedUpdate`（`0.1 / 0.02`），是物理补偿上限；5 fps 要补 10 次但只补 5 次，时钟与物理一起慢一半。配置下限因此硬夹在 10。

**判断「后台」踩到的坑**：本作开着 `runInBackground`，`Application.isFocused` 在这台机器上几乎恒为 true——最小化报 true，Alt+Tab 到浏览器也报 true，只有启动加载那几秒为 false。可靠判据是 `GetForegroundWindow()` 的进程 id 是否本进程，外加 `IsIconic` 补最小化；`isFocused` 只留作补充。防抖 0.4 s（连续两次才限帧），回前台立即还原。

**实测**（第 36 天，20 s 窗口）：

| 状态 | targetFrameRate / vSync | 实测 fps | 20 s 内游戏时间 | 速率 |
|---|---|---|---|---|
| 前台 | -1 / 1 | 46 | 32 分钟 | 1.58 分/秒 |
| Alt+Tab 到浏览器 | 20 / 0 | 19.9 | 32 分钟 | 1.58 分/秒 |
| 最小化 | 20 / 0 | 19.9 | 32 分钟 | 1.58 分/秒 |
| 回前台 | -1 / 1 | 38–60 | — | — |

基准 1 天 = 15 分钟真实 = 1.60 游戏分/真实秒，前后台差在 `time` 的分钟取整噪声内。

**相关**：`DEV_AgentBridge` 的 `throttle <fps|off>` 是同一套开关的实验入口，用来在没有插件的情况下单独验证帧率与时钟的关系。

### 切到别的窗口后，光标被锁、视角自己转

玩家反馈：游戏不在前台时照样吃键鼠。实测确认的是鼠标那一半，并且有两个独立原因叠在一起。

**根因**

- FreeLook 在 FREELOOK 里 `Cursor.lockState = Locked`、`visible = false`，只有退出自由视角、卸载、或相机模式变了才 `Release()`。Alt+Tab 切窗口不在这几种里，锁就一直挂着：光标被隐藏、钉在窗口内，别的窗口点不到。
- `Input.GetAxisRaw("Mouse X")` 来自 Raw Input，窗口在后台照样每帧给增量。`Postfix` 不看焦点，直接把增量叠进 `SetDeltaAngle` —— 于是后台动一下鼠标，切回来视角已经转掉一大截。

实测（修复前）：切走后 `CursorInfo.showing=False`、`GetCursorPos` 固定在 (853,491)；Alt+Tab 到浏览器移 700 px，切回视角转了约 60°。

**改法**

- `MouseLookPatch.Postfix` 开头加前台判断，失焦直接返回、不消费这一帧的 Mouse X。
- 前台判据用 `GetForegroundWindow()` 的 pid 比对本进程，不用 `Application.isFocused`：本作开着 `runInBackground`，那个值切到浏览器照样报 true（后台限帧插件已经踩过同一个坑）。
- 新增 `ReleaseOnBlur()`：失焦时直接 `lockState = None`、`visible = true`；不还原 `_savedLock`，因为游戏自己的光标状态在这期间可能变过，还原旧值容易又锁回去。

**实测**（修复后）

| 场景 | 光标 | 视角 |
|---|---|---|
| 前台 | showing=False，位置固定 (853,491) | 移 400 px 转约 50° |
| Alt+Tab 切走 | showing=True，可移动，pos 853 → 1706 | — |
| 后台移 700 px | — | 完全不动 |
| 切回 | 重新锁回 | 与切走前逐像素一致 |

**键盘那一半当时判错了，用户实测推翻**：我第一次的判据是 `bridge "keys"`——失焦时 `anyKey=False`、`held=[]`，于是写成「键盘不受影响」。玩家给出的反例很直接：在浏览器里打字按到 J，停在 `PRESS ANY BUTTON` 的画面被按了两次 J，直接进了标题选单。复现成立（前台是别的进程，注入 J 两次即进选单），而同一时刻 `keys` 依旧报 `anyKey=False`。

原因是两个输入层不是一回事：Unity 旧 `Input.GetKey` 只认本窗口消息，失焦就停，`keys` 报 false 没错；但 **Rewired 的键盘走 Raw Input，是全局的，与窗口焦点无关**。「Unity 那层停了」不等于「游戏没收到键」。

### 失焦时掐掉 Rewired 键鼠（`mmxr.bginput`）

**为什么现成的两个开关都挡不住**

- `ReInput.configuration.ignoreInputWhenAppNotInFocus` 实测本来就是 True，但它内部同样看 `Application.isFocused`，而本作这个值恒 true（连最小化都 true），所以形同虚设。
- `RewiredStandaloneInputModule.m_HasFocus` 只在 `OnApplicationFocus` 回调里更新，也一直是 true；`Process()` 第 649 行那个 `!m_HasFocus && ShouldIgnoreEventsOnNoFocus()` 永远不成立。
- 第一版插件只覆盖 `m_HasFocus`，实测无效：日志里没有任何一次命中，`Process()` 根本没被调用——标题菜单不走 EventSystem，读的是 `Input.GetButtonDown("Decide")` 之类。

**改法**

- 新增插件 `MMXR.BackgroundInput`（`mmxr.bginput`，配置「后台/启用」「后台/日志」）。
- 每帧用 `GetForegroundWindow()` 的 pid 判真实前台（不用 `Application.isFocused`）；状态一变就把 `ReInput.controllers.Keyboard.enabled` 与 `Mouse.enabled` 置 false，回前台还原失焦前读到的原值，不硬写 true。
- 反射取 `Rewired.ReInput` 的控制器，插件不引用 Rewired 程序集；解析失败按 1 秒重试。
- `m_HasFocus` 那层保留作兜底，UI 模块真被调用时也能挡住。

**实测**（前台 pid 与游戏 pid 分开核对）

| 场景 | 动作 | 结果 |
|---|---|---|
| 前台 | 按 J | 进标题选单，正常 |
| Alt+Tab 切走（前台为别的进程） | 连按 J 三次 | 仍停在选单，未载入；日志出现「转到后台，已屏蔽 Rewired 键鼠」 |
| 切回前台 | 按 ↓ | 高亮从「继续游戏」移到「载入游戏」，恢复有效 |

### 发布包自带 BepInEx 运行时

原来的包只有 24 个插件 dll，玩家还得自己去 GitHub 下 BepInEx 5.4.x、解压、先启动一次生成 `BepInEx\plugins`，装错了版本（6.x / IL2CPP）还要从头排查。现在 `pack.ps1` 把运行时一起打进 zip：

- 游戏根的 `version.dll`（UnityDoorstop 4.3.0 注入代理）与 `.doorstop_version`。
- `BepInEx\core` 下 12 个 dll（BepInEx 5.4.23 + HarmonyX + MonoMod + Mono.Cecil），`.xml` 文档不带。
- `doorstop_config.ini` **重新生成**，不拷本机那份：本机 `target_assembly` 写的是 `C:\Program Files (x86)\Steam\...` 的绝对路径，还开着 `debug_enabled = true`，原样发出去别人装到别的盘就是起不来。新配置用相对路径 `BepInEx\core\BepInEx.Preloader.dll`，debug 关掉。
- 新增 `THIRD-PARTY-NOTICES.txt`：写明 BepInEx 5.4.23 与 UnityDoorstop 4.3.0 是 LGPL-2.1、各自的项目地址，以及「覆盖同名文件即可替换」的可替换性说明。

包体 1.46 MB，SHA256 见 release 页。安装步骤从「先装 BepInEx 再解压」缩成「解压到游戏根目录」一步；已经自己装过 BepInEx 的，只覆盖 `BepInEx\plugins` 即可。旧装法用 `winhttp.dll` 注入的，要删掉它只留 `version.dll`，两条注入链不要同时存在。

## 1.21.7

队友战车贴到自己车旁边还在动。改成 1–2 个车位以内直接停住。

### 根因

`NativeFollowTick` 对「离玩家太近」的处理是**往外挪**，不是停：`pdist < NativePlayerGuard(8)` 时给一个远离玩家的方向，速度压到最多 4 m/s。原注释写着「一冻结就卡在玩家旁边出不来」。于是玩家停着、队友车落在 6–8 m 处时，它每帧都在给自己找一个「不贴着」的方向——看起来就是贴着你蹭。

另一半原因是距离算错了对象：`dist` 是到**槽位点**的距离，槽位点在玩家车后 15–16 m。按 `NativeStopDist 4.5` 熄火时，与玩家的实际距离本就有 15 m 左右；一旦被挤进这个范围，又是上面那套往外挪。

### 改法

新增 `NearHoldDist`（默认 14 m，约 1.5 个战车长）：与玩家车中心距 ≤ 14 m 时这一帧速度直接清 0，走原有的 `mv.StopMoving()` 分支，刚体水平速度归零。玩家一开走、`pdist` 超过 14，下一帧自动恢复跟随，不存在「卡在旁边出不来」。

原来的「往外挪」降级成兜底：只有把 `NearHoldDist` 调到比 `NativePlayerGuard` 还小时才可能执行。

14 m 的依据：Maus 车长 ≈10 m、常规底盘 ≈7 m，中心距 14 m 时两车车头之间还留 3–7 m，视觉上是一到两个车位。

### 实测（1.21.7 运行时日志）

| 场景 | 日志 | 结果 |
|---|---|---|
| 进图摆位，两车贴得很近 | `gap=8.0 spd=0.0`、`gap=9.4 spd=0.0` | 旧版这里会给 4 m/s 往外挪，现在完全静止 |
| 同上 | `gap=9.9 / 12.9 spd=0.0` | 都不动 |
| 把 NearHoldDist 临时调到 30 验热读 | `gap=19.8 spd=0.0` | 阈值生效立刻刹车，参数热读正常 |
| 同一辆车 gap 过 30 | `gap=30.1 spd=7.9 pSpeed=7.5` | 立刻恢复跟随 |
| 改回 14，跟在车后 | `dist=4.4 gap=20.2 spd=0.0` | 到槽位熄火，不往里挤 |

参数在 `mmxr-tuning.json` 的 `NearHoldDist`：想更远改大（20 约等于 2 个车位），想更近改小。

### 三、跟随逻辑收成一套（2380 → 1110 行）

**删掉第二套实现**：`NativeFollow` 开关后面的刚体驱动路径，1014 行，自成一个完整跟随——自己的选位、卡死重挑、绕行、摆位、生成、25 个每车状态表。`NativeFollow=1` 时它从不执行，只有把参数设 0 才会跑。代价是「改一处漏一处」：本版上面的近距死区只加在新路径，旧路径里同一套「贴玩家往外挪」原封不动留着。现在 `Prefix` 只有一条路，`NativeFollowTick` 拿不到玩家/实体/navmesh 就把驾驶交回原版。

**去掉每帧白烧的物理查询**：`SlotPoint`（内含 1–3 次 `OverlapBoxNonAlloc`）以前每车每帧先算一遍，随后被正后串联无条件覆盖，只有「正后方 4–16 m 全被压」时它的结果才用得上。改成找不到位才调。

**三个清速度的闸门合成一个判断**：

```
float speed = hold || nearHold || !mayStart ? 0f : Mathf.Clamp(...);
```

以前是 hold、nearHold、排队时序三处各清一次，读的时候要在脑子里叠三层——「离玩家还有 15 m 却按 4.5 m 熄火」这类误判就长在这种结构上。

**其余**：

- `dist` / `pdist` → `gapSlot` / `gapPlayer`，两个距离不再差一个字母。
- 删死代码：「贴玩家往外挪」（`nearHold` 已保证 `pdist < 8` 时速度必为 0）、空方法 `RebuildIgnores`、`ProbeWall` / `BlockedLoose` / `CameraVisible` / `Freeze` / `Thaw` / `IsTakyaku` 六个无人调用的方法、18 个旧路径参数、25 个旧状态表、拿 `_natNow.Count` 当链序号的 `chainNk`。
- 可调参数从 60 项降到 16 项，`mmxr-tuning.json` 里的旧键会被静默忽略。

**实测**

| 场景 | 日志 | 结果 |
|---|---|---|
| 开局两车贴在一起 | `gap=10.4 spd=0.0`（连报 20 s 不变） | 原地不动 |
| 玩家油门起步 | `gap=34.2 spd=13.7 pSpeed=13.9` | 立刻追上，无卡顿 |

### 四、去掉队友的反应延迟

原来起步/停车按编队序号往后推：`NativeOrderLag` 1 s × order，0 号车立刻动、1 号等 1 s、2 号等 2 s，目的是别整队同一帧起步。实际感受是「踩了油门，排在后面的车愣一下才动」。整套排队时序删掉——`mayStart` / `mayStop` / `_playerMoveAt` / `_playerStopAt` / `_playerWasMoving` / `_natGo` 和「排队 … 起步/停住」日志一起移除。速度只剩两个条件：压进槽位圈（hold）、离玩家车 14 m 内（nearHold）。

实测：`gap=10.5 spd=0.0`（静止）→ 踩油门 → `gap=33.1 spd=12.6 pSpeed=13.8`，同帧起速。

本档只有 1 台队友车（order=0），旧公式里它的延迟本来就是 0，所以这里验证的是「没坏掉 + 同帧响应」；order≥1 的 1 s/2 s 差异是按代码删掉的，没有多车存档可采样。可调参数降到 14 项。

## 1.21.6

拍照模式两件事：H 从「只藏跟随着的那一个」改成「藏己方整队」，以及把拍照时没关干净的血条与数字收掉。

### 一、H 只藏自己，车顶的人浮空

**根因**

H 原来只对 `CamController.Following` 这棵子树关 Renderer。但乘客不是车 GameObject 的子物体——位置由车的座位点/碰撞体驱动，Transform 各自独立。车一藏，人留在原坐标，就成了悬空的半截人。队友名下那另一台跟着的车也不在 following 里，照样留在画面。

更麻烦的是：队友站在车顶时 `HumanEntity.IsRiding` 仍是 `false`（人没坐在座位上，是站在车的碰撞体上）。所以按「是否乘车」去分「藏车时连带藏谁」这条路走不通，任何细分都会漏人。

**改法**

`H` 一次处理整队：遍历 `GetAllPartyMembers(includeDog: true)`，每个成员的 `FindHumanGameObject` 与 `GetVehicle() ?? GetLastVehicle()` 的 `FindVehicleGameObject` 都收进去，`GetComponentsInChildren<Renderer/Light>(true)` 展开、按 InstanceID 去重。相机跟随目标另外兜底补一个，不依赖它是否在队伍里。

**顺带修的还原 bug**

原来退出时一律 `renderer.enabled = true`，会把本来禁用的部件（损坏件、收起的天线）打开。现在逐件记 `enabled` 原值，再次按 H 和退出拍照都按原值还原。

**实测**

| 场景 | 日志 | 结果 |
|---|---|---|
| 满队站车顶 | `隐藏己方 人 4 · 车 2，Renderer+Light 127` | 两辆战车、3 名队员、狗全部消失，无浮空残留 |
| 单车上路 | `隐藏己方 人 1 · 车 1，Renderer+Light 37` | 车与影子一起消失 |
| 再按一次 H | `显示己方（人 1 · 车 1）` | 与隐藏前逐像素一致 |
| F5 退出 | `时钟还原 19:21（日 2）→ 日 2 19:21` | UI、小地图、键位条全回来 |

### 二、拍照时还留着血条和数字

**根因**：这些不是 Canvas 上的东西，`HideUi` 关不到。`HudPlugin.OnGUI` 用 IMGUI 画血条与数字；`NativeEnemyInfoPanel` 的接管逻辑更是把条和数字画在「原版面板的屏幕矩形」上——而原版面板的 Canvas 已经被关了，于是出现「面板没了、49/49 和距离数字浮在原位」。`MxUiGate.PhotoMode` 这个开关早就存在，但只有 `TargetDistanceTag` 一个人在问它。

**改法**：三处判据都补上 `MxUiGate.PhotoMode`——`HudPlugin.OnGUI`（血条 + 距离一起收）、`NativeEnemyInfoPanel`（停止接管）、`HudAimTarget`（清空锁定目标，血条与卡片同步消失）。

**实测**：拍照中敌人信息面板、`49 / 49` 血条、`106 m` 距离标签、小地图、底部键位条、电台名全部消失；F5 退出后逐项原样回来（`时钟还原 19:44（日 33）→ 日 33 19:44`）。

## 1.21.5

把「同一个事实被写了好几遍，改一处漏一处」这类 bug 从流程上掐掉。1.21.4 审计出的 9 个问题里 5 个属于这一类，全部不是逻辑写错。

**清单收成一份**

- 新增 `plugins.json`：每个插件一行（`dir / assembly / deploy / kind / guid / display`），顺序即编译与投放顺序。deploy、pack、verify 全部从它取清单，两份发行 README 的 dll 块由它生成（`<!-- dll-list:begin -->` 标记内，`python tools\mxxr.py gen-docs` 重写）。「这 15 个文件」「17 个 dll」这类手写数字一并删掉，改成不带数字的表述。
- `pack.ps1` 的 `$parts` 从 18 行硬编码变成 `$manifest.plugins` 读取——这正是 1.21.4 差点发出去漏 5 个插件的那个口子。

**重试收进 Shared，插件不再能自己写**

- `MxPatches.Retry` 改成 `private`，插件在编译期就调不到；重试改由 `MxPatches.Tick()` 里的 `TickRechecks()` 统一驱动（1 秒/tag 节流），`Apply()` 后只要还有暂挂就自动登记。`Retry` 的名字和位置不变，但「剥离功能时把 Update 一起删掉 → 功能永久静默失效」这条路已经不存在了（1.21.3 的 `MMXR 立绘` 就是这个坑）。
- 删掉 9 个插件里的 `Update` 重试块与 `_nextRetry` 字段（Achievements / Combat / Headlamp / Hud / Portrait / RarityBoost / TitleBgm / TurretFollow / VehicleFollow）。
- `MMXR 警戒`、`MMXR DLC 闸门` 各自还有一份「扫类型 + 试挂 + 3 秒轮询」的 MxPatches 副本（这是第三、第四份实现），改成调 `MxPatches.PatchAll`。
- `MMXR 语言修复` 从裸 `Harmony.PatchAll(typeof(...))` 改走账本；`拍照模式` 的输入闸门同理（`PHOTO 补丁挂载完成 ok=4`）。

**守卫从 3 条扩到 8 条（`tools\mxxr.py guard`，deploy 编译前 throw）**

G1 清单自洽 / G2 代码身份与清单逐字一致（能解析 `MxId.X`）/ G3 有 csproj 就必须登记 / G4 有补丁类必须走账本 / G5 没有补丁类不许 PatchAll / G6 插件里不许出现 `MxPatches.Retry(`、`Stopwatch.`、`_nextRetry` / G7 版本统一 / G8 发行文档 dll 块与清单逐字一致。原本的「开发件 DEV_ 前缀」守卫并入 G1。BootSkip 是唯一豁免（要能单 dll 独立发包），理由写在清单的 `ledger_exempt` 字段里。

**日志断言改成豁免制**

- 新增 `tools/verify-rules.json`：任何 `[Warning` / `[Error` / `Exception` 默认算失败，只有 `log_allow` 里写了 `pattern + reason + since` 的才放行（当前 3 条：Fallback handler、LOOT 暂挂、ButtonGuideField）。禁区列表 4 条：`补丁挂载完成 ok=0 暂挂=0`、`暂挂=[1-9]`、`补丁补挂失败`、服务断言。
- 插件数断言从「自洽」升级成「= 清单里依赖共享库的正式件数」：加插件漏登记会当场失败。
- `scripts\verify.ps1` 的日志断言整段交给 `python tools\mxxr.py check-log`，脚本本身只剩部署/启动/截图/目录核对。

**实测（1.21.5，构建 1.21.5+58d8dc2，23 个 dll）**

- `verify.ps1`：`到 title_bg 21.4 s`、`插件 21 个（清单期望 21）`、`启动期补丁 9 条`、`通过：25 个 dll 在位，日志断言全过`（零告警）。
- 启动期补丁 6 → 9 条（语言修复、警戒、DLC 闸门并入账本，各 54–56 ms）。
- 进图后 `TURRET 1 / PARTY 3 / LOOT 5 / HUD 4 / COMBAT 5`，`补丁账本 启动期 9 条 528 ms；进图后 18 条 853 ms`，全程 `暂挂=0`。
- 拍照模式：F5 进 → `PHOTO 补丁挂载完成 ok=4 暂挂=0 用时=194ms`、输入闸门冻结 BattleManager.Update；F5 出 → 时钟/相机/UI 恢复，暂停计数 0。
- 语言修复：`保留存档语言 CHN（跳过 FULL 强制 ENG）` 照旧。

## 1.21.4

对 1.21.3 做一轮静态审计，修掉三处「代码与承诺不一致」真缺陷，另补两个会让发行包少件、自检必挂的清单问题。

- `MxPatches.Retry` 注释写「每秒最多试一次」，实现却每次调用都立刻反射重试 → 按 tag 加 1 秒节流（`_lastRetry` + `Stopwatch.GetTimestamp()`）。挂载失败的插件不再每帧反射。
- `MMXR 立绘` 剥离替换功能后没有 `Update`，启动期挂载失败就永久静默（功能无提示失效）→ 补 `Update` 里 `Retry(Harmony, "PORTRAIT", Pending)`。
- `MMXR 标题转台` 没有任何 Harmony 补丁类，却仍调 `PatchAll`，日志打出 `TITLESPIN 补丁挂载完成 ok=0 暂挂=0 用时=0ms`，看着像挂载失败 → 重写为纯 `Update` 调 `TitleSpin.Poll()`，删掉 `Harmony`/`Pending`/`PatchAll`/`Retry`/`OnDestroy`。
- `scripts\pack.ps1` 的 `$parts` 缺 `MMXR.FreeLook` / `MMXR.Fov` / `MMXR.TitleBgm` / `MMXR.TitleCamera` / `MMXR.VehicleRadio` → **正式发布包会少 5 个插件**；已补齐（23 个文件 = Shared + 22 插件），头注释 17/18 一并改。
- `scripts\verify.ps1`：插件数断言写死 16（实际 21）、默认 `$Version` 写死 1.20.9，不带参数跑必挂 → 改成「插件数 = 日志里『插件 已声明：』行数」自洽比对、`$Version` 默认从 `MMXR.Shared.csproj` 的 `<Version>` 读；`$expect` 补 5 个 dll。
- 发行文档 `docs\release\README.zh-CN.md` / `README.en.md` 的 dll 清单缺 8 个（TurretFollow / PhotoMode / LanguageFix / FreeLook / Fov / TitleBgm / TitleCamera / VehicleRadio），已补全；立绘段不再提 `skin.ini`。
- `src\MMXR.Shared\MxId.cs` 的 Portrait 注释改回现状（只做新档默认，替换实现归档在 `src\_parked\portrait-replace`）。
- 实测：部署 `1.21.4`（23 个 dll，构建 `1.21.4+107fbe4`），日志 `PORTRAIT 补丁挂载完成 ok=1`、`补丁账本 启动期 6 条`、无 `TITLESPIN ok=0`；`scripts\verify.ps1` 从「必挂」变为 `通过：25 个 dll 在位，日志断言全过`（23 核心件 + 2 开发件）。

## 1.21.3

立绘收窄：**贴图替换整块撤出主线，只留新档默认織田non**。替换不值得继续占开发时间，以后单独排期。

- `MMXR 立绘` 只剩一件事：`GameManager.SaveData.NewGame` 的 Postfix 把 `_config_visualFlag` 从 false 改成 true（受 `ForceOdanon` 控制）。游戏内视觉模式设置项照旧存在、也能改，老存档不碰。
- 补丁挂载从"进图后"改回**启动期**（`MxPatches.PatchAll`）。原来推迟到进图才挂是错的：`NewGame` 在标题画面按下"新游戏"那一刻就调用，进图前补丁还没挂上，这一条此前等于没生效。
- 删掉 `PortraitSkin.cs`、`PortraitSpec.cs`、`Image.set_sprite` 全局 Prefix，以及 `OverrideDir` / `SkinFile` / `LogEach` 三个配置项；插件不再创建 `BepInEx\portraits\`，不再读 `skin.ini`。
- 替换相关的实现、尺寸规格表、守卫、工具、文档整体移到 `src\_parked\portrait-replace\`（含 `README.md` 写清重新接回要动的五处）。
- `scripts\deploy.ps1` 不再投放 `portraits\sprite-spec.tsv` 与 `portraits\README.txt`。
- 开发桥保留 `sprites <kw>`（仅 `-Dev` 部署，通用侦察能力，不属于替换功能）。
- 1.21.2 的规格表/守卫/工具条目保留为历史记录，那些产物现在都在 `src\_parked\` 下。

## 1.21.2

立绘从"能换"补成"换得可控"：尺寸固定成规格表、运行时守卫、做套件的工具三件一起上。

- 规格表 `data\portrait-spec.tsv`（56 条，部署到 `BepInEx\portraits\sprite-spec.tsv`）：对话大立绘 832×2048（10 角色 × 2 套）、BustUp 500×568（8 角色 × 2 套 + 狗）、菜单小头像 247×121（8 角色 × 2 套）、`dog_status` 155×146、`dog_status_skill` 247×121、`S_Dog000_00` 560×772。来源两路：包里独立 Sprite（`defaultlocalgroup_assets_portrait.bundle`）+ 运行时拼图集（开发桥 dump）。
- 守卫：扫目录时按表校验，宽必须是原图宽的 1–8 整数倍、高 = 原图高 × 同一倍率；不合规的图直接剔除、打一行「立绘 尺寸不合规 已忽略 N 张：名字 实际尺寸：原因」，画面上回退原版。规格表缺失时打「立绘 缺规格表」，退回只看名字的老行为。
- 工具 `tools\portrait-skin.ps1`：`List` 看规格、`New` 建套件目录 + manifest、`New -Scale -Filter` 生成占位图、`Check` 校验并以退出码 1 报错、`Export` 导出原图底版、`Deploy` 铺规格表。配套 `tools\portrait_spec_scan.py`（扫包生成表）、`tools\portrait_export.py`（导出底版）。
- 开发桥新增 `sprites <kw>`：dump 内存里已加载 Sprite 的名字 / rect / ppu / 贴图名，补"运行时拼图集"那部分尺寸。
- 文档：新增 `docs\portrait-skin.md`（规格、三步换套件、校验、守卫、日志关键字）；`portraits\README.txt` 尺寸表按实测更正（`dog_status` 155×146、`dog_status_skill` 247×121、BustUp 统一 500×568），并写明换套件必须重启。
- 实测：`taris_status_odanon.png` 300×300 被 `Check` 判 FAIL（退出码 1），游戏里被守卫剔除、状态页保持原版小头像；同套件里 1000×1136 的 `BustUp_PC000_00_odanon.png` 照常替换（`ppu=200`，`人类装备`页整块蓝底）。
- 部署脚本：`scripts\deploy.ps1` 顺带投放 `portraits\sprite-spec.tsv` 与 `portraits\README.txt`。

## 1.21.1

插件身份不再用哈希：`mmxr.f100d864` 这种一串十六进制的 guid 全部换成有含义的短名，日志、配置文件名、依赖声明里看到的就是名字本身。

- 短名逐条：`mmxr.shared` `mmxr.party` `mmxr.combat` `mmxr.aggro` `mmxr.dlc` `mmxr.hud` `mmxr.keyhints` `mmxr.logview` `mmxr.lights` `mmxr.loot` `mmxr.turret` `mmxr.photomode` `mmxr.chestglow` `mmxr.portrait` `mmxr.achievements` `mmxr.masteroverrides` `mmxr.langfix` `mmxr.agentbridge` `mmxr.bootskip` `mmxr.debugmenu` `mmxr.titlebgm` `mmxr.titlecamera` `mmxr.radio` `mmxr.fov`；退役的 `mmxr.vehicle` / `mmxr.battle` 留占位，不复用。
- 配置文件跟着改名，设置不丢：`mmxr.1b6ea1f5.cfg → mmxr.photomode.cfg`、`mmxr.d1f98001 → mmxr.hud`、`mmxr.f5e95443 → mmxr.party`、`mmxr.429809f7 → mmxr.aggro`、`mmxr.9a853c71 → mmxr.lights`、`mmxr.d0093929 → mmxr.logview`、`mmxr.39fc28ca → mmxr.keyhints`、`mmxr.21de58b0 → mmxr.portrait`、`mmxr.f100d864 → mmxr.fov`。
- 文档同步：`docs\plugin-center-registry.md` 删掉「哈希源名 / 当前代号」两列，guid 列即短名；`plugin-center.schema.json` 的 guid 规则由 `mmxr\.[0-9a-f]{8}` 改为 `mmxr\.[a-z][a-z0-9]*`。
- 实测：启动日志显示 `插件 已声明：MMXR 视野 1.21.1（mmxr.fov）`；键位条第 6 格 `[舒适] 视野`、F9 快门、F1 面板沿用迁移后的配置，无缺失依赖。
- 立绘：修 `(Clone)` 后缀对不上。运行时 Sprite 名会被 Unity 加后缀（实测 `taris_status_odanon(Clone)`、`BustUp_PC000_00_odanon(Clone)`），原来只做全等比较，套件文件名按资源名写（`taris_status_odanon.png`）时永远不命中；现在先全等、再剥掉 `(Clone)` 对一次。
- 立绘首次真替换实测（Z01，套件 `test1`，`skin.ini` 已复原为空）：`taris_status_odanon.png`（494×242）命中，日志 `立绘 覆盖 taris_status_odanon ← …ppu=200`，状态页战车卡底部头像整块变成洋红；`BustUp_PC000_00_odanon.png`（1000×1136）命中，`人类装备`页 500×568 大立绘整块变成蓝底，位置与占位尺寸不变。
- 文档同步：登记表补上 `mmxr.freelook` / `mmxr.radio` / `mmxr.titlecamera` / `mmxr.titlebgm` 四行（之前只存在于代码与部署目录），`取号方式` 一节里的「算哈希」措辞改回「取新短名」。

## 1.21.0

补丁分期这套架构定成主线，版本号按架构改动跳到 1.21；顺手把快捷键重排了一遍，补上一直漏掉的「视野」。

- 左下角键位条从 7 格扩到 8 格，键位固定为：F1 快捷键 · F2 敌人信息 · F3 小地图 · F4 车灯 · F5 拍照模式 · F6 视野 · F7 电台切歌 · F8 电台开关，条上从左到右与键号同序。
- 视野从 `Ctrl+F7` 改到 `F6`（不再吃组合键，能进条），拍照模式快门从 `F6` 挪到 `F9` 让位；拍照模式自己的提示行随之变成「F5 退出拍照模式 · F9 拍照」。
- `NativeKeyBar.MaxSlots` 7 → 8；`ShortKey` 支持组合键压缩显示（`Ctrl+F9` → `C+F9`），以后真要往条上放组合键，不会再被整体截断成「Ctrl」。
- 存量配置自动迁移：`mmxr.fov.cfg` 的 `fov.mode` 由 `F7 + LeftControl` 改为 `F6`，`mmxr.photomode.cfg` 的 `photomode.shot` 由 `F6` 改为 `F9`。
- 实测（Z01）：进图后 8 格齐，第 6 格显示 `[舒适] 视野`；按 F6 切「原版」，画面视野明显收窄、条上档位同步变 `[原版]`；F5 进拍照、F9 存图 `MMXR_20261205_185738_676.png`（2560×1406），提示行同步显示 F9。
- 架构（1.20.122 落地，本版定为主线）：补丁分期 Boot/Map + 补丁账本，启动期只挂 5 条、其余 20 条进图后一次挂完。

## 1.20.122

补丁分期：25 条 Harmony 补丁里 20 条挪到进图后挂，启动期只留 5 条；拍照模式的输入闸门改成首次按 F5 才装。启动期补丁耗时 约 1.6 s → 264 ms。

- 新增补丁账本（`MxPatches`）：`PatchAll` 走启动期，`PatchWhenReady` 进队等 `Tick()` 判「主角实体存在」再挂；每次挂载计时，队列清空时打一行汇总。以后补丁条数再涨，日志里能直接看见。
- 进图后挂（20 条）：产出星级 5、战斗改造 5、信息界面 4、队友战车跟随 3、立绘 2、炮塔跟随 1。
- 拍照模式：4 条输入闸门补丁（`BattleManager.Update` / `GameManager.Update` / `MenuCursor.Update` / `AimView.Update`）从 `Awake` 挪到第一次按 F5 进入拍照模式时安装；不进拍照模式就完全不装。
- 实测（调试图，同机）：`补丁账本 启动期 5 条 264 ms；等进图再挂 6 个插件`（改造前 25 条约 1.6 s）；进图瞬间 `进图后 20 条 899 ms`，其中 PARTY 121 / HUD 187 / TURRET 43 / COMBAT 193 / LOOT 272 / PORTRAIT 83 ms。
- 进图验收（Z01 存档）：底部 F1~F8 键位条正常、小地图实心与敌人标记正常；F5 进入拍照模式时打 `输入闸门 已就绪（用时 171 ms）`，退出后相机/时间/UI 均恢复，全程无异常日志。

## 1.20.121

启动期把两块纯扫描挪到进图后，标题画面不再干这些活。

- 宝箱光效：`Tick` 先判「场上有主角」，标题里既不碰 Addressables 预制体、也不扫小地图字典。实测预制体冷加载从启动期 708 ms 挪到进图后第一帧。
- 插件键位条：`EnsureBar` 同样加进图判定。标题里 `Resources.FindObjectsOfTypeAll<ButtonGuide>()` 一次要 ~290 ms，而且找不到模板还会每 3 s 重试。
- 实测（调试图，同机）：`插件声明 完成` 2872 → 2504 ms，`标题曲：进入标题` 6515 → 6031 ms，`后处理现状` 7763 → 6711 ms。
- 进图验收（Z01 存档）：`宝箱光效 已取到原版预制体` / `首个原版特效实例已生成`（在册宝箱 52、光效=1）、`插件键位条 已挂载 源=Canvas - Perspective/Static/FieldCommand/ButtonGuideField_Left`，两块功能都正常。
- 共享库调试构建的日志行加「进程启动至今毫秒」前缀（`[1234ms]`），Release 不带，便于以后继续量启动。
- AHK 配套件：拉起游戏前先看 Steam 在不在。Steam 在跑最多等 60 秒；Steam 没开（要冷启动 + 登录 + 可能更新）放宽到 180 秒；超时的提示按当时 Steam 状态给不同原因。等待改成每 2 秒轮询，游戏一出现就往下走，不再死等 30 秒。
- AHK 配套件：游戏退出后脚本不再跟着退。先把手里的 O/P 松开、停掉转发，弹一次框问要不要退出；选「否」就留在托盘静默等，游戏下次启动自动恢复转发（不会再重复弹框），选「是」才退出。

## 1.20.120

新插件 `MMXR 视野`（`mmxr.fov`）：FOV 两档 + 强制关运动模糊。

- 八台第三人称虚拟相机（野外/地下 × 车/人 × 自由/锁定）出厂 FOV 全是 **35° 竖直**（16:10 下约 60° 水平）；舒适档按 `FovComfortMul`（默认 1.45）放大到 **50.75° 竖直**（约 81° 水平），原版档原样还原。炮镜 `_aimView` 不参与，它的 FOV 归原版变焦管。
- `Ctrl+F7` 循环两档（舒适 ← 默认 / 原版），键位存 `mmxr.fov` 自己的 cfg。
- 运动模糊每 2 秒检查一次 `PostProcessingVolume`，发现被打开就 `enabled.Override(false)`；`FovNoMotionBlur=0` 可放行。
- 实测后处理现状：运动模糊=开（已关）、泛光=开、景深=关。

## 1.20.119

同上的首版（版本串未统一，1.20.120 覆盖）。

## 1.20.118

血条与数字整体上移一个条高，数字改「当前 / 最大」并居中。

- `barY` 565/588 → 544/588（条高 21/588 不变），整块往上挪一格。
- 数字文本改成 `Hp / HpMax`（数据自带最大值），`TextAnchor.MiddleCenter` 在条子上方居中。
- 实测（Z01，巨大螞蟻 76 m）：`50 / 50` 居中落在条子上方，仍在面板空带内。

## 1.20.117

血条压成半高贴面板下沿，上方补当前血量数字。

- `barH` 42/588 → 21/588，`barY` 537/588 → 565/588（条子底边贴着面板下沿上方 2 单位）。
- 数字右对齐到条子右端，位置在条子上沿再往上 2 单位；字号 `panel.height*17/588`、粗体、带 1px 暗描边，跟着面板 alpha 一起淡入淡出。
- 实测（Z01，巨大螞蟻 55 m）：`50` 落在空带里、不压「光束」行。

## 1.20.116

血条定稿进原版信息面板底部的空带。

- 几何按实测定：`barY = panel.y + panel.height*(537/588)`、`barH = panel.height*(42/588)`、`barW = panel.width*(470/560)` 居中；空带实测在面板画布 531–585 之间（耐性/状態栏下方、面板底边之上），血条落在其中不再压「光束」行。
- 去掉右侧 `50 / 50` 数字（1.20.110 那版压在光束行上）；只留白条 + 暗红损失段 + 1px 暗外框。
- `HudAimTarget` 新增 `AimSightGate`（默认 1）：保留原版 `IsInsight` 遮挡判定；调 0 可只按锥角+距离选目标，排查用。
- 排查结论：多次抓不到目标是「清单非空但两只巨大螞蟻都判不通视」——`敌人清单 2 只` + `候选 2 只，最正 巨大螞蟻 夹角度 24°、平面距 121 m、通视 N`。临时诊断日志（`敌人清单`、`候选`）验证完已删。
- 实测：关掉通视门后 8° 内命中 `瞄准目标 巨大螞蟻，表面距 53 m，夹角 8°`，截图确认血条落在空带正中；`AimTargetRange` 已从临时 3000 改回 320。

## 1.20.115

血条从 500/588 下移到空带（537/588），高度 30→42。

## 1.20.114

`HudAimTarget` 加 `AimSightGate` 开关（默认遵守 IsInsight）。

## 1.20.113

`HudAimTarget` 加临时诊断：无目标时每 1.5 s 打一次「候选 N 只，最正 <名> 夹角度/平面距/通视」。

## 1.20.112

`EnemyCache` 加「敌人清单 N 只」日志，用来判定 `BattleBrainBase.Enemies` 是否为空。

## 1.20.111

血条去掉 `50 / 50` 数字，高度 30/588、位置 500/588，加 1px 暗外框。

## 1.20.110

血条画进原版信息面板：`HudPlugin.DrawPanelHpBar()` + `NativeEnemyInfoPanel.TryGetPanelScreenRect()`（取 `Information02` 的屏幕矩形，不用根对象 524×63 那块）。

## 1.20.109

`NativeEnemyInfoPanel` 加面板结构转储（`DumpLayout`，一次性打印 `面板结构` / `面板屏幕矩形`），用于定位可见面板是 `Information02`（560×588）。

## 1.20.108

档位文案改成跟实际显示一致：`全部（信息卡+距离）` → `全部（敌人面板+距离）`，插件简介同步改口。

- 理由：IMGUI 血条小卡自 `ddc8b48` 起就没调用方了，「全部」档实际显示的是原版信息面板副本 + 头顶距离，写「信息卡」是误导。

## 1.20.107

血条/信息卡与距离标签改用同一对阈值。

- 新增 `AimTargetDeg`（默认 8）/ `AimTargetRange`（默认 320），两边都读这一对；`EnemyHpBarAimDeg`、`EnemyHpBarRange`、`TargetDistDeg`、`TargetDistRange` 四个键作废。
- 出现与消失完全同步，200–320 m 之间「只有数字没有卡片」的夹层消失。
- 实测（Z01 第 3 天）：`瞄准目标 巨大螞蟻，表面距 188 m，夹角 6°`，距离标签与左上原版信息面板同帧出现、同帧消失。

## 1.20.106

准星目标收敛成一个：血条/信息卡与距离标签不再各跑一遍选取。

- 新增 `HudAimTarget`：每帧挑一次「相机锥内最正 + IsInsight 通过」的敌人，表面距也只算一次（`Utils.GetCharaToCharaDistance`）；`EnemyHpBar.Tick()` 与 `TargetDistanceTag.Tick()` 都改成读它。
- `EnemyCache` 换数据源：从 1 Hz `FindObjectsOfType<EnemyBrain>()` 改成读游戏自带的 `BattleBrainBase.Enemies`（`OnEnable` 加 / `OnDestroy` 删，反编译 `BattleBrainBase.cs` L1004 / L1044 / L1049），不再有周期扫描、不再每次分配数组；同一帧按 `Time.frameCount` 记戳，三个消费者只转换一次。
- 目标变化时打一条 `瞄准目标 <名字>，表面距 xx m，夹角 n°`（变化才打，不刷屏），失目标打 `[dbg] 瞄准目标 无`。
- 实测（Z01 第 3 天）：服务日志 `敌人目标 ← 信息界面·小地图、信息界面·血条、信息界面·距离（3 个消费者）`；小地图红点照常（说明新数据源非空）；转动视角后连续打出 `巨大螞蟻 93 / 206 / 189 / 231 m`，206 m 时血条被 200 m 阈值挡住而数字还在（1.20.107 已消除该分叉）。
- 文档：新增 `docs/enemy-info-hud.md`，写明「一个目标两条显示」的链路，以及血条小卡为什么看不见。
## 1.20.104

战车电台的加载日志与提示文案不再写死键名。

- `战车电台已加载：F7 切歌，F8 开关`、切歌调试行都改成读 `MxHotkey.Describe(...)`；改键后日志跟着变，不会再出现「日志说 F2、实际按 F7」。
- 插件里三处注释/hint 里的 F2 / F11 一并改成 F7 / F8。

## 1.20.103

底部插件键位条重排：键号连续、顺序即键号，排障键全部降到 Ctrl 层。

- 一条规则定下来：**玩家键占满 F1–F8 裸键，从左到右就是键号递增；排障键一律 Ctrl+Fx，不上键位条。**
- 新分配（括号里是旧键）：F1 快捷键 · F2 敌人信息（F3）· F3 小地图（F4）· F4 车灯（F7）· F5 拍照模式（不变）· F6 拍照（不变，只在拍照内有效）· F7 电台切歌（F2）· F8 电台开关（F11）。
- 排障键：Ctrl+F8 调试历史（F8）· Ctrl+F9 导出日志（F9）· Ctrl+F10 警戒抑制（F10）· Ctrl+F11 跟随诊断（F12）· Ctrl+F12 CSV 遥测（Ctrl+F1）。
- `NativeKeyBar` 的 `Order` / `Labels` 改成与键号同序：原先顺序固定成 快捷键 / 敌人信息 / 小地图 / 拍照 / 车灯 / 电台切歌 / 电台开关，读出来是 F1、F3、F4、F5、F7、F2、F11，两把电台键挂在末尾像漏号。
- 旧的 `mmxr.hud / 9a853c71 / 429809f7 / d0093929 / f5e95443` 五份 cfg 直接删掉让默认值重建：这些键原本都是默认值，删掉没有丢用户改动；`mmxr.photomode`（拍照）保留。
- 实测（Z01 第 3 天，1.20.103）：启动日志 13 条键位分配全部符合新表；键位条读作 `F1 快捷键 · F2 [全部] 敌人信息 · F3 [实心] 小地图 · F4 [原版] 车灯 · F5 拍照模式 · F7 电台切歌 · F8 电台开关`，整条不越屏。
- 实按验证：F2 循环到 `[不显示]`、F3 到 `[隐藏]`、F4 到 `[更远]`，键位条标签同步；F7 切歌 `滅亡序曲 → 呼喚`、F8 关电台并交还地图 BGM；单按 F10 无「警戒抑制」日志（已归 Ctrl 层）。
## 1.20.102

拍照键挪到标题右边，F6 不再埋在正文里。

- 标题行改成「MMXR 拍照模式」+ 右侧「F5 退出拍照模式 · F6 拍照」，两个键并排成一组。
- 正文删掉原来那行「F6 拍照 · 存原生分辨率 PNG」——键位已在标题行，PNG 属实现细节，不占版面。
- 实测（Z01 第 3 天）：面板标题行显示 `F5 退出拍照模式 · F6 拍照`（橙色），正文 6 行，F6 仍正常出图（`MMXR_20261205_111822_688.png`）。

## 1.20.101

拍照模式左下角面板重排：去重复、去裁字，宽度改成实量。

- 宽度不再写死 520：按 `_line.CalcSize` 量标题、右侧键位提示和每行正文，取最大值加左右内边距，夹在 `[440, Screen.width-32]`。中文加粗、字库替换后右边不会再被切。
- 行数与框高统一走 `BodyLines()`，`PanelHeight()` 也用它算行数，「已保存」那行出现/消失时框高和避让位置自动跟着变。
- 去掉重复：`ShiftTime` 里那句 `ShowNotice("时间 … 档 n/25")` 删掉，面板时间行本来就显示时刻和档位；截图里压在面板上沿的那条「拍照模式 · 时间 23:00 · 档 25/25」不再出现。
- 去掉重复：「Q/E 焦段」改成「Q/E 变焦」，焦段度数只留在状态行（`焦段 35°`）。
- 行文案精简：`Shift 加速 ×8` → `Shift ×8`，`存原生分辨率 PNG` 随 F6 一起挪走，`[ ] 或 PgUp / PgDn 换档` → `[ ] / PgUp·PgDn 换档`。
- 提示条（notice）宽度同样改成实量，位置改成紧贴面板上方 8px。
- 实测（Z01 第 3 天）：18:39 进拍照，面板 7 行全部完整显示、右边无截断；按 `]` 两次到 `时间 20:01 · 档 3/25` 无重复提示；F6 出图后多一行「已保存：MMXR_…_688.png」框高同步变高；F5 退出桥报 `第 3 天 18:43`，日志 `时钟还原 20:01（日 2）→ 日 2 18:39`。
## 1.20.100

拍照模式的时间换档只动时钟，不碰成就名单。

- 曾经试过在退出时按进拍照前的名单回滚 `_unlockedTrophies`，按用户要求撤掉：成就归游戏管，插件不滚。
- 已知副作用（不改代码，只记录）：`GameManager.Update` 每帧 `if (SurvivedDay >= 50) UnlockTrophy("MMXR_15351IUP")`（`GameManager.cs` L754）。所以在第 49 天进拍照、按 `]` 跨到第 50 天，会真解锁「存活 50 天」并写进 `_saveData._unlockedTrophies`；退出只还原 `_currentTime`，这条成就留着。
- 其余日界相关只有菜单里的存活天数显示（`SurvivalDaysInMenu` / `AchieveInfomation` 读 `CurrentTime`），退出后随时钟一起回原样。
- 回归实测：第 3 天 19:11 进拍照 → `]` 20:00 → 退出 `第 3 天 19:16`，日志 `时钟还原 20:00（日 2）→ 日 2 19:11`。

## 1.20.99

档位从固定 4 档换成 25 档：**进入拍照那一刻的时刻 + 24 个整点**，按时间顺序排成一圈。

- 建表在 `Enter()`：`_enterClock` 取 `CurrentTime % fullDay`（含 OFFSET，与档位同基准），先把自己那一档（19:31 这种带分钟的）放在 0 号，再往后排 24 个整点，绕一圈到 entry 前一小时。日志 `拍照模式 时间档：进入 19.53h，共 25 档`。
- `[` / `]`（PgUp / PgDn）就是在这一圈上前进/后退一格。除 0 号档写回 `_enterCurrentTime` 之外，其余档位仍然只调 `TimeUtils.TimeSpecification(小时, 0, 0)`，不自造时间。
- 后退会跨天：原版 `TimeSpecification` 只能往前推，从 22:00 按 `[` 会补一整天到「次日 21:00」。因为退出时会还原，跨天只影响照片本身，不影响存档。
- 偶尔差 1 分钟（`21:01`），是原版换算带着小数余量，不是档位算错。
- 面板时间行改成「时间 21:01 · [ ] 或 PgUp / PgDn 换档 3/25」，档位序号也进去。
- 实测（Z01，第 3 天）：19:31 进拍照 → `]` 20:00 → 21:01 → 22:00（夜）→ `[` 次日 21:01 → F5 退出，桥报 `第 3 天 19:36`，日志 `时钟还原 21:01（日 3）→ 日 2 19:31`。

## 1.20.97

拍照模式的改时间变成「只在本机内试」：进拍照时记下 `saveData._currentTime` 与 `SurvivedDay`，退出时原样写回。

- 记录点放在 `Enter()`（拿到相机与跟随目标、开始布置之前），字段 `_enterCurrentTime` / `_enterSurvivedDay` / `_hasEnterTime`；`Enter()` 里任何一步失败走 `Exit()` 时如果没记成，`_hasEnterTime` 为 false 就跳过还原。
- 还原放在恢复暂停之后，直接写 `saveData._currentTime`（同一份数据，`CurrentTime`、`CurrentTimeOfDay`、`SurvivedDay`、天空 `m_timeAction` 全部随之回到原值），并留一行日志 `拍照模式 退出：时钟还原 HH:MM（日 X）→ 日 Y HH:MM`。
- 实测（Z01，第 3 天）：19:30 进拍照 → 连按两格到第 4 天 06:00（画面白天）→ F5 退出，桥报 `第 3 天 19:35`，日志 `时钟还原 06:00（日 2）→ 日 2 19:30`；退出后画面回到沙尘白天、HUD 恢复、时间从 19:30 继续走。
- 也就是说拍照期间怎么翻四档都不会带到外面，四档纯当取景用。代价是离开拍照就没法把时间留在新档位。

## 1.20.96

拍照模式下改时钟，直接借用原版调试菜单那一套：四档 0 / 6 / 12 / 18 点，一句 `TimeUtils.TimeSpecification(小时, 0, 0)`，不自己碰 `SaveData`，也没有任何光照补丁。

- 四档的出处是 `Mm24f.DebugMenu.DebugTimeMenu` 的四个按钮 `OnDecide_0hours / 6hours / 12hours / 18hours`，它们做的唯一一件事就是这次调用。
- 档位选择：按当前钟点找最近的档，再按 `[` / `]`（或 PgUp / PgDn）往前后挪一格。
- **原版机制单向**：`TimeSpecification` 一旦发现目标钟点已经过去，就补一整天把时间推到次日。实测 Z01（第 3 天 19:11）连按 `]`：00:00 → 06:00 → 12:00 → 18:00，桥报的日期从第 3 天走到第 4 天；按 `[` 后退同样会跨。
- `SurvivedDay` 的日界落在钟点 18:00（不是 00:00），所以 12:00 → 18:00 这一格让 `SurvivedDay` 2 → 3，而 19:11 → 00:00 反而没动它。也就是说「跨不跨天」得看这个偏移，不是看零点。
- 画面确实跟着走：00:00 是星空暗场、12:00 / 18:00 是沙尘白天，说明 Z01 不需要任何太阳补丁，原版 `SkyBox.m_timeAction → GameManager.CurrentTimeOfDay` 这条链本来就是通的。1.20.80–1.20.86 那套 `SyncSceneLighting()` 已全部删除。
- 面板时间行：「时间 18:00 · [ ] 或 PgUp / PgDn  0 / 6 / 12 / 18 点四档」。
- 键位坑：`MxHotkey.Register` 返回的 KeyCode 读不到（同一份代码里硬编码 `KeyCode.LeftBracket` 就能收到），时间两键改成直接读 `Input.GetKeyDown`，注册只用于 F1 一览显示。

## 1.20.86

拍照模式加时间控制：`[` / `]` 把游戏时钟按 3 小时一档前后拨，一天 8 档（0/3/6/9/12/15/18/21 点），**不跨天**。

- 粒度取 3 小时：再细就得考虑分钟级排版和"到底调没调"的反馈，粗档反而好用。到 21:00 再按 `]` 只提示「已到当天最后一档」，不会滚到次日 00:00。
- 不跨天的实现：`SurvivedDay = floor(_currentTime / fullDay)`，所以只改 `_currentTime` 的当天余数、日序号原样保留。实测从 15:00 连按三次 `]` 停在「第 3 天 21:00」，再按仍是第 3 天 21:00。
- 踩到的坑：`GameManager.CurrentTime` 是 `OFFSET_DATETIME + _currentTime`，能写的是 `_currentTime`。第一版拿 `_currentTime % fullDay` 当钟点，写进去的位置和界面显示的钟点差一个偏移（日志显示 21:00 档，天空是另一个时刻）。现在档位用 `CurrentTime` 定，改动按差值换算回 `_currentTime`。
- 面板多一行「时间 18:00 · [ / ] 前后拨 3 小时（不跨天）」，调完弹一条「时间 18:00 · 第 18 点档」。
- **Z01 原本不吃时间**：这张图没有 `DayNightController`，只有固定布光，改时钟天空纹丝不动（12:00 与 21:00 两张截图平均亮度 119.91 / 119.93）。所以新增 `SyncSceneLighting()`：没有 `DayNightController` 的图，按原版同一套公式自己摆太阳（欧拉 = 时刻×360−90，强度按 0.23/0.25/0.73/0.75 四个拐点收放），同时把 `SkyBox.m_time` 写成当地时刻并把它自己的漂移速度清零，让 `compose_sky` 每帧重算。
- 有 `DayNightController` 的图不插手，标题场景直接跳过（标题布光是美术定的）。想保住 Z01 原来的固定白天，把 `PhotoTimeRelight` 调成 0。
- 实测（Z01，第 3 天）：15:00 沙尘白天、18:00 亮、20:18 星空夜、21:00 猩红暮色；退出拍照后画面停在新时刻，与时钟一致。
- **本节已被 1.20.96 推翻**：3 小时 8 档、`SyncSceneLighting`、`PhotoTimeRelight` 全部删除，改回原版四档。

## 1.20.79

电台切歌的触发源全部打上日志，另给「交还」加了 3 秒迟滞。

- 上一版把「上一首只放了 7.7 秒 / 11.1 秒就切下一首」当成 bug，插桩后复现不了。日志显示索引变化只来自 `NextTrack`，而 `NextTrack` 只有两个入口：`MxHotkey.Pressed("radio.next")` 与 `Tick` 的超时分支。7.7 秒远小于曲目时长（144 秒），超时分支不可能成立，所以那两次是人手按 F2 按出来的，不是逻辑问题。
- 现在两处入口各留一行日志：`F2 按下`（debug）与 `到时长自动切 X / Y`（debug），下次真出问题时能一眼分开是手按还是超时。
- `交还` 加了 3 秒迟滞：进档、换图的那一瞬间 `GetPlayerBrain` / 队伍列表 / 相机都不稳，条件短暂不成立就会「交还 → 立刻接管」，当前这首随即从头重放。现在要连续 3 秒都不满足才真交还，`Begin` 侧仍是立即响应。

## 1.20.78

电台不再依赖 F1 面板状态，键位条加两个槽，键位条上方加一行当前曲名。

- 切歌要先把 F1 面板打开才按得动，根因在 `MxHotkeyHost`：非 `Always` 的键在面板收起时直接 `continue`，`Fired` 永远不会置位，`MxHotkey.Pressed` 恒为 false。`radio.next` / `radio.toggle` 都标了 `SetAlways(true)`，跟车灯、信息界面、小地图同属「介入层」。
- 按键判定同时从裸 `Input.GetKeyDown` 换成 `MxHotkey.Pressed`，统一走焦点/输入法/同键互斥那一套。
- `NativeKeyBar` 追加 `radio.next`（电台切歌）与 `radio.toggle`（电台开关），槽位上限 5 → 7。
- 键位条上方新增曲名行，格式 `电台 · 曲名`，字体字号沿用第一个槽，只在键位条可见时显示。
- HUD 与电台分属两个程序集，`MMXR.Hud` 不能反向引用 `MMXR.VehicleRadio`，中间过一层 `MMXR.Shared.MxRadioLabel`（`public static string Text`）：电台每帧写，HUD 每帧读。
- 实测（F1 收起状态）：按 F2，日志 `F2 按下` → 第 2/24 首 `呼喚`，左下角曲名行同步变成「电台 · 呼喚」。

## 1.20.77

新插件 **MMXR 战车电台**（`mmxr.radio`）：坐在战车里时，用点唱机那 24 张唱片顶掉地图 BGM，F2 切歌、F11 开关；下车、进战斗、读图自动交还原版。

- 原版地图音乐只有一个事件 `BGM_Maps`，放哪首由 Wwise switch group `Maps` 决定，值来自场景里的 `WwiseSetSwitchArea`（进出区域触发），每张图固定，玩家无从干预。
- 接管方式：车在放时先 `BGM_Maps_Stop` 掐掉原版，再 `PostEvent(Play_BGMxx)`；交还时先 `BGM_Maps_Stop` 再 `BGM_Maps`，让容器按当前 switch 重新起，避免停在旧区域那首上。
- 放不放在这场，判定顺序：`VehicleRadio` 开关 → `BattleManager.IsInWar` → 当前场景不是 `Title` → `GetPlayerBrain` 拿到的必须是 `VehicleBrain`，且这台车在 `GetAllPartyMembers` 里能对上 `GetVehicle()`。
- 最后那条是必须的：标题转台那台 `title_work_tank` 也能被 `GetPlayerBrain` 拿到，只看「是不是 VehicleBrain」会让标题画面同时响两首（标题轮播 + 电台）。
- 曲目表沿用标题轮播的 24 首和实测时长，播完自动下一首；`VehicleRadioSecScale` 可加速整轮。
- 标题场景实测 100 秒内电台零输出，只剩标题曲在轮播。

## 1.20.76

SE 齐射只跟主炮走。

- 之前只要这次攻击不是 SE 就追加（机枪、其他枪类都算），现在要求 `weapon.MasterData.Type == CANNON`，`MACHINE_GUN` 等不再触发。
- 类型枚举只有 `NONE / CANNON / MACHINE_GUN / SE` 四种，判断直接落在 `CANNON` 上，没有额外分支。

## 1.20.75

底部原生键位条去掉「拍照 F6」。

- F6 只在拍照模式激活时才认（`PhotoModePlugin.Update` 里先 `if (!_active) return;` 才轮到查 F6），常驻显示等于告诉人一个平时按不出反应的键。
- `NativeKeyBar` 的 `Order` / `Labels` 里删掉 `photomode.shot`，槽位上限 6 → 5。F5「拍照模式」保留，它随时可用。

## 1.20.74

纵向死区默认值从 1.5 降到 0.5 像素。横向仍不过死区。

## 1.20.73

鼠标视角死区只留纵向，横向（`Mouse X`）恢复原始值直接进灵敏度换算。

## 1.20.72

鼠标视角加死区，手抖不再让画面轻轻晃。

- 步行和战车两种状态用的都是 `MouseLookPatch` 里那段 `Input.GetAxisRaw("Mouse X"/"Mouse Y")`，原来只有 0.01 的阈值挡噪声，等于没有。
- 现在小于 `MouseLookDeadzone`（默认 1.5 像素/帧）的位移直接丢弃；超过的部分整体减掉 1.5，所以刚过阈值时从 0 平滑起步，不会在临界点突然跳一格。
- 炮镜 `AimLook` 用同一套死区，`MouseLookDeadzone` 设 0 就回到原样。

## 1.20.71

标题曲轮播改成每首按自己的音源长度放完再切，长曲不再被统一的 180 秒上限截断。

- 原来的切歌判据只有一个数：`TitleBgmTrackSec`，默认 180 秒。25 首里有 10 首超过 180 秒（最长《聖戰》352.9 秒），一轮 70.6 分钟会被砍成 59.3 分钟，每首的尾巴都被掐掉。
- 现在 25 首各自带一个实测时长（`Track.Sec`，从 `StreamingAssets\Audio\GeneratedSoundBanks\Windows\<mediaId>.wem` 量出来），切歌时用本首自己的长度；`TitleBgmTrackSec` 只在读不到长度时兜底。
- 时长怎么量的：按 RIFF 逐 chunk 遍历取 `fmt` 平均码率和 `data` 长度来除。不能用 `find(b'data')`——Wwise Vorbis 的数据段内部会出现 `data` 字节序列，会把 size 读成几亿。
- 25 首平均 169.5 秒（2.82 分钟），总长 70.6 分钟；最短 64.0 秒（《滅亡》），最长 352.9 秒（《聖戰》）。
- 调试开关 `TitleBgmSecScale`（默认 1）：设成 0.03 时整轮按比例快进，日志里每首会打「上一首实际播了 X 秒」。实测 158 秒曲播 4.7 秒、282 秒曲播 8.5 秒、107 秒曲播 3.2 秒、178 秒曲播 5.4 秒，全部等于本首秒数 × 系数，确认走的是逐曲长度而不是统一上限。

## 1.20.70

新插件 **MMXR 标题转台**（`mmxr.titlecamera`）：标题画面的战车、两个角色和狗整体绕车身竖轴慢慢自转，相机和背景保持原样。

- 标题场景没有简化：一台完整的 `title_work_tank`（六只 `WheelCollider`、`title001_00` Animator、全部炮塔挂点）加两个完整 `SkinnedMesh` 角色（含手指骨节）和一只狗。
- 为什么不转相机：标题远景是一块贴图板（`title_bg`，`MeshFilter` + `MeshRenderer`）加一块地面 `Plane`，不是天空盒，尺寸只够原机位那一个角度。实测相机转 30°、后退 13 米都会露出板子边缘和纯色空区。
- 转的是 `title_work_tank` 的父节点（根级 `GameObject`），但绕车身自身的世界位置并反向补偿父节点位置——那层父节点原点离车身好几米，直接绕它转会画一个大圈把车甩到画面外。
- 车身带 `Rigidbody` 和轮碰撞体，转父节点等于整体搬运。实测 yaw 0°→120° 车身世界坐标始终 `(33.05, 2.42, 25.41)`，高度不变，狗和角色跟着一起转。
- 开关 `TitleSpin`（0 关，默认 1），转速 `TitleSpinDegPerSec`（默认 2，即三分钟一圈），改 `mmxr-tuning.json` 即时生效。

## 1.20.69

新插件 **MMXR 标题曲**（`mmxr.titlebgm`）：标题画面不再只放那一首，改成点唱机的曲子轮播。

- 原版标题确实只有一首：Wwise 交互音乐容器 `SND_BGM_MAP\BGM_Title` 下只挂了一个音乐段 `MMXR_Thema_(Reborn Version)`（`237897913.wem`，2 分 28 秒），事件是 `Play_BGM01_THEME`；游戏进标题时自己会发一次 `Stop_BGM01_THEME`（实测日志抓到），这就是它的全部曲库。
- 点唱机那 24 张唱片（`masterdata/record.json`）全部是同一个 `BGM.bnk` 里的事件（`Play_BGMxx` / `Stop_BGMxx`，46 首都在里面），所以标题场景直接发这些事件就能响，不需要额外加载 bank。
- 玩法：进标题 2 秒后先掐掉原版主题曲，把 24 首洗成一张歌单顺序放；歌单放完再重洗，且新一轮开头避开上一轮结尾那首。
- 切歌判据：优先读 Wwise 播放位置，位置跳回开头就算放完；位置读不到（音乐容器常见，实测一直是 `AK_Fail`）就按 `TitleBgmTrackSec` 上限切，默认 180 秒。
- 停曲先按 playingId 精确停（`ExecuteActionOnPlayingID`），再补一个 `Stop_BGMxx`，避免离开标题时误伤新场景已经起播的曲子。
- 开关 `TitleBgm`（0 关）、单曲上限 `TitleBgmTrackSec`，改 `mmxr-tuning.json` 即时生效。
- 曲目一共 25 首：点唱机 24 张唱片 + 标题那首 `MMXR_Thema_(Reborn Version)`。
- 第 25 首不是点唱机那种 Sound 事件——它在 `SND_BGM_MAP` 这个交互音乐容器里，唱片表上没有。播它得先 `SetSwitch("Maps", "Title")` 再发 `BGM_Maps`，停用 `BGM_Maps_Stop`；实测 `SetSwitch=AK_Success`、`playingId` 正常起。
- 第 25 首加入时默认排在最后：第一张歌单把它压在末尾，之后跟其它曲子一起洗。
- 不做「只放已收集的唱片」：全部 25 首一视同仁。`GameManager.GetIntegerFlag` 在标题画面本来也读不到（`_saveData` 为空）。

## 1.20.68

拍照模式下不再画常驻距离。

- `MxUiGate` 新增 `PhotoMode` 标志，由 PhotoMode 插件在进入（`MxHotkey.FreezeKeys(true)` 同一处）与退出时写；没有并进 `MxUiGate.Hidden`，免得一拍就把所有常驻面板一起关掉，各插件要收手自己判断。
- `TargetDistanceTag.Tick` 见到该标志直接清空目标，不出数字、也不给信息卡留避让位。
- 炮镜距离、信息卡、小地图在拍照模式下的表现没动。

## 1.20.67

常驻距离标签不再带小数，AHK 配套件修一处语法。

- 敌人头顶那行常驻距离原来按原版 `AimViewMarker` 的 `F2` 打印（`1452.37 m` 这种），位数一直在跳；改成 `Mathf.FloorToInt` 之后拼 `" m"`。向下取整而不是四舍五入：距离只会随靠近一格格往下掉，不会先跳小再跳回来。
- 炮镜里的距离（`AimDistance`）没动，仍是两位小数——那条是瞄准用的，精度有意义。
- `MMXR-MouseKeys.ahk` 的滚轮下映射行 `Forward("Down");` 补空格成 `Forward("Down") ;`。AHK v2 里行内注释的分号必须和前面的代码隔开，贴着写会被当成表达式的一部分。

## 1.20.66

鼠标视角扩到炮镜（`CamMode.AIM_VIEW`），灵敏度抬到能用。

- 自由视角灵敏度 `MouseLookSens` 默认 0.16 → 0.5（0.16 实测太肉，200 px 横移只转不到 10°）。
- 炮镜走的是另一套相机：`CinemachineVirtualCamera` + `CinemachinePOV`，角度就在 `_aimViewPov` 的两个 `AxisState.Value` 里。开镜后没人再动这两个值，所以直接往上面叠鼠标位移即可，不用改 Cinemachine 的输入源。
- 炮镜灵敏度单独一个 `AimLookSens`，默认 0.35（视野更窄，同样的位移看着更猛）；改 `mmxr-tuning.json` 保存后 1 秒内生效。
- 炮镜的水平轴不环绕、垂直轴按游戏给的 `m_MinValue/m_MaxValue` 夹住，不会翻过头。

配套件 **MMXR-MouseKeys.ahk**（AHK v2，随 `deploy.ps1` 投放到游戏根目录，版本号同批）：

- 游戏里的输入走 Rewired，`keybd_event` 那套老注入它不认，AHK 的 `Send` 认；所以鼠标那几个游戏没绑定的键走 AHK 转。
- 中键 → I 指令菜单，左键 → 空格 交互，右键 → H 取消，滚轮上/下 → 方向键 ↑/↓。
- 只在游戏窗口前台时转发（`#HotIf WinActive` + 回调里再确认一次），切出去不往别的窗口塞键。
- 启动：游戏没跑就走 `steam://rungameid/1637230`，等 30 秒，没起来每 5 秒再看、最多 6 次，仍没有就提示退出；游戏退出脚本自动退出，托盘菜单留了「退出」。


## 1.20.64

新插件 **MMXR 鼠标视角**（`mmxr.freelook`）：普通游玩时鼠标一动就转相机。

- 原版这条线上只有方向键：`CamController.Update` 读 `Camera Horizontal/Vertical`，换算成角度后交给 `FreeCamera.SetDeltaAngle`；鼠标根本不在通路上（实测普通状态推 1000 px，画面一格不动）。
- 做法：在 `CamController.Update` 之后补一次 `SetDeltaAngle(dy × sens, dx × sens)`，原版方向键逻辑一行不改，两套输入可以叠用。
- 只在 `CamMode.FREELOOK` 且没被 `LockPlayerControl` 时生效；瞄准、锁定、菜单、事件相机、拍照模式全部不碰。
- 自由视角期间光标锁定并隐藏，否则鼠标滑到屏幕边缘就没有位移了；一离开自由视角立刻还原原来的光标状态。
- 灵敏度 `MouseLookSens` 默认 0.16 度/像素；`MouseLook: 0` 整体关掉。


## 1.20.62

拍照模式改成鼠标一动就转机位，不用按右键。

- 光标本来就是锁定的，所以直接读 `Mouse X/Y` 的原始位移；进入后 0.2 s 内不响应，丢掉锁定瞬间的假位移。
- 灵敏度走 `mmxr-tuning.json` 的 `PhotoLookSense`（默认 2，原来是右键拖动时的 2.5）。
- 提示行与键位说明改成「移动鼠标旋转 · 滚轮缩放 · Q/E 焦段」。


## 1.20.61

车灯三档改名，第三档改成「照得更远、只略亮一点」。

| 档 | 名字 | 行为 |
|---|---|---|
| 0 | 原版 | 自己的灯关掉，画面完全交给游戏那套 —— 原版车灯入夜会自己亮，所以不叫「关」 |
| 1 | 更远 | range × 2.5，亮度沿用 prefab（不变） |
| 2 | 远光 | range × 4（原来 × 2，比第二档还近），亮度 × 1.3（原来 × 3.5，白得发糊） |

- 数值仍走 `mmxr-tuning.json` 的 `VehLampBrightRangeMul` / `VehLampBrightIntensityMul`，默认值已改。
- 键位条与 F1 面板上的档位名跟着变：`[原版] 车灯` / `[更远] 车灯` / `[远光] 车灯`。


## 1.20.60

拍照模式左下角的提示重排成统一字号。

- 标题与正文统一 18 号（原来 16 / 13 两档），行高按字号 ×1.45 留，行间再隔 6px，不再有字压到下一行的下缘。
- 框宽 400 → 520，框高改成按行数算（有「已保存」那行时自动多一格），不再写死 192。
- 退出键写到标题行右端，琥珀色「F5 退出拍照模式」；正文那行改成「F6 拍照 · 存原生分辨率 PNG」，同一个键不再写两遍。
- 拍照时的临时提示条跟着面板高度上移，不会压到面板上。

## 1.20.59

F1 和 F2 合并成一个键：F2 撤销，左下角键位条改由 F1 面板的开合状态驱动。

- F1 展开面板 → 屏幕上是整页键位（原版按键图 + 插件键表），左下角那条收起，不摆两份一样的字。
- F1 收起面板 → 左下角键位条露出来当常驻速查（快捷键 / 敌人信息 / 小地图 / 拍照模式 / 拍照 / 车灯）。
- 一个键管两件事：要么看整页、要么看常驻条，不用记第二个键。

## 1.20.58

F2 定下来了，左下角那条插件键位条改成只放非调试开关。

- **F2 = 左下角插件键位条的显示/隐藏**。它是「这条的开关」，所以本身不列在条里，收起后仍能按 F2 叫回来。
- 键位条 6 格，全是随手能按的开关，顺序按功能：快捷键 F1 / 敌人信息 F3 / 小地图 F4 / 拍照模式 F5 / 拍照 F6 / 车灯 F7。
- 移出两格：日志 F8·F9 与警戒抑制 F10 —— 排障用的键不占左下角，回 F1 面板里查。
- 删掉「按键图」那格：按键图早就并进 F1 面板顶部，跟着 F1 一起出现，没有独立键，那一格一直是空的。

## 1.20.57

插件快捷键按功能重排，F1～F12 一格一个功能，顺手修掉 F7 被「导出日志」和「拍照模式」同时占用的问题。

| 键 | 功能块 | 动作 | 原来 |
|---|---|---|---|
| F1 | 面板 | 快捷键面板 收起/展开 | F1 |
| F3 | 信息显示 | 敌人信息（不显示 / 仅距离 / 全部） | F3 |
| F4 | 信息显示 | 小地图（原版 / 实心 / 隐藏） | F5 |
| F5 | 画面 | 拍照模式 | F7 |
| F6 | 画面 | 拍照（存原生 PNG） | F12 |
| F7 | 画面 | 车灯（关 / 更远 / 更亮） | F11 |
| F8 | 日志 | 调试历史 | F6 |
| F9 | 日志 | 导出日志 | F2（曾因撞键被改派） |
| F10 | 战斗 | 警戒抑制 | F8 |
| F11 | 开发 | 跟随诊断（仅 Debug） | F9 |
| F12 | 开发 | CSV 遥测（仅 Debug） | F10 |

- F2 空出来留给后续常驻开关。
- 面板键表按功能块排列（信息显示 → 画面 → 日志 → 战斗 → 开发）：`MxHotkey.Register` / `RegisterCycle` 新增可选 `order` 参数，`MxHotkeyEntry.Order` 决定组位次，同组并列保持登记顺序。
- 键位以 BepInEx\config 为准，老配置不自动迁移；这一台的 `mmxr.*.cfg` 已同步改好，别的机器要重排得删掉对应 cfg 项或手改。

# CHANGELOG


### 1.20.56：F1 面板做成一整页，字号 18

- 字号：全页一档 18（面板标题、组名、「琥珀色键需按住 Shift」、键表、脚注都取 `MxTheme.FontSize`），行高 `FontSize + 10`（28），面板标题区 32。
- 键帽里的字比正文小一号：键名 `14 * s`（面板满宽时约 29），键面功能名 16。原来键名 `18 * s`（约 37）在 94px 的键帽里行高超过半格，「空格」二字的下缘会被削掉。
- 键面文字按自己的字号留框高（`字号 × 1.35`，最多占键帽高的 58%），不再按固定 52% 切块，上下两行都不裁。
- 面板标题与「原版按键」组名落在同一条左边界（`BlockPad + GroupX`）；组名不再用富文本写整行（富文本首字会右偏几像素），金色组名与灰色 Shift 说明分两个标签画，实测两行首字都在 x=1389。
- 不再上下两截：键帽图与下面的插件键表**同宽、贴紧**。
  - 表格列宽取消 400 封顶、不再在面板内居中，改成填满面板内宽（`colW = (面板宽 - 列距) / 2`），左边界与键帽图同一个 `BlockPad`。
  - `BlockPad` 10 → 8，`BlockGap` 10 → 2，键帽图与表格之间只留 2px。
  - 键帽图按可用宽度铺满（缩放上限 2 → 2.2），与表格同宽；`PanelPad` 12 → 8，组名与表格行落在同一条左边界上。
- 删掉「琥珀色键需要按住 Shift」那行脚注：它原来画在块底、框高不够，下缘被切掉半个字。现在这句话接在组名行里，完整可读，也不占额外高度。
- 原版按键的组名改成表格同款金色，「战车 / 步行」情境留在右侧；删掉组名下的分隔线与块左侧的情境色条，两者都是「这是另一块」的视觉暗示。
- 不用开 F1 就能按的键不再进表：F3 敌人信息 / F5 小地图 / F7 拍照 / F8 警戒抑制 / F11 车灯（`Always` 层）随时可按，列在速查表里只是占位；表里只留要开面板才能按的维护键（F1 / F2 / F6 / F9 / F10）。
- 底色再透一档：`MxTheme.Backdrop` alpha 0.80 → 0.65。
- 战车 / 步行 的状态从组名行右侧挪到 P 正下方那一格（L 与小键盘 4 之间），30 号大字、跟右侧小键盘数字同一条中线；战斗中在下面多一行 18 号灰字。
- 队友跟随的诊断与遥测都不进正式包：`MMXR.VehicleFollow` 新增 `MMXR_DEVTOOLS` 常量，要求 `MMXRTelemetry=1` **且** `Configuration=Debug` 才定义，F9「跟随诊断」与 F10「CSV 遥测」的注册、按键处理一起放在这个开关下。Release 即使误传 `-p:MMXRTelemetry=1`，dll 里也搜不到「跟随诊断」「CSV 遥测」，`party.diag` 这个 id 也不存在；Debug 三者都在。
- 实测 `C:\mxshot\ee1.png`（整页：18 号字、键帽字缩小不裁、标题与组名左边界齐、表里无 Always 键）、`ee1_panel.png`（1:1 键帽区）、`ef1.png` / `eg3.png`（状态字落在 P 下方空格、与第二排键帽同中线）。


### 1.20.55：F1 面板字号统一，底色再透一档

> 这一版的 19 号字与块底脚注已被 1.20.56 推翻，留作记录。

- 全页只留一档字号：标题（快捷键 F1 收起）、区块名（原版按键 / 战车）、键面功能名（前进 / 乘降菜单）、Shift 提示、键表、脚注全部取 `MxTheme.FontSize`，值从 16 提到 19。19 是上半截键面功能名原来实际渲染的尺寸（`9.5 * s`，`s` 恒被 2 封顶），所以这次是把下半截抬上去、把 15 和 22 两档收回来，不是另起一个数。
- KeyHints 侧新增 `MxHotkey.PanelFont` 作为唯一取号入口，区块里的标题/状态/功能名/提示行都读它，不再各自写字面量。
- 键名也统一：原来多字符的键名（「空格」）走 `11*s` 的小号，比 `W` 小一号；现在整块键名只有 `18*s` 一档，「空格」与单字符键同大，宽键帽里放得下。
- 行高不再写死：`MxTheme.RowHeight` 默认 `FontSize + 8`（24 → 27），字号改了行距自动跟；`mmxr-tuning.json` 里的 `PanelRowH` 仍可覆盖。
- 面板底色 `MxTheme.Backdrop` 的 alpha 从 0.93 降到 0.80，面板后面的地形能透出来一档。
- 顺带修一处渲染：键面字体原来按 16 建、再往 19/22/36 渲染，动态字体的字宽会跟图集对不上，「琥珀色键需要按住 Shift」那行糊成一团；改成按 36 建后这行清楚可读。
- 实测 `C:\mxshot\dx1.png`（全页十九号字、空格与 W 同大、底色更透）。

### 1.20.54：车灯也进左下角键位条

- 底栏末尾补一条 `F11 [档位] 车灯`，档位照旧读 `MxHotkey.StateName`（关 / 更远 / 更亮），与 F3、F5 同一套口径，按一次 F11 整条自动重建。
- `NativeKeyBar` 的槽位上限从 6 提到 7，格子仍从 `MMXR_RawSlot` 复制，不会因为多一条而叠字；7 条排满也只占屏幕左侧约一半，原版手柄提示区不受影响。
- 实测 `C:\mxshot\dr1_bar.png`（`F11 [关] 车灯`）、`dr2_bar.png`（按一次后 `[更远]`）、`dr3_bar.png`（循环回 `[关]`）。

### 1.20.53：F3 的提示改名「敌人信息」

- 底栏与 F1 面板里这条动作原来叫「信息显示」，看不出显示的是谁的东西；实际内容全是准星附近敌人的（距离数字 + 名字/血条/耐性/距离档/敌对状态卡），改成「敌人信息」。
- 只改标签文案与日志前缀（`敌人信息 档位：…`），键位、三档语义、共享服务口径都不动。底栏因此显示成 `F3 [全部] 敌人信息`。
- 实测 `C:\mxshot\dq1.png`（底栏）、`dq3.png`（F1 面板行 `[全部] 敌人信息`）。

### 1.20.52：步行手电的朝向改成跟人物本体，不再跟相机

- 症状：步行进拍照模式后绕人转相机，人身上那盏灯（原版 `HumanSpotlight`）跟着相机跑，永远朝屏幕正前方打，从侧面/正面拍时人和近处地面反而是暗的。
- 根因在原版 `HumanSpotlight.Update` 里：玩家本体那盏灯每帧按 `本体 - 相机`（`CamController.Camera`）重算，位置放在相机方向上 0.35 m，朝向取 `LookRotation(本体 - 相机)`。跟随视角下人和相机几乎同向，所以看不出来；相机一脱钩（拍照模式的轨道相机）就露馅。
- 改法：`PatchHumanLampAim` 拦掉玩家本体的那次 `Update`，灯回到 prefab 里 `__LIGHT` 挂点（`_initialPosition`），朝向取 `HumanBehavior.transform.forward`。相机彻底不参与，人物朝哪灯朝哪。队友（partyIndex ≠ 0）仍走原版那条局部零位分支。
- 实测（`C:\mxshot\do1.png` 相机在背后、`do2.png` 绕到正面）：同一站姿下相机动了，光斑跟人的朝向不动，绕到正面时脸被自己那盏灯照到；`do6.png`：正常视角里用 Shift+← 转镜头，光斑留在人物朝向一侧。
- `C:\mxshot\do5.png` 退出拍照模式后跟随视角，前方地面照明与改动前一致。

### 1.20.51：键位条键名改自绘，修场景切换后 F1 被裁成半个字

- 症状：进「海底隧道」这类场景后，插件键位条上「F1/F3/F7/F6/F8」只剩残缺的半个字符，沙漠里正常。
- 根因：键名一直在用原版 `ButtonGuideField` 的 TMP（`ButtonIcon/Button/Text_Button`），字体、字号是建条时从原条抄的运行时值；场景切换原条被重建，字号/缩放跟着变，我们这条仍是旧值，`F1` 两个字符放不进那格就被裁掉。
- 键名改为 uGUI `Text` + 系统雅黑（与标签同一套），字号按自己矩形算、`Overflow` 不裁字，不再受原版 TMP 与场景影响。
- 顺带修一个叠字 bug：`EnsureSlots` 原来复制的是**已加工过**的格子，第 5、6 格（日志 / 警戒抑制）会把标签文字层叠两遍，笔画发糊、偏粗。现在 `Build` 时先留一份未加工的原始格（`MMXR_RawSlot`，不激活），缺格子只从它复制。
- 实测 `C:\mxshot\dk2.png`：沙漠底栏 `F1 快捷键 / F3 信息显示 / F7 拍照模式 / F6 日志 / F8 警戒抑制` 全部完整。
- 底栏多态动作（F3 信息显示等）的标签改为带当前档位：新增 `MxHotkey.StateName(id)` 一处取值，`SoundContent` 拼成 `[档位] 标签`，与 F1 面板同一口径；档位一变整条重建。
- 实测 `C:\mxshot\dm1.png` / `dm2.png`：底栏 `F3 [全部] 信息显示` → 按一次 F3 后 `F3 [不显示] 信息显示`，与面板行一致。

### 1.20.50：常驻距离标签只留一套定位，锚点取包围盒顶

- 不再克隆原版 `AimViewMarker`：它把锚点钉死在 `__HIT`（比机体根高约 1.6 m），数字又排在菱形上方，蚂蚁这种矮目标上就飘出去半屏。克隆出来的那份连同 `MarkerAnchorFix`（把锚点改到 `transform.position`）一起删掉，`MarkerAnchorFix.cs` 文件移除。
- 定位只剩一条：目标所有 `Renderer` 包围盒的 `max.y` 投屏幕，数字底边再让固定 `6 px` 空隙。大小目标同一套算法，没有按体型/高度补偿的分支。
- **不留兜底**：`TopY` 的 `pos.y + 1.2m` 保底删掉，一个有效 `Renderer` 都没有就本帧不画，不退回根节点；距离直接调 `Utils.GetCharaToCharaDistance`，失败不再换 `Vector3.Distance` 凑数；染色只按射程一条规则（射程内白、超射程灰），射程未知按白画，不再另立近中远三档去猜。
- 字号跟屏幕高度走（1080 高取 15），阴影偏移 2 px；数字框宽度按字号算，不再写死 96 px。
- 数字渲染仍是 IMGUI 一层，与敌人信息卡共用避让（`Showing` / `Top` / `Bottom`），炮镜打开时整体让位给原版每目标标记。
- 实测 `C:\mxshot\di4.png`：125.46 的底边压在蚂蚁包围盒顶上方 6 px；`C:\mxshot\dg2.png`：83.43 同类。

### 1.20.49：F1 面板「原版按键」块改回自绘，对齐网格

- 不再贴原版 `ControllerSteam_Keybord`（1768×648 烘焙图）：键位写死在像素里，改过绑定就对不上；黑条上的功能名也只能按量出来的槽位硬贴，`Vehicle Accel=O` / `Vehicle Brake=P` 这类在原图上被标成了 W/S。
- 现在按 `mmxr_keys_defaults.txt` 的绑定逐键现算：每个动作只在它真实绑定的键上标一次，共用键只标一个名字，车载/步行/战斗中三套各自成图。空格、方向键、小键盘数字键都按实际绑定走。
- 版式换成**规整网格**，不照真实键盘那套半格错开：宽键都取整列，上下排严格对列；W 压在 S 正上方、E 压在 D 正上方。
- **只画用得着的键**：没绑定的键（数字排、F 排、Tab/Esc/回车、未用的字母）一律不画也不占列，中间的空档（T Y、F G H、B N M）整列删掉，Shift 和修饰键也不画。
- 战车态把 `Move Vertical` 的 W/S 也摊出来（前进/后退），但只取 W/S 两颗：同一条绑定也挂在 ↑↓ 上，那两颗要留给 Shift+↑↓ 的镜头说明。W 正好压在 S 正上方，WASD 四颗齐了。
- **说明文字全收进键面**：上行键名、下行小字功能名，主区与小键盘同一套画法，没有文字悬在键外；键帽内缩 5 单位、行距同宽，格子之间横竖一样宽。
- 方向键塞进空格右侧的空位（第 4 排列 5 + 第 5 排列 4–6），不额外占行；小键盘挂在主区右侧、只空一格，行高与主区同排对齐。
- 功能名不再按字号量宽另开一条，四字标签（炮塔左转/炮塔右转）整颗键只放得下一行字，之前按 10 号量、11 号画，两端各被裁掉几个像素。
- 字体沿用系统雅黑（原版日文字体缺简体字，见 `native-keybar.md`），字号随块宽缩放，键帽约 82px 见方。
- 删掉 `Assets\keystrip.png` 与 `scripts\export_keystrip.py`。
- 实测截图 `C:\mxshot\fat_p.jpg`（战车态：E 乘降菜单、R 镜头回中、O 加速、P 刹车、K/L 炮塔左右转、J 交互、↑ 镜头上、小键盘 1–9）。

### 1.20.49：车灯改成完全独立的一套灯，档位重定为「关 / 更远 / 更亮」

- **不再碰原版那两盏 Spot**。1.20.47/1.20.48 是劫持 `VehicleBehavior.UpdateSpotlight` 强行开原版灯，等于接管了原版状态机（下车、剧情旗标、手动开关都得逐条照顾）。现在改为从 `_spotlightPrefab` 另外 Instantiate 两盏灯，挂到 `__LIGHT_00/01` 定位点下，名字 `mmxr_lamp`，**不**加进 `_spotlights` —— `TurnOnSpotlight` / `TurnOffSpotlight` / `requestOff` / `F_FORCE_FLASHLIGHT_OFF` 全都碰不到它，昼夜自然也不影响。晚上两套灯叠着亮，原版那点亮度影响很小。
- **档位重定**：`关 / 更远 / 更亮`（原为 `原版 / 更远 / 最远`）。
  - 关：`enabled = false`，画面退回原版；
  - 更远：range × 2.5，亮度沿用 prefab；
  - 更亮：range × 2，亮度 × 3.5（原版 intensity 3 → 10.5）。
  - 倍数走 `mmxr-tuning.json` 的 `VehLampFarRangeMul` / `VehLampFarIntensityMul` / `VehLampBrightRangeMul` / `VehLampBrightIntensityMul`。
- 基准值取 `_spotlightPrefab` 原件而不是场上实例：热重载后复用已存在的 `mmxr_lamp` 时不会把上一轮放大过的 range 再乘一次。
- 开销控制沿用 1.20.48 的思路：玩家车 2 s 扫一次、建灯失败 0.5 s 重试、档位不变不重写灯属性、灯对象常驻不反复创建销毁。
- 实测（第 3 天 22:49 夜、第 4 天 07:37 白天，存档 `Z01_map`）：`__LIGHT_00/01` 下各 1 个 `mmxr_lamp`；白天原版 `TANK_Light00(Clone)` 不存在、光斑只来自独立灯——`bridge\shots\lampday_s.jpg`；夜间三档对照 `lampoff_s.jpg`（只剩原版小光斑）/ `lampfar_s.jpg` / `lampbright_s.jpg`。

### 1.20.48：收掉车灯相关的每帧重建与重复写入

- `PatchVehicleLightAlwaysOn` 不再每帧反射调 `TurnOnSpotlight`：`MethodInfo` 换成 `AccessTools.MethodDelegate` 缓存委托，`_spotlights` 与 `_flashlightControl` 用 `FieldRefAccess` 一次绑定。
- **灯在场就立刻返回**：每帧成本只剩一次 `List<GameObject>` 遍历，不再实例化、不写材质、不走反射。原版白天每帧调 `TurnOffSpotlight` 的 `Destroy` + `Clear` + emissive 归零也一并被跳过。
- 灯不在场时按 0.5 s 限流重试（`RetryInterval`）：`__LIGHT_00/01` 定位点缺失或 prefab 出错时，原版 `SetSpotlight` 每帧抛一次 `ArgumentException` 再自己吞掉，不限流就是每帧抛异常 + 每帧实例化尝试。
- 修一个会导致灯永久点不亮的情况：`_spotlights` 里只剩被销毁的残骸（伪 null）时先 `Clear()`，否则 `TurnOnSpotlight` 首行的 `if (_spotlights.Count != 0) return;` 会一直拦住重建。
- `PatchVehicleLight.Refresh` 不再每 0.2 s 全量重写灯的 `range / intensity / angle / cookie / shadows / cullingMask`（这几个属性赋值会让渲染管线重算）：新增 `_appliedMode`，只在**档位变化**时重刷，新纳管的灯在 `Track` 里按当前档位写一次。
- 实测（第 3 天 23:34–23:56，夜间；第 4 天 07:26，白天，档位「更远」）：连续采样 `__LIGHT_00` 下始终**只有 1 个** `TANK_Light00(Clone)`，跨昼夜边界也没有出现销毁再重建。

### 1.20.47：车灯后两档白天也亮

- 原版 `VehicleBehavior.UpdateSpotlight` 只在 `GameManager.IsNightTime` 为真时调 `TurnOnSpotlight()` 实例化两盏 Spot，白天一律 `TurnOffSpotlight()` 把它们销毁。之前只放大 range，所以「更远 / 最远」两档在白天根本不亮 —— 档位等于白切。
- 新增 `PatchVehicleLightAlwaysOn`（`UpdateSpotlight` 的 Prefix）：档位非 0 时跳过昼夜判定，直接调 `TurnOnSpotlight()` 并返回 false。灯已存在时原方法自己就 return，不会反复实例化。
- 仍然尊重原版四种「要求关灯」，这几种情况照原逻辑走：`requestOff`（下车/熄火）、`F_FORCE_FLASHLIGHT_OFF` 剧情旗标、玩家手动把开关拨到 `OFF`、车辆 param 的 `FlashlightControl = NEVER`。
- 实测（第 4 天 07:59，白天）：档位「最远」时 `__LIGHT_00/TANK_Light00(Clone)` 存在、车头前方沙地出现明显光斑（`bridge\shots\day1.png`）；切回「原版」档后 Clone 消失、光斑消失（`day2.png`）；对照基线 `day0.png`。夜晚行为不变。

### 1.20.46：快捷键分层权限——介入层随时按，维护层要 F1 开着

- **分成两层，按「F1 收起时能不能按」划界**：
  - **介入层（常驻）**：车灯、信息显示、小地图、警戒抑制、拍照模式、拍照。游戏里随手要用，**F1 收起也能直接按**——注册后调 `MxHotkey.SetAlways(id, true)`。
  - **维护层（受面板管）**：日志回看、导出日志、跟随诊断、CSV 遥测。排障用，**必须 F1 面板开着才响应**，不标 `Always`。
- `logview.history` 原来被标成「排错例外」（F1 收起也能开日志，理由是出问题时没入口），这次按分层约定**撤掉**，改为需要面板开启。`MxHotkeyHost.Update` 的判定本体没动，只把注释从「排错键例外」改成两层语义。
- 拍照两项本来自己读 `Input`、不走宿主轮询，天然不受面板约束；补标 `Always` 只为让面板把它们算作常驻键。
- **面板底部加一行灰字**：「日志 / 诊断 / 遥测：需面板开着才响应；其余随时可按」——收起状态下按维护键是没动静的，写在面板上省得以为坏了。
- 顺手清掉 `LogViewPlugin.Update` 里每开一次日志就重复注册一次 `logview.export` 的残留（会在运行期重新触发改派逻辑）。
- 实机证据：`bridge\shots\t8.png` / `t8_crop.png`（1180×750 面板含脚注）。三层行为逐条验过——收起+F3 生效、收起+F6 被挡、展开+F6 生效。

### 1.20.43：F1 面板顶部改成原版键帽图 + 自绘文字（F4 并入 F1）

- **F4 不再单独占键**，原「按住 F4 的按键提示」并进 F1 面板顶部：新增 `IMxPanelBlock` 接口（`Order` / `MeasureWidth` / `Draw`），`MxHotkey` 加 `PanelBlocks`、`AddPanelBlock`、`PanelOpen`，宿主按区块顺序先画区块再画表格。
  - 区块高度改成**每帧现量**（`MeasureBlocks`）：面板宽高不变时 `BuildLayout` 不重跑，缓存旧高度会把新内容压扁（实测出现过区块 67px、原版图被压成一条）。
- **借原版资源，不自己画键位**：`ControllerSteam_Keybord`（1768×648，橙红键帽 + 22 条黑条）从 `resources.assets` 导出（`scripts\export_keystrip.py`）后嵌入 `KeyHints.dll`（`Assets\keystrip.png` → `MMXR.KeyHints.keystrip.png`），整张按面板内宽等比缩放贴上去，只在 22 个黑条槽位上自绘中文功能名。槽位坐标按三列橙像素带实测、硬编码（基准 1768×648）。
  - 语义取自 `BepInEx\config\mmxr_keys_defaults.txt` 的原版默认绑定：W/↑ 加速或前进、S/↓ 刹车或后退、A/← 左转或左移、D/→ 右转或右移、J/Space 交互·决定、H/Esc 取消·返回、Shift+方向 镜头四向、R 镜头回中、P 刹车或步行、K/L 炮塔左右转（步行时瞄准缩放）、V/C/I/E/U 五个菜单、O 加速或行动说明、右下 H 逃跑开关（仅战斗）。
  - Q 槽在原版快照里没有对应动作、右下 H 槽非战斗时无效，两处画淡横线（`-`），不猜。
- **面板最大宽 780 → 1180**：780 时整张图只有 0.42 倍、字约 19px 读不清；1180 下约 0.64 倍。插件速查表两列封顶 400 并在面板内居中，不跟着摊开。
- 文字排版的三个坑（都实机踩过、都写进注释）：
  - `Font.CreateDynamicFontFromOSFont` 造的字体在游戏里**字形索引整体错位**（「镜头」→「镜斗」、「交互」→「夺互」、「系统」→「系統」），改用游戏自身 `GUI.skin.font`。
  - 该字体是 dynamic font，**换字号就重建图集、再次错位**；`GUI.matrix` 缩放同样会按缩放后的尺寸重建字形（「刹车」→「刹牛」、「左转」→「石转」），所以字号钉死 28px，不再放大。
  - 字库对个别汉字 advance 不准（「上」「下」凭空多出半个字宽），改成**逐字自绘、按字宽自己步进**；字重偏细，用 1px 双偏移黑描边压住。
- **底板 `ControllerSteam` 找到了，但不是底板**：Sprite 在 `resources.assets`（texture 引用为空），实际贴图在 Addressables 图集 `OptionMenuTexturesAtlas`（`StreamingAssets\aa\...\defaultlocalgroup_assets_atlas_optionmenu.bundle`，4 页 2048²、DXT5），导出为 `out\keystrip\atlas_ControllerSteam.png`。它是**手柄示意图**（Xbox 手柄 + LT/LB/RT/RB/A/B/X/Y 引线），与键盘键位不是一回事，所以没有叠进面板，面板底色仍用自绘深色底。
- 实机证据：`bridge\shots\f1wide9.png` / `f1wide9_crop.png`（1180 面板，22 条文字全出）、`f1wide9_s.jpg`（整屏）；字距/字形对照 `f1wide1`→`f1wide8` 系列。

### 1.20.27：键位交回 BepInEx 自己的配置，F1 一栏改回 IMGUI 自绘

- **键位不再由共享库自己记在内存里**，改为 BepInEx 原生配置：
  - 每个有键位的插件在 `Awake` 最前面调 `MxHotkey.UseConfig(插件名, Config)`，登记时就在**该插件自己的** `BepInEx\config\mmxr.xxxxxxxx.cfg` 里开 `[快捷键]` 段，每项是 BepInEx 的 `KeyboardShortcut`（可写 `F11`、`LeftControl + F2`），带中文注释和 `# Default value`。
  - 面板自己（宿主没有插件实例）用共享的 `mmxr.hotkeys.cfg`，`center.panel` 一项默认 `F1`，同样可改。
  - 配置文件优先：cfg 里写什么就用什么；键被清空（`None`）就是该动作不绑键，插件本身照常工作。
  - 真撞键时才改派，并把改派结果写回 cfg——**只在该项仍是代码默认值时才写**，用户手改过的值一律不覆盖。实机确认：`keypanel.panel = F4`（默认 F2 被占）、`logview.export = F2`（默认 F7 被占），配置文件与面板显示一致。
- **F1 一栏回到 IMGUI 自绘**，删掉 780 行的 uGUI/TMP 实现 `MxHotkeyPanel.cs`：
  - 字体不指定，走 Unity 内置字体的系统回退——简体（"快捷键""拍照模式""车灯"）全部正常出字，不再依赖游戏 TMP 字库（那边 192 字、简体覆盖 2/9），也没有 `CreateDynamicFontFromOSFont` 的字号跳变问题（动态字体按 `fontSize` 栅格化，字号一变就重建图集）。
  - 不再需要等 `MxNativeUi` 递字体，跨场景不掉字，也不用管 Canvas 排序与 HUD 画布盖住面板。
  - 底色改为自己烘一张 1×1 实色纹理（`Texture2D.whiteTexture` 乘 `GUI.color` 在这版 Unity 上不出色，实测红块能画、深色块看不见），不透明度 0.86。
  - 版式：宽 780、左右两列，按整组切分不劈组；字号 16、行高 24；组名橙色顶格，条目按 绿=开 / 灰=关 上色。面板贴屏幕右上角——左上角是敌人信息卡，IMGUI 画在 uGUI Canvas 之下、压不住那张卡，叠在一起两边都读不了。
  - 内容收敛成纯速查表：只列**有键**的动作，去掉了插件用途长句、`MMXR 服務` 区块和 `[被动]` 行——这张表是查按键用的，不再承担插件目录的职责。
  - 保留 1.20.19 的让位语义：拍照 `FreezeKeys`、日志 `SuppressPanel("logview")`、按键提示 `SuppressPanel("keyhint")`、`Always`（F1 收起也能按 F6）、`MxUiGate.Hidden`（加载时不画）。
- 原生键位条上那一格从「插件面板」改成「快捷鍵」（繁体，`鍵` 在游戏 TMP 字库里，简体 `键` 会显示成方框）。
- 实机：`bridge\shots\f1final_crop.png`（两列速查表）、`f1off.jpg`（F1 收起后无残留）、`f6over.jpg`（F6 日志打开时面板自动让位）、`probe_crop.png`（贴图通道探针）。

### 1.20.19：逐项实机核对 16 个插件，修掉三个「列得出来、用不出来」的问题

- **F1 一览在游戏内根本弹不出来**（实机确认，最严重）。两个独立原因：
  - `MxHotkeyPanel` 的画布 `sortingOrder` 是 500，标题菜单能看见，进游戏后被 HUD 的 Overlay 画布整块盖住 → 提到 `30000`。
  - 面板等 `MxNativeUi.LabelFont` 等到就 `Hide()`，而游戏内键位条没有把外观递过来（日志：`快捷键面板：等原版字体，键位条还没把外观递过来`）→ 加兜底 `PickFallbackFont()`：优先 `UDShinGo*`，否则取场上 `characterTable` 最多的一套；只在没递外观时生效。
- **「MMXR 炮塔跟随」的组名显示成 `mmxr.turret`**：`RegisterPassive` 的第一个参数（插件显示名）传了 `MxId.TurretFollow` 这个 guid 常量，改成中文名。
- **两张全屏面板叠在一起谁也读不了**：F1 一览、F6 日志回看、按住 F4 的按键提示都会画左上角整屏。
  - `SuppressPanel` 改成带占用者的集合（`SuppressPanel("logview", true)`），三个插件同时要求让位时最后一个放开才恢复。
  - `SuppressPanel` 只收显示、不再改 F1 的开合状态，让位结束面板自己回来，不用再按一次。
  - 拍照模式原本靠 `SuppressPanel` 顺带停掉全部轮询，现在拆出 `FreezeKeys(bool)`，拍照时冻结所有插件键，日志回看只压面板、键照常轮询（否则 F6 关不掉自己）。
  - 「F1 收起时其它键不响应」这条保留，但给排错键开例外：`MxHotkey.SetAlways("logview.history", true)`，F1 收起也能按 F6 打开日志。

### 1.20.18：试验件——把「控制器導覽」整页搬进自建 Canvas

- 新增 `src\MMXR.Shared\MxGuideProbe.cs`（试验件，不占热键，由 bridge 的 `invoke` 调）：
  - `Build`：在标题菜单把 `Canvas/TitleMain/Option/Option_Controller/ControllerImageSteam` 整块 `Instantiate` 进自建 Canvas（ScreenSpaceOverlay、sortingOrder 950、CanvasScaler 1920×1080、`DontDestroyOnLoad`）。
  - 结论一：**克隆本身没问题**，标题页上整页（手柄图、三列键位、连线标签）正常渲染，字体与红键帽都是原版像素。
  - 结论二：**跨场景会掉字**——进游戏后页面还在，但 TMP 只剩残缺字形，原因是标题场景卸载时字体图集/材质被一起释放。所以活对象不能直接搬。
  - `Bake`：在标题页把这页按「所有 Image + TMP 外框」的并集截成一张 `Texture2D`（`1797×1262`，含 30px 余量，最下面一行 `L 上一頁/砲塔左旋轉` 才会保住），再关掉活对象、换成普通 `Image` 显示。进游戏后整页文字完好。
  - 两个坑：① `CanvasScaler` 首帧 `scaleFactor` 还是 1，要 `yield return null` + `ForceUpdateCanvases()` 再量，否则页面被放大裁掉；② 这页内容比它自己的 `RectTransform` 大，只量 rect 会切掉上下标签，要按子节点外框量。
- 实机：`bridge\shots\probe_title.png`（克隆版）、`probe_game.png`（跨场景掉字）、`bake5_title.png` / `bake5_game.png`（烘图版，游戏内完整）。
- 顺带给 AgentBridge 加了 `tex <名字> <节点路径>`：把 UI 子树的 sprite 贴图落成 PNG（`bridge\dumps\<名字>\`）。用它导出了这一页的贴图，其中 `ControllerSteam_Keybord`（1768×648）就是键盘键帽全图。

### 1.20.17：F1 面板键位列照「控制器導覽」的按键方块重画

- 键名从行右端挪到行首，形态照原版 `選項設定 → 控制器導覽` 页里那种按键方块：**一圈细红橙边＋近黑填充＋白字**，宽度随键名自动伸缩（`F1` 窄、`F12` 略宽、`啟用` 更宽），不再用 1.20.16 的圆形金底键帽。
- 尺寸跟该页列表里的方块同档：`bh = clamp(rowH - 14, 22, 30)`，键名字号 `bh * 0.56`；行文本从徽标右侧 `6 + bw + 14` 起排。
- 纯状态行（`[被動]` 那批，键名是 `—`）不再画空徽标，文字直接从行首起排。
- 说明一处实现限制：`控制器導覽` 整张键盘（W/Shift/Space/鼠标）是**一张烘焙好的 Image**（`ControllerImageSteam/Keyboard`），上面只叠 `Text_*` 标签，运行时没有可逐键取用的按键 sprite，因此只能照其样式自绘，不能真去 `Instantiate` 那一页的元素。
- 实机：`bridge\shots\badge_v3.png`（整屏）、`bridge\shots\badge_zoom.jpg`（徽标 2 倍特写）。

### 1.20.16：F1 面板整屏两列，键帽放回原版大小

- 版式推倒重排：整屏铺开摊成左右两列，**先填满左列再填右列**；分列位置尽量落在组名那一行，不把一个插件组的条目劈成两半。
- 行高按每列行数摊（`avail / perCol`，夹 26–52），字号不再为了塞进一屏而压缩（`scale = rowH / 44`，下限 0.85）。原来是三层宽度估算＋半列并排，短行并排、长行独占，结果右列大量留白还照样截断，这套 `Plan()` / `EstimateWidth()` 已经删掉。
- 键帽尺寸对齐原版左下角 `ButtonGuide` 的圆形键位图标（`CapSize = 44`，实际 `clamp(rowH * 0.85, 30, 44)`）：≤3 字的键名写在金底里用白字，长键名（`滑鼠中鍵`）排在键帽左边、右端对齐。
- 组名与用途拆成两行：组名粗体橙色，用途小字灰色跟一行，长描述不再被 `…` 截断。
- 修两个实机问题：① 键帽 `RectTransform` 锚的是右缘，之前按中心算位置，键名压在金底半边；② `CanvasScaler` 首帧 `scaleFactor` 还没生效，读到的画布宽度是屏幕像素，右列会顶出屏幕——改成每帧比对画布尺寸、变了就重建。
- 观感朝原版列表靠：行间一条细分隔线，组名左侧一小段橙色竖条（照 `死亡快遞` 那页的行样式）。
- 实机：`bridge\shots\full2col_v4.png`，46 行分两列一屏放下，字号与底部键位条同族。

### 1.20.15：F1 快捷键面板改用游戏自己的字体与键帽

- F1 面板从 IMGUI 整段重写成 uGUI＋TMP（`src\MMXR.Shared\MxHotkeyPanel.cs`），`MxHotkeyHost` 只留一行 `MxHotkeyPanel.Tick(_visible)`。IMGUI 那套 `GUI.matrix` 还原、`MxLayout.Place` 手算排版一起删掉。
- 字体与键帽不再自己找：`MMXR.Hud` 把原版键位条上抄到的 `TMP_FontAsset` / `fontSharedMaterial` / 圆形金底贴图放进 `MxNativeUi`（`src\MMXR.Shared\MxNativeUi.cs`），面板直接取用，字形与 HUD 完全一致。共享库仍不引用 `Assembly-CSharp`，走的是单向传递。
- 文案统一转繁体：游戏这几套字体资产都是**静态子集**，只有本地化表里出现过的字，简体文案上屏就是方框。面板里所有文字过一遍 `Tc()`（先词组替换、再逐字表），并把原版任何一套字体里都没有的 `暫/匯/給/診/試` 换成同义说法。
- 版式：面板固定 900 宽贴左上（不再铺满整屏），行高按行数压、字号随行高缩，键帽与键名按行高自适应；底色改不透明（0.96），压在游戏 HUD 之上（`sortingOrder=500`），不再跟原生提示文字叠字。
- 走过的弯路记一笔：`TMP_FontAsset.HasCharacter()` 在没调 `ReadFontAssetDefinition()` 前恒为 false，别拿它当「这套字体缺不缺字」的判据；这 7 套资产的 `HasCharacter` 对能正常显示的字也报 false，只能靠实机截图核对。
- 实机：`bridge\shots\final_f1c.png`，36 行一屏显示完，繁体字形与底部键位条同族，无方框。

### 1.20.14：小地图改三档（原版 / 实心 / 隐藏）

- F5 从「开/关实心」改成三档循环：**原版 → 实心（去半透明）→ 隐藏**。F1 面板里显示为 `小地图`，档名字符串随 `MxHotkey.RegisterCycle` 声明，面板直接显示当前档。
- 隐藏档按的是 `MiniMapController.m_canvasGroup`（游戏自己的显隐开关）到 0，读图、战斗、菜单里都不出现；实心档仍然只顶父链上那个写死 0.5 的组，两套互不干扰。
- 修一个切档卡死的坑：隐藏档把 alpha 写成 0 之后游戏不会自己淡回来，进隐藏档时先记 `_origOwnAlpha`（连同 `blocksRaycasts` / `interactable`），离开时还原；否则从隐藏切到原版/实心是空屏。
- 控制器实例换图会换，`m_canvasGroup` 缓存按 `__instance` 变化重建。
- 调参键 `MiniMapMode`（0/1/2），旧的 `MiniMapSolid` 仍认。
- 实机：F1 面板里连按 F5，日志依次 `小地图 档位：实心 / 隐藏 / 原版`，四张截图（`q0`–`q3`）覆盖三档与隐藏后再恢复。

### 1.20.13：诊断日志改条件编译，调试走 Debug 构建

- 新增 `MxLog.D`，标 `[Conditional("DEBUG")]`：Release 编译时调用点整条消失，排查完不用回头删代码。走 `LogInfo` 而不是 `LogDebug`——BepInEx 默认 `LogLevel=Info`，`LogDebug` 会被整段吞掉。
- `scripts\deploy.ps1` 加 `-DebugBuild`，把 `--configuration` 与 `bin\<配置>\` 一起切成 Debug；不带该开关仍是原来的 Release 行为。用法：`.\scripts\deploy.ps1 -Version 1.20.13 -DebugBuild`，日志里诊断行带 `[dbg]` 前缀。
- `NativeKeyBar` 的 `Diag` / `Dump` 恢复并改标 `[Conditional("DEBUG")]`（方法本身也是），选模板/字形不对时仍能一眼看到字体、材质、字号、矩形、文本，但不会再进 Release。
- 核对：Release 的 `MMXR.Hud.dll` 里搜不到「原版标签」这个字符串字面量，Debug 里在；Debug 构建实机日志出现 `[dbg] 原版标签 font=UDShinGoStdTC-Med SDF … text=切換角色`。

### 1.20.12：插件键位条改用游戏原生的 `ButtonGuide`

- 新增游戏原生样式的插件键位条（`src\MMXR.Hud\NativeKeyBar.cs`）：把 `Canvas - Perspective/Static/FieldCommand/ButtonGuideField_Left` 整条复制一份，显示 MMXR 自己的热键（`插件面板 / 按鍵圖 / 資訊顯示 / 拍照模式 / 日誌 / 警戒抑制`），与游戏原本那条同一套圆形金底键帽、同一套字体与字号，左右对齐地叠在它上方。`MxTuning` 可关（`NativeKeyBar=0`）、可调间距（`NativeKeyBarGap`）。
- 副本直接挂到原条的父节点（`FieldCommand`）下，不另建画布：原条在 `ScreenSpaceCamera` 画布里，自建 `ScreenSpaceOverlay` 会换一套坐标系，字号和位置都对不上；挂父节点还白拿一条门控——游戏自己隐藏那条（锁定操作 / 菜单 / 独占事件）时，我们跟着一起隐藏。
- 外观只在运行时抄，不照 prefab：键帽贴图、字体、`fontSharedMaterial`、字号、颜色全部取「此刻在屏幕上、且 `Text_Content` 已有文本」的那一格。场上有隐藏副本，它 `lossyScale` 为 0、文本为空、字体还是没换过的 `FOT-NewRodinPro`，从它那儿抄只会得到方框键帽 + 无中文字形的碎字。
- 副本上的 `ButtonGuide` 组件禁用（不用它的 `InitializeElement` / `SetPlatformImage`），格子内容按内容签名自己写，变了才重建；格子不够时复制 `Button_NN` 追加。
- 排查记录：`LocalizeFontAssetSwap` 不能禁用（中文是它运行时换上去的），也不能靠 `FoceUpdate()` 补；`enableAutoSizing` 会把字号撑满键帽；用 `lossyScale` 筛模板在 `ScreenSpaceCamera` 下必然筛空（scale 本来就极小）。

### 1.20.11：拍照模式抄游戏自己的两道写法

- 入口门控抄 `MenuController.Update` 那套单点判断：`ActionMenu.IsOpened`、`MenuController.IsOpened`、`GameManager.IsUserControlLocked` 任一成立就拒绝进入，并弹一行提示（“游戏指令菜单开着，先选一个指令关掉”之类），2.5 秒自动消失。之前是先进去再硬隐藏 UI，靠 `MxHotkey.SuppressPanel` 事后补 F1 面板，属于治标。
- 暂停/锁的来源与计数抄 `TimeKeeper.Pause([CallerFilePath])` 的思路：`SystemTime.Pause("PhotoMode.Enter")` / `Resume("PhotoMode.Exit")` 带来源字符串，进入/退出日志追加 `暂停计数=N，控制锁=相机 x / 全局 y`（反射读 `TimeKeeper._pauseCount`、`CamController._lockUserControl`、`GameManager._lockUserControl`）。出 `invalid lock count` 时不用猜是谁多解了一次。
- 不动的部分：冻结四个读取者、双重锁、退出时先开闸门——1.20.9 的隔离逻辑原样保留。

### 1.20.10：修 `MMXR.Vehicle` 敌信息卡在标题画面刷异常

- `EnemyHpBar.Tick()` 每帧调 `GameManager.GetPlayerBrain(nullable: true)`，但标题画面/读盘阶段没有领队，`nullable` 不挡：内部走 `GetLeaderHumanEntity` 先抛 `ArgumentException`（有时是 `NullReferenceException`）。结果是标题画面日志被刷爆，`verify.ps1` 的“无意外异常”断言直接 FAIL。
- 改成带缓存的取法：成功后缓存 2 秒，失败后退避 1 秒再试；异常不再每帧抛出。

### 1.20.9：拍照模式战斗输入隔离补完

- `MMXR.PhotoMode` 进入时除 `CamController.LockPlayerControl()` 外，同时调用 `GameManager.LockPlayerControl()`：前者只影响读 `CamController` 锁的代码，角色/载具输入、键位提示、逃跑 HUD 看的是 `GameManager.IsUserControlLocked`，两套计数都锁才算全覆盖。退出对称解锁，`OnDestroy` 兜底。
- 修复 1.20.7 遗留问题：战斗状态下暂停进拍照模式，按 V 会切“自動攻擊ON”（写存档）、按 H 会翻 `BattleManager.Runaway`（退出后立刻撤逃）、菜单键与瞄准开火也会被读到。根因是这些读取点不看 `SystemTime.IsStopped`。
- 1.20.8 已加的四个冻结补丁（`BattleManager.Update` / `GameManager.Update` / `MenuCursor.Update` / `AimView.Update`）本次保持不变，只补锁。
- 实机（Z01_map 真实战斗）：闸门外按 V → “自動攻擊ON”横幅；拍照模式内连按 V/H/方向/空格/J 零变化，退出后仍是“開始自動攻擊”，无“逃跑”HUD，无 `invalid lock count`。
- 踩坑记录：想一次性拦 `UnityEngine.Input.GetButtonDown(string)` 是死路，该方法是 InternalCall（无 IL 体），Harmony 挂不上；只能按“读取者”打补丁。详见 `docs\photomode-feasibility.md`。

### 1.20.7：新增 `MMXR.PhotoMode`（拍照模式 MVP）

- 新增独立 `MMXR.PhotoMode` 1.20.7，GUID `mmxr.photomode`，这一版不挂 Harmony 补丁（1.20.8 起为输入闸门引入 Harmony，见上），不改战斗逻辑、不碰存档。
- F7 进入/退出，F12 拍照；进入时 `CamController.RequestExclusive()` + `LockPlayerControl()`，并禁用主相机上的 `CinemachineBrain` 与场上所有 `FreeCamera`，避免暂停后 VirtualCamera / `FreeCamera.Update()` 继续覆盖手动相机。
- 暂停走 `TimeManager.SystemTime.Pause()` / `Resume()`，不直接写 `Time.timeScale`；退出时恢复相机位置/旋转/nearClip/FOV/targetTexture、时间、UI、光标和主相机独占。
- 轨道机位围绕当前跟随目标的 `__CAMERA`，右键拖动旋转、滚轮缩放，`SphereCast` 防穿墙；MVP 固定原生分辨率，输出到 `BepInEx\photos\MMXR_<时间>.png`。
- 轴心兜底：`CamController.Following` 为空时，反射读 `CinemachineBrain.ActiveVirtualCamera.Follow`，避免剧情/载具状态下误判“没有跟随目标”。
- 进入时 `MxHotkey.SuppressPanel(true)` 收起并暂停 F1 快捷键面板，F12 的 PNG 不会带插件面板；退出时 `false`，F1 可重新打开。
- 隐藏 UI 先走 `PerspectiveCanvas.RequestCanvasHide()`，再枚举全部 `Canvas` 根保存 `enabled` 后统一关闭；退出按快照恢复，不直接 `SetActive(false)`。
- 截图复用 `AgentBridge.Shot()` 的 `CaptureScreenshotIntoRenderTexture` + Blit 翻转 + `EncodeToPNG` 路径，复制实现，不依赖 `DEV_AgentBridge`。
- 拍照模式的两个键用直接 `Input.GetKeyDown` 读取，不受 F1 一览收起限制；游戏动作本身仍按 `docs\input-pitfalls.md` 的 Rewired 规则。
- 人工验收通过（非战斗场景）：暂停期间游戏动作键不触发任何游戏行为；退出后相机回到进入拍照模式那一刻的状态，`FreeCamera` 立即回位。战斗场景的输入穿透由 1.20.8/1.20.9 修复。

### 1.20.6：新增 `MMXR.TurretFollow`（玩家战车自由视角炮塔跟随）

- 新增 `MMXR.TurretFollow` 1.20.6：`VehicleBehavior.RotateTurret` 前缀接管玩家战车在 `CamController.CamMode.FREELOOK` 且无战斗目标时的炮塔旋转，主炮底座按 75°/s 跟随相机水平朝向，带 2° 死区；有战斗目标、瞄准视角、敌方/队友 AI 战车一律交还原版。
- 只转 `VehicleBehavior.Turret`（`_turretRoot`），不碰 `_turretSelect`、`MMounts`、`SMounts`；机枪作为主炮底座的一部分机械联动，不做独立旋转。
- 手动 `Turret Rotate L/R` 优先，松手后 2 秒内保持手动朝向；相机正上方俯视导致水平方向退化时保持当前炮塔朝向，不回正。
- 踩坑：当前 build 的 Unity `InputManager` 没有 `Turret Rotate R/L` 轴（`globalgamemanagers` 里只有 512 个默认/手柄轴），`VehicleBehavior.RotateTurret` 里的 `Input.GetButton` 是死路径；手动键必须走 Rewired action。当前用 `Input.GetKey(KeyCode.L/K)` + 小键盘兜底验证，正式件应改读 Rewired。详见 `docs\input-pitfalls.md`。

### 1.20.5：炮镜/射击瞄准时隐藏常驻敌人信息卡

- `MMXR.Hud` 1.20.5：`NativeEnemyInfoPanel` 在 `AimView` 打开（`!AimView.IsOpenable`）时不再显示插件的信息卡，只保留原版瞄准界面；修复 1920x1080 下常驻面板被屏幕下沿裁掉、只剩左下角一截的问题。
- `MMXR.Headlamp` 1.20.5：车灯改成 F11 三档循环——`原版 / 更远 / 最远`。原版档完整还原灯的原值；另外两档亮度、颜色、角度、cookie、阴影、cullingMask 全部沿用原版，只按原版 `range` 放大 `VehLightRangeFarMul=2` / `VehLightRangeFarthestMul=3`。不再使用旧的 `VehLightIntensity=8`，也不再做暖光/冷光染色。
- 常驻距离标签原本就在炮镜打开时销毁自己的 marker，本次不改。

### 1.20.4：修复每次启动被强制切成英文

- 新增 `MMXR.LanguageFix`：原版 `TitleController.SetRomTypeLanguage()` 的 `FULL` 分支会按 `_newInDefaultConstructor` 强制 `ChangeLanguageType("ENG")`；该标志是 `[NonSerialized]`，每次反序列化都会被私有构造置回 `true`，所以存档里的 `CHN` 每次启动都会被覆盖。
- 补丁只在 `save_data10` 已存在时、在原方法执行前清掉该标志，保留玩家已保存的语言；首次启动没有系统设置槽时不碰，原版行为不变。
- 不改存档、不拦 `ChangeLanguageType`，语言菜单仍可正常切换中/日/英/韩。
- `MMXR.Hud` 1.20.4：准星锁定敌人时不再画自绘小信息卡，改为复制原版攻击菜单的 `ActionMenuInformation` 大面板，名字、描述、五项抗性、距离档和敌对状态与攻击菜单完全同源；瞄准时原生面板出现则自动让位，避免双面板。
- `MMXR.Hud` 1.20.4：补上原版 `ActionMenuEnemy` 的遮挡判定——用 `CharacterBrainBase.IsInsight()` 从玩家 `__CAMERA` 向目标 `__CAMERA` 打 `Physics.Raycast`，命中 `BlindEnemySightLayerMask` 的目标不再显示面板；判定结果每 10 帧缓存一次。
- `MMXR.Hud` 1.20.4：常驻距离标签同样走 `IsInsight`，墙后/遮挡目标不再挂距离数字；显示对象改为直接克隆原版 `AimViewMarker`（取 `ActionMenuEnemy._markerOriginal`，挂到 `PerspectiveCanvas`），距离数字、F2 格式、白/灰染色和定位全部由原组件自己跑；HUD 的 IMGUI 数字只作模板缺失时的兜底。

### 1.20.3：撤掉命中 +6；跟随停距默认 4.5 m

- 141 条 `_accuracy +6` 从本机 `mmxr_overrides.txt` 撤除，本机规则回到 204 条，与公开包同一份。这组是早先“主动 SE 齐射”方案里我自行附带的项（当时标的是“可选”），不是用户点名的需求；公开包本来也没带它。
- `NativeStopDist` 默认从 3 m 改为 4.5 m，与本机调参一致：新装首次生成的 `mmxr-tuning.json` 直接是 4.5。已有配置里写了 3 的仍以文件为准，改这一项即生效。
- `pack.ps1` 的禁止 `+6` 断言保留，防止这组再被误加回来。

### 1.20.2：平衡覆盖扩到 204 条（只差命中 +6 没进包）

- `mmxr_overrides.txt` 从 9 条扩到 204 条，分 6 段：
  - 迎击 SE 命中率 9 条（18–65 → 45–90）
  - 迎击 SE 无限弹 9 条（`_magazine 0`，不消耗弹药、零费用）
  - 迎击 SE 减重 9 条（`_weight ×0.6`）
  - 迎击 SE 耐久 18 条（`_defence` / `_defenceMax` 绝对值，338–1350）
  - 车辆 SE 减重 141 条（`_weight ×0.55`）
  - 敌方攻击可迎击 18 条（`enemyAct._interceptable = true`，含ダイダロス砲撃/全門発射、軍艦サウルス全体砲弾攻撃、デストレーラー乱射…）
- 仍未进包：141 条 `_accuracy +6`（本机自用，不随公开包）。
- `pack.ps1` 断言改成 204 条 + 六段各自数量（9/9/9/18/141/18）+ 禁止出现 `+6` 命中规则。
- 本机 `mmxr-tuning.json` 的 `NativeStopDist 4.5` 当时未随包（1.20.3 起改为代码默认 4.5）；`mmxr_keys.txt` 的翻页键对调仍属本机偏好，未随包。

### 1.20.1：迎击命中率随包投放

- 包内新增 `BepInEx\config\mmxr_overrides.txt`（9 条规则），把 9 件迎击 SE 的 `_accuracy` 从原版 18–65 抬到 45–90：`AT_PATRIOT` 45、`LASER_GORGON` 55、`BEAM_GUARDIAN` 90、`NOSE_DETECTOR` 55、`PHALANX_BREAKER` 45/55/65、`FLASH_INTERCEPT_MYTH` 70、`MACHINA_LIGHT_DISC` 80。
- 只带命中率这一项；无限弹、减重、耐久 ×1.5 等其余 322 条本机规则不进公开包。
- `pack.ps1` 出包时断言：该文件必须存在、恰好 9 条规则、格式为 `itemVehicleWeapon|_itemId|VWID_*|_accuracy|<值>`、不含本机路径。
- 删掉该文件即回到原版迎击率；玩家已有同名配置时按 README 说明合并，不要整份覆盖。

### 1.20.0：公开构建不再带遥测，F10 只留在开发构建

- CSV 遥测（F10）只有排查跟随参数时才用得上，而且要持续写盘，不适合放进公开包：用 `MMXR_TELEMETRY` 条件编译把遥测字段、`TickTelemetry`、F10 注册与分发全部包起来，公开发布构建里连字符串都不存在。
- `deploy.ps1 -Dev` 自动加 `-p:MMXRTelemetry=1`，开发构建保留 F10；普通 `deploy.ps1` 不带该属性，产物即公开版。
- 保留 F7 日志导出（`BepInEx\config\MMXR-logs.txt`，手动触发、体积几十 KB，方便玩家报问题时贴日志）。
- 顺带补掉旧 dll 清扫漏洞：`KeyHud.dll` / `DebugOverlay.dll` 也一并清理，`verify.ps1` 把这两个名字加入遗留断言。

### 1.19.9：CSV 遥测加 32 MB 硬上限

- 单行约 50–60 字节，按最多十几行/秒算，一小时也就几 MB；但误按 F10 后一直开着不关，几天下来仍会积累。
- 新增上限：`mmxr-telemetry.csv` 到 32 MB 时写一行收尾、自动关闭遥测，并在 F1 面板/日志里报一次"已到上限，自动停止"。
- 上限在每次追加前用自己累计的字节数判断，不额外做文件 stat。

### 1.19.8：F1 全屏底色不再近乎纯黑

- 面板底色从 `rgba(0,0,0,0.95)` 改为 `rgba(13,15,20,0.62)`：透出更多游戏画面，同时保留足够的文字对比度。

### 1.19.7：F1 全屏一页，其它快捷键受 F1 管控

- F1 一览不再分页：宽度吃满屏幕，行高按总行数压到刚好，一屏显示全部条目；插件用途并进组名那一行，不再单占一行。
- F1 只做开/关，不再有"翻页 / 最后一页收起"三步逻辑。
- 其它快捷键（F3/F5/F6/F8/F9/F10 等）只在 F1 一览打开时响应，收起后一律不触发。

### 1.19.6：F1 / F2 按内容拆开，不再各列一遍

- F1（快捷键一览）继续常驻列 MMXR 各插件/服务的名字、用途与快捷键。
- F2（按键提示）只画原版键位示意：按住显示当前情境（战车/步行/战斗）可用键，底部只留 Shift 与 F2 说明。
- F2 原先那段"F1/F3/F5/F6/F9/F10 属于哪个插件"整段删除——与 F1 重复，也把面板撑高，720p 下还会压住底部说明。

### 1.19.4：先收范围，再改名

本轮按"每个插件只做一件事"重新划范围，然后按"对象 + 动作"重定短名，14 个插件一起改：

- 改名：`MMXR.Party → MMXR.VehicleFollow`、`MMXR.Treasure → MMXR.ChestGlow`、`MMXR.Aggro → MMXR.AggroRange`、`MMXR.Dlc → MMXR.DlcGate`、`MMXR.Lights → MMXR.Headlamp`、`MMXR.Loot → MMXR.RarityBoost`、`KeyHud → KeyHints`、`DebugOverlay → LogView`；`MMXR.Trophy → MMXR.Achievements`。guid 与哈希源名全部不动。
- 范围收敛：
  - 队友跟随只管"有人乘坐、玩家没开"的战车，步行队员交还原版 `HumanAiInput.UpdateFollowState`。
  - 宝箱光效只认 `Treasure`，资源点不再处理。
  - 车灯只做战车聚光灯，人形手电整段删掉。
  - 按键提示改为**按住 F2 显示**，只列当前情境可用的键，并标出所属插件。
  - 日志回看只收 MMXR 自己的日志（缓存 32 条硬上限），F6 回看、F7 导出到 `BepInEx\config\MMXR-logs.txt`。
- 产出星级（原掉落品质）：范围回到野外掉落 + 制造 + 商店三路，机制从"强制最高"改成**按概率抬星**：+1/+2/+3/+4 依次 30%/10%/5%/2%，封顶 ★5，四个概率都写进 `mmxr-tuning.json`。
- `verify.ps1` 旧名断言改拦 `MMXR.ShopRarity.dll` / `MMXR.Aggro.dll` / `MMXR.Lights.dll` / `MMXR.Dlc.dll`，不再误拦现行的 `MMXR.ChestGlow.dll`。

> 2026-12-01 注：本文件在 01:20 左右被一次脚本操作误截断（0 字节），1.11.16–46 的逐版本条目已丢失。
> 下面保留的是本轮会话能确认的条目；历史版本的可回退二进制仍在 `out\backup\plugins\`（57 个文件，
> `PartyVehicle.1.11.38.dll` 加若干 `PartyVehicle.run_*.dll` 时间戳快照），需要按 hash 核对时可直接对这些文件重算。

### 1.19.3：两个短名再按语义收紧

- 1.19.2 的 `MMXR.TeamFollow` / `MMXR.ChestGlow` 只是"短"，含义被压掉了：`TeamFollow` 读起来仍是"队伍跟随"（正是被纠正过的说法），`ChestGlow` 只说了箱子、漏了资源点。本轮改成：
  - `MMXR.TeamFollow` → **`MMXR.TeamVehicleFollow`**（队友 + 战车 + 跟随，三层都在名字里）
  - `MMXR.ChestGlow` → **`MMXR.PickupGlow`**（拾取物光效，箱子与资源点同一套）
  - `MMXR.Achievements` 保持（Steam 侧就是 Achievements，无需再动）。
- 工程、`AssemblyName`、命名空间、类名、`MxId` 常量、registry 代号（`teamvehiclefollow` / `pickupglow`）同步；guid 与哈希源名仍不动。
- `verify.ps1` 旧名断言再补 `MMXR.TeamFollow.dll` / `MMXR.ChestGlow.dll`，连同 1.19.2 的三个旧名一起拦。
### 1.19.2：三个短名一并改掉

- **短名按功能重命名**（用户指出 `MMXR.Trophy` 这类短名也不准确）：
  - `MMXR.Trophy` → **`MMXR.Achievements`**（显示名 `MMXR 成就`）
  - `MMXR.Party` → **`MMXR.TeamFollow`**（显示名 `MMXR 队友战车跟随`）
  - `MMXR.Treasure` → **`MMXR.ChestGlow`**（显示名 `MMXR 宝箱光效`）
  目录、csproj、`AssemblyName`、`RootNamespace`、`.cs` 命名空间、类名（`AchievementsPlugin` / `TeamFollowPlugin` / `ChestGlowPlugin` / `ChestGlow`）、`MxId` 常量名同步；**guid 与哈希源名不动**（`mmxr.trophy` / `mmxr.party` / `mmxr.treasure`），老配置文件名、服务绑定不受影响。
- **旧 dll 必须清**：改名前的 `MMXR.Trophy.dll` / `MMXR.Party.dll` / `MMXR.Treasure.dll` 与新版同 guid，同时存在就是两份实例打同一批补丁。`deploy.ps1` 的 `MMXR.*` 清扫本来就会删它们；`verify.ps1` 新增这三条旧名断言，手拷升级时会被拦下来。
- **同步**：`deploy.ps1` / `verify.ps1` / `pack.ps1` 清单、双语 README 的 dll 名录、`plugin-center-registry.md` 代号（`achievements` / `teamfollow` / `chestglow`）、`CHANGELOG`。
- 版本 1.19.1 → **1.19.2**（文件名变了，包与 tag 一起换）。
### 1.19.1：BootSkip 单飞 + 三处正名

- **BootSkip 出独立包**：`BootSkip` 是唯一真正零依赖的件——`BootSkip.csproj` 不引 `MMXR.Shared`、源码零 `Mx*` 调用，单 dll 约 5.6 KB。新增 `pack.ps1 -Standalone`，额外产出 `dist\MMXR-BootSkip-<ver>.zip`（只含 `BepInEx\plugins\BootSkip.dll` + 独立 README/LICENSE）。校验单 dll、构建指纹、禁词，并额外断言二进制里没有 `MMXR.Shared` 字样。主包仍含同一个 `BootSkip.dll`；两包同 guid 同文件，文案明确「装了主包就别再装这个」。
- **正名三处（公开口径按用户实测纠正）**：
  - `MMXR.Trophy`（`mmxr.trophy`）：`MMXR 奖杯` → **`MMXR 成就`**。Steam 版就是成就，原版 bug 是只缺第 43 条（Steam 卡 42/43），不是"奖杯挂了"。
  - `MMXR.Party`（`mmxr.party`）：`MMXR 队伍跟随` → **`MMXR 队友战车跟随`**。实际行为是队友驾驶（非玩家驾驶）的战车按玩家车头方向一字纵队跟随，不是"整个队伍跟车"。
  - `MMXR.Treasure`（`mmxr.treasure`）：描述从"最近的宝箱挂原版光效"改为**替换或追加箱子的发光效果**（实例化原版 `FX_MAP_Treasure_Scrap_01` 预制体给最近的箱子/资源点，不改原资源）。
- **文档同步**：`docs\release\` 双语 README、`NEXUS.md`、`docs\plugin-center-registry.md`、根 `README.md` 措辞全部按上口径改；guid 与文件名一律不动（短名留到 1.19.2 才改）。
- **版本**：全部 csproj 与 `[BepInPlugin]` 由 1.19.0 升到 1.19.1（`MxDeps.cs` 注释里的「1.19.0 实测」是历史记录，保留）。
- **单件空环境实测**：把 `plugins\` 里除 `BootSkip.dll` 外的 16 个 dll 全部挪走后启动——日志只有 1 条 `Loading [MMXR 开机跳过 1.19.1]`，紧跟 `开机 Logo 已跳过`，零 `Could not load`，进标题画面正常。测完 17 个 dll 已原样还原。

### 1.19.0：公开发布准备（Nexus + GitHub Release）

- **`[BepInDependency("BepInEx", "5.4.0")]` 试过，不可用，已撤**：BepInEx 5 的依赖表只查已加载插件，核心自身不在表里，结果 14 个插件全被判「missing dependencies: BepInEx (v5.4.0 or newer)」拒绝加载（日志 23 条 `Could not load`，标题时间回落到 16 s、BootSkip 不生效）。改成运行期自报：`MxDeps.BepInExVersion` 读 `BepInEx.dll` 程序集版本（本机 5.4.23），低于 5.4.0 记 Error、否则正常一行 `运行环境：BepInEx 5.4.23`；`插件声明 完成` 行尾也带上 BepInEx 版本，方便收 bug 报告。
  - 另：`Paths.BepInExVersion` 在这版 BepInEx 里不存在（CS0117），别再用。
- **版本口径统一**：`MasterOverrides` 从 0.2.0 并入 1.19.0，并加入 `deploy.ps1` 的 `$pluginDirs`（以后跟着发布号走）。发布包里所有 `[BepInPlugin]` 版本 = 包版本。
- **新增 `scripts\pack.ps1`**：发布包只从"已验证的部署目录"取件，不另拼一份 bin。校验：tag 必须精确指向 HEAD 且工作区干净；包内恰好 15 个 dll、无 `DEV_`；每个 dll 的 `ProductVersion` 必须等于 `<版本>+<git sha>`（手编/旧构建混入即中止）；二进制 ASCII+UTF16 双扫 `C:\My\`、`C:\Users\`、`bridge\cmd.txt` 等本机痕迹。产出 `dist\MMXR-<ver>.zip` + `.sha256`。
- **发布文案与素材**：`docs\release\` 下有 `README.en.md`、`README.zh-CN.md`、`LICENSE`（MIT + 非官方声明）、`NEXUS.md`（短描述 ≤255 字符 + BBCode 全文）、`icon.png`（256×256，自绘坦克剪影，不含游戏素材）。
- **实机**：`构建 1.19.0+4cd9b96`，到 title 11.1 s，`通过：17 个 dll 在位，日志断言全过`；日志新增 `运行环境：BepInEx 5.4.23`。

### 1.18.20：调试历史倒过来（最新在最下方）

- **排序修正**：`F6` 回看面板原来是自下而上画的——标题压在最底、`#1` 在标题上面往上堆，最新的反而在屏幕最上。改成自上而下：标题在最上，序号递增往下，**最新一条贴面板底边**，新日志从下方进来，符合读日志的直觉（最新的一眼在最后）。
- **实测**：临时把 `_history` 默认置 true 截一张（32 条缓存，标题 `缓存 32 条，最近序号 #42`，随后 `#11 … #42` 自上而下递增，`#42` 在底边），截完立即改回快捷键开关，重投终检 `构建 1.18.20+f8b7769`。

### 1.18.19：BootSkip 转正（`BootSkip.dll` / `MMXR 开机跳过`）

- **进核心投放**：开机跳 Logo 对所有人都是纯收益，不再留在开发件里。核心件从 14 变 **15 个 dll**（`MMXR.Shared` + 14 个插件），`BootSkip.dll` 随包发放；显示名改成 `MMXR 开机跳过`，guid `mmxr.bootskip` 不变（身份不改）。
- **开发件只剩两个**：`DEV_AgentBridge`、`DEV_DebugMenuLoader`（`-Dev` 才投）。`DEV_BootSkip` 退役，部署时无条件删除——它和正式件同 guid，同时加载就是两个实例打同一补丁。
- **实测**：`Loading [MMXR 开机跳过 1.18.19]` 后紧跟 `开机 Logo 已跳过：不启动 Exec，_end 直接置 true`（全日志仅 1 条，无重复实例）；`plugins\` 里 `BootSkip.dll` 在位、`DEV_BootSkip.dll` 不存在；`已部署 15 个 dll（核心 1.18.19，构建 1.18.19+6e697d4）（含 2 个开发件）`，自检 `通过：17 个 dll 在位`。

### 1.18.18：开发件强制 `DEV_` 前缀（文件名 + 显示名）

- **前缀统一为 `DEV_`**：`DEV_AgentBridge.dll`（`DEV_AgentBridge`）、`DEV_BootSkip.dll`（`DEV_BootSkip`）、`DEV_DebugMenuLoader.dll`（`DEV_DebugMenuLoader`）。文件名与 `[BepInPlugin]` 显示名同一串前缀——`plugins\` 里一眼分得清，`Player.log` 里 `grep DEV_` 就能拿到全套开发件。
- **守卫③（部署前）**：开发件的显示名与投放文件名都必须以 `DEV_` 开头，核心件不许带；违反即 `throw`。用临时改名实测触发：`开发件命名违规：BootSkip 的显示名「Boot Skip」缺 DEV_ 前缀`，随后还原。
- **旧名清除**：部署时无条件删 `AgentBridge.dll` / `BootSkip.dll` / `DebugMenuLoader.dll`，避免无前缀旧名与 `DEV_` 版同时被 BepInEx 加载（双 bridge / 双补丁）。`verify.ps1` 也会把旧名残留判为 FAIL。
- **实测**（`plugins\` 已被清空后从零投放）：日志 16 条 `Loading [...]`，前三条正是 `DEV_AgentBridge 0.1.0` / `DEV_BootSkip 0.1.0` / `DEV_DebugMenuLoader 0.11.1`，其余 13 条核心件照旧；`通过：17 个 dll 在位，日志断言全过`。

### 1.18.17：工程化收口（构建配置集中、部署守卫、启动自检脚本）

- **僵尸工程归档**：`MMXR.Vehicle`（1.17.1 的旧合并树，与 Party/Aggro/Dlc/Combat 打同一批方法）、`MMXR.Battle`（警戒抑制，从未进过投放清单）、`KeyPanel`（2690 行、无 `BepInPlugin`、从未参与编译）、`MasterDataDumper`、`HudClick`、`DebugBoard`、`PvShell`、`TextOverride`、`DebugMenuProbe` 全部 `git mv` 到 `src\_parked\archive-2026-12-02\`。`src\` 根下现在正好 17 个目录 = 14 个核心件 + 3 个开发件。
- **构建配置集中到 `Directory.Build.props`**：`GameDir` / `BepInExCore` / `GameManaged` 三个属性替代了散在 19 个 csproj 里的约 230 条绝对 `HintPath`，换游戏路径只改一处。同时关掉 SDK 的 `IncludeSourceRevisionInInformationalVersion`（它会把完整 sha 拼到我们传的短 sha 后面）。
- **构建指纹**：`deploy.ps1` 给每次 `dotnet build` 传 `-p:InformationalVersion=<版本>+<git 短 sha>`，插件启动日志打成 `共享库 MMXR.Shared 1.18.16（构建 1.18.16+28f0e5e）`。手编的 dll 没有 `（构建 …）` 这一段，一眼能看出。
- **`ProjectReference` 取代 Shared 的 dll 引用**：7 个插件的 `<Reference Include="MMXR.Shared">` 改成工程引用，Shared 版本与插件必然同源，不会再出现「插件用了昨天的 Shared.dll」。
- **部署守卫**（跑在编译之前，失败就 `throw`）：
  1. *补丁目标唯一性*：扫描所有可投放插件的 `[HarmonyPatch(typeof(X), "Y")]`，同一个 `类型#方法#参数表` 出现在两个插件里就报错。当前 21 个目标、无冲突。用临时探针（在 Trophy 里写一份 `VehicleAiInput.GetTransition` 前缀）实测触发：`补丁目标冲突：VehicleAiInput#GetTransition 同时由「MMXR.TeamFollow」和「MMXR.Achievements」打补丁`。同插件内多类打同一目标（HUD 的两份小地图补丁）不算冲突。
  2. *共享库边界*：`MMXR.Shared.csproj` 出现 `<Reference Include="Assembly-CSharp">`、或 Shared 的 .cs 里出现 `using Mm24f` 就报错。
- **`scripts\verify.ps1`（启动自检）**：停游戏 → 部署 → 启动 → 清空 `bridge\out.txt` 后轮询 `scene` 到 `title_bg`（避免把上一轮的应答当成本轮）→ 等日志 flush → 断言插件数 13、依赖 0 不满足、服务启用数、构建指纹、无「越权取数/丢弃快照/登记冲突」、无意外异常（白名单 `Fallback handler` 与 `LOOT 补丁暂挂`）→ 检查 17 个 dll 在位 → 截图 `bridge\shots\verify.png`。失败返回非零并列出每条。实测：`到 title_bg：9.1 s`、`通过：17 个 dll 在位，日志断言全过`。
- **MxService 四条运行时断言**：`Publish` 时服务不 Active → 丢弃快照并警告；同一 id 被两个提供方 `Provide` → 「服务 登记冲突」；`Fetch(id, consumer)` 未 `Demand` → 「服务 越权取数」；服务停用即清空数据槽；`ResolveAll` 末尾显性列出「无提供方」的服务。`MiniMapPartyIcons` 改用带消费者名的 `Fetch` 重载。
- **小地图清理合并**：`EnemyMiniMapIcons` 与 `MiniMapPartyIcons` 各写一份的 `Resources.FindObjectsOfTypeAll<Image>()` 全量清除逻辑收进 `MiniMapIconPurge`（`ByPrefix` / `ByExactName`），实现只有一份，调用时机仍各自独立。
- **版本统一**：`MMXR.Battle` 原来 csproj 写 1.17.4、`BepInPlugin` 写 1.17.1，与其它插件不同号；这次统一到发布号。`deploy.ps1` 的 `$pluginDirs` 补上 `MMXR.Battle`，避免它的版本永远不跟着升。

### 1.18.16：BootSkip 改纯补丁、开发件收进 `-Dev` 开关、停用目录清空

- **BootSkip 重写为纯 Harmony 补丁**：删掉 `Update` 轮询、0.4 秒场景探测和逐帧反射。判据来自反编译——整个启动流程只等一个静态字段 `CompanyLogo._end`（`AppInitializer` 两处 `WaitUntil(CompanyLogo.IsEnd())`），而它只在 `Exec()` 协程末尾置 true。于是只留一个 `CompanyLogo.Start` 前缀：反射把 `_end` 置 true、`SetActive(false)` 关掉宿主、`return false` 不启动 `Exec`。日志只剩一行 `开机 Logo 已跳过：不启动 Exec，_end 直接置 true`。
- **启动耗时实测**：两次冷启动到 `title_bg` 分别 9.8 s / 7.7 s，旧版轮询方案 56–66 s（含完整 Logo 演出与等待）。
- **`deploy.ps1` 加 `-Dev`**：默认仍只投 14 个核心件（版本钉 1.18.x）；`-Dev` 才额外编译并投放 `AgentBridge / BootSkip / DebugMenuLoader`。不带 `-Dev` 时若目录里还有这三个旧二进制，只打印提示、不覆盖，用来暴露版本漂移。部署输出末尾会写明“（含 3 个开发件）”。
- **`plugins.disabled\` 清空**：删掉 `AgentBridge.dll.old`、`DebugMenuLoader.dll`、`HudClick.dll` 三份重复副本。`HudClick` 已被 `AgentBridge` 的 `click` 命令取代，`docs\bepinex-notes.md` 的插件表同步改掉。
- **实测**：`Loading [Boot Skip 0.1.0]` 后紧跟跳过日志；13 个插件、14 条依赖 0 不满足、`服务检查 完成：登记 2 项，启用 2 项，跳过 0 项` 全部照旧；标题屏正常可点（`bridge\shots\boot_skip.png`）。

### 1.18.15：第二、三个消费者到位（敌人图标走缓存、场上载具变跨插件服务），DLC 闸门退出面板

- **跨插件真跑通**：新增服务 `world.vehicles`（"场上载具"），由 `MMXR 队伍跟随` 提供、1 Hz 扫 `VehicleAiInput`，队伍跟随的 HIDING 看门狗与 HUD 小地图队友箭头读同一份快照。HUD 原来自己 1 s 扫一遍，删掉。同一个 `VehicleAiInput` 扫描点从 2 处变 1 处。
- **敌人目标加第三消费者**：小地图敌人图标原来自己 2 s 扫一遍 `EnemyBrain`，改读 `EnemyCache.All()`（1 Hz、与血条/距离同一份）。`EnemyBrain` 扫描点从 2 处变 1 处。
- **MxService 补两件事**：① `Publish / Fetch` 数据槽——快照以 `object` 放着，消费方自己 cast 成 `VehicleAiInput[]`，共享库仍然不引用 `Assembly-CSharp`；② 晚到消费者记账——`Demand` 可以早于 `Provide`（BepInEx 的 Awake 顺序不保证），先记在 `_pending`，`Provide` 时补进来。实测日志正是这个顺序：`场上载具 ← 信息界面·小地图（1 个消费者）` → 补上 `队伍跟随` 后变 2 个。
- **DLC 闸门退出面板**：`DlcPlugin` 删掉 `RegisterPassive`（纯放行、没有任何开关与数值差异）。Master Overrides 保留——它改写数值表，是"为什么数值变了"的解释行。
- **可观测性**：`VehicleScan` 在快照数量变化时打 `场上载具 快照=N 辆`；小地图队友箭头在 `Fetch` 拿到 null 时只警告一次，避免每 1 s 刷屏。
- **实测**：`服务检查 完成：登记 2 项，启用 2 项，跳过 0 项`；`敌人目标 ← 小地图、血条、距离（3 个消费者）`、`场上载具 ← 小地图、队伍跟随（2 个消费者）`；`场上载具 快照=0 辆 → 1 辆`，无空快照告警；面板两行服务都是"启用"（`bridge\shots\svc2.png`），默认收起后 HUD 与 21 个敌人小地图标记正常（`bridge\shots\svc2_final.png`）。13 个插件、14 条依赖、0 不满足。
- **仍未迁**：人像扫描（单消费者、一次性）、CSV 遥测（单消费者）、跟随碰撞体缓存（单消费者）——没有第二个要的人，迁了只是多一层间接。

### 1.18.14：共享层加"服务"引用计数，先迁"敌人目标"验证；纯补丁件退出插件中心一览

- **MxService（新）**：`Provide / Demand / Release / Active`，按消费者集合算引用计数。与 `MxDeps` 分工明确——`MxDeps` 说"谁依赖谁、版本够不够"（插件加载后收不回去），`MxService` 说"这块数据现在有没有人要"（可随时停启，是运行期成本开关）。`Demand` 晚到不写死，统一在 `MxHotkeyHost.Start` 里 `ResolveAll()` 对账并打表。
- **迁移"敌人目标"**：`MMXR.Hud\EnemyCache` 从裸缓存改成服务 `hud.enemy.targets`，由 `HudPlugin` 提供；血条与距离标签各自 `Demand/Release`，跟随信息显示档位。`All()` 先问 `MxService.Active`，false 时清空旧数组（跨场景不攥已销毁对象）、`_nextScan` 归零，重新有人要时立刻扫一遍。切到"不显示"档即停扫，不再有 `FindObjectsOfType`。
- **进 F1 面板**：新增"MMXR 服务"区块（组名 + 灰字用途 + 一行 `敌人目标 ← 消费者`，键位列显示"启用/跳过"，绿/灰），服务状态变化经 `MxService.Signature` 触发重建；`_builtTitle` 挪到切页之后计算，"翻页/收起"文案不再受上一次页数影响。
- **奖杯退出面板**：`AchievementsPlugin` 删掉 `RegisterPassive`，纯 Harmony 补丁件不再占一览里的一行；依赖声明与 guid 保留，依赖检查照旧 14 条。
- **实测**：启用态 `服务 启用：敌人目标 ← 信息界面·血条、信息界面·距离（2 个消费者）`，面板 `启用`（`bridge\shots\svc_on.png`）；临时把信息显示默认档改为"不显示"，日志变 `服务 暂停：敌人目标（无消费者）` / `服务检查 完成：登记 1 项，启用 0 项，跳过 1 项`，面板 `跳过` 且屏幕上信息卡与距离一起消失（`bridge\shots\svc_off.png`）；还原后 43 行仍 2 页、默认收起、HUD 正常（`bridge\shots\svc_final.png`）。13 个插件、14 条依赖、0 不满足。
- **坑**：源文件是 CRLF，PowerShell 里用含 `\n` 的多行 `Replace` 必然失配（本次两次静默没生效，靠 mtime 与 grep 才发现），一律先归一化成 LF 再替换。
### 1.18.13：F1 一览改成预排页 + F1 翻页（不再滚动）

- **不做滚动**：删掉 `HandleWheel`、平滑缓动 `SmoothScroll`、`_scroll`/`_scrollTarget`/`_maxScroll`/`_panelRect` 与滚动条绘制，`MxTheme` 里的 `ScrollTrack`/`ScrollThumb`/`ScrollStep` 一并删除。
- **按屏幕切成页**：`BuildLayout` 末尾按“可视高度能放几行”算页数 `ceil(总行/容量)`，再按等分数在每一页边界附近吸附到最近的组名行，让各页行数接近且不把同一个插件劈成两页；结果写进 `List<int> _pageStarts`，`_pageCount` 即页数。
- **只画当前页**：`DrawPanel` 用 `_pageStarts[_page]` 到下一页起点作行区间，面板高度 = 本页行数 × 行高（页短则面板也短），标题在多页时追加 `n/m`。
- **F1 语义**：收起状态下按 F1 → 显示第 1 页；已在某页且不是末页 → 下一页；在末页 → 收起并回到第 1 页。加同帧去重守卫 `_lastFireFrame`，避免一次按键被算两遍。
- **实测**（`bridge\shots\page1.png`、`page2_eq.png`）：720p 下 43 行切成 2 页，第 1 页从“MMXR 战斗改造”之上开始、第 2 页从“MMXR 日志回看”组头开始，均 21–22 行，标题显示 `1/2`、`2/2`；13 插件、14 条依赖、0 不满足。

### 1.18.12：滚轮步长加大并加缓动（后被 1.18.13 的分页取代）

- 滚轮一格从固定 `d * 54f` 改为 `d * MxTheme.ScrollStep`（默认 120，热改键 `PanelScrollStep`）。
- 加 `_scrollTarget` + 指数缓动 `1 - exp(-18*dt)`，滚轮只改目标位、每帧逼近，避免一格跳 6 行的生硬感。
- 滚轮读取从 `Input.GetAxis("Mouse ScrollWheel")`（带回弹、一格会拖成多帧）换成 `Input.mouseScrollDelta.y`（逐帧原始增量）。
- 结论是仍然“太跳”，因此 1.18.13 直接改成分页，本版代码已不存在。
### 1.18.11：把 CS2 模组 UI 里值得借的三件事落到插件面板（主题表、度量表、主题指纹）

- **主题表**：新增 `MMXR.Shared\MxTheme`，F1 一览的颜色（标题白、组名橙、用途灰蓝、条目浅灰、开/关、滚动条、底色）与字号、行高、三档缩进、最小标签宽、右侧留白、标题高全部集中在这里；`MxHotkeyHost` 里不再有字面量的 `new Color(...)` 与 `const float rowH = 18f`。
- **数值可热改**：`MxTheme` 的行高/缩进/最小标签宽/右侧留白/标题高走 `MxTuning.Get`，对应 `mmxr-tuning.json` 的 `PanelRowH`、`PanelGroupX`、`PanelPurposeX`、`PanelEntryX`、`PanelMinLabel`、`PanelRightPad`、`PanelHeaderH`；颜色仍是常量（`MxTuning` 只解析数字键）。
- **度量表**：新增 `MMXR.Shared\MxText`，按字符缓存 `GUIStyle.CalcSize` 的单字宽度，`Width()` 改成逐字累加；`Fit()` 先用累加值算出能塞几个字，再用真实测量确认并允许 ±1 字回调，最多 2–3 次精确测量，不再对每个子串反复 `CalcSize`（原先最坏几十次）。
- **接上度量**：`BuildLayout` 的标签列宽、键位列宽改走 `MxText.Width`，标题/组名/用途/条目四处裁字改走 `MxText.Fit`，本地私有 `Fit` 删除。
- **主题指纹**：`MxHotkeyHost` 记录 `_builtTheme = MxTheme.Signature`，主题数值或分辨率、热键版本任一变化才重建布局，改 `mmxr-tuning.json` 后下一帧自动重排。
- **验证**：临时把条目文本加长到超过屏幕半宽，实拍确认省略号落在同一列、键位列不位移（`bridge\shots\theme_clip2.png`）；还原后正常态与 1.18.10 外观一致（`bridge\shots\theme_final2.png`）。日志 13 插件 / 14 依赖 / 0 不满足，唯一警告仍是既存的 LOOT `PatchShopBuyWindow` IL 编译失败。
### 1.18.10：性能收口（人像只扫一次、敌人扫描共用、面板布局缓存）

- **人像**：去掉每 2 秒一次的目录热扫，`PortraitSkin` 只在插件 `Awake` 里扫一次、之后全程走缓存；换套件需要重启游戏。这样主线程不再周期性做 `Directory.GetFiles` + 每图一次 mtime。
- **敌人扫描**：新增 `MMXR.Hud\EnemyCache`，`FindObjectsOfType<EnemyBrain>` 一秒一次、血条与距离标签共用同一份结果（原来两边各扫一遍）。
- **角度判定**：两个 HUD 都从 `Vector3.Distance` + `Vector3.Angle`（每敌一次 acos）改成平方距离 + 点积/模长比 cos，按 cos 阈值取最近目标；逐敌数学运算里不再有开方以外的三角函数。
- **血条文字**：`Hp / HpMax` 与五项耐性数字改成按值缓存（耐性走 −200..200 查表），逐帧不再 `int.ToString()` 与字符串拼接。
- **面板**：`MxHotkeyHost` 增加布局缓存 `_rows`，分组、列宽、每行最终文本与颜色在 `MxHotkey.Version` 或分辨率变化时重建一次；逐帧只画，不再每帧 100+ 次 `CalcSize`、几十个 `GUIContent`/字符串。版本号在登记、`SetState`、`Cycle` 时自增。
- **宝箱光效**：sprite 兜底模式（预制体加载失败时）的逐帧 `GetComponentsInChildren<SpriteRenderer>()` 与名字判断改成建光柱时缓存一次，之后只改 `color.a`。
- **队伍跟随**：`_colCache`（transform→Collider）超过 256 条时清理已销毁的键，避免长时间游玩后无界增长。
- 实测（`bridge\shots\opt_1.png` / `opt_f3.png` / `opt_wheel.png`）：面板外观与 1.18.9 一致，`F3` 切档后条目文字与颜色立即更新（说明版本号失效重建生效），滚轮仍可滚（`面板滚动 32/106` → `27/106`），距离标签在实机场景里正常显示（`134.3 m`），13 个插件、14 条依赖、0 不满足。
### 1.18.9：插件登记字符串统一限字数

- 面板是单列，任何一段超长字符串都会把整块横向拉长；现在在登记入口统一截断，超长只影响它自己那一行。
- 上限：插件名 16 字、动作 id 40 字、动作名 24 字、用途/hint 60 字、多态每档名 8 字、多态最多 8 档（超档会裁掉多余档）。
- 截断由 `MxHotkey.Clip()` 统一做，同时写一条 `注册字符串超长已截断：<插件> · <项> <原长> → <上限> 字（<原文>）` 警告；`MxDeps.Provide` 的插件名与用途也走同一套上限。
- 面板自身的 `快捷键面板` 条目原来直接塞进 `_entries`，绕过了截断，这次一并改走 `Clip()`。
- 实测：临时把面板动作名改成 26 字，日志出现 `动作名 26 → 24 字`，面板首行只显示前 24 字、键位列未被挤出；还原为 `快捷键面板` 后 13 个插件、14 条依赖、0 不满足，与 1.18.8 的画面一致。
### 1.18.8：单列给足宽度，长标签不再整片省略

- 单列宽度按最长条目的实测宽度来定，但 1280 宽下自然宽度只有约 170px，几乎每行都被 `Fit` 裁出 `…`。现在给 `labelW` 一个 300px 下限，面板宽约 373px，条目名与用途基本能整句显示；超过屏宽的极端长文本仍走 `Fit`。
- 实测（`bridge\shots\col_b.png`、`wheel_down.png`）：组名/用途/条目无一被省略号截断，键位列仍贴最右。

### 1.18.7：F1 一览改成一列

- 删掉按屏宽四列装箱、最多向右扩 4 列、装满丢页脚的整套逻辑，改为一列纵列：
  - 宽度 = 22（组名缩进）+ 标签列 + 14 + 键位列 + 16（滚动条留白），上限为屏宽减两边 8px 边距；
  - 行数 = 各组「组名 1 行 + 用途 0/1 行 + 条目数」，内容高度超出可视高度时全部保留、靠滚轮看。
- 内容整体塞进 `GUI.BeginGroup` 裁剪，绘制起点 `y = -_scroll`，因此滚动时标题行保持不动、只有正文平移。
- 右侧 2px 轨道（白 18% 透明）+ 橙色滑块（高度按可视/内容比例，最小 16px）。
- 实测：单列纵列正常，13 组全部在内，不再有页脚计数。

### 1.18.6：给滚轮加诊断日志

- `HandleWheel()` 在 `_scroll` 真正变化时写一行 `面板滚动 <当前>/<上限>`，用于实机确认 `Input.GetAxis("Mouse ScrollWheel")` 是否被面板收到（IMGUI 不独占输入，需要证据而不是猜测）。

### 1.18.5：面板默认收起，并支持鼠标滚轮上下滚

- `_visible = false`：启动后不再自动弹面板，`Start` 里同步 `MxHotkey.SetState("center.panel", false)`；F1 切换时把 `_scroll` 归零。
- 滚轮：新增 `_scroll` / `_maxScroll` / `_panelRect`；`Update` 末尾调 `HandleWheel()`，`Input.GetAxis("Mouse ScrollWheel")` 取滚动量，仅在鼠标落在 `_panelRect` 内生效，步长 54px/格，`Clamp` 到 `[0, _maxScroll]`。
- 标题在可滚时追加「　滚轮 ↓」提示；4 列时代「装满丢页脚」的行为一并取消，改为内容可滚动。
### 1.18.4：F1 一览改用内置字体、统一字号，修掉启动几秒后整体“缩小”

- 症状：面板刚出现时组名字宽 66px，约 6 秒后变成 62px，整块面板一起缩一圈；之后稳定不变。
- 排查：连拍 40 帧逐帧量同一段文字（`MMXR 奖杯`）的像素宽高，确认是「一次性跳变」而不是每帧抖动；`Screen.width/height` 全程 1280×720，不是分辨率变化。
- 两个可疑成因都堵掉：
  1. `Font.CreateDynamicFontFromOSFont` 的动态字体只有一张图集、按 `font.fontSize` 栅格化，11/12/13 三种 `fontSize` 共用同一个 Font 时，图集重建会在两个尺寸间缩放 → 改为 Unity 内置字体（`GUI.skin.label` 自带），不再创建 OS 动态字体。
  2. 别的 `OnGUI`（游戏的加载画面）会改全局 `GUI.matrix` 且不一定还原，我们的面板继承到那个缩放 → `OnGUI` 里先把 `GUI.matrix` 置为 identity，画完再还原。
- 统一字号 12px，四个样式只靠颜色和缩进区分：标题白、组名橙（x+8）、用途灰蓝（x+16）、条目浅灰/绿/灰（x+22），键位列在最右。
- 实测：从面板第一帧起 `MMXR 奖杯` 恒为 62×9px，不再跳变；中文用内置字体正常渲染，无方块。

### 1.18.1：F1 一览改为按屏宽四列扩展，标题/组名不再加粗

- 插件变多后单列会顶出屏幕底边。现在一列固定占屏宽 1/4（`colW = Floor((Screen.width - 8)/4)`），装不下就往右再开一列，最多自身 + 向右扩展 3 次（共 4 列），到顶后剩余组只记页脚 `…另有 N 组（已满 4 列）`。
- 按插件分组装箱：一组（组名 + 灰字用途 + 各条目）不跨列拆开，避免同组被劈成两半。
- 列宽固定后长文本会硬切，新增 `Fit()` 按实测宽度逐字裁剪并补 `…`（组名、条目标签、用途、标题都走它）。
- `_head`（组名）与 `_title`（标题行）改 `FontStyle.Normal`：原先是加粗，用户要求去掉。
- 上一轮事故的复原：`MxHotkey.cs` 曾在拼接时被压成单行报废，本次按 `ilspycmd` 反编译底本重写为 `MxHotkey.cs` + `MxHotkeyEntry.cs` + `MxHotkeyHost.cs` 三个文件，公开签名与 id、冲突改派、多态、被动语义全部保持（1.18.0 的 dll 与 1.18.1 的 API 完全一致）。

### 1.18.0：`MMXR 队伍与战斗` 按功能拆成四个插件

- `MMXR 队伍与战斗`（`mmxr.vehicle`）退役，拆为：`MMXR 队伍跟随`（`mmxr.party`，F9/F10 诊断与遥测）、`MMXR 战斗改造`（`mmxr.combat`，SE 连射 + 迎击互保，被动）、`MMXR 警戒`（`mmxr.aggro`，F8 冻结警戒值与警戒缩放，原 `MMXR 警戒抑制` 并入）、`MMXR DLC 闸门`（`mmxr.dlc`，被动）。
- 警戒调参从跟随插件的 `mmxr-tuning.json` 里搬出来，独立成 `mmxr-aggro.json`（6 个 `Aggro*` 字段），跟随插件不再持有战斗参数。
- 每个新插件自带 `Core.cs`（`Log` + `Event()` 转 `MxDiag.Log`），命名空间独立；`MMXR 队伍跟随` 不再依赖 Master Overrides，`MMXR 战斗改造` 只声明可选依赖（缺失时退回原版数值）。
- `deploy.ps1` parts 由 12 增至 14（新增四个工程、去掉退役两个）；版本号不再写死改源码，统一用 `Info.Metadata.Version`。
- 实机：`依赖检查 完成：声明 14 条，不满足 0 条`、`插件声明 完成：共 13 个插件`，四个新插件补丁全部挂载（`ok=3/5/1/1`）。

### 1.17.4（文档）：解除「冻结」，短名拆成哈希源名 + 当前代号

- 哈希源名（`mmxr.vehicle` 等）降为归档字段：算过哈希就永不改，也不再承担语义。
- 新增「当前代号」列，随插件实际范围自由改名：`shared → center`、`vehicle → squad`、`battle → noaggro`、`hud → unitinfo`、`keyhud → keypanel`、`debugoverlay → logview`、`lights → headlamp`、`loot → loottier`、`treasure → pickupglow`、`trophy → platinum`、`masteroverrides → mastertables`；`portrait` 本就准确，沿用。
- guid 全部不变，所以依赖键、Harmony id、`mmxr.portrait.cfg` 这类配置文件名都不受影响。
### 1.17.4：快捷键动作 id 也按代号改名，并加 id 冲突检查

- `MxHotkey.Register*` 的 id 改为 `<当前代号>.<动作>`：`debug.history → logview.history`、`battle.noaggro → noaggro.freeze`、`hud.info → unitinfo.mode`、`hud.minimap → unitinfo.minimap`、`keyhud.panel → keypanel.panel`、`veh.diag → squad.diag`、`veh.telemetry → squad.telemetry`、`overlay → center.panel`。
- 六个被动插件的 id 从共用的 `"passive"` 拆成 `headlamp.passive` / `loottier.passive` / `portrait.passive` / `pickupglow.passive` / `platinum.passive` / `mastertables.passive`——原来 `Find(id)` 只认 id 不认插件，会命中最先登记那个。
- `MxHotkey` 新增 `WarnIfIdTaken`：登记时若 id 已被别的插件占用，记 `快捷键 id 冲突：… 已被「…」占用，「…」再用会让状态互相覆盖`。
- id 不落盘、不进配置文件名、不参与 F1 排序，所以改名不影响任何设置，F1 上的键位与档位显示不变。
### 1.17.3：隐性依赖显式化（Master Overrides 接入中心）

- `Master Overrides` 原本不引用 Shared、不进一览，但 SE 连射/迎击的数值全靠它改表——这是个没写出来的硬前提。现在给它加 `MMXR.Shared` 引用、`RequireShared`、`Provide("按配置改写 MasterData 表")` 与 `RegisterPassive`，并纳入 `deploy.ps1` 的 parts（12 个 dll）。
- `MMXR 队伍与战斗` 对它声明可选依赖：缺失只 Warning，连射/迎击机制仍在，但数值回到原版。
- 实测：`依赖检查 完成：声明 12 条，不满足 0 条`；F1 出现 `Master Overrides / 按配置改写 MasterData 表 / [被动] 改表 —`。

### 1.17.2：guid 改为哈希形式，身份与语义解耦

- 新增 `MMXR.Shared\MxId.cs`：guid 统一 `mmxr.` + 8 位十六进制（对哈希源名 `mmxr.<旧短名>` 做 SHA-256、取前 4 字节）。全部 `[BepInPlugin]`、`MxDeps.Provide`、`new Harmony(...)` 改引用常量，代码里不再出现 guid 字面量。
- 以后改显示名、改用途、甚至拆分功能，依赖键和 BepInEx 配置文件名都不再跟着漂。登记表见 `docs\plugin-center-registry.md`。
- 立绘配置 `BepInEx\config\mmxr.portrait.cfg` 由部署脚本改名为 `mmxr.portrait.cfg`，设置保留。
### 1.17.1：插件名称与用途对齐实际内容

- 显示名从「品牌 + 英文泛词」改成功能名，F1 一览与依赖日志同步：`MMXR Vehicle → MMXR 队伍与战斗`、`MMXR Battle → MMXR 警戒抑制`、`MMXR HUD → MMXR 信息界面`、`MMXR Key HUD → MMXR 按键提示`、`MMXR Debug Overlay → MMXR 日志回看`、`MMXR Lights → MMXR 车灯`、`MMXR Loot → MMXR 掉落品质`、`MMXR Treasure → MMXR 宝箱光效`、`MMXR Portrait → MMXR 立绘`、`MMXR Trophy → MMXR 奖杯`；F1 面板自身的组名改 `MMXR 插件中心`。
- 用途重写，按代码里真正在做的事写：Trophy 实际是补原版缺失的白金奖杯（不是"记录"）、Loot 也管制造与商店而不仅是掉落、HUD 还有准星瞄准距离/属性图标/队友箭头、Vehicle 的主体是队友跟随与战斗改动（SE 连射、迎击互保、警戒缩放）而不是"车辆数据"。
- 未动的：guid（`mmxr.*` 不变）、dll 文件名、键位分配、区域占位；API 与依赖检查无变化。

### PartyVehicle v1.11.58：小地图队友箭头不再累积

- 原因：箭头是克隆 `m_PlayerIcon` 生成的场景物体（名字 `pv_minimap_party`），但登记表是静态字典。热重载换程序集后静态表清零，上一版实例建的箭头还挂在 `m_MiniMapImage` 下没人删，每重载一次就多留一套（本次会话 8 次重载 = 最多 16 个）。
- 修法：`Init()` 首次执行时先 `PurgeSceneIcons()` 按名字扫场景（`Resources.FindObjectsOfTypeAll<Image>` + `scene.IsValid()` 过滤资源）删掉全部残留；插件 `OnDestroy`（含热重载卸载）调 `Cleanup()` 一并清理。
- 另外补了帧内收敛：这一帧没扫到的车（被换掉/场景切换），对应图标立即 `SetActive(false)`，车回来时复用同一只。
- 实测：热重载后 `车=2 图标实例=2 可见=2`（修前会随重载次数线性增长）。
## 2026-12-01（续）

### PartyVehicle v1.11.52–57：只跟随、不摆位；原版跟随落地

按"只跟随不要摆位"：

- 删除原生模式的远程 `agent.Warp` 与 F9 侧旁摆位；自写驱动那套 `wantRelocate` 用 `AllowRelocate=0` 整体关掉（默认关）。跑丢不瞬移，自己开回来。
- F9 改为"立即打印诊断"，配合 5 s 一次的常规诊断。

原版跟随的实测修正：

- 方向改取 `agent.steeringTarget`（原版 `GroundedMovement.PositionMoveTo` 同款）。用 `nextPosition - position` 当方向会随时间越跑越歪，实测车来回翻头。
- 加原版"按夹角降速"：`speed *= clamp(1 - 车头与路径夹角 / 90, 0.15, 1)`。不加这条，20 m/s 配 60°/s 转向半径约 19 m，车绕着玩家画圈。
- 加到达滞回：`NativeStopDist` 内熄火、`NativeResumeDist` 外才再起步，避免在槽位边上反复蹭。
- 贴玩家 `< NativePlayerGuard` 时不冻结（冻结会卡在玩家旁边出不来），改成按距离权重往"远离玩家"方向偏，并限速 4 m/s。
- 实测静置收敛：巴士停在槽位 2.6 m、坦克 3.9 m，与玩家中心距 13.8 m，`spd=0`，`tilt=5°`，无摆位日志、无异常。

### PartyVehicle v1.11.50/51：新增原版跟随模式

`NativeFollow=1`（默认开）时，非战斗跟随不再走自写驾驶：

- 目标 = 玩家侧后槽位（`SlotPoint`，中心距口径），原版 `VehicleAiInput.UpdateFollowState` 被整段跳过（Prefix 返回 false）。
- 路径交给原版 `GroundedMovement`/`NavMeshAgent`：每帧 `MoveTo(槽位)`，速度按中心距线性给（`NativeSpeedK`/`NativeSpeedCap`），进 `NativeStopDist` 停。
- 朝向按 `NativeTurnDeg` 限速；坡度照原版（地面法线 + `MaxTiltDeg` 钳制，`Quaternion.Slerp` 收敛）。
- 进战斗/切玩家车时 `RestoreNativeSpeed` 把 `Movement.Speed` 还原成车本身的极速，否则战斗里一档都跑不动。
- `NativeFollow=0` 立刻退回 1.11.49 的自写驾驶，可 A/B。

### PartyVehicle v1.11.48/49：距离按模型中心 + 参数热调 + 试错工装

- 跟随侧所有距离（`dist`/`gap`/斥力/摆位基准/队友车间距/日志 `pPos,cPos`）改为 `CenterXZ()`：取 `Collider.bounds.center` 的 XZ 投影，按 InstanceID 缓存，无碰撞体退回 `transform.position`。
- 23 项参数从 `BepInEx\config\mmxr-tuning.json` 热读，1 s 查 mtime，改完保存即生效；首次运行自动生成模板（排除 `_` 开头字段）。
- 新增 `AccelRamp=18`/`BrakeRamp=6` 两个可调限幅，删掉从未生效的 `ParkDecel`。
- F9 一键重摆读档摆位（后被 1.11.52 改成打印诊断）；F10 开关 CSV 遥测 `BepInEx\config\pv-telemetry.csv`（`t,id,order,gap,speed_rb,yaw,pitch,roll,playerSpeed`，0.2 s 一行）。

### PartyVehicle v1.11.47：遥控接口整体剥离

- `src\PartyVehicle\RemoteDrive.cs` → `src\_parked\RemoteDrive\RemoteDrive.cs`（不在 csproj 编译范围），恢复步骤在同目录 `README.md`，协议文档仍留 `docs\remote-drive.md`。
- `PartyVehicle.cs` 删掉全部 5 处引用（端口启动、Stop、Tick、跟进钩子里的 Note/NoteSize/PlayerTransform/Get/Drive），DLL 45,568 B → 33,280 B，端口 47777 不再监听。
- 顺手把"就地熄火"日志从每帧一条改成每车 5 s 一条。

## 热重载基础设施（1.11.45 起，一直有效）

- `plugins\PartyVehicle.bin` 由 `PvShell.dll` 按字节 `Assembly.Load` 载入，0.5 s 查 mtime，变了就销毁旧实例、0.3 s 后载新副本。
- 程序集名必须带版本（`PartyVehicle_v1_11_57`），否则 Mono 按简单名复用已载入的旧副本。
- `scripts\deploy.ps1 -Version X.Y.Z`：改版本串 + csproj `AssemblyName`/`<Version>` → 编译 → 覆盖 bin → 回读日志，全程约 5 s，游戏内 1 s 生效。
