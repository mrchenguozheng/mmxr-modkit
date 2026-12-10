# 迎击拦截取证：为什么「光束射出去了、导弹照炸」，以及当年修了什么

整理时间：2026-12-10
版本基线：1.21.57（HEAD `6ed43bd`），工作区有 4 处未提交改动
核对对象：`src\MMXR.Combat\TeamIntercept.cs`、覆盖表、`out\game-code\Assembly-CSharp.decompiled.cs`、`Player.log`

## 写法约定（为了不再靠回忆下结论）

- **实测**：本机跑过命令 / 读过文件，标注文件路径与行号，可复跑。
- **提交原文**：引自 git 提交说明，标提交号。
- **[推断]**：没有直接证据的推理，不当作结论用。
- 已被推翻的结论整段移入「已排除」，保留排除依据，避免以后重新捡起来。

## 一、现象（用户口径）

迎击时：飘字（INTERCEPT）出现 → 敌弹从远处飞来、时间完全够 → 迎击的光束**确实发射了** → 敌弹仍未被击落，照常结算伤害。

三个要素缺一不可，尤其第三条：不是「没有东西飞出去」，是「飞出去了但没起作用」。

## 二、原版拦截链（实测行号，`out\game-code\Assembly-CSharp.decompiled.cs`）

入口是 `TeamIntercept.cs` L390 与 L502，两者都还是原版调用，没被绕开：

```
390: brain.GetBrain().Intercept(bullet, w);
392: Show(bullet.transform.position);
502: brain.GetBrain().Intercept(bullet, weapon);
512: Show(bullet.transform.position);
```

`VehicleBrain.Intercept` L107529 → `InterceptCoroutine` L107534：

- L107536 入口检查 `!weapon.IsShotPossible()` → `yield break`
- L107546 `PrepareFxInfo(param, attackRangeParam, ..., actionInfo: **null**, ...)`
- L107550 阈值 = 初始距离 × 0.6
- L107551 `WaitUntil(... 距离 <= 阈值 ...)`，即敌弹飞到 60% 才发射
- L107554 `EmitIntercepter(key, target)`

`FxListenerBase.EmitBullet` L98799：

- L98803 `Emit(...)` 生成弹体 GameObject
- L98805 `InitBulletBehavior(...)` 绑定目标与弹道
- L98812 `BattleCalculator.Calculate(_myBattleBrain, referenceHelper.BattleBrain, info.actionInfo, ...)` ← **`actionInfo` 为 null，抛 NRE**
- L98813 `AddDamageStatement(damageStatement)` 与 L98816 `damageStatement.isMiss = false` 因异常**都没有执行**

`FX_BulletBehaviourBase`（L86210）：

- L86320 `public virtual void Intercepted()` ← **空方法**
- L86254 `IsAllMiss()`：遍历 `_damageStatements`，为空即返回 true

`FX_GuidedBulletBehaviour`（L86338）L86562 `override Intercepted()` → `Release()` + `Hit(intercepted: true)`
`FX_LaserBulletBehaviour`（L86612）**没有 override**，继承空实现。

## 三、因果链（这条链是本案的核心，每一步都可核对）

1. `InterceptCoroutine` 传 `actionInfo = null`（L107546）。
2. `EmitBullet` 先建弹体、再算伤害；`Calculate(null)` 在 L98812 抛 NRE。该日志共 17 条 NRE，其中 **14 条**堆栈完整落在 `DamageStatement..ctor ← BattleCalculator.Calculate ← EmitBullet ← EmitIntercepter ← InterceptCoroutine`（实测计数，见第七节命令 4）。弹体已存在并开始飞行。
3. 伤害语句一条也没加进去（L98813 未执行），`isMiss = false` 也没写上（L98816 未执行）。
4. 于是激光弹的 `IsAllMiss()`（L86254）遍历空集合 → **恒为 true**。
5. `Growing` 走 miss 分支（L86724 `if (!IsAllMiss())` 不进）：
   - L86732-86735 长度到位只做 `LostAndRelease()`；L86751 把 `_lostLifetime = _lifetime + 1f`；
   - L86736 `Physics.Raycast(..., SceneCollisions)` 问的是正前方场景碰撞，射向空中弹体**必然打空**，L86738 不进；
   - 只能等 L86740 `_lifetime > _lostLifetime`（**再过 1 秒真实时间**，`_lifetime` 由 `TimeManager.SystemTime.DeltaTime` 累加，L86663）才走 L86742 `Hit(..., miss: true, explosion: false)`。
6. `Hit` 末尾 L86777-86784 取 `Target.Object.GetComponent<FX_BulletBehaviourBase>()` 调 `Intercepted()`。**全表只有这一处调用点**，且取的是被拦那枚敌弹的组件，不是迎击器的。
7. 敌弹若为制导类（L86562 override）→ `Release + Hit(intercepted:true)` 自毁，拦截成立；若为非制导类（L86320 空实现）→ 调了也不消失；若敌弹在 1 秒内抵达 → 更早就已经结算了。
8. 迎击件若为制导型，则根本走不到第 6 步——它的 `Intercepted`（L86562-86569）只 `Release()` + 销毁自己，不触目标。

