# BepInEx 接入笔记

## 版本与机制

- BepInEx 5.4.23.2 x64（Mono 版，非 IL2CPP），包在 `out\BepInEx_win_x64_5.4.23.2.zip`
- 注入链路：`version.dll`（doorstop 4.3.0 代理，自编）→ 读 `doorstop_config.ini` → 加载 `BepInEx\core\BepInEx.Preloader.dll` → 写 `BepInEx\LogOutput.log`
- 游戏 Unity 2019.3.10f1 + Mono，`Supports SRE: False`（插件里不能用 Reflection.Emit 动态造类型）

## Steam 启动注入（2026-11-28 定位并解决）

长期现象：从 Steam 库点开始游戏（`steam.exe -applaunch 1637230`）时 BepInEx 完全不初始化——`LogOutput.log` 不生成、插件不加载，但进程模块里确实能看到代理 DLL。手动 `Start-Process` 直接启动 exe 则一切正常。

排查中逐一排除的变量：启动路径（Junction 侧 / 真实侧）、工作目录（设成 `C:\Windows`）、`SteamAppId` / `SteamGameId` / `SteamClientLaunch` / `SteamOverlayGameId` 环境变量、`target_assembly` 相对与绝对两种写法、进程模块清单差异（两边实质一致，代理都先进了进程）。全部排除后仍失败，说明问题不在加载顺序。

**根因**：doorstop 4.3 的 `init_env_vars()` 读环境变量 `DOORSTOP_DISABLE`，变量存在就把 `config.enabled` 置 FALSE 直接退出：

```
DOORSTOP_DISABLE is set! Disabling Doorstop!
Doorstop disabled!
```

这个变量只出现在 Steam 拉起的子进程环境里，用户级与系统级环境变量中都没有，属于运行时注入，来源未定位。

**修法**：`doorstop_config.ini` 改一行

```ini
ignore_disable_switch = true
```

**代理名换成 `version.dll`**：doorstop 4.3 的 `src/windows/proxy/proxylist.txt` 同时含 version 的 18 个符号与 winhttp 的 64 个，同一份产物改名即可用。`version.dll` 由 exe 静态导入，加载序号 16，比 winhttp（28）更早，也早于 `gameoverlayrenderer64.dll`（36）和 `steamclient64.dll`（41）。原 `winhttp.dll` 已改名 `winhttp.dll.old` 停用。

改完实测（Steam 直接启动）：`LogOutput.log` 67810 字节、4 个插件全加载、0~7 秒连拍无 KADOKAWA / 24frame 任何一帧、`title overlay created under TitleMain` 正常出现。

旧的绕法（设 `SteamAppId` / `SteamGameId` 后从真实路径 `Start-Process`）仍然可用，但已不必要。

### 自己编一份带日志的代理

doorstop 4.3.0 源码在 `tools\UnityDoorstop`。构建：`tools\xmake\xmake.exe f -a x64 --include_logging=y`，然后 `tools\xmake\xmake.exe -y`，产物 `build\windows\x64\release\doorstop.dll`。

`--include_logging=y` 版本会往**当前工作目录**写 `doorstop_<tickcount>.log`，逐项打印 config 与失败原因。官方那个 `winhttp.dll` 是关日志编译的，所以此前完全看不到内部状态——这是定位这类「代理已加载但没生效」问题的唯一第一手证据。

**副作用：日志会越攒越多，且没有上限。** 每注入一次就多一份 `doorstop_<开机毫秒数十六进制>.log`（约 1.4–2.6 KB），既不做轮转也不做保留——源码里 `src/windows/logger.h` 只有 `#if VERBOSE` 的 `CreateFile(..., CREATE_ALWAYS)`，没有任何清理逻辑；`VERBOSE` 是编译期开关，`doorstop_config.ini` 里没有对应选项。本机 2026-11-28 至 12-02 四天攒了 952 份、1.8 MB，其中大量停在 `Hooks installed`（进程注入后即退出，多为重复拉起/单实例互踢/启动中途被杀）。

清理：`BepInEx\plugins\clean-doorstop-logs.ps1`（源文件 `scripts\clean-doorstop-logs.ps1`，由 `deploy.ps1` 每次部署时顺带投放并执行一次）。默认删 1 天前的、但无论如何保留最新 20 份；支持 `-KeepDays 0`（只留最新 20 份）、`-KeepNew N`、`-WhatIf` 预演、`-GameDir` 指定目录。脚本按自身位置自动认「上两级 = 游戏根目录」，放在 plugins 里可直接跑，删除只影响这一份注入记录，不影响 BepInEx 与插件加载。


