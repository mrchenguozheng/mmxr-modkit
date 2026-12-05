# 插件键位条（NativeKeyBar）

底部那条键位提示改成游戏原生 `ButtonGuide` 的样式，用来显示 MMXR 自己的热键。引擎里的实现是 `src\MMXR.Hud\NativeKeyBar.cs`（`internal static class NativeKeyBar`，命名空间 `MMXR.Vehicle`），由 `HudPlugin.Update()` 每帧 `Tick()`，`OnDestroy` 里 `Reset()`。

## 为什么不改游戏那条

游戏那条归 `Mm24f.UI.FieldCommandGuide`（`Singleton<FieldCommandGuide>`）所有。它的 `Update()` 每次切换 `ButtonGuideType`（`FIELD_NORMAL / FIELD_IB / CAUTION / BATTLE / EXTINCT / NONE`）都会用 `_buttonGuide.InitializeElement(...)` 把整条重写一遍，BATTLE 档还每帧刷 `SetTextGuide`。抢过来改成插件键等于每帧和游戏对写，一定会被覆盖。

所以是**复制一条**：`Instantiate` 原条，禁用副本上的 `ButtonGuide` 组件，格子里的 TMP 全部自己写。

## 目录与锚点

原条位置（`bridge\dumps\ui.txt`）：

```
Canvas - Perspective (ScreenSpaceCamera)
└─ Static/FieldCommand {FieldCommandGuide}
   └─ ButtonGuideField_Left {CanvasGroup, HorizontalLayoutGroup, ButtonGuide, ContentSizeFitter}
      ├─ Button_01 {HorizontalLayoutGroup}
      │  ├─ ButtonIcon {LayoutElement 59x59}
      │  │  └─ Button {Image 金底键帽}
      │  │     ├─ ButtonSub {Image 41x41}   ← +/− 图标，我们用不到，隐藏
      │  │     └─ Text_Button {TMP 30x60}   ← 键名，如 "X" / "F1"
      │  └─ Text_Content {TMP}              ← 标签，如 "切換角色"
      │     └─ (ButtonIcon 下另有 Text_Press "長押し"，隐藏)
```

- 副本挂在 `FieldCommand` 下，和 `ButtonGuideField_Left` 同级，`SetAsLastSibling()`。
- 锚点、轴心、`localScale`、`localRotation` 照抄原条，位置 = 原条 `anchoredPosition` + 向上抬 `原条高度 + NativeKeyBarGap`，保证两条永远左对齐、样式一致。
- 不另建画布：原条在 `ScreenSpaceCamera` 画布（物体 z≈3407）里，自建 `ScreenSpaceOverlay` 会换一套坐标系。

## 显隐

挂父节点顺带白拿一条门控：`FieldCommandGuide.Update()` 里 `_rootPanel.SetActive(!flag)`，`flag` 由 `_forceHidden`、`GameManager.IsUserControlLocked`、`EventScriptEngine.IsInExclusiveMode` 等决定；`FieldCommand` 被关掉时副本一起消失，不用自己重拼这套条件。

自己只留两道：`MxUiGate.Hidden`（F1 面板/模态窗口）与 `MxTuning.Get("NativeKeyBar", 1f)`，实现方式是副本上 `CanvasGroup.alpha` 0/1。

## 外观从运行时抄，不照 prefab

`ButtonGuide` 的 prefab 里键帽是方框、TMP 字体是 `FOT-NewRodinPro-DB SDF`（无中文字形）；圆形键帽与 `UDShinGoStdTC-Med SDF` 都是运行时换上去的。所以 `CaptureReference()` 取的是「此刻在屏幕上、且 `Text_Content` 已有文本」的那一格：

- `ButtonIcon/Button` 的 `Image.sprite`
- `Text_Button` 与 `Text_Content` 的 `font`、`fontSharedMaterial`、`fontSize`、`color`

模板筛选条件是 `activeInHierarchy` + 名称前缀 `ButtonGuideField` + 第一个格子 `Text_Content` 非空。**不能拿 `lossyScale` 当判据**：原条在 `ScreenSpaceCamera` 下 scale 本来就极小；而场上那条隐藏副本 scale 为 0、文本为空、字体没换，是最容易误选的坑。

颜色是直接抄的（键面金底深字、标签白字带描边），与原生一致。

## 内容

`Order[]` 与 `Labels[]` 一一对应，最多 `MaxSlots = 6` 条：

| 键 | Tuning id | 标签 |
|---|---|---|
| F1 | `center.panel` | 快捷键 |
| F4 | `keypanel.panel` | 按键图 |
| F3 | `unitinfo.mode` | 信息显示 |
| F7 | `photomode.toggle` | 拍照模式 |
| F6 | `logview.history` | 日志 |
| F8 | `aggro.freeze` | 警戒抑制 |

