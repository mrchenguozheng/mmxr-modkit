# CONTRIBUTING

改代码、构建、发版看这一份。玩家安装与功能说明在 [README.md](README.md)；用编码代理改仓库的，先让它读 [AGENTS.md](AGENTS.md)。

## 环境

| 需要 | 用途 |
|---|---|
| Windows 10/11 x64 | 构建与实机验证 |
| .NET 8 SDK 或更高 | 插件目标 `netstandard2.0`；`tools\StubGen` 是 `net8.0` |
| PowerShell 7 | 全部构建 / 部署 / 打包脚本 |
| Python 3 | `tools\mxxr.py`（清单守卫、文档同步、日志断言） |
| 正版 Steam 游戏 | 编译时取 `Assembly-CSharp` 与 Unity 模块；`verify.ps1` 要启动游戏 |
| git | 远端 `git@github.com:mrchenguozheng/mmxr-modkit.git` |

截图里的本机路径只是示例，脚本参数都有默认值，换机器改 `Directory.Build.props` 的 `GameDir` 一处即可。

## 仓库布局

```
src\                 插件源码，一个目录一个工程（详见 plugins.json）
  MMXR.Shared\       共享库：F1 面板、快捷键、日志、服务注册表、补丁账本
  _parked\           不投放的归档工程（不进清单、不编译）
refs\managed\        游戏程序集的签名桩（CI 编译用，不可运行）
tools\
  StubGen\           桩生成器（Mono.Cecil）
  gen-stubs.ps1      一键重建桩 + refs\MANIFEST.txt
  mxxr.py            清单守卫 / 文档同步 / 日志断言
  ahk2exe.lock.json  Ahk2Exe 与 AHK v2 的版本与 sha256 锁
  verify-rules.json  verify.ps1 的断言规则
scripts\             构建、部署、打包、验证脚本（见 scripts\README.md）
docs\                分析文档；docs\release\ 是发行文案
.github\workflows\   build.yml
```

## 构建与部署

```powershell
.\scripts\deploy.ps1 -Version x.y.z            # 正式件；x.y.z 换成要部署的批次号
.\scripts\deploy.ps1 -Version x.y.z -Dev       # 多带 DEV_AgentBridge / DEV_DebugMenuLoader
.\scripts\deploy.ps1 -Version x.y.z -DebugBuild # Debug 配置，MxLog.D 才输出
```

一次 `deploy` 做四件事：

1. 把 `Directory.Build.props` 的 `<MxxrVersion>` 改成本次版本号，再跑 `gen-version` 重写 `MxVersion.g.cs`（正式件与 Shared 都继承这个批次号，`[BepInPlugin]` 引用常量，不再逐个改文件）
2. 跑 `python tools\mxxr.py guard`，不过就停
3. 按清单顺序 `dotnet build`，打上 `InformationalVersion=<版本>+<短 sha>`
4. 拷 dll 到游戏的 `BepInEx\plugins`，清掉无前缀的旧名，未加 `-Dev` 时只提示开发件版本漂移、不覆盖

脚本里 `throw` 的三条硬约束（不是注释纪律）：

- `MMXR.Shared` 不许引用 `Assembly-CSharp.dll`、不许 `using Mm24f`，否则全部插件一起绑死到游戏版本
- 同一个 `HarmonyPatch` 目标不许出现在两个可投放插件里，否则两份前缀叠加、行为取决于 Harmony 顺序
- 开发件投放名与显示名必须带 `DEV_` 前缀，正式件不许带

## 验证

```powershell
.\scripts\verify.ps1                 # 版本默认取 Directory.Build.props 的 <MxxrVersion>
```

部署 → 启动游戏 → 断言 `Player.log` 与目录 → 截图，断言规则在 `tools\verify-rules.json`，人只看最后一行「通过 / 失败 N 条」。规则里也包含 `mxxr.py check-docs`，发行 README 的 dll 清单块与清单不同步同样算失败。

## 打包发布

```powershell
.\scripts\pack.ps1 -Version x.y.z    # x.y.z 换成 HEAD 上已打 tag 的批次号
```

包从部署目录出，不另拼一份 bin；自带运行时，玩家不需要装 BepInEx：

