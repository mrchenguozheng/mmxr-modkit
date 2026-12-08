# scripts

每个脚本都要能独立重跑，参数默认值指向本机真实路径。

## export-metadata.ps1

从 `Assembly-CSharp.dll` 读取 CLI 元数据，导出类型与成员清单。

```powershell
pwsh -File .\export-metadata.ps1
```

默认参数：

| 参数 | 默认值 |
|---|---|
| `-Dll` | `C:\My\steamapps\common\Metal Max Xeno Reborn\METAL MAX Xeno Reborn_Data\Managed\Assembly-CSharp.dll` |
| `-OutDir` | `C:\My\Modding Projects\Metal Max Xeno Reborn Modding\docs` |

产出：

- `assembly-types.txt`：`namespace / type / methods / fields`
- `assembly-members.txt`：`namespace / type / kind(M|F) / member`

依赖：PowerShell 7 自带的 `System.Reflection.Metadata`，不需要安装 dnSpy 或 .NET SDK。

## save_tool.py

存档解包与回写，容器格式见 `docs/save-format.md`。

```bash
py save_tool.py unpack --slot 0
py save_tool.py unpack --all
py save_tool.py pack --tag save_data0
```

| 参数 | 默认值 |
|---|---|
| `--save-dir` | `%USERPROFILE%\AppData\LocalLow\KADOKAWA GAMES\METAL MAX Xeno Reborn` |
| `--work-dir` | `C:\My\Modding Projects\Metal Max Xeno Reborn Modding\assets\saves` |

依赖 `pycryptodome`。`pack` 只写 `<tag>.new`，不覆盖原始存档；替换 `m_SaveDataClass` 后会重新把外壳凑到 16 字节对齐。

## build-launcher.ps1

把 `MMXR-Launcher.ahk` 编成玩家侧单文件 `dist\MMXR Launcher.exe`（AHK v2 运行时内嵌，玩家不用装 AHK）。

```powershell
pwsh -File .\build-launcher.ps1                      # 版本取 csproj
pwsh -File .\build-launcher.ps1 -DeployToGame        # 顺带丢进游戏根目录试跑
```

| 参数 | 默认值 |
|---|---|
| `-Version` | `Directory.Build.props` 的 `<MxxrVersion>`（批次号） |
| `-Ahk2Exe` | 本机 AHK 安装目录的 `Compiler\Ahk2Exe.exe`；版本不符 `tools\ahk2exe.lock.json` 就跳过，改查 `out\ahk2exe` 缓存、再按 lock 下载 |
| `-Base` | 本机 `v2\AutoHotkey64.exe`；同上，没有或版本不符就按 lock 下 AHK v2 到 `out\ahk2exe` |
| `-OutDir` | `dist` |

脚本里的 `;@Ahk2Exe-SetVersion` / `SetMainIcon` 指令负责 exe 的版本资源与图标（图标源 `assets\launcher\MMXR-Launcher.ico`，由 `docs\release\icon.png` 转出）。
`pack.ps1` 会校验 exe 的 `FileVersion` 是否等于 `<Version>.0`，并把 exe 放进发布包根目录。
GitHub Actions 的 `.github/workflows/build.yml`（`launcher` job）跑的是同一份脚本。

## analyze_masterdata.py

扫 `out/masterdata` 下的表导出 JSON，生成 `docs/masterdata-schema.md`（每张表的条目数、字段数、结构类型、大小）。

```bash
py analyze_masterdata.py
```

无参数。行数组型 `{"_list":[...]}` 与字典型都处理；字段清单直接从 JSON 的键读，不依赖反编译。

## export_masterdata_tables.py

把 `out/masterdata` 里的装备/道具/技能/敌人表合成一份多表 Excel，带中文表头与类型翻译。

```bash
py export_masterdata_tables.py [输出路径]
```

| 参数 | 默认值 |
|---|---|
| `argv[1]` | `out\MMXR-装备数据总表.xlsx` |

依赖 `openpyxl`。类型枚举的中文映射（车种、攻击属性、弹种、道具类型、芯片效果等）写在本文件开头的字典里，改中文名只改那里。

## query_text.py

在 `messageText` 表里跨四语检索文本，输出 `msgId / msgType / 日|英|繁|韩`。

```bash
py query_text.py "迎击" --limit 20
py query_text.py --id MES_000123
```

| 参数 | 默认值 |
|---|---|
| `pattern` | 无（正则，忽略大小写） |
| `--type` | 无（按 `_msgType` 过滤） |
| `--limit` | 60 |

## build_forge_steps.py

从 `weaponRecipe.json` 建改造链图，算每条配方跨几级、整条链多长、按 `ForgeChain.Star` 落到几星，输出 `out/forge-steps.csv`。

```bash
py build_forge_steps.py
```

无参数，路径写死为本机工程目录。武器和引擎一起出，605 条。规则见 `docs/forge-rarity.md`。

## dump_bullet_speed.py

扫名字里带 `bullet` 的 `*.prefab.bundle`，读弹体组件的速度字段，输出 `out/bullet-speed.csv`（306 条：`prefab / class / initialVelocity / maxVelocity / timeVelocity / initialHeading / lifetimeLimit / endVelocity / velocity`）。

```bash
py dump_bullet_speed.py
```

| 参数 | 默认值 |
|---|---|
| 游戏 bundle 目录 | `C:\Program Files (x86)\Steam\steamapps\common\Metal Max Xeno Reborn\...\StreamingAssets\aa\Windows\StandaloneWindows64` |

依赖 `UnityPy`。`class` 列区分制导 / 激光 / 瞬中，判断能否被迎击先看这一列。

## probe_actioninfo.py

在 `defaultlocalgroup_assets_.bundle` 里找 `ActionMenuInformation` 相关的 MonoBehaviour，打印 typetree 与组件字段。

```bash
py probe_actioninfo.py
```

无参数。**用途是反证**：这个 bundle 里没有 UI prefab，跑出来是 0 命中。查面板层级别用离线，改用 AgentBridge 的 `ui` / `tree`（见 `docs/data-extraction.md`）。

## gen_se_balance.py

生成 SE 的弹仓与价格覆盖行，写 `out/se-balance.txt`；带 `apply` 参数时直接合并进 `docs/release/mmxr_overrides.txt` 的第 6、7 段（幂等，重跑会先删旧段）。

```bash
py gen_se_balance.py          # 只生成，打印前后统计
py gen_se_balance.py apply    # 生成并写回发布用覆盖文件
```

| 规则 | 值 |
|---|---|
| 弹仓 | `ceil(原值 × 1.5)`，至少 +1；跳过 `INTERCEPT` / `NOT_WEAPON` |
| 价格 | `round(原值 × 0.6)` |

写的是绝对值，不用 `*1.5`：`Overrides.Coerce` 对 int 走 `Math.Round`，`3×1.5=4.5` 会被四舍五入到 4，和「至少 +1」冲突。迎击 SE 的弹仓必须跳过，那些件已被第 2 段改成 0（无限弹）。

## list_bundle.py

列一个 bundle 里的对象类型与名字。

```bash
py list_bundle.py <bundle 路径>
```

## 约定

- 新脚本命名用动词短语，如 `unpack-masterdata.ps1`、`decode-save.ps1`
- 脚本只读游戏文件，写操作一律输出到 `assets/` 或 `out/`，不直接改游戏目录
- 每个脚本在本文追加一节说明参数与产出
