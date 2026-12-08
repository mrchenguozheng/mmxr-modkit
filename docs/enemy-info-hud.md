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

## 抗性条：原版有，但画不出来

面板里的 `Information02/Resist`（330×208）本来就是五根属性条，对应火 / 电 / 音 / 冷 / 光束，每根有图标、填充条、文字框。原版 `ActionMenuInformation.SetGaugeFill` 有两个毛病：

- 把抗性 `Clamp` 到 `[-100, 0]`，正抗性（抵抗、吸收）一律压成 0 → 条是空的；
- `_gaugeTextStrong / _gaugeTextWeak` 两个数组从来没被赋过 `text` → 条上没有任何数字。

结果就是「抗性 150 的怪」和「抗性 0 的怪」在面板上长得一模一样。

### 现做法（`src\MMXR.Hud\ResistGaugeFix.cs`）

`SetGaugeFill` Postfix 原样跑完之后重画，不动 prefab、不动布局：

- 条的 `fillAmount = clamp01(|抗性| / 100)`，长度表示强度
- **不用颜色承载信息**，全部统一成原版常态色
- 文字写成「属性字 + 类别字 + 数值」：

| 抗性 | 文字 | 含义 |
| --- | --- | --- |
| ≥ 100 | `火吸150` | 吸收，伤害转回血 |
| 1~99 | `火抗30` | 减伤 |
| ≤ -1 | `火弱-45` | 易伤，伤害放大 |
| 0 | 空 | 无修正，不写字 |

属性字由 `_gaugeBlue` 数组下标反查（0=火、1=电、2=音、3=冷、4=光），不另维护映射表。

### 物理抗性单独一行

物理不在原版五根条里，但在 `Information02/Resist` 最后一行下面克隆第 5 根的文字框挂一行，格式同上（`物吸100` / `物抗50` / `物弱-45`，0 时空着）。

行距**不写死像素**：取第 4 根与第 5 根的世界坐标差，克隆行再挪同样一段。这个差值含 `CanvasScaler` 的当前缩放，1920×1080、2560×1440、21:9 都是同一段相对距离，换分辨率不会错行。

状态格（`Information02/Status`）保持原样，只显示「敵對 / 非敵對」。

### 实测布局（日志 `面板结构` 输出）

```text
Information02  560×588  anchor 0.5,0.5
  Text_Name      pos   0, 168  460× 48
  Text_Description pos 0,  78  460×128
  Resist         pos -86, -90 330×208
  Distance       pos 167, -40 140×104
  Status         pos 167,-132 140×104
```

根对象本身只有 524×63，子节点是溢出画的，定位要拿 `Information02` 当基准。

### 踩过的坑

- **属性字只拼一次**：`Tag()` 返回值本身已含「物」，外层再拼一次就成了「物物无」。现在 `Tag()` 只返回类别字，拼接统一在外层做。
- **不要用颜色承载信息**：条的颜色只表示填充长度，文字才是判据；同一段文字在低分辨率下缩到 8 px 仍然要能读。
- **行距不要写像素**：`RowHeight = 41.6` 是按 1920×1080 量出来的，换分辨率就错行。改用相邻两根条的世界坐标差，`CanvasScaler` 的缩放已经含在差值里。

