# 取数据的方法与脚本

本仓所有数值结论都从两个地方来：**导出的 MasterData JSON** 和 **Addressables bundle 里的 prefab**。这份文档说明怎么取、用什么脚本、哪些环节会骗人。

## 三类数据源

| 数据 | 在哪 | 怎么读 |
| --- | --- | --- |
| 数值表（武器/敌人/配方/常量） | `Mm24f.Master.MasterManager` 的 ScriptableObject | 已导出为 `out\masterdata\*.json` |
| 资源（弹体 prefab、材质、图集、UI） | `StreamingAssets\aa\Windows\StandaloneWindows64\*.bundle` | UnityPy 1.25.4 离线读 |
| 界面结构（面板层级、屏幕矩形） | 运行时场景树 | BepInEx + AgentBridge 的 `ui` / `tree` 命令 |

脚本分两层：`scripts\` 下是可重跑的正式件，`out\_scratch\` 下是 134 个一次性探针（`_probe_*`、`find_*`、`scan_*`），**不要当文档看**，需要时重写一个比翻旧脚本快。

## MasterData JSON

产物：`out\masterdata\` 下 30 余张表，行数组型是 `{"_list":[...]}`，字典型是 `{"_<Interface>k__BackingField":{...}}`，文本字段普遍是 `[日文, 英文, 繁体中文, 韩文]` 四槽。

**生成这批 JSON 的脚本不在仓库里。** 表本身是 Addressables 里的 ScriptableObject（地址表见 `docs\masterdata-tables.txt`），但离线全扫命中 0 —— 这一点在 `docs\roadmap.md` 的「已知死路」里记着，表实际只在内存里可读。所以重取只能走运行时 dump，或者退回 AssetStudio 手工导出。JSON 本身做过结构校验（`scripts\analyze_masterdata.py` 能完整解析），可信；但**要重新生成，得先重建 dump 脚本**。

下游三个脚本都吃这批 JSON：

| 脚本 | 产出 | 用法 |
| --- | --- | --- |
| `scripts\analyze_masterdata.py` | `docs\masterdata-schema.md` | `py scripts\analyze_masterdata.py`，扫全表出字段清单与行数 |
| `scripts\export_masterdata_tables.py` | `out\MMXR-装备数据总表.xlsx` | `py scripts\export_masterdata_tables.py [输出路径]`，多表工作簿 |
| `scripts\query_text.py` | 终端输出 | `py scripts\query_text.py "关键词" [--type MSGTYPE] [--limit N]`，在 `messageText` 里跨四语检索 |

中文名对照在 `tools\items.tsv`（约 24 万字节，id 与中日文名）。

## Addressables bundle 的三个坑

1. **文件名就是资产路径明文**，但**内容被压缩**，二进制 grep 搜不到内部字符串。想找某个类或某个 prefab，只能按文件名匹配或用 UnityPy 打开逐个读 typetree。
2. 共 2024 个 `.bundle`，971,751,362 B，命名统一 `defaultlocalgroup_assets_*`。全量扫一遍要几分钟，先用文件名缩小范围。
3. **`defaultlocalgroup_assets_.bundle` 里没有 UI prefab。** `scripts\probe_actioninfo.py` 专门验证过：扫这个 bundle 找 `ActionMenuInformation`，0 命中。所以敌人信息面板的层级不要指望离线读出来，直接用 `ui` 命令看运行时。

读单个 bundle 的内容清单：`scripts\list_bundle.py`（`py scripts\list_bundle.py <bundle 路径>`）。

## 弹速与弹体行为

`scripts\dump_bullet_speed.py` 扫所有名字里带 `bullet` 的 `*.prefab.bundle`，通过 `MonoScript` 反查组件类型，读 `FX_BulletBehaviourBase` 及其子类的序列化字段，输出：

```text
out\bullet-speed.csv   306 条
字段：prefab / class / initialVelocity / maxVelocity / timeVelocity /
      initialHeading / lifetimeLimit / endVelocity / velocity
```

`class` 直接区分 `FX_GuidedBulletBehaviour`（制导，可被迎击）、`FX_LaserBulletBehaviour`（激光，瞬时线）、`FX_ImmediateHitBulletBehaviour`（瞬中）——判断某类弹能不能被拦，先看这个列。

## 改造链

`scripts\build_forge_steps.py` 从 `weaponRecipe.json` + `itemVehicleWeapon.json` + `itemVehicleEngine.json` 建图，输出 `out\forge-steps.csv`（605 条）：

```text
kind / recipe / frm / to / frmName / toName / steps / chainLen / k / starFrom / starTo / numA / money / scrap
```

`steps` 是这条配方跨几级（直跳是 2），`chainLen` 是整条链总段数，`starFrom/starTo` 是按 `ForgeChain.Star` 算出来的星级。规则说明见 `docs\forge-rarity.md`。

`scripts\dump_forge_edges.py` 是它的精简前身，只出边，调试建图时用。

## 界面结构

面板层级、坐标、字号这类东西**离线读不到，一律实测**：

```text
BepInEx 控制台 / AgentBridge：
  ui <name>            只 dump 可见 Canvas 子树，含常驻 HUD
  tree <name>          全场景层级
  tree <name> <prefix> 从某节点往下
```

输出每行是 `节点名 [inactive] @屏幕x,屏幕y 宽x高 {组件类型列表} text=[文本内容]`，坐标以左上为原点，可以直接喂给 `click`。敌人信息面板那套 524×63 / 560×588 / 330×208 的数字就是这么量出来的，记在 `docs\enemy-info-hud.md`。

## 环境约定

- 本机 PowerShell **不支持 heredoc**，`python - <<'PY'` 会报 `Missing file specification`；Python 脚本必须先落盘再执行。
- 脚本只读游戏文件，写操作一律输出到 `out\` 或 `assets\`，不直接改游戏目录（`scripts\README.md` 的约定）。
- UnityPy 已经装好（1.25.4），`openpyxl` 是导出工作簿的依赖。