- 键名走 `MxHotkey.Describe(id)`（Rewired 里注册后的实际绑定，所以 F2 被占时 F4 会自动出现在这里）；`"?"` / `"None"` / 空则跳过该条。
- 标签一律写简体：原版标签字体 `UDShinGoStdTC-Med SDF` 是日文字形，缺简体专用字，所以标签不走 TMP（见下文「简体文案」一节）。
- 内容拼成 `key|label;` 当签名，没变就不重建；重建后 `LayoutRebuilder.ForceRebuildLayoutImmediate` 重排。
- 格子不够时 `Instantiate` 第一个 `Button_NN` 追加，命名 `Button_MMXR_N`；`ButtonSub` 与 `Text_Press` 一律隐藏。

## 踩坑

1. 禁用副本的 `LocalizeFontAssetSwap` → 中文全成镜像碎块。中文字体就是它运行时换的，禁用等于回到无中文字形的图集。
2. 用它 `FoceUpdate()` 强制重挂 → 仍乱码，因为此时 `font` 还是错的。
3. 抄模板 `font` + 禁用组件 → 仍乱码，同上。
4. `enableAutoSizing` 打开 → 键名字号被撑满 59x59 键帽，顶格溢出；已关掉并把 `Text_Button` 归中（anchor/pivot 0.5、`anchoredPosition` 0、`sizeDelta` 54x60）。
5. 把 `lossyScale > 0.01` 加进模板筛选 → 一条都找不到，键位条完全不显示。原条在 `ScreenSpaceCamera` 画布下 scale 极小。
6. 第一版把副本放进自建 overlay 画布 → 键帽是 prefab 的方块、字号和位置都与原生对不上。挂回父节点后一次通过。

## 诊断

`Diag()` / `Dump()` 标了 `[Conditional("DEBUG")]`，只在 Debug 构建里存在，Release（`deploy.ps1` 默认）调用点整条消失。要看这些字段就投 Debug：

```
.\scripts\deploy.ps1 -Version X -DebugBuild
```

日志里是 `[dbg] 原版标签 font=… mat=… size=… scale=… rect=… text=…` 四行，够定位「模板选错」和「字体没换」两类问题。

## 截图对照

`bridge\shots\h1_bar.png`（原生基准）与 `k10_bar.png`（本轮结果）2 倍放大对照：圆形金底键帽、`F1` 深字、标签白字带描边，两条左对齐上下相邻。

## 键帽：圆形 → 自绘方形 → 纯文字（2026-12-04）

原版运行时把键帽换成 Steam 那套**圆形胶囊**，插件这条克隆后也跟着是圆的，和底部原生手柄提示（`X 切換角色` / `主選單` 那种方形图标底）风格不统一。

中间试过一版 `CapSprite()` 自绘 64×64 九宫格方形（深底 `(0.10,0.11,0.09)`＋金边 `(0.84,0.76,0.42)`，圆角 6、边宽 4、border 8，`Image.type = Sliced`），截图确认形状没问题，但用户否决，明确要求**不画贴图、只留文字**。

现行做法（`MakeSlot()`）：

- `ButtonIcon/Button` 的 `Image.enabled = false`，不赋任何 sprite，`CapSprite()` 与 `_capSprite` 字段已删除。
- 键名 `Text_Button` 改成亮金 `(1f, 0.87f, 0.50f, 1f)`——没有金底之后原版深色字在沙地上看不清。
- 圆形帽原来占 54px，空着会让键名和标签之间拉出一道大缝；给 `ButtonIcon` 加 `LayoutElement`，`preferredWidth = minWidth = 50`。**不能更小**：38 时 `F1` 的 `1` 会和后面的中文标签挤在一起。

效果：上排是「金色 F1 + 白色 快捷键」，无底框，与下排原生方块图标并排不打架。实测截图 `C:\mxshot\tl1_bar.jpg`。

原版贴图仍保留在 `_refCapSprite` 里给 `MxNativeUi` 用（F1 面板那张原版按键图不在这条链路上，改不到）。

## 简体文案与标签字体（2026-12-04）

插件自己的 UI 文案统一写简体，不跟游戏那条繁体/简体混排的原生提示走。

### 为什么不能直接写简体

原版标签字体是 `UDShinGoStdTC-Med SDF`（日文字形，材质 `UDShinGoStdTC-Med SDF-Normal-Shadow-Left`，size 22）。写「快捷键」「信息显示」时，`键`、`显` 这类简体专用字在该字库里没有字形，TMP 直接掉成方框（截图 `td1_bar.jpg`）。

### 试过且不可行的三条路

| 方案 | 结果 |
|---|---|
| 给 `_refLabelFont.fallbackFontAssetTable` 挂动态字体 | 字体建成功、日志有记录，但 TMP 生成 mesh 时不查 fallback，方框不变 |
| 整个 label 换成动态 TMP 字体 | 动态字体落在 `TextMeshPro/Mobile/Distance Field`，这套资源下 atlas 为空，全部变方框 |
| uGUI `Text` 与 TMP 挂在同一个 GameObject | `MakeLabelText` 抛 `NullReferenceException`，整条 bar 建不起来，还留下半成品副本（屏幕上出现两排原生提示） |

### 现行做法

