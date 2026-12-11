# 技术概览

## 1. 引擎与运行环境

| 项 | 值 | 依据 |
|---|---|---|
| Unity 版本 | 2019.3.10f1 | `UnityPlayer.dll` 文件版本、bundle 头 `UnityFS5.x.x2019.3.10f1` |
| 脚本后端 | Mono | 存在 `MonoBleedingEdge\`，无 IL2CPP 输出目录 |
| 目标架构 | x64 | 主程序 PE machine `0x8664` |
| 加密/加壳 | 无 | 主程序与 `Assembly-CSharp.dll` 均为标准 PE，可直接反编译 |
| 反作弊 | 无 | 无 EAC / BattlEye / 任何 ring0 驱动 |

可用的通用 mod 底座：BepInEx 5.4.23.6（Windows x64），HarmonyX 随附。

## 2. 文件布局

```
METAL MAX Xeno Reborn.exe            888 KB
UnityPlayer.dll                      24.6 MB
MonoBleedingEdge\                     Mono 运行时
METAL MAX Xeno Reborn_Data\
  Managed\                           托管程序集（Assembly-CSharp 3.24 MB 等 100+ 个）
  Plugins\                           Wwise（AkSoundEngine 3 MB）、steam_api64（x86_64 子目录）
  Resources\                         unity default resources / unity_builtin_extra
  StreamingAssets\
    aa\Windows\                      Addressables：catalog.json 3.9 MB + 2024 个 bundle（0.9 GB）
    Audio\GeneratedSoundBanks\       Wwise 音频包与 voice 事件映射
  resources.assets                   60 MB（+ 115 MB resS）
  sharedassets0..73.assets           主体资源，含 level* 场景，累计约 6 GB
  globalgamemanagers                 8.1 MB
```

## 3. 程序集结构

`Assembly-CSharp.dll` 元数据统计：3489 个类型、22409 个方法、17768 个字段，未混淆。

命名空间分布（前几位）：

```
类型数  命名空间
1876    HutongGames.PlayMaker.Actions       PlayMaker 动作库（第三方，忽略）
1526    (全局)                              泛型实例化/嵌套类型
 848    Rewired.Integration.PlayMaker       输入系统集成（第三方）
 242    Mm24f.UI                             游戏 UI
 154    Mm24f.UI.MainMenu                    主菜单与车库
 126    Mm24f.Master                         数据表类型
 112    Mm24f.Character                      角色、敌人、载具实体与 AI
  50    LunarCatsStudio.SuperCombiner        网格合并（第三方）
  48    Mm24f.Core                           核心系统
  40    Mm24f.DebugMenu                      调试菜单
  32    Mm24f.Map                            地图与刷怪
  30    Mm24f.Interact                       交互物件
