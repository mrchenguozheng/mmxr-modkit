# 立绘套件替换（已剥离，待重新排期）

2026-12-05 决定：**贴图替换不该继续占用开发时间**。`MMXR 立绘` 只保留「新档默认织田non」这一件事，
替换相关的实现、规格表、守卫、工具全部挪到这里，主线不带这套东西。

## 这里有什么

| 文件 | 作用 |
| --- | --- |
| `PortraitSkin.cs` | 套件扫描：`skin.ini` → 子目录 → 图片按文件名（去扩展名）= Sprite 名建映射，懒加载纹理 |
| `PortraitSpec.cs` | 尺寸规格表读取 + 只读文件头拿 PNG/JPEG 宽高的校验 |
| `tools\portrait-skin.ps1` | `List` / `New` / `Check` / `Export` / `Deploy` 五个动作 |
| `tools\portrait_spec_scan.py` | 扫游戏资源包生成规格表 |
| `tools\portrait_export.py` | 从 `defaultlocalgroup_assets_portrait.bundle` 导出原图底版 |
| `data\portrait-spec.tsv` | 56 条尺寸规格（实测，含包内独立 Sprite 与运行时拼图集两路来源） |
| `data\portrait-README.txt` | 给玩家看的套件说明（当初投放到 `BepInEx\portraits\README.txt`） |
| `docs\portrait-skin.md` | 规格、三步换套件、校验、守卫、日志关键字全表 |

## 已验证到什么程度（重新接回时不用从零开始）

- 机制成立：`UnityEngine.UI.Image.set_sprite` 全局 Prefix + 名字映射，命中即换图，ppu 按 `100 × 新图宽 / 原图宽` 折算，显示尺寸恒等于原版占位。
- 名字必须逐字等于资源名；运行时 Sprite 名带 `(Clone)` 后缀，已在 `PortraitSkin` 里做了剥离后二次匹配。
- 实测替换成功：`taris_status_odanon`（247×121 原图，2x 替换）与 `BustUp_PC000_00_odanon`（500×568 原图，2x 替换，`ppu=200`）。
- 守卫实测：300×300 的 `taris_status_odanon.png` 被 `Check` 判 FAIL 且被运行时剔除，同套件里合规的图照常替换。
- 已知代价：目录只在插件 `Awake` 里扫一次，换套件必须重启游戏。

## 重新接回要动的地方

1. 把 `PortraitSkin.cs`、`PortraitSpec.cs` 放回 `src\MMXR.Portrait\`。
2. `PortraitPatches.cs` 末尾补回 `PatchSpriteOverride`（`[HarmonyPatch(typeof(Image), "set_sprite")]`，Prefix 里 `ref Sprite value`）。
3. `PortraitPlugin.Awake` 里补回 `OverrideDir` / `SkinFile` / `LogEach` 三个配置、目录创建、`PortraitSkin.Root/SettingsName` 赋值与 `ScanNow()`；
   补丁挂载从 `PatchAll` 改回 `PatchWhenReady(..., InMap)`（贴图补丁只在进图后才会被调用），并把 `InMap()` 判据一起搬回来。
4. `tools\portrait-skin.ps1` 放回 `tools\`，它里面的 `$Repo` / `$SpecPath` 按 `data\portrait-spec.tsv` 的返还位置调。
5. `scripts\deploy.ps1` 里补回 `portraits\sprite-spec.tsv` 与 `portraits\README.txt` 的投放段（原样在 git 历史里：提交 `1351e69`）。

## 顺带保留的东西

开发桥（`DEV_AgentBridge`，仅 `-Dev` 部署，玩家包不带）里留了 `sprites <kw>` 命令：
dump 内存里已加载 Sprite 的名字 / rect 尺寸 / ppu / 贴图名，写到 `bridge\dumps\sprites\`。
它是通用侦察能力，不属于替换功能，重新接回时拿来核尺寸省事。
