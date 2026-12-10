# 发布流程

本地发布，tag 推上去只触发 CI 编译验证，正式包由本机 `pack.ps1` 产出、人工上传。

## 顺序

1. **升版本**：只改 `Directory.Build.props` 的 `<MxxrVersion>`，然后
   `python tools\mxxr.py gen-version`（重写两个 `MxVersion.g.cs`）。
2. **编译**：`python tools\mxxr.py build`，26 个 dll 全出。
3. **关游戏**：部署要覆盖 `BepInEx\plugins` 下的 dll，游戏在跑会占用文件。
4. **部署**：`.\scripts\deploy.ps1 -Version <ver>`，带三道守卫与构建指纹。
5. **编启动器**：`.\scripts\build-launcher.ps1 -Version <ver>`，
   产物 `dist\MMXR Launcher.exe` 的版本资源必须与本次版本一致，`pack.ps1` 会查这一项。
6. **预检**：`.\scripts\check-release.ps1`（见下）。
7. **打 tag**：`git tag v<ver> <commit>`，轻量 tag，与历史一致。
8. **打包**：`.\scripts\pack.ps1 -Version <ver> -SkipDeploy`，出 `dist\MMXR-Modkit-<ver>.zip` 与 SHA256。
9. **推送**：`git push origin main`、`git push origin v<ver>`。
10. **上传**：GitHub Release 附件 zip + sha256；Nexus 用 `docs\release\NEXUS.md` 模板。

第 6 步的意义是：第 9 步之前把所有静态检查做完，别让 CI 替本地发现问题。

## 预检脚本

`.\scripts\check-release.ps1` 只读，不编译、不部署、不下载、不碰游戏进程，几秒出结果。

| 检查项 | 拦的是什么 |
| --- | --- |
| `Directory.Build.props` / 两个 `MxVersion.g.cs` | 升版只改一处、忘了 `gen-version` |
| `dist\MMXR Launcher.exe` 版本资源 | 启动器还是上一版编的 |
| 已部署 dll 指纹 `版本+短sha` | 游戏里还是旧构建，`pack` 会因指纹不符停 |
| `pack.ps1` 总条数常数 vs 覆盖表实际条数 | **改覆盖表却忘了同步 `pack.ps1` 里的 488** |
| `pack.ps1` 分段常数 `@(0,9,9,18,141,141,152,18)` vs 实际分段 | 分段结构变化没同步 |
| 覆盖表格式白名单 | 新加的规则行不是 `pack` 认的两种格式 |
| HEAD 精确 tag（`-SkipTag` 可跳过） | tag 没打或打错 commit |
| 工作区干净（`-AllowDirty` 可跳过） | 包里混入未提交改动 |

还没打 tag 时用 `.\scripts\check-release.ps1 -SkipTag`；开发中自检加 `-AllowDirty`。

## 覆盖表的坑

`docs\release\mmxr_overrides.txt` 一改，`scripts\pack.ps1` 里三处硬编码必须同步：

- `if ($ovRules.Count -ne 488)` — 总条数
- `$ovExpect = @(0, 9, 9, 18, 141, 141, 152, 18)` — 八段计数
- 日志里那句 `配置 OK：…（488 条；命中0/…）`

1.21.58 发布时漏同步过一次，CI 跑到 step 8 才报「应为 497 条，实际 488 条」。预检现在会在本地先报。

## tag 不移动

tag 一旦推到远端就不 force 移动。已经推了才发现问题，按升版本重发处理（1.21.58 → 1.21.59），不要重写已发布的 tag——外部缓存、Release 附件、玩家手里的包都按 tag 回溯，移动 tag 会让这些指向漂移。

## 打包产物

`dist\MMXR-Modkit-<ver>.zip`，附带 SHA256。包内件来自**已验证的部署目录**（`-SkipDeploy` 时）或本次部署，`pack.ps1` 会校验 26 个 dll 的指纹与 tag 的短 sha 一致。
