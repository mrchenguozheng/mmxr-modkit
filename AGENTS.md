# AGENTS.md

给在本仓库里工作的编码代理（Codex / Cursor / Claude Code 等）。人看的流程在 [CONTRIBUTING.md](CONTRIBUTING.md)。

## 这是什么

`METAL MAX Xeno Reborn`（Unity 2019.3.10f1 / Mono）的 BepInEx 5 插件仓库：24 个运行时 Harmony 补丁插件 + 1 个共享库 `MMXR.Shared`。游戏本体程序集不入库，编译期靠 `refs\managed\` 的签名桩（只含签名，不可运行）。

仓库里还有分析脚本、存档工具和发行文案，但不是本仓库的主产物。

## 先决条件

- Windows x64、PowerShell 7、.NET 8 SDK、Python 3
- 游戏安装路径只在 `Directory.Build.props` 的 `GameDir` 写一次，换机器改这一处
- 不要在 Linux / macOS 上构建：脚本是 PowerShell，路径是 Windows 风格

## 三条命令

```powershell
python tools\mxxr.py bump --version <x.y.z> --msg "<说明>"   # 升版闭环：写批次号 → gen-version → 守卫 → 编译 → 部署 → dll 校验
.\scripts\verify.ps1 -Version <x.y.z>   # 启动游戏，断言日志与目录，截图，最后一行给结论
.\scripts\pack.ps1 -Version <x.y.z>     # 出发布包（自带 BepInEx 运行时与注入代理）
```

`bump` 勾 `--commit --tag --push` 时顺带走提交与推送；只想改号不发布就加 `--no-deploy`。

单独核对投放目录（逐件批次号、旧版本残留）：

```powershell
python tools\mxxr.py dllver [--dev]
```

`deploy.ps1` 仍可单独用（只做编译投放、不改批次号）；工具清单见 `tools\README.md`。

只改文档时不必跑这三条，但必须跑：

```powershell
python tools\mxxr.py guard
```

没有游戏安装时，最低限度是 guard 加一次干净环境编译（新克隆先跑 `.\scripts\fetch-stubs.ps1` 取回签名桩，桩不入库）：

```powershell
dotnet build src\MMXR.Hud\MMXR.Hud.csproj -c Release -p:GameManaged=refs\managed -p:BepInExCore=<BepInEx 5.4.23.6 的 core 目录>
```

## 改代码前必须知道

1. **`plugins.json` 是唯一清单。** 新增或删除插件先改它；顺序就是编译与投放顺序，`MMXR.Shared` 必须第一行。
2. **`MMXR.Shared` 不许引用 `Assembly-CSharp`、不许 `using Mm24f`。** 一旦引用，全部插件一起绑死到游戏版本。
3. **补丁必须走 `MxPatches.PatchWhenReady` 账本。** 插件里不写自己的重试与 `Stopwatch` 节流，这些只能留在 Shared。
4. **游戏动作读 Rewired。** `UnityEngine.Input.GetButton` 在本作里是死路径，只有临时验证才用 `GetKey`。
5. **运行时补丁，不替换托管程序集，不写存档。** 不碰 `Assembly-CSharp.dll`，不写 `save_data*`。
6. **临时诊断用 `MxLog.D`。** 它带 `[Conditional("DEBUG")]`，Release 里调用点会整条消失，不用回头删。

## 查代码的标准路径（别逐类 ilspycmd）

游戏原版代码已全量反编译成单文件 `out\game-code\Assembly-CSharp.decompiled.cs`（约 21.8 万行）。回答「原版怎么算」「这行为改没改」按这个顺序，三步就能落到具体行：

1. `docs\patch-map.md` —— grep 类型或方法名。**表里有，就说明插件改过，不能按原版答。**
2. `out\code-index.md` —— grep 类型全名，拿行号（2781 条类型/命名空间；本地生成，不入库）。
3. `Read` 上面那个单文件的对应行号。

插件侧已有成文结论在 `docs\plugin-effects.md` 和各模块文档（`forge-rarity.md`、`intercept.md`、`party-vehicle.md` 等），先读再翻代码。

一键同时搜游戏代码、插件源码、文档：

```powershell
python tools\mxxr.py where WeaponCustomMenu
```

（`.\scripts\find.ps1 -Q <词>` 是同一能力的 PowerShell 版，保留兼容。）

看日志只看插件相关行：

```powershell
python tools\mxxr.py logtail --lines 40
```

两份索引由脚本生成：`docs\patch-map.md` 入库（只有方法名）；`out\code-index.md` 与全量反编译同源，按版权规避只留本地。改完源码重跑：

```powershell
python tools\gen-index.py
```

`out\` 不入库，新克隆里没有全量反编译时按下面重生成（ilspycmd 不带 `-o` 才是写 stdout 单文件）：

```powershell
ilspycmd "C:\My\steamapps\common\Metal Max Xeno Reborn\METAL MAX Xeno Reborn_Data\Managed\Assembly-CSharp.dll" > out\game-code\Assembly-CSharp.decompiled.cs
```

`out\decompile2` ~ `out\decompile26`、`out\_scratch` 都是早期或临时产物，只当历史，不要再往那里加东西，也不要拿去引用：**唯一权威副本是 `out\game-code\Assembly-CSharp.decompiled.cs`**。文档里若还见到带 decompile-all 字样的旧文件名，一律改指这一份。

## 文档块是生成的

根 `README.md` 与 `docs\release\README.zh-CN.md` 里有两类标记块：

- `<!-- dll-list:begin -->`：dll 清单，来自 `plugins.json`
- `<!-- hotkey-table:begin -->`：快捷键表，来自源码里的 `MxHotkey.Register*`

改完跑 `python tools\mxxr.py gen-docs` 重写，**不要手改块内内容**；`guard` 的 G8 会比对，手改必 FAIL。英文说明与 NEXUS 不放键位表，只指到 F1 面板。

## 键位只有一个事实源

键位、档位名、Ctrl 修饰、`SetAlways` 分层都写在 `MxHotkey.Register` / `RegisterCycle` 的调用点上，F1 面板显示的就是这些值。

- 要改玩家看到的名字，改调用点的 `label`，再 `gen-docs`
- **不要**在 README、注释、发行文案里另写一套键位
- 档位名如果是 `string[] ModeNames` 这类常量，改常量即可
- `#if MMXR_DEVTOOLS` 里的注册不会进正式包的表格