结论：**「光束发射了、导弹照炸」是三件事叠加的结果——NRE 把 `IsAllMiss` 钉成 true、命中出口只剩一条要等 1 秒的场景射线、敌弹自身 `Intercepted` 可能是空实现。** 其中第一条在当时是恒有项（协程固定传 `null`），后两条随迎击件与敌弹的弹种而变化。

## 四、当年修的是什么（这才是「修了就生效」的那次改动）

### 4.1 文件与版本

`src\MMXR.Combat\EnemyBulletIntercept.cs`（489 行）。1.21.22 已存在该文件（依据 `e522aeb` 提交说明原文：「1.21.22 曾用 `BulletClassTable`（332 条）+ `EnemyBulletIntercept`（强制改写 `interceptable`）…」）。`625919b`（2026-12-08 23:17）是它的定稿版本。

### 4.2 两个补丁，分工明确

`PatchBulletIntercepted` —— Prefix `FX_BulletBehaviourBase.Intercepted`（实测源码）：

```
命中时给弹体挂 InterceptKilled 标记 → 制导类 return true（走它自己的 Release + Hit(intercepted:true)）
→ 其余类型（光束、瞬中）UnityEngine.Object.Destroy(gameObject); return false
```

配套 `PatchBlockInterceptedDamage` —— Prefix `FX_BulletBehaviourBase.ApplyDamageStatements`：身上有 `InterceptKilled` 就不再应用伤害语句（防同一帧已排队的结算）。

`PatchLaserInterceptFallback` —— Prefix `FX_LaserBulletBehaviour.LostAndRelease`：目标 GameObject 上是弹体时**立刻** `victim.Intercepted()`，不等那 1 秒、不赌场景射线。

### 4.3 提交说明原文（`625919b`）

> 迎击掷骰成功、拦截器弹体也生成，敌弹仍照旧结算伤害。原因是 `FX_LaserBulletBehaviour.Growing` 在 `IsAllMiss()` 为真时（拦截器目标是弹体、伤害语句为空，恒为真）只做 `LostAndRelease` 后靠 `Physics.Raycast(SceneCollisions)` 触发 `Hit`，而那道射线问的是正前方有没有挡路的东西，射向空中弹体必然打空，`Hit` 末尾的 `Intercepted()` 永远调不到。
> 在 `LostAndRelease` 加 Prefix 兜底：目标 GameObject 上是弹体时直接判废。
> 实测同一波齐射 8/8 全部作废。

这段说明与第三节的链条一致，且给出了唯一一条实测数据：8/8。

## 五、现在这些补丁还在不在（实测）

`e522aeb`（2026-12-09 02:45，1.21.23 «删除弹型表与强制可迎击通道»）：

```
src/MMXR.Combat/EnemyBulletIntercept.cs | 489 -------------------------------- (整份删除)
src/MMXR.Combat/BulletClassTable.cs     | 441 ----------------------- (删除)
docs/intercept-bullet-criteria.md       | 190 -------- (删除)
src/MMXR.Combat/TeamIntercept.cs        |  63 +--- (删 EffectIdOf / 部分 Candidates / SelfOnly 判断)
```

删除理由（提交说明）：范围收回原版后，强制改写 `interceptable` + 332 条弹型表的组合已等价空转；且 `FX_Bullet_Hit_Immediately` 这类瞬中弹体不是 `FX_ImmediateHitBulletBehaviour`，Prefix 挡不住，会把「咬、撞击、俯冲、斩击」误标成可迎击。

实测现状：全仓 `src` 搜索 `LostAndRelease` → **0 命中**；当前 `src\MMXR.Combat` 只有 `CombatPlugin.cs`、`Core.cs`、`CritZeroFix.cs`、`SeVolley.cs`、`TeamIntercept.cs` 五个文件。

即：**1.21.23 之后，`PatchBulletIntercepted`、`PatchBlockInterceptedDamage`、`PatchLaserInterceptFallback` 三个都不在构建里。**

由此得到两条硬约束（实测行号，非推断）：

- **只有激光型迎击件有「让敌弹作废」这条通路**：全表仅一处调用 `Target.Object.GetComponent<FX_BulletBehaviourBase>().Intercepted()`，在 L86782，属于 `FX_LaserBulletBehaviour.Hit`。制导型迎击弹的 `Intercepted`（L86562-86569）只 `Release()` + 销毁自己（L86568），不触目标。
- **敌弹是否真的消失，取决于被拦敌弹自己的类型**：制导敌弹（`FX_GuidedBulletBehaviour`）L86562 会 `Release + Hit(intercepted: true)` 自毁；非制导敌弹（光束、瞬中）L86320 是空方法，调了也不消失。