- `winhttp.dll`（UnityDoorstop 4.6.0 代理）、`.doorstop_version`
- `BepInEx\core` 的 12 个 dll
- 重生成的相对路径 `doorstop_config.ini`（`ignore_disable_switch = true`，Steam 启动也能注入）

出包前强校验：tag 精确指向 HEAD、`ProductVersion == 版本+sha`、包内无 `DEV_`、二进制双扫（ASCII / UTF-16）不含本机路径与 `bridge\cmd.txt`。产物是 `dist\MMXR-Modkit-<版本>.zip` 与同名 `.sha256`。

正式发布走 tag，一条命令：

```powershell
.\scripts\release.ps1 -Version x.y.z
```

依次做：改 `<MxxrVersion>` → `gen-version` → `gen-docs` → `guard` → 本机全量编译 → 提交 → 打 `vx.y.z` → 推 main 与 tag。推 tag 后 `build.yml` 用 tag 出完整 zip 并建 **draft** Release（附件 `MMXR-Modkit-<版本>.zip` 与 `.sha256`）；draft 玩家看不到，实机验证后在页面上点 publish 才算发布。`-NoPush` 只做到本地提交 + 打 tag，`-SkipBuild` 跳过本机编译。`x.y.z` 必须是 `CHANGELOG.md` 里已经写好条目的版本，否则脚本第一步就停下。

## 清单驱动

`plugins.json` 是唯一事实源：`deploy.ps1` / `pack.ps1` / `verify.ps1` 的 dll 清单、发行 README 的 dll 块都从它来。顺序即编译与投放顺序，共享库必须第一行。`kind`：`shared`（无 `[BepInPlugin]`）/ `core`（正式件）/ `dev`（投放名带 `DEV_`）。

新增一个插件：

1. `plugins.json` 加一行（`dir` / `assembly` / `deploy` / `kind` / `guid` / `display`）
2. `MMXR.Shared\MxId.cs` 加 guid 常量，代码里只引用常量，不写字面量
3. 建 `src\<目录>\<目录>.csproj`，`netstandard2.0`，引用 `BepInEx` / `0Harmony` / 需要的 Unity 模块，`ProjectReference` 指到 `MMXR.Shared`
4. 写 `[BepInPlugin(MxId.X, "显示名", MxVersion.Value)]`，显示名与清单逐字一致；版本不写死，统一走批次号
5. 补丁走 `MxPatches.PatchWhenReady` 账本；有用户可操作动作的 `MxHotkey.Register` / `RegisterCycle`，被动但可见的 `RegisterPassive`，纯补丁件只 `MxDeps.Provide`
6. `python tools\mxxr.py guard` → `deploy` → `verify` → `python tools\mxxr.py gen-docs`

