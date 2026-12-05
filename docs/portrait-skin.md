# MMXR 立绘套件：规格、制作、校验、守卫

立绘替换这条路走的是 `UnityEngine.UI.Image.set_sprite` 的全局 Prefix：所有 UI 给 Image 赋 Sprite 时都会过一次映射表，命中就换成套件里的图。
名字、尺寸、失败行为都在这一页定死，插件和工具按同一份规格表执行。

## 一、目录与开关

```
BepInEx\portraits\
    skin.ini                 # skin = <子文件夹名>；留空 = 不替换
    sprite-spec.tsv          # 尺寸规格表（name \t width \t height \t source）
    README.txt
    odanon_hd\               # 一套
        S_PC000_00_odanon.png
        BustUp_PC000_00_odanon.png
        taris_status_odanon.png
```

- 文件名（去扩展名）= 立绘资源名，一张对一张；png / jpg / jpeg，只扫套件目录顶层。
- **换套件、加图都必须重启游戏**：目录只在插件 `Awake` 里扫一次。
- 只替换"当前正在显示的那套"（原版 / 織田non）里名字对得上的图；名字不对、尺寸不合规、图坏了，都回退原版，不会留空白。

## 二、尺寸规格（固定）

图上大小由 ppu 折算，插件用 `ppu = 100 × 新图宽 / 原图宽`，所以**显示尺寸永远等于原图占位**，改尺寸只会改清晰度，不会撑破 UI。
规则只有一条：**宽必须是原图宽的 1~8 整数倍，高 = 原图高 × 同一倍率**。常用 2x（高清重绘）或 1x（原分辨率改色）。

| 类别 | 名字样例 | 原图尺寸 | 备注 |
| --- | --- | --- | --- |
| 对话大立绘 | `S_PC000_00` / `S_PC000_00_odanon` | 832×2048 | 10 个角色 × 原版/織田non 两套 |
| 菜单大立绘（BustUp） | `BustUp_PC000_00(_odanon)`、`BustUp_Dog000_00` | 500×568 | 8 个角色 × 2 套 + 狗 |
| 菜单小头像 | `taris_status(_odanon)` … `poem_status(_odanon)` | 247×121 | 8 个角色 × 2 套 |
| 狗小头像 | `dog_status` / `dog_status_skill` | 155×146 / 247×121 | 狗没有織田non 版 |
| 狗大立绘 | `S_Dog000_00` | 560×772 | |

完整的 56 条在 `BepInEx\portraits\sprite-spec.tsv`（仓库里是 `data\portrait-spec.tsv`），`tools\portrait-skin.ps1 List` 可以直接看。
表里的 `source` 说明来源：`defaultlocalgroup_assets_portrait.bundle`（包里独立 Sprite）或 `runtime:sprites-*.txt`（游戏运行时拼的图集，用开发桥 dump 出来的）。
**表里没有的名字照旧能替换，只是不做尺寸校验**，日志会打一行"未登记名字 N 张"。

## 三、三步换套件

1. 建目录 + 拿清单：
   ```
   .\tools\portrait-skin.ps1 New odanon_hd
   ```
   生成 `BepInEx\portraits\odanon_hd\manifest.txt`（每个名字的原尺寸 / 2x / 3x）。
2. 画图或改图，文件名严格等于资源名（例如 `taris_status_odanon.png`）。要底版可以导出原图：
   ```
   .\tools\portrait-skin.ps1 Export "S_PC000*" C:\temp\base
   ```
   （只覆盖 `portrait.bundle` 里有独立 Sprite 的大立绘；BustUp / 小头像是运行时拼图集，包里没有单张，只能按规格表尺寸新建。）
3. 校验 + 启用：
   ```
   .\tools\portrait-skin.ps1 Check odanon_hd      # 不合规退出码 1
   ```
   然后 `skin.ini` 写 `skin = odanon_hd`，重启游戏。

## 四、校验（`Check`）

逐张看：名字是否在规格表、宽是否为原图宽整数倍、倍率是否 1~8、高是否同倍率、格式是否 png/jpg/jpeg、同名文件是否只差大小写、文件名是否误带 `(Clone)`。
输出一张表，末行给"通过 / 不合规 / 未登记"计数，**有任何不合规就退出码 1**，可以直接塞进打包脚本。

## 五、守卫（运行时）

插件启动扫目录时用同一份规格表做同一套检查，不合规的图**直接剔除**，不会进映射表：

```
[Warning] 立绘 尺寸不合规 已忽略 1 张：taris_status_odanon 300x300：宽必须是 247 的整数倍，实际 300
[Info]    立绘 套件=test2 图=1 规格表=56 目录=…\portraits\test2
```

被剔除的名字等于没提供，画面上就是原版。规格表缺失时打 `立绘 缺规格表 sprite-spec.tsv，尺寸不校验`，退回"只看名字"的老行为。

## 六、查错关键字（`BepInEx\LogOutput.log`）

| 日志 | 含义 |
| --- | --- |
| `立绘 套件=<名> 图=N 规格表=M` | 套件读到了 N 张可用的图 |
| `立绘 没有可用图（目录不存在 / 为空 / 全部尺寸不合规）` | 全部被剔，回退原版 |
| `立绘 尺寸不合规 已忽略 N 张：…` | 逐条给出名字、实际尺寸、要求 |
| `立绘 未登记名字 N 张` | 名字不在规格表，放行但不校验 |
| `立绘 缺少规格表` | 没铺 `sprite-spec.tsv`，尺寸不校验 |
| `立绘 覆盖 <名字> ← <文件> WxH ppu=` | 这张真的换了 |
| `立绘 读图失败 <路径>` | 图本身坏了（Unity 的 LoadImage 只认 png/jpg/jpeg） |

## 七、已验证

- `taris_status_odanon.png` 494×242（2x，原 247×121）→ 状态页战车卡底部头像整块替换，占位尺寸不变。
- `BustUp_PC000_00_odanon.png` 1000×1136（2x，原 500×568）→ `人类装备`页大立绘整块替换，`ppu=200`。
- `taris_status_odanon.png` 300×300（故意错）→ `Check` 判 FAIL 退出码 1；游戏里被守卫剔除，状态页保持原版小头像，同套件里合规的 BustUp 照常替换。