即「拦成功」需要同时成立：迎击件是激光型 + 被拦敌弹是制导型。删掉补丁后，任一条件不满足就退回第三节的「光束射出去、导弹照炸」。

## 六、已排除的假设（附排除依据）

### 6.1 「NRE 不影响拦截，只是日志噪音」

已被第三节推翻：NRE 直接导致 `_damageStatements` 为空，而 `IsAllMiss()` 正是读这个集合，于是拦截弹被判成「全失」，命中判定从 L86728 的立即 `Hit(miss:false)` 退化成 L86736 的射线 + L86740 的 1 秒等待。**NRE 是因果链第一环，不是旁支。**

### 6.2 「弹仓门 `IsShotPossible` 导致迎击弹根本没发射」

不成立（对本案现象）：用户所述是光束**已经发射**。而且当前覆盖表第 2 段确实把 9 件迎击件统一 `_magazine | 0`（`docs\release\mmxr_overrides.txt` L10-18，实测）：

```
itemVehicleWeapon|_itemId|VWID_S_AT_PATRIOT|_magazine|0
…（共 9 行：PATRIOT / LASER_GORGON / BEAM_GUARDIAN / NOSE_DETECTOR / PHALANX_BREAKER ×3 / FLASH_INTERCEPT_MYTH / MACHINA_LIGHT_DISC）
```

`Magazine == 0` → `IsBulletInfinity` → `UseBullet()` 不扣弹 → `IsShotPossible()` 恒 true，弹仓门已被覆盖绕开。这条只能解释「迎击弹没发射」类的旧现象，不能解释「发射了没击落」。

### 6.3 「光束没打到，是飘字时序问题」

时序确实存在，但不是拦截失败的原因：`Show()` 在掷骰成功那一帧就调用（L392 / L512），而原版要等敌弹到 60%（L107550-107551）才发弹，发弹后还要走第三节那条失败路径。飘字早于击落是**结果**，不是**原因**。

### 6.4 「18 条敌方招式可迎击的覆盖是当前状态的一部分」

对不上：两份覆盖表（仓库 `docs\release\` 与游戏侧 `BepInEx\config\`）实测均 509 行，第 194 行仍是 `# ---- 6. 敌方攻击可迎击（18 种原本拦不了的招式）----`，其下 18 条 `enemyAct|...|_interceptable|true` 仍在。用户口径是「已改回原版」。属「主张」与「本机文件」冲突，未闭合，见第八节。

## 七、自查命令（可复跑，避免二次记忆）

```powershell
cd 'C:\My\Modding Projects\Metal Max Xeno Reborn Modding'

# 1. 补丁是否还在（期望 0 命中）
Select-String -Path 'src\*\*.cs' -Pattern 'LostAndRelease|PatchBulletIntercepted'

# 2. 当前是否仍走原版入口（期望 L390 / L502 两处 Intercept）
Select-String -Path 'src\MMXR.Combat\TeamIntercept.cs' -Pattern '\.Intercept\('

# 3. 覆盖表段结构（期望 509 行、第 194 行段标题、L10-18 九条 magazine 0）
(Get-Content 'docs\release\mmxr_overrides.txt').Count
Select-String -Path 'docs\release\mmxr_overrides.txt' -Pattern '_magazine\|0|enemyAct'

# 4. 日志里的 NRE 计数（实测：NRE 总数 17，其中 14 条堆栈含 EmitIntercepter）
(Select-String -Path 'C:\Users\mrche\AppData\LocalLow\KADOKAWA GAMES\METAL MAX Xeno Reborn\Player.log' -Pattern 'NullReferenceException').Count
(Select-String -Path 'C:\Users\mrche\AppData\LocalLow\KADOKAWA GAMES\METAL MAX Xeno Reborn\Player.log' -Pattern 'EmitIntercepter').Count

# 5. 当年那次修复的原文
git show 625919b --stat
git show 625919b --stat -- src/MMXR.Combat/EnemyBulletIntercept.cs
```

## 八、未闭合项

1. **补丁已删但现象是否复现**：1.21.23 删掉三个补丁后没有留下回归记录。按第五节的硬约束，需要两组对照才能判定：激光件 + 制导敌弹（应能自毁）、激光件 + 非制导敌弹（缺 `PatchBulletIntercepted` 时预计不消失）。用户口径的「现在能正确迎击」若来自前一组，与本文并不矛盾。
2. **覆盖表 18 条 `enemyAct`**：用户称已回原版，本机两份文件均仍在。需确认改动是否落在别的工作副本或分支。
3. **是否恢复补丁**：若确认光束型件在当前版本失效，恢复 `EnemyBulletIntercept.cs` 的三段补丁即可，但要注意 `e522aeb` 的删除理由（瞬中弹体误标可迎击）——恢复时应只取 `Intercepted` / `LostAndRelease` / `ApplyDamageStatements` 三段，不带 `interceptable` 强制改写与 332 条弹型表。