```

游戏自有命名空间从 `Mm24f` 开始（24Frame 的缩写）。

### 关键类

| 类 | 方法/字段规模 | 作用 |
|---|---|---|
| `Mm24f.Core.GameManager` | 199 方法 | 全局状态入口：金钱、难度、生存模式、队伍上限、存档流程 |
| `Mm24f.Core.MasterManager` | 54 成员 | 所有数据表的加载与访问 |
| `Mm24f.Core.SaveManager` | 33 方法 | 存档序列化、压缩、写盘、槽位管理 |
| `Mm24f.Library.Crypt` | 3 方法 | `Encrypt` / `Decrypt`，字段 `AesKey`、`AesIV` |
| `Mm24f.Battle.BattleManager` | — | 战斗流程 |
| `Mm24f.Battle.BattleCalculator` | — | 伤害计算 |
| `Mm24f.Character.EnemyBattleBrain` | — | 敌人战斗 AI |
| `Mm24f.UI.LocalizeText` | 6 方法 | 按 `_msgid` 取当前语言文本 |
| `Mm24f.UI.LocalizeFontAssetSwap` | 8 方法 | 按语言换字体 asset（含 `_useSubFontAsset`） |

## 4. 数据表体系

`MasterData<T>` + 40 余个 `Mm*` 类，一一对应 Addressables 里的 `MasterData/Mm*` 资产。见
`docs/masterdata-tables.txt`。

`MasterManager` 提供 `LoadAll()` / `Load()` / `Reload()` / `OnSetInstance()` 与 `EXPORT_DIR`、
`RESOURCES_DIR` 字段，说明表可以整批重载，具备热更新条件（待实测）。

## 5. 存档格式

路径：`%USERPROFILE%\AppData\LocalLow\KADOKAWA GAMES\METAL MAX Xeno Reborn\`

```
save_data0 .. save_data10     每个约 96 KB，无扩展名
Player.log / Player-prev.log  Unity 日志
```

结构（已实测）：

1. 文件头 `1F 8B 08`：gzip 压缩
2. 解压后 130,790 字节，开头 `E3 FD 07` + 明文 `[ENCRYPTED]` 标记
3. 其后是一整段 Base64 密文

对应的代码路径：

- `SaveManager.CompressToBase64()` / `DecompressFromBase64()`
- `SaveManager.SerializeSaveData()` / `SerializeSystemSaveData()`
- `SaveManager.Save()` / `Load()` / `WriteFile()` / `ReadFile()`
- `Crypt.Encrypt()` / `Crypt.Decrypt()`，密钥与 IV 在字段 `AesKey`、`AesIV`

`SaveManager` 字段还暴露了存档内容结构：`_flags_key/val`、`_questFlags_key/val`、
`_messageVariables_key/val`、`_map_obj_key/val`、`_spawnerDestroyed_key/val`、`_activeQuestIds_val`、
`_tempHumanItems`、`_tempHumanScrap`、`shopItemList`、`weaponRecipeList`、`debugSlot`。

结论：不需要 hook 进程，拿到 `AesKey` / `AesIV` 即可离线解密、编辑、再加密回写。

## 6. 本地化

语言枚举 `Mm24f.Master.Language` 只有四个值：`JPN`、`ENG`、`CHN`、`KOR`。

文本来源三处：

- `MasterData/MmMessageText`：主文本表，按 msgid 索引
- `Assets/MmSystem/EventScript/map_text_*.asset`：按地图分区的事件文本（Z01/Z02/Z03/IB/LI/D01）
- `Assets/MmSystem/UI/TutorialMessage/Textures/TutorialImages/`：教程图带 `_CHN` `_KOR` `_ENG` 后缀

运行时组件：

| 组件 | 作用 |
|---|---|
| `LocalizeText` | 按 `_msgid` 取文本，字段 `_nowLanguage`、`_useSubFontAsset`、`_spacingLineValue` |
| `LocalizeFontAssetSwap` | 按语言切换字体 asset |
| `LocalizeImageSwap` / `LocalizeSpriteSwap` | 按语言切换图片 |

`CHN` 槽位实际是繁体中文。项目决策：不做简体补丁。

## 7. 调试菜单

`Mm24f.DebugMenu` 下 19 个类在正式版程序集里都在：

```
DebugMenu                DebugItemMenu           DebugCharaMenu         DebugCharaFuncMenu
DebugVehicleMenu         DebugVehicleEquipmentMenu  DebugVehicleRemodelMenu
DebugHumanWeaponMenu     DebugHumanProtectorMenu DebugSkillMenu         DebugFlagMenu
DebugSceneMenu           DebugTimeMenu           DebugSystemMenu        DebugPartyMenu
DebugEffectViewer        DebugGraphicMenu        DebugViewerMenu       DebugBrokenVehicleCheck
```

入口未知（`DebugMenu` 类本身只有构造函数，开关逻辑应在 `SystemMenu` 或某处 `Update`）。

## 8. 资源修改通道

| 资源 | 位置 | 工具 |
|---|---|---|
| 数据表 | Addressables bundle | AssetStudio / UnityPy 改 ScriptableObject |
| 场景与预制体 | `level*` / `sharedassets*` | 同上，注意 PlayMaker FSM 在 prefab 内 |
| 贴图 / UI | `sharedassets*.resS` 与 bundle | 直接替换纹理，注意 mip 与格式 |
| 语音 | `StreamingAssets\Audio\GeneratedSoundBanks` | Wwise `.bnk`，配 `VoiceMedia_PC*.txt` 事件映射 |
| 字体 | 待定位（TMP asset） | `LocalizeFontAssetSwap` 指向的 asset |

## 9. 风险与注意事项

1. `C:\Program Files (x86)\Steam\steamapps` 是 Junction，删除只能用 `cmd /c rmdir`，禁止递归删除
2. Steam 若判定文件缺失会自动校验甚至重下，改游戏文件前先备份 `Managed\` 与 `_Data\`
3. Addressables 的 bundle 需保持原有大小与对齐，回包后务必启动验证
4. 存档改动前整目录备份；加密是 AES，写错会直接判定存档损坏
