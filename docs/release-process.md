# 发布流程

出包只有 CI。本机的 build 只为「改完进游戏验」，产物留在游戏目录，不打包、不上传。

## 本机：开发验证（产物不进包）

1. 改代码。
2. `python tools\mxxr.py build`，26 个 dll 全出。
3. 关游戏，`.\scripts\deploy.ps1 -Version <版本>` 覆盖 `BepInEx\plugins`（带三道守卫与构建指纹）。
4. 开游戏实机跑，确认改动生效。

本地 dll 的指纹是 `版本+本地 commit`，只在本机游戏目录里有意义，不对外。

## 发布：交给 CI

1. **升版本**：只改 `Directory.Build.props` 的 `<MxxrVersion>`，然后 `python tools\mxxr.py gen-version`（重写两个 `MxVersion.g.cs`）。
2. **提交**。
3. **预检**：`.\scripts\check-release.ps1 -SkipTag`。CI 也会跑同一支脚本，本地跑是为了不进 CI 就知道结果。
4. **打 tag**：`git tag v<ver> <commit>`，轻量 tag。
5. **推**：`git push origin main`、`git push origin v<ver>`。
6. **CI 跑完**：`plugins`（先预检，再编 27 个工程）→ `launcher` → `package`（跑 `pack.ps1` 组 zip + 建 draft Release）。
7. **下载 draft 的 zip 实机复验**：解压覆盖游戏根目录，跑一遍关键改动。CI 的 dll 与本地编的不是同一份二进制，验的必须是包里这批。
8. **publish**：Release 页面把 draft 点成发布。Nexus 用 `docs\release\NEXUS.bbcode.txt` 贴描述（说明与短描述见 `NEXUS.md`），传同一个 zip。

第 6 步之后到第 8 步之间，玩家看不到包——draft 只有仓库成员可见。

## 预检脚本

`.\scripts\check-release.ps1` 只读，不编译、不部署、不碰游戏进程，几秒出结果。CI 与本地跑的是同一支。

| 检查项 | 拦的是什么 |
| --- | --- |
| `Directory.Build.props` / 两个 `MxVersion.g.cs` | 升版只改一处、忘了 `gen-version` |
| `dist\MMXR Launcher.exe` 版本资源（CI 跳过） | 启动器还是上一版编的 |
| 已部署 dll 指纹 `版本+短sha`（CI 跳过） | 游戏里还是旧构建 |
| `pack.ps1` 总条数常数 vs 覆盖表实际条数 | **改覆盖表却忘了同步 `pack.ps1` 里的 470** |
| `pack.ps1` 分段常数 `@(0,9,9,18,141,141,152,18)` vs 实际分段 | 分段结构变了没同步 |
| 覆盖表格式白名单 | 新规则行不是 `pack` 认的两种格式 |
| HEAD 精确 tag（`-SkipTag` 跳过） | tag 没打或打错 commit |
| 工作区干净（`-AllowDirty` 跳过） | 包里混入未提交改动 |

CI 里这两项跳过是正常的：runner 没有游戏安装，也没有 `dist\MMXR Launcher.exe`；启动器版本由 `launcher` job 自己校验，dll 指纹由 `package` job 的 `pack.ps1` 逐件校验。

## 本地 pack 的定位

`scripts\pack.ps1` 保留，用于离线出包、应急和本地核对门禁——CI 的 `package` job 跑的就是它、同一套断言（覆盖表条数、dll 指纹、本机路径扫描、启动器版本）。它不是发布主路径，不再手动上传。

## 覆盖表的坑

`docs\release\mmxr_overrides.txt` 一改，`scripts\pack.ps1` 里三处硬编码必须同步：

- `if ($ovRules.Count -ne 470)` — 总条数
- `$ovExpect = @(0, 9, 9, 18, 141, 141, 152)` — 七段计数
- 日志里那句 `配置 OK：…（470 条；命中0/…）`

1.21.58 发布时漏同步过一次，CI 跑到 `package` 的第 8 步才报「应为 497 条，实际 488 条」。现在预检在 `plugins` 的最前面就会报。

## tag 不移动

tag 一旦推到远端就不 force 移动。已推才发现问题，按升版本重发处理（1.21.58 → 1.21.59）——Release 附件、draft、外部缓存、玩家手里的包都按 tag 回溯，移动 tag 会让这些指向漂移。1.21.58 曾连移两次，是事故不是范例。

## 换 BepInEx 版本

运行时版本只有一个事实源：仓库根的 `versions.json`（`bepinex` / `bepinex_series` / `bepinex_min` / `doorstop` / `release_asset`）。

1. 改 `versions.json` 里的数，别的文件都不要动补丁号。
2. 把新运行时替换进游戏目录（`winhttp.dll` + `BepInEx\core` 12 个 dll + `.doorstop_version`）。
3. 跑 `python tools\mxxr.py gen-docs`：三份 README 的版本表重生成，内部文档与第三方声明里的补丁号机械替换。
4. 跑 `python tools\mxxr.py guard`：G9 会挑出任何还写着旧补丁号的地方，也会拦下 CI 与 `pack.ps1` 里写死的版本。

`build.yml` 的下载 tag 与缓存 key、`pack.ps1` 的运行时断言都读这个文件，所以升版不需要再逐个搜。

## 产物

CI 产出 `MMXR-Modkit-<ver>.zip`（插件 26 dll + BepInEx 5.4.23.6 + Doorstop 4.6.0 + 启动器 + 文档 + 默认覆盖表配置）与同名 `.sha256`，挂在 `v<ver>` 的 draft Release 上。包内件由 `pack.ps1` 校验指纹与 tag 的短 sha 一致。