下线插件：`plugins.json` 删行、目录挪进 `src\_parked\`、在 `docs\plugin-center-registry.md` 把该 guid 标「已停用」并保留。guid 永不复用。

`guard` 的检查项：

| 组 | 内容 |
|---|---|
| G1 | 清单自洽：`dir` / `deploy` / `guid` 不重复，目录与 csproj 存在，`assembly` = 目录名 + `.dll`，`DEV_` 前缀与 `kind` 对应，第一行是共享库 |
| G2 | 源码 `[BepInPlugin]` 的 guid / 显示名与清单逐字一致，版本参数必须是 `MxVersion.Value`，共享库不许有插件身份 |
| G3 | `src\` 下每个工程都登记了（漏登记 = 发布包漏件） |
| G4 | 有 `[HarmonyPatch]` 的插件必须走 `MxPatches`（`ledger_exempt` 可豁免，如 BootSkip） |
| G5 | 调了 `PatchAll` 却没有补丁类（空转） |
| G6 | 插件里不许出现自建重试与计时（`MxPatches.Retry` / `Stopwatch` / `_nextRetry`） |
| G7 | 批次号单一事实源：`Directory.Build.props` 的 `<MxxrVersion>`；正式件与 Shared 的 csproj 不许再写 `<Version>`，`[BepInPlugin]` 全走 `MxVersion.Value`，生成常量必须与 props 一致 |
| G8 | 两份发行 README 的 dll 清单块与清单同步 |

## CI

`.github/workflows/build.yml`，两个 job，都不建 Release：

- `plugins`：下载（或从缓存取）BepInEx 5.4.23.6 的 core 当引用，对着 `refs\managed` 的签名桩编译 `plugins.json` 里全部 27 个工程，收集 dll 成 artifact
- `launcher`：`scripts\build-launcher.ps1` 按 `tools\ahk2exe.lock.json` 编 `MMXR Launcher.exe`，自检版本资源与「无双扫到本机路径」

CI 出的 dll 没经过实机验证，所以不进 Release。

### 签名桩

`plugins.json` 里 27 个工程有 23 个在编译期直接引用 `Assembly-CSharp.dll`，其余引用 Unity 模块——都是原厂私有程序集。`tools\StubGen` 把它们剥成只含签名的引用程序集：方法体统一换成 `ldnull; throw`，删私有字段与私有方法，保留属性与事件的全部访问器，20 个文件从 6,228,480 B 缩到 2,762,240 B。

只在两种情况重建：游戏本体更新，或新增了 Unity 模块引用。

```powershell
.\tools\gen-stubs.ps1
```

脚本按各 csproj 的 `$(GameManaged)` 引用自动收集清单，重建后把源与桩的 SHA256、大小写进 `refs\MANIFEST.txt`。两条纪律：**桩只能当编译期引用，绝不进发布包，绝不部署到游戏目录**。

改 StubGen 时注意两个已经踩过的坑：① 属性访问器一旦从 `Methods` 移除，Cecil 懒解析 `PropertyDefinition.GetMethod` 返回 null，整条属性会在写回时消失（`TMP_FontAsset.characterTable` 丢过一次，14 个工程全红）；② `Unity.Postprocessing.Runtime.dll` 的自定义特性构造会让写回抛「declared in another module」，用 `--strip-attributes` 清特性解决。

CI 缓存两处：`ext/bepinex`（key 固定带 BepInEx 版本，命中时连 API 调用都省）与 `out/ahk2exe`（key 跟 lock 文件 hash 走）。缓存里只放校验过的 `Ahk2Exe.exe` 与 `v2\AutoHotkey64.exe`，不留整包与 zip。

## 设计约束

1. **运行时补丁，不替换托管程序集。** 不碰 `Assembly-CSharp.dll`，所有改动都是 Harmony 补丁，卸载即删 dll。
2. **共享库保持零游戏依赖。** `MMXR.Shared` 不引用 `Assembly-CSharp`，跨插件的类型只走 `object` 快照与 `MxService`。
3. **游戏动作读 Rewired。** `UnityEngine.Input.GetButton` 在本作里是死路径（`InputManager` 没有那些动作名）；要跟随游戏内改键与手柄，走 `ReInput.players.GetPlayer(0).GetButton(...)`。
4. **补丁挂载走账本，重试只由 Shared 驱动。** `MxPatches.PatchWhenReady` 记账，失败重试只由 `MxPatches.Tick` 推进；插件里不写自己的 `Update` 轮询。
5. **跨插件数据走 `MxService`。** 有消费者才跑、归零即停；快照只用一轮，不留长时间引用。
6. **临时诊断走 `MxLog.D`。** 标了 `[Conditional("DEBUG")]`，Release 编译时调用点整条消失，不用回头删代码。
7. **界面数字可热改。** 颜色在 `MxTheme`，行高 / 缩进 / 灵敏度等数字在 `mmxr-tuning.json`，下一次重建布局生效。
8. **F1 面板文案用繁体。** 游戏自带字体是静态子集、没有 ttf 可重烘，缺字会出方框；新文案先确认用字，实机截图验收。
9. **不写存档。** 插件对存档只读；需要改数值走 MasterData 覆盖，不碰 `save_data*`。

## 提交约定

- 一个可验证的改动一提交：插件行为变更 + 版本号 + `CHANGELOG.md` 条目一起提交，文档滞后不单独开提交
- 版本号只改 `Directory.Build.props` 的 `<MxxrVersion>`，再 `gen-version`；不手改单个 csproj 或源码里的特性
- 提交前至少跑一遍 `python tools\mxxr.py guard`；改到 `docs\release` 的 dll 块要 `gen-docs`
