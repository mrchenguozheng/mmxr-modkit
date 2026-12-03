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

- 面板固定 `RowW = 900` 宽贴左上（不再铺满整屏），底板 alpha 0.96，压住背后的游戏 HUD 与提示文字。
- 行高 `min(30, 可用高度 / 行数)`，字号随行高缩（`scale = rowH / 30`，夹在 0.62–1）。
- 键帽 `cap = clamp(rowH - 2, 12, 26)`，键名字号 `cap * 0.42`、文本框宽 `cap * 2.4`，行被压扁时不会互相叠字。
- 键位列固定在每行右端向内 `KeyCol = 84`，正文 `offsetMax` 让开这一列，不会顶到屏幕最右边。
- 内容签名（`MxHotkey.Version` / `MxTheme.Signature` / `MxService.Signature`）变了才重建。

## 验收

`bridge\shots\final_f1c.png`：36 行一屏、繁体字形与底部键位条同族、无方框。
