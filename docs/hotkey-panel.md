# F1 快捷键面板（uGUI 版）

`src\MMXR.Shared\MxHotkeyPanel.cs`：`MxHotkeyHost.Update()` 末尾一句 `MxHotkeyPanel.Tick(_visible)` 驱动。
自建 `Canvas`（ScreenSpaceOverlay，`sortingOrder = 500`）+ `CanvasScaler`（1920×1080，match 0.5），
内容是一张不透明底板 + 标题 + 若干行（键帽 `Image` + 键名 TMP + 正文 TMP）。

## 字体与键帽从哪来

共享库不能引用 `Assembly-CSharp`，所以不自己去 `Resources` 里翻：

- `MMXR.Hud\NativeKeyBar.cs` 的 `CaptureReference()` 抄完原版 `ButtonGuideField_Left` 的外观后，
  调 `MxNativeUi.Provide(...)` 把 `TMP_FontAsset`、`fontSharedMaterial`、圆形金底贴图递过来。
- `src\MMXR.Shared\MxNativeUi.cs` 只是这个传递口的静态字段，面板要用就直接取。
- 面板等不到 `MxNativeUi.LabelFont`（还在标题画面/载入中）就先不显示，不退回 Unity 内置字体。

## 字体是静态子集，文案必须用繁体

游戏里那 7 套 `TMP_FontAsset`（`UDShinGoStdTC-Med SDF`、`FOT-NewRodinPro-*`、`MO-UDShinGoHangKo2-Reg`、
`TT_SNewRodin-DB`、`LiberationSans SDF`）都是**静态图集**，字表里只有本地化表实际用到的字，
并且游戏本体不带任何 ttf/otf，没法重新烘一套全字库。所以：

- 面板所有文案过一遍 `MxHotkeyPanel.Tc()`：先按词组替换（`信息 → 資訊`、`日志 → 日誌`、`概率 → 機率`…），
  再走逐字对照表 `Pairs`（写成 `"键鍵"` 这种成对字面量，别用两串平行字符串，少一个字就整体错位）。
- 原版任何一套字体里都没有的字，直接换说法：`暂停 → 停止`、`导出 → 输出`、`只给 → 只挂`、`诊断 → 资讯`、`调试 → 修改`。
- 新加文案先确认用字，实机出方框就照上面两条加词条。
- 兜底：`AttachFallbacks()` 把其余原版字体挂成 `fallbackFontAssetTable`，能补一部分缺字。

## 别拿 `HasCharacter` 当判据

`TMP_FontAsset.HasCharacter(char)` 在没调 `ReadFontAssetDefinition()` 之前恒为 `false`；
即使调了，在这几套静态子集上对**能正常显示**的字也常报 `false`（字形由回退链提供）。
判断「缺不缺字」只能靠实机截图，别写进逻辑。

## 版式

- 面板铺满整屏（`anchorMin 0 / anchorMax 1`，四边留 `Inset = 8`），底板 alpha 0.96，压住背后的游戏 HUD 与提示文字。
- 左右两列，列宽 `colW = (画布宽 - 2*Inset - Gap) / 2`，`Gap = 32`；**先填满左列再填右列**。分列位置 `SplitIndex()` 取离中点最近的组名行，不劈开插件组。
- 行高 `clamp((画布高 - 2*Inset - TitleH - 8) / perCol, 26, 52)`，字号 `scale = clamp(rowH / 44, 0.85, 1)`，不再为塞一屏而压缩。
- 键名徽标放**行首**，样式照 `選項設定 → 控制器導覽` 页的按键方块：描边 `Image`（红橙 `0.85/0.30/0.18`，alpha 0.95）套一层内缩 1.5px 的近黑填充 `Image`，白字键名居中；锚 `(0, 0.5)`、`anchoredPosition (6, 0)`。
  高度 `bh = clamp(rowH - 14, 22, 30)`，字号 `clamp(bh * 0.56, 11, 18)`，宽度 `max(bh, TextW(键名) + 14)` 自适应。行文本 `offsetMin.x = 6 + bw + 14`；非条目行从 `EntryX` 起排。
- **注意**：`控制器導覽` 那页整张键盘（W/Shift/Space/鼠标）是一张烘焙 `Image`（`ControllerImageSteam/Keyboard`），只有 `Text_*` 标签叠在上面，运行时没有可逐键取用的 sprite，`GraphicFont_Switch` 也只有 20 个手柄字形——所以只能照样式自绘，别指望 `Instantiate` 那一页的元素。
- 键名为 `—` 的纯状态行不画徽标，文字直接从行首起排；组名行左侧一条橙色竖条（4 宽），其余行底部一条 1 像素、8% 白的分隔线。
- 组名（`Kind 0`）与用途（`Kind 1`）分行：组名粗体 `GroupFont`，用途小字 `PurposeFont`，长描述不会被省略号截断。
- 画布尺寸每帧比对（`MeasureRoot()`）：`CanvasScaler` 首帧还没算好 `scaleFactor` 时读到的是屏幕像素，会把右列顶出屏幕，尺寸一变就重建。
- 内容签名（`MxHotkey.Version` / `MxTheme.Signature` / `MxService.Signature`）变了才重建。

## 验收

`bridge\shots\final_f1c.png`：36 行一屏、繁体字形与底部键位条同族、无方框。