`MakeLabelText(TextMeshProUGUI tmp)` 另起子物体 `MMXR_Label_SC`（`RectTransform` 拉伸填满 `Text_Content`），挂 uGUI `Text` + `Shadow`（`(0,0,0,0.9)`、`(1,-1)`），字体 `Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 24)`，`fontSize = round(_refLabelSize × 1.1)`，`alignment = MiddleLeft`、`horizontalOverflow = Overflow`；同时把原 TMP `enabled = false`（只关组件，不改文本，保留它的 layout 语义）。

- 键名（`F1` 这类拉丁字符）仍走原版 TMP，观感与原生最接近。
- TMP 关掉后不再在布局里报宽度，必须给 `Text_Content` 挂 `LayoutElement`：`minWidth 40` / `preferredWidth 88` 打底，`RefreshContent()` 写完文本后按 `slot.LabelText.preferredWidth + 4` 动态更新，否则所有标签挤成一串（`tj1_bar.jpg`）。
- 图标位宽度 50px 是下限，38 时 `F1` 的 `1` 会压到中文标签。
- 只保留一个字库：`_scFont` 一份系统字体给 uGUI `Text` 用；TMP 动态字体、fallback 挂接、`BindLabelFont` 全部删除，`MMXR.Hud.csproj` 里为 `GlyphRenderMode` 加的 `UnityEngine.TextCoreModule` 引用也一并去掉。

最终效果 `C:\mxshot\tl1_bar.jpg`：上排「金色 F1 + 白色 快捷键 / 信息显示 / 拍照模式 / 日志 / 警戒抑制」。

## 显隐时机跟原版那条同步（2026-12-04）

原版那条不是自己决定露不露：`FieldCommandGuide.Update` 每帧算
`flag = _forceHidden || GameManager == null || IsUserControlLocked || EventScriptEngine == null || IsInExclusiveMode`，
然后 `_rootPanel.gameObject.SetActive(!flag)`。复刻这串条件迟早会和原版错开（原版加一个开关我们就少一条）。

现在直接看结果，`NativeGuideVisible()`：

- 读副本对应的原条 `ButtonGuideField_Left` 的 `activeInHierarchy`（含全部祖先，`_rootPanel` 关掉也在里面），
- 再乘它的 `CanvasGroup.alpha`（原版若用淡出，我们跟着淡出），
- 再与 `MxUiGate.Hidden`（Loading）和 `NativeKeyBar` 配置项相与。

原条在场景切换时会整条重建，`RebindSource()` 按 `ButtonGuideField` 前缀在父节点下重新认一次，认不到就退回只按 Loading 判断。

实测：`C:\mxshot\g1m.png`（按 C 开系统菜单，两条一起消失，只剩菜单自己的 A 返回 / B 确定）、`C:\mxshot\g1n.png`（Esc 退出，两条一起回来）。
## 键位总表（1.20.103 起）

一条规则：**玩家键占满 F1–F8 裸键，从左到右就是键号递增；排障键一律降到 Ctrl 层，不上键位条。**

| 键 | 显示 | 动作 id | 层 | 备注 |
| --- | --- | --- | --- | --- |
| F1 | 快捷键 | `center.panel` | 面板 | 面板开关本身，始终响应 |
| F2 | [档] 敌人信息 | `unitinfo.mode` | 介入 | 不显示 / 仅距离 / 全部 |
| F3 | [档] 小地图 | `unitinfo.minimap` | 介入 | 原版 / 实心 / 隐藏 |
| F4 | [档] 车灯 | `headlamp.mode` | 介入 | 原版 / 更远 / 远光 |
| F5 | 拍照模式 | `photomode.toggle` | 介入 | 进出拍照 |
| F6 | 拍照 | `photomode.shot` | 介入 | 只在拍照模式里有效，所以键位条上没有它，F5 之后直接跳到 F7 |
| F7 | 电台切歌 | `radio.next` | 介入 | 乘车时 |
| F8 | 电台开关 | `radio.toggle` | 介入 | 乘车时 |
| Ctrl+F8 | [开/关] 调试历史 | `logview.history` | 维护 | 需 F1 面板开着 |
| Ctrl+F9 | 导出日志 | `logview.export` | 维护 | 需 F1 面板开着 |
| Ctrl+F10 | 警戒抑制 | `aggro.freeze` | 介入 | 调试用，裸 F10 不再响应 |
| Ctrl+F11 | 跟随诊断 | `party.diag` | 维护 | 需 F1 面板开着 |
| Ctrl+F12 | CSV 遥测 | `party.telemetry` | 维护 | 需 F1 面板开着 |
| PgUp / PgDn（或 `[` `]`） | 时间后退 / 前进 | `photomode.timeback` / `timefwd` | 拍照内 | 25 档：进入时刻 + 24 整点 |

重排前的问题：`Order` 数组的显示顺序和键号无关，实际读出来是 F1、F3、F4、F5、F7、F2、F11 —— 中间插了两把电台键，看着像漏号。现在 `Order` 与键号同序，最短一条就是 F1→F8（F6 缺位见上表）。

`NativeKeyBar` 的 `Order` / `Labels` 两个数组按同一顺序写，改顺序必须两个一起改；`MaxSlots` 现为 7。
