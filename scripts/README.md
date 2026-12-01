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

## 约定

- 新脚本命名用动词短语，如 `unpack-masterdata.ps1`、`decode-save.ps1`
- 脚本只读游戏文件，写操作一律输出到 `assets/` 或 `out/`，不直接改游戏目录
- 每个脚本在本文追加一节说明参数与产出
