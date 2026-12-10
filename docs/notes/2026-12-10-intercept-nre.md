# 迎击拦截取证：光束射出去了、导弹照炸

整理 2026-12-10 · 基线 1.21.57（HEAD `6ed43bd`）· 行号与命令均可复跑
依据：`src\MMXR.Combat\TeamIntercept.cs`、覆盖表、`out\game-code\Assembly-CSharp.decompiled.cs`、`Player.log`

## 结论

- 「光束发射了、导弹照炸」是三件事叠加：NRE 把 `IsAllMiss` 钉成 true、命中出口只剩一条等 1 秒的场景射线、敌弹的 `Intercepted` 可能是空实现。
- 当年修它的是 `EnemyBulletIntercept.cs`（489 行）的三个补丁，`625919b`（2026-12-08）定稿，提交自述实测同波齐射 8/8 作废。
- `e522aeb`（1.21.23）把该文件整份删除；现全仓 `src` 无补丁，能否拦住回到弹种组合。

## 现象

飘字出现 → 敌弹从远处飞来、时间充足 → 光束确实发射 → 敌弹未被击落，照常结算伤害。关键在「飞出去了但没起作用」，不是「没飞出去」。

## 机制链

1. `InterceptCoroutine` L107546 传 `actionInfo: null`；敌弹飞到 60% 才发拦截弹（L107550-551）。
2. `EmitBullet` L98803 建弹体、L98805 绑弹道、L98812 `Calculate(null)` 抛 NRE。当晚日志（21:52 轮转出的 `Player-prev.log`，398,588 B）NRE 共 19 条，其中 14 条堆栈落在 `DamageStatement..ctor ← EmitIntercepter ← InterceptCoroutine`。L98813 `AddDamageStatement` 与 L98816 `isMiss=false` 均未执行。
3. 伤害语句为空 → `IsAllMiss()`（L86254）恒 true → `Growing` 走 miss 分支（L86724）。
4. 长度到位只 `LostAndRelease`（L86732-35），`_lostLifetime = _lifetime + 1f`（L86751）；场景射线 L86736 射向空中弹体必打空。
5. 只能等 1 秒（L86740，`_lifetime` 按 `SystemTime` 累加 L86663）走 L86742，末尾 L86782 调敌弹的 `Intercepted()`。**全表仅此一处调用点。**
6. 敌弹制导（L86562）→ 自毁；非制导（L86320 空方法）→ 不消失。迎击件为制导型时只销毁自己（L86568），走不到第 5 步。

## 当年的修复（`EnemyBulletIntercept.cs`，1.21.22 起）

- `PatchBulletIntercepted`：Prefix 基类 `Intercepted`，非制导弹体直接 `Destroy` + `return false`，制导 `return true`。
- `PatchBlockInterceptedDamage`：Prefix `ApplyDamageStatements`，带 `InterceptKilled` 标记就不再结算。
- `PatchLaserInterceptFallback`：Prefix `Laser LostAndRelease`，目标是弹体时立刻 `victim.Intercepted()`，不等 1 秒、不赌射线。

## 现状

`e522aeb` 删除 `EnemyBulletIntercept.cs`（489 行）、`BulletClassTable.cs`（441 行）与 `intercept-bullet-criteria.md`，理由是范围收回原版后强制 `interceptable` 已空转、且瞬中弹体会被误标可迎击。

实测：`src` 搜 `LostAndRelease` 为 0 命中，`src\MMXR.Combat` 只剩 5 个 `.cs`。两条硬约束：

- 只有激光型迎击件有 L86782 这条「让敌弹作废」的通路；
- 敌弹是否真消失，取决于敌弹自身是否为制导类。

## 已排除

- **NRE 只是噪音**：不成立，它是因果首环（见机制链第 2-3 步）。
- **弹仓门 `IsShotPossible`**：不成立。9 件迎击件已统一 `_magazine|0`（覆盖表 L10-18），弹仓门被绕开；且现象里光束已经发射。
- **飘字时序导致没击落**：是结果不是原因。`Show()` 在掷骰当帧（L392/L512），发弹在敌弹 60% 处。
- **18 条 `enemyAct` 已回原版**：本机两份覆盖表均 509 行、第 194 行段落在、18 条仍在；与你口径冲突，见未闭合。

## 自查

```powershell
$r='C:\My\Modding Projects\Metal Max Xeno Reborn Modding'
Select-String -Path "$r\src\*\*.cs" -Pattern 'LostAndRelease|PatchBulletIntercepted'        # 期望 0
Select-String -Path "$r\src\MMXR.Combat\TeamIntercept.cs" -Pattern '\.Intercept\('           # 期望 L390/L502
Select-String -Path "$r\docs\release\mmxr_overrides.txt" -Pattern '_magazine\|0|enemyAct'    # 期望 9 / 18
Select-String -Path 'C:\Users\mrche\AppData\LocalLow\KADOKAWA GAMES\METAL MAX Xeno Reborn\Player-prev.log' -Pattern 'NullReferenceException|EmitIntercepter'  # 期望 19 / 14；当前 Player.log 已被新会话覆盖
git -C $r show 625919b --stat
```

## 未闭合

1. 删补丁后没有回归记录。需两组对照：激光件 + 制导敌弹（应自毁）、激光件 + 非制导敌弹（缺 `PatchBulletIntercepted` 预计不消失）。
2. 18 条 `enemyAct` 与你「已改回原版」的说法冲突，需确认改动落在哪份副本。
3. 若恢复补丁，只取 `Intercepted` / `LostAndRelease` / `ApplyDamageStatements` 三段，不带 `interceptable` 强制改写与 332 条弹型表。
