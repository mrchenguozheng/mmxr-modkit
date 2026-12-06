# 准星敌人信息：一个目标、两条显示

适用 1.20.108 起。

## 一条链

```
BattleBrainBase.Enemies（游戏自带活清单，OnEnable 加 / OnDestroy 删）
        │
        ▼
EnemyCache.All()            —— 按 Time.frameCount 记戳，一帧只转换一次；不再有 FindObjectsOfType
        │
        ▼
HudAimTarget.Tick()         —— 唯一的目标选取处：8° 锥角 + 320 m 平面距 + IsInsight，挑余弦最大
        │                      表面距也只在这里算一次（Utils.GetCharaToCharaDistance）
        ├──► EnemyHpBar.Tick()        —— 只做 1.5 s 停留，把目标转给 NativeEnemyInfoPanel
        └──► TargetDistanceTag.Tick() —— 只取 Dist 取整成「xx m」
```

阈值只有一对：`AimTargetDeg`（默认 8）/ `AimTargetRange`（默认 320），写在 `BepInEx\config\mmxr-tuning.json`。
两边的出现与消失永远同步，不再有「200–320 m 只有数字没有卡片」的夹层。

## 血条为什么看不见

`EnemyHpBar.Draw()` 里那套 IMGUI 小卡（名字 + 血条 + 血量数字 + 五项耐性）**从 `ddc8b48`（1.20.x，「不再回退旧 IMGUI 小信息卡」）起就没有调用方**了。
现在 `HudPlugin.OnGUI()` 只画 `TargetDistanceTag.Draw()`，代码注释也写着「敌人信息只走原版大面板，旧 IMGUI 小卡不再回退」。

所以「全部」档实际显示的是两份东西：

1. **原版信息面板副本**（`NativeEnemyInfoPanel`）：把 `ActionMenuInformation` 复制到 HUD 画布、禁用副本组件阻止其 `Start()`、手动 `Initialize(entity, brain)`，固定画在屏幕左上。口径与原版完全一致：効果五行耐性条 + 距離档（近/中/遠）+ 状態（敵対/非敵対）。
2. **头顶常驻距离**（`TargetDistanceTag`）：白字「188 m」，跟着敌人头顶走。

原版 `ActionMenuInformation` **本身就没有血条、没有血量数字**——它只有耐性、距离档、敌对状态。所以切换成原版面板后，血量条这个东西就整体消失了，`EnemyHpBar.Draw()` 里那段代码还在，但没人调。

## 要恢复血条的话，三个选项

| 做法 | 代价 |
| --- | --- |
| 重新调用 `EnemyHpBar.Draw()`（旧 IMGUI 小卡） | 与左上原版面板信息重复（耐性、距离档、状態各一份），当初就是为了去重才停画的 |
| 给 `NativeEnemyInfoPanel` 补一条血条 + 血量数字 | 要往原版面板的层级里插 UI，动的是原版 prefab 的排版，风险中等 |
| 只补「血量数字」一行到原版面板 | 改动最小，血条图形不做，只加 `e.Hp / e.HpMax` |

现状（1.20.116）：选了方案二，但没往原版层级里插 UI——用 IMGUI 在面板屏幕矩形上叠一条血条，画在面板底部空带里。

## 血条怎么叠上去的（1.20.116 定稿）

- 取矩形：`NativeEnemyInfoPanel.TryGetPanelScreenRect()` 拿 `Information02`（可见的那块 560×588）的 `GetWorldCorners` → `RectTransformUtility.WorldToScreenPoint(null, …)`，转成 GUI 口径（左上原点、y 向下）。**根对象只有 524×63，不能用。**
- 画：`HudPlugin.DrawPanelHpBar()`，每帧按面板矩形重算，跟着面板一起淡入淡出（`NativeEnemyInfoPanel.Alpha`）。
- 几何：`barW = w*470/560`、`barH = h*42/588`、`barX` 居中、`barY = y + h*537/588`。
- 空带实测：面板画布 531–585（耐性/状態栏下方、面板底边之上）；531 以上就压到「光束」那一行了。
- 样式：白条 + 暗红损失段 + 1px 暗外框，**不画血量数字**（数字会挤占光束行）。

## 选目标为什么有时一条都不出

`HudAimTarget` 默认按原版 `ActionMenuEnemy` 的口径做三重过滤：8° 锥角、320 m 平面距、`CharacterBrainBase.IsInsight`（从自己 `__CAMERA` 到目标 `__CAMERA` 打射线，只对 `FieldController.BlindEnemySightLayerMask` 生效）。

蚁类贴地/钻地时射线常年被判不通视，于是「清单里有敌人、小地图有红点，面板一条不出」。排查用 `aimsightgate`（`mmxr-tuning.json` 里 `"AimSightGate": 0`）可关掉这一层，只按锥角+距离选。