## 已排除的无效方向

- `winhttp.dll` 文件损坏：SHA256 与官方包一致（`D3B62F4C9C3E2196EF82603C52D6B98C043A0D6C125C081FD33D7CA3798B41B8`）
- `BepInEx\core` 缺文件：18 个文件齐全，Preloader / BepInEx / 0Harmony 都在
- 杀软拦截：Defender 实时保护本来就是关的，威胁记录为空，Smart App Control 状态 0
- Junction 结构：`C:\Program Files (x86)\Steam\steamapps` 是 Junction → `C:\My\steamapps`，`C:\My\steamapps` 本身不是 reparse point
- 路径解析：把 `target_assembly` 改成绝对路径无效
- Steam 未登录（`PersonaName = anonymous`）不是根因，关闭 Steam 后直接从真实路径启动也会被转交

## 插件开发

- 目标框架 `netstandard2.0`，引用 `BepInEx\core\BepInEx.dll`、`Assembly-CSharp.dll`、`UnityEngine.dll`、`UnityEngine.CoreModule.dll`，全部 `<Private>false</Private>`
- 编译：`dotnet build -c Release`，把 `bin\Release\<Name>.dll` 丢进 `BepInEx\plugins\`
- 日志写 `BepInEx\LogOutput.log`；`Chainloader startup complete` 之后的 `[Info :<插件名>]` 才是插件自己的输出

## 现有插件

| 插件 | 源码 | 作用 |
|---|---|---|
| MasterOverrides | `src\MasterOverrides` | 按 `BepInEx\config\mmxr_overrides.txt` 改表，规则 `表名\|id字段\|匹配值\|目标字段\|新值` |
| DebugMenuLoader | `src\DebugMenuLoader` | F1 手动开关 `DebugSystemMenu`，父链激活 + 同级压制 + 方向键接管 |
| BootSkip | `src\BootSkip` | **正式件**（`BootSkip.dll`，显示名 `MMXR 开机跳过`）：跳过公司 Logo，纯 Harmony 补丁——`CompanyLogo.Start` 前缀里把静态 `_end` 置 true、关掉宿主、不启动 `Exec` 协程。不轮询、不逐帧反射 |

`HudClick` 已退役（`AgentBridge` 的 `click` 命令取代了它）；`MasterDataDumper`、`TextOverride`、`DebugMenuProbe`、`PvShell`、`DebugBoard` 都不进游戏，源码留着当参考。`plugins.disabled\` 已清空。

## 开发件与正式投放分开

`scripts\deploy.ps1` 默认投 15 个核心件（`MMXR.Shared` + 14 个插件，含 `BootSkip.dll`，版本钉 1.18.x）。开发件只剩两个，强制 `DEV_` 前缀（文件名与 `[BepInPlugin]` 显示名同一串），只有加 `-Dev` 才编译并投放；部署时无条件清掉无前缀旧名，避免两版同时加载：

| 开发件 | 为什么留 |
|---|---|
| `DEV_AgentBridge` | 进程内控制通道（`127.0.0.1:7391`，`bridge\cmd.txt` 写命令）。游戏窗口被 UIPI 保护，外部 `PostMessage` / `SendInput` 全部无效，截图与点击只能走它 |
| `DEV_DebugMenuLoader` | `DEV_AgentBridge` 的 `debugmenu <面板>` 靠反射调 `Loader.Toggle`，缺了它 bridge 一半命令失效 |

`BootSkip` 不在开发件里：它被转成正式件（开机跳 Logo 对所有人都是纯收益）。`DEV_BootSkip` 已退役，部署会删掉它——同 guid 的 dll 同时加载会起两个实例、打两遍补丁。

前缀由守卫③强制：开发件显示名/文件名缺 `DEV_` 就 `throw`，核心件带了也 `throw`；`verify.ps1` 另外把无前缀旧名与 `DEV_BootSkip.dll` 的残留判为失败。

## 构建配置与三道守卫

路径只在 `Directory.Build.props` 写一次：`GameDir`（游戏根）、`BepInExCore`、`GameManaged`。各 csproj 只写自己额外需要的程序集，插件之间引用 `MMXR.Shared` 一律用 `ProjectReference`（不再是 `bin\Release\MMXR.Shared.dll` 的 dll 引用，避免拿到旧共享库）。

`deploy.ps1` 在编译**之前**跑三道守卫，命中就 `throw`：

1. **补丁目标唯一性**：扫描所有可投放插件源码里的 `[HarmonyPatch(typeof(X), "Y")]`，拼接 `类型#方法#参数表`，同一个签名出现在两个插件里即失败。这条防的是「旧合并树被误加回清单」，当前扫描 21 个目标、0 冲突。同一插件内多个类打同一目标是合法用法（HUD 两份小地图补丁就是），不算冲突。
2. **共享库边界**：`MMXR.Shared.csproj` 出现 `<Reference Include="Assembly-CSharp">`，或 Shared 的 `.cs` 里出现 `using Mm24f`，即失败。
3. **开发件前缀**：开发件的 `[BepInPlugin]` 显示名与投放文件名都必须以 `DEV_` 开头；核心件带了 `DEV_` 也失败。