## 常见的坑

- 加了工程没登记 `plugins.json` → G3 FAIL（发布包会漏件）
- 改了源码里的版本字面量或 csproj 的 `<Version>` → G7 FAIL；版本只在 `Directory.Build.props` 的 `<MxxrVersion>` 改，再跑 `python tools\mxxr.py gen-version`
- 忘了跑 `gen-version` / `gen-docs` → G7 或 G8 FAIL（生成文件与文档版本串没跟上）
- 新增 Unity 模块引用没重建桩 → CI 编不过，跑 `.\tools\gen-stubs.ps1`（它末尾会自动重打 `dist\refs-stubs.zip`，桩包要跟着传到 release tag `refs-v1`，否则 CI 取到的还是旧桩）
- 桩改了但 `refs\stubs.zip.sha256` 没更新 → CI 的 `check-stubs.ps1` 在下载那步就报哈希不符
- 把 `refs\managed` 的桩打进包或部署到游戏 → 必须避免，桩只用于编译
- PowerShell 没有 heredoc：提交信息先 `Write` 到文件，再 `git commit -F <file>`
- 整文件重写会动行尾：仓库存 LF、工作区检出 CRLF，优先用局部编辑

## 提交

- 一个可验证的改动一提交；插件行为 + `CHANGELOG.md` 一起。版本号不跟着功能提交走，只在发版时由 `release.ps1` 统一改
- 提交信息：第一行 `<模块>：<做了什么>`，正文列要点
- 推送前确认分支与 tag 状态；不要自行 force push 或改写已有 tag

历史重写过一次（2026-12-09，`git filter-repo` 剔除 `docs\assembly-types.txt` 与 `docs\code-index.md`），全部提交 sha 已变更，旧克隆不能 `pull`，只能重新克隆。重写前的全量备份在仓库外 `..\_mmxr-before-filter-20261209.bundle`，不入库。`refs\managed\Assembly-CSharp.dll` 签名桩按需保留，不在此列。

## 不要做

- 不要修改或删除游戏目录里的原文件（`BepInEx\plugins` 里本包自己的 dll 除外）
- 不要碰存档 `save_data*`
- 不要提交 `bin/`、`obj/`、`out/`、`keys/`
- 不要为了让守卫通过而改守卫规则
