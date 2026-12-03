# 小地图三档

`F5` 循环三档：**原版 → 实心 → 隐藏**。挂在 F1 面板里按才生效（快捷键面板开着时其它热键才响应）。默认值走 `BepInEx\config\mmxr-tuning.json` 的 `MiniMapMode`（0 原版 / 1 实心 / 2 隐藏，旧键 `MiniMapSolid` 仍认）。

实现 `src\MMXR.Hud\MiniMapSolidToggle.cs`，`[HarmonyPatch(typeof(MiniMapController), "Update")]` 的 Postfix，每帧在游戏自己算完 alpha 之后再动手。

## 三档各做什么

| 档 | 做法 | 效果 |
|---|---|---|
| 原版 | 什么都不顶，还原自己顶过的祖先 | 游戏原本那套淡入淡出，半透明 |
| 实心 | 把父链上那个**写死 0.5 的 CanvasGroup** 顶到 1 | 图面不透明 |
| 隐藏 | 把控制器自己的 `m_canvasGroup` 按到 0 | 读图/战斗/菜单里也不出现 |

两个 `CanvasGroup` 分工不同，这是整个补丁的关键：

- `MiniMapController.m_canvasGroup` 是**游戏的显隐开关**，战斗/菜单/读图时它主动淡到 0。实心档一律不碰它，否则小地图会永远赖在屏幕上。
- `MiniMap` 父节点上另有一个写死 `0.5` 的组，半透明就是它造成的。实心档只顶住「正在显示中」（`alpha > 0.05`）的祖先，并记住原值。

## 踩坑：切回原版必须还 alpha

隐藏档把显隐组写成 0 之后，**游戏不会因为我们松手就把它淡回来**——它只在自己的显隐时机写这个值。所以进隐藏档时要先记下 `_origOwnAlpha`，离开时还原；否则切到「原版 / 实心」会一直是空屏，只有等下一次进战斗或读图才恢复。

`blocksRaycasts` / `interactable` 同理：`alpha=0` 的 CanvasGroup 仍然挡点击，隐藏时必须一起关掉，退出时按记住的原值还原。

## 其它

- 控制器实例换图时会变，`m_canvasGroup` 的缓存按 `__instance` 变化重建，否则隐藏会按在旧对象上。
- 换图时父链要重建（`BuildChain`，向上最多 5 层），之后每帧只做几次 alpha 比较。
- 每帧顶住是必须的：降到 4 Hz 就能看到 alpha 在 1 和游戏目标值之间来回跳。

## 实机核对

`bridge\shots\q0_mm.jpg`（原版，背景透出来）、`q1_mm.jpg`（实心，不透明）、`q2_mm.jpg`（隐藏，整块消失）、`q3_mm.jpg`（隐藏后再切回原版，恢复半透明）。日志依次 `小地图 档位：实心 / 隐藏 / 原版`。
