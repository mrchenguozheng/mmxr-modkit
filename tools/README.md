# tools

按用途分组。**能用 `mxxr.py` 的先用它**，其余脚本是历史路径或特定场景，不要新写重复的。

## 协议与守卫（最常用）

| 文件 | 用途 |
|---|---|
| `mxxr.py` | 清单/版本/文档/日志的唯一入口：`guard`、`gen-version`、`gen-docs`、`check-docs`、`check-log`、`parts`、`build`、`bump`、`dllver`、`where`、`logtail` |

```powershell
python tools\mxxr.py bump --version 1.21.32 --msg "改动说明" --commit --tag --push
python tools\mxxr.py dllver            # 投放目录逐件核对批次号与旧版本残留
python tools\mxxr.py where MmEnemyAct  # 反编译 / 插件源码 / 文档三处一起搜
python tools\mxxr.py logtail --lines 40
```

- `bump` 内部按顺序做：写 `Directory.Build.props` 的 `<MxxrVersion>` → `gen-version` → `scripts\deploy.ps1`（守卫 + 编译 + 投放）→ `dllver` 校验。不再手工一步步来。
- `dllver` 默认不查开发件（它们各有版本号），要看加 `--dev`。

## 代码定位

| 文件 | 用途 | 状态 |
|---|---|---|
| `gen-index.py` | 扫 `src` 的 `HarmonyPatch` / `AccessTools`，生成 `docs\patch-map.md` 与本地 `out\code-index.md` | 在用 |
| `..\scripts\find.ps1` | 三处一起搜的 PowerShell 版，`mxxr.py where` 之前的路径 | 保留 |

## 程序集探针（Mono.Cecil，读 `Assembly-CSharp.dll`）

**先读源码再上探针**：原版行为查 `out\game-code\Assembly-CSharp.decompiled.cs`（AGENTS.md「查代码的标准路径」三步法）。下面的脚本只处理源码看不出来的东西——迭代器状态机、编译期内联、泛型实例化、IL 级差异。

| 文件 | 用途 |
|---|---|
| `ildump.ps1` | 反汇编某个类型/方法的 IL |
| `strref.ps1` | 找字符串常量被哪些方法引用 |
| `findtype.ps1` | 按名字模式列类型 |
| `actionrefs.ps1` | 找 Rewired action 的读取调用点 |
| `actionusers.ps1` | 找出所有读输入的调用点并按 action 归类 |

这些只读游戏安装里的 dll，不产生文件。

## 运行时控制（需要先部署 `DEV_AgentBridge`）

| 文件 | 用途 |
|---|---|
| `bridge.ps1` | 通过进程内通道发命令：截图、点击、dump UI 树、调 debugmenu。参数 `-Command` |

外部模拟键鼠会被 UIPI 拦，游戏在管理员权限下运行时只能走这条路。

## 输入注入（普通窗口，非管理员游戏）

| 文件 | 用途 |
|---|---|
| `focus.ps1` | 前台给游戏窗口 |
| `press.ps1` / `hold.ps1` / `sendkey.ps1` | 单键 / 按住时长 / 连按 |
| `bootprobe.ps1` | 冷启动计时探针：从进程启动到标题/进图，记秒数 |

## 生成与资源

| 文件 | 用途 |
|---|---|
| `gen-stubs.ps1` | 从本机游戏程序集重生成 `refs\managed` 签名桩（公开仓库编译依赖） |
| `gen-items.ps1` | 从 MasterData 生成本目录 `items.tsv`（DebugBoard 的物品清单） |
| `items.tsv` | 上一条的产物，DebugBoard 读取 |
| `verify-rules.json` | `check-log` 的允许/禁止/缺少规则，改断言先改这里 |
| `ahk2exe.lock.json` | 启动器编译用的 Ahk2Exe / AHK v2 版本锁 |

## 可执行件

| 文件 | 用途 |
|---|---|
| `DebugBoard.exe` | 独立调试板（读 `items.tsv`，改内存表用） |
| `KeyPanel.exe` | 按键/焦点面板 |
| `grab.exe` + `grab.cs` | 取窗口像素的小工具，源码在同目录 |

## 约定

- 新增工具先问「这个能力能不能并进 `mxxr.py`」；能并的就加子命令，不再散一个 ps1。
- 只在 Windows 上跑，路径写死本机真实位置，不写相对推导。
- 一次性验证脚本用完删掉，别留在 `tools` 里。