部署同时写构建指纹：每次 `dotnet build` 带 `-p:InformationalVersion=<版本>+<git 短 sha>`，启动日志里是 `共享库 MMXR.Shared 1.18.19（构建 1.18.19+xxxxxxx）`。没有 `（构建 …）` 就是手编的 dll。

`scripts\verify.ps1` 是验收入口：停游戏 → 部署 → 启动 → 轮询 bridge `scene` 到 `title_bg` → 断言日志（插件数与「插件 已声明：」行数自洽、依赖 0 不满足、服务启用数、构建指纹、无服务断言告警、无白名单外异常）→ 检查 25 个 dll 在位（23 核心件 + 2 开发件）→ 截图 `bridge\shots\verify.png`，最后一行给「通过 / 失败 N 条」。插件数不写死：加插件只需在 registry 登记一行，脚本跟着日志自洽。

## 归档

`src\_parked\` 放不投放的工程，`archive-2026-12-02\` 是这一轮的：`MMXR.Vehicle`（1.17.1 旧合并树）、`MMXR.Battle`（警戒抑制，未投放）、`KeyPanel`、`MasterDataDumper`、`HudClick`、`DebugBoard`、`PvShell`、`TextOverride`、`DebugMenuProbe`。判断标准只有一条：`src\` 根下每个目录要么在 `deploy.ps1` 的清单里，要么在 `_parked\`。归档后 `src\` 正好 17 个目录 = 15 核心（含 BootSkip）+ 2 开发。

## 公开发布（Nexus + GitHub Release）

- `scripts\pack.ps1 -Version X`：发布包唯一入口。前置是 HEAD 已打精确 tag `vX` 且工作区干净；它复用已验证的部署目录取 15 个 dll，强校验「数量 15 / 无 `DEV_` / `ProductVersion == X+<sha>` / 二进制里无 `C:\My\` 与 `bridge\cmd.txt`」，产出 `dist\MMXR-X.zip` + `.sha256`。
- 发布文案在 `docs\release\`：`README.en.md` / `README.zh-CN.md`（包内改名 `README.md`）、`LICENSE`、`NEXUS.md`、`icon.png`。
- **`[BepInDependency("BepInEx", "5.4.0")]` 在 BepInEx 5 上是死路**：依赖表只查已加载插件，核心不在表里 → 全部插件被判缺依赖、直接 `Could not load`（1.19.0 实机 23 条）。BepInEx 版本改用运行期自报（`MxDeps.BepInExVersion`，取 `BepInEx.dll` 程序集版本），别再加回去。
- 空配置首跑实测：删掉 `config\mmxr*` 后启动，仅 `mmxr-aggro.json` / `mmxr-tuning.json` 自动重建，除既有 `LOOT 补丁暂挂` 外零 Error。

## 改表要用的关键路径

- `Mm24f.Core.MasterManager` 静态单例 → `_xxx` 私有字段（如 `_messageText`、`_enemy`）
- 表对象 = `Mm24f.Master.MmXxx`（ScriptableObject 子类），数据在泛型基类 `MasterTable<T>` 的私有字段 `_list` 里
- 表里还有 `_useItemSkills`、`_useSkillAiPatterns`、`_species` 这类配置数组，别和数据行搞混
- 文本行结构：`_msgId` + `_texts`（4 元素，`[日文, 英文, 繁体中文, 韩文]`）
- `messageText` 对象上挂着 `<Interface>k__BackingField`（延迟初始化的字典），如果改 `_list` 不生效，改动就得打到那个字典上
