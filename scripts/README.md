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
| `-Version` | `src\MMXR.PhotoMode\MMXR.PhotoMode.csproj` 的 `<Version>` |
| `-Ahk2Exe` | 本机 AHK 安装目录的 `Compiler\Ahk2Exe.exe`；版本不符 `tools\ahk2exe.lock.json` 就跳过，改查 `out\ahk2exe` 缓存、再按 lock 下载 |
| `-Base` | 本机 `v2\AutoHotkey64.exe`；同上，没有或版本不符就按 lock 下 AHK v2 到 `out\ahk2exe` |
| `-OutDir` | `dist` |

脚本里的 `;@Ahk2Exe-SetVersion` / `SetMainIcon` 指令负责 exe 的版本资源与图标（图标源 `assets\launcher\MMXR-Launcher.ico`，由 `docs\release\icon.png` 转出）。
`pack.ps1` 会校验 exe 的 `FileVersion` 是否等于 `<Version>.0`，并把 exe 放进发布包根目录。
GitHub Actions 的 `.github/workflows/build.yml`（`launcher` job）跑的是同一份脚本。

## 约定

- 新脚本命名用动词短语，如 `unpack-masterdata.ps1`、`decode-save.ps1`
- 脚本只读游戏文件，写操作一律输出到 `assets/` 或 `out/`，不直接改游戏目录
- 每个脚本在本文追加一节说明参数与产出
