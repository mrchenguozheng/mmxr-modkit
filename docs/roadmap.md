# 下一步路线

按投入排序，同一档内先做影响面大的。已完成项见 README。

## 已完成的地基

- BepInEx 5.4.23.6 注入（启动方式有坑，见 `docs\bepinex-notes.md`）
- 43 张 MasterData 表运行时导出（`out\masterdata\`，21.1 MB / 18,978 条）
- 配置驱动的运行时表改写（`src\MasterOverrides`，规则文件 `BepInEx\config\mmxr_overrides.txt`）
- 验证：文本槽改字、`SECONDS_IN_DAY` 900→90，界面与实际行为都跟着变

## 优先项：修复 DLC 物品

Steam DLC 已于 2022-06-21 下架，但基础包 MasterData 仍保留 7 个 DLC 箱子与奖励：

- `OBJ_BOX_IB_DLC_0010` → `HOID_DOG_FOOD_SUPER`（スーパーわんわんグルメ）
- `OBJ_BOX_IB_DLC_0020` → `ENGINE_OLD_FRIEND_R`（オールドフレンドR）
- `OBJ_BOX_IB_DLC_0030` → `VWID_C_PS_BURST`（PSバースト砲R）
- `OBJ_BOX_IB_DLC_0040` → `VWID_C_NS_SPARK`（NSスパルク砲）
- `OBJ_BOX_IB_DLC_0050` → `VWID_S_AMAZON_TYPHOON`（アマゾンタイフーン）
- `OBJ_BOX_IB_DLC_0060` → `HWID_DOG_WEAPON_DLC`（ポチガンエビ風味）
- `OBJ_BOX_IB_DLC_0070` → `VWID_M_GEO_VULCAN`（ガトリング牙王）

现状：箱子、供应商、道具数值和模型引用都在，缺的是“授权 → 场景实体生成”这一段；地图点还在，所以宝箱光效能亮，但场景里没有箱子。

做法：

1. 先只读确认：7 个箱子的 prefab/场景摆放是随 DLC 授权动态生成，还是根本没打包；查 `mapObj` 记录之外的 Addressables/场景对象。
2. 资源仍在：做本地调试生成器，按 `_dropDif` 走原版 Treasure 开箱流程，默认关闭，不进普通存档自动刷。
3. 资源缺失：用现有 Treasure 预制体 + 指定掉落表生成，奖励 itemId 按上表硬绑定。
4. 验收：7 个箱子都能开、掉落对应正确、数值与 MasterData 一致，关闭开关后场景不残留。

边界：只做本地单机恢复，不碰购买授权、不改存档；分发时明确标注“恢复已下架 DLC 内容”，不混进普通发布包。

## 第一档：极低投入

### 1. DebugMenu 反射激活

游戏正式版里 `Mm24f.DebugMenu` 的调试类仍在（19 个，`DebugSystemMenu` 有 88 个方法含 `Open`/`Close`）。IL 里没有 `F2` 一类热键字符串，说明入口不在按键绑定层，没必要继续猜键位。

（2026-11-29 补充，见 `action-audit.md`）真正被代码读的三个调试 action 是 `OnDebug`（End，总闸）、`DebugLog`（C，切日志层显示）、`DebugMenu`（V / F1，开/关游戏自带系统菜单），都在 `Mm24f.UI.MenuController.Update` 里；没有一个会打开 19 个调试界面。`DEBUG_HIGH_SPEED` 零引用，是死键。

做法：插件里自己 new GameObject + AddComponent，再反射调 `Open()`。不依赖资源里是否挂了 prefab。

价值：进去以后有钱、物品、传送、战斗参数的直接开关，所有数值验证不用读档走路找怪。

风险：`Open()` 可能需要已初始化的单例或 Canvas 引用，失败时按依赖顺序逐个补。

### 2. 规则文件增强

当前只支持绝对值赋值，想“血量 ×3”要先算 288 个新值。加上三种写法：

- `*3`：乘算
- `+50` / `-20`：加算
- `1-999`：区间随机取整（用于掉落权重一类）

实现点：`SetValue` 里先取原值，按前缀判断运算，再写回。

## 第二档：低投入

### 3. 规则热重载

文件监听 `mmxr_overrides.txt` 的修改时间，变了就重新应用全部规则。省去每次改数值都重启游戏。

注意：改文本要等界面重建才看得见，改数值立即生效。

### 4. 打包成可分发的 mod

结构：`BepInEx\plugins\MasterOverrides.dll` + `BepInEx\config\mmxr_overrides.txt` + 安装说明。一个 zip 换机器能直接用。附带 `doorstop_config.ini` 与 `winhttp.dll` 不打包，让用户自己装 BepInEx。

## 第三档：中投入

### 5. GameManager 层 QoL

`Mm24f.Core.GameManager` 有 `get_Gold`、`AddGold`、`get_Difficulty`、`AddItemIntoInventory`。做金钱倍率、免死、快速存读，需要 hook 方法而不只是改表。

### 6. 文本批量改写

3058 条文本按译名表整体换风格。技术上是批量规则，工作量在翻译本身。注意四个语言槽独立，只改 `[2]` 不影响日英韩。

### 6.5 拍照模式插件（用户点名，后续做）

目标：自由机位、隐藏 UI、暂停/慢动作、景深与滤镜、直接输出 PNG。单独插件，不改战斗逻辑。

可行性已确认：`CamController.RequestExclusive()` 可接管主相机，`TimeManager.SystemTime.Pause()` 可安全暂停，`PerspectiveCanvas.RequestCanvasHide()` 可隐藏透视 UI，`AgentBridge.Shot()` 已验证原生分辨率截图。难点在覆盖层/世界空间 UI 的完整隐藏、暂停后的输入隔离，以及 `FreeCamera` 会继续写相机位置；主相机后处理层是否可复用也需实机确认。

详细入口、实现路线、分档范围和验证清单见 `docs\photomode-feasibility.md`。等主线发布收尾后单独排期。

## 第四档：高投入

### 7. 资源替换

换模型、贴图、UI 走 Addressables（2024 个 bundle，0.9 GB）。难点是 catalog 依赖与 bundle 重打包，不是单点技术问题。

## 已知死路（不要重试）

- 存档回写：三种编码方式都被游戏判无效，附加黑屏，用户已叫停
- 从 Addressables / `resources.assets` 离线提取表：全扫 0 命中，表只在内存里
- 从 Junction 一侧路径启动：doorstop 静默失败
- 程序模拟按键进游戏：`SendKeys` / `keybd_event` 无效（只认前台，且这条路径不进 Unity 输入队列）

（2026-11-29 修正）`PostMessage(hwnd, WM_KEYDOWN/WM_KEYUP)` 直投 Unity 窗口是**有效**的：游戏的 `Input.GetButtonDown("ActionMenu")` 一类读的是 Unity legacy Input，走窗口消息队列。实测用 I 键开出行动菜单、D 键切乘降页、J 键触发全员下车都成功。注意同一个键连投两次可能因按下沿未复位只生效一次，必要时先补一发 KEYUP。
