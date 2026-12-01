# 存档格式（save_data0..10）

> 全部结论来自实机存档 `save_data0`（2024/12/22，主角「泰利斯」，`_gold = 17407320`），
> 解密 → 解包 → 重新打包 → 再解包，内层 JSON 与原档**逐字符一致**。

## 1. 目录

```
%USERPROFILE%\AppData\LocalLow\KADOKAWA GAMES\METAL MAX Xeno Reborn\
    save_data0 .. save_data10     每个约 96 KB，0 号通常最新
```

脚本默认从这里的 `save_data0` 读，解出的文件写到
`assets\saves\<tag>.outer.json` / `<tag>.inner.json`，回写产物是 `<tag>.new`，**不覆盖原始存档**。

## 2. 容器链路（四层，全部实测）

```
save_dataN                              ← 整文件 gzip
  解压后 = [3 字节头 E3 FD 07] + "[ENCRYPTED]" + Base64
  Base64 解码 = AES-128-CBC 密文（无填充，长度 16 对齐）
  AES 解密   = 外壳 JSON：
              {"m_SaveDataHeader":"<转义 JSON>","m_SaveDataClass":"<Base64>"}[END]\0\0\0\0\0
  m_SaveDataClass 解码 = gzip
  gzip 解压 = UTF-16LE 编码的存档 JSON（约 500,960 字符）
```

要点：

- 密钥/IV 是 `Mm24f.Library.Crypt` 的 **编译期常量**（`Private, Static, Literal`，在 metadata Constant 表里）：
  - Key `P7muUfeBOrjSqSA5`，IV `ECEVrxP1Onld8Tsw`，各 16 字符，按 **UTF-8** 取字节 → AES-128
  - 模式 CBC，**必须 NoPadding**（用 PKCS7 会报 `Padding is invalid`）
- 外壳尾部 `[END]` 后面跟若干 `\0`，用途是**把外壳字节数补到 16 的倍数**（原档是 5 个 `\0`）。补 `\0` 是原厂自己的做法，不是我们发明的。
- 外壳里 `m_SaveDataHeader` 是一段**转义过的 JSON 字符串**，含 `m_strtime` / `m_place` / `m_cleared` / `m_survival` / `m_dlc[7]`，读档界面显示的就是它。
- 内层是 **UTF-16LE**，不是 UTF-8。按 UTF-8 读会把「泰利斯」读成乱码——这一步踩过坑。

## 3. 内层结构（真正能改的东西）

顶层 47 个键，实测取值（save_data0）：

| 键 | 类型 / 数量 | 说明 |
| --- | --- | --- |
| `_humanEntities` | 9 | 人类角色：`_pcId`、`_customName`、等级加成、`_likeabilityUpCount`、`_ridingVehicleId`、`_lastVehicleId` |
| `_vehicleEntities` | 10 | 车辆：底盘、装备槽、状态 |
| `_party` | 4 | 当前队伍成员引用 |
| `_currentLeader` | int | 当前操作角色 |
| `_currentTime` | double | 游戏内时间 |
| `_gold` | int | **金钱，17407320**。最容易改的一个字段 |
| `_humanWeapons` / `_humanProtectors` | 162 / 188 | 人类武器、防具实例（带强化值） |
| `_vehicleWeapons` / `_vehicleEngines` / `_vehicleTraitChips` | 227 / 53 / 121 | 车载武器、引擎、特性芯片 |
| `_knownItemIdSet` | 573 | 已认识的道具 ID 集合（改它 = 解锁图鉴/商店可见性） |
| `_reachedMap` | 15 | 已到达地图 |
| `_boughtShopItems` | 145 | 已买过的商店条目 |
| `_unlockedTrophies` | 28 | 已解锁奖杯 |
| `_tempHumanItems` / `_tempHumanScrap` | 3525 / 2 | 人类道具袋（**背包主要在这里**）、废料 |
| `_flags_key` / `_flags_int_val` | 485 / 485 | 剧情 flag，int 值；上游另有 `_flags_val`（本档为空） |
| `_questFlags_key` / `_questFlags_val` | 82 / 82 | 任务状态 |
| `_map_obj_key` / `_map_obj_val` | 57 / 57 | 地图物件状态 |
| `_spawnerDestroyed_key` / `_spawnerDestroyed_val` | 126 / 126 | 已清掉的刷怪点 |
| `_destroyCount_key` / `_destroyCount_val` | 109 / 109 | 破坏计数 |
| `_messageVariables_key` / `_val` | 0 / 0 | 对话变量，本档未用 |
| `_activeQuestIds_val` / `_haveTalkedTo_*` | 0 | 本档未用 |
| `_autoAttack` | bool | 自动战斗 |
| `_config_messageSpeed` / `_config_difficulty` / `_config_survivalModeFlag` / `_config_visualFlag` | int / bool | 设置项，与 `GameManager` 的同名属性对应 |
| `_lastSceneName` / `_lastPointName` / `_createdAtMapJump` | str / bool | 存档位置、是否由地图跳转产生 |

`_flags_key` / `_flags_int_val` 是**平行数组**（同下标一一对应），改 flag 要两边同步的概念只适用于 key/val 成对的表；`_flags_*` 三个数组里 `_flags_val` 为空说明该档全部用 int 型。

## 4. 可改什么（按用途）

1. **钱**：`_gold`，直接改整数，无校验。
2. **背包**：`_tempHumanItems`（3525 条），每条含道具 ID / 数量；配合 `_knownItemIdSet` 可把未获得的道具塞进去。
3. **角色成长**：`_humanEntities[*]` 的 `_hpMaxLvBonus` / `_strengthLvBonus` / `_agilityLvBonus` / `_accuracyLvBonus` / `_criticalRate` 等「LvBonus」字段是**加成值**，不是最终值；直接抬这几个数不用碰等级表。
4. **车辆**：`_vehicleEntities[*]` 换底盘/引擎/芯片；`_vehicleTraitChips` 是芯片实例池。
5. **进度**：`_reachedMap`、`_map_obj_*`、`_questFlags_*`、`_flags_key/_flags_int_val`。
6. **难度/模式**：`_config_difficulty`、`_config_survivalModeFlag` —— 生存模式开关就这一个 bool。

## 5. 脚本

```
py scripts\save_tool.py unpack --slot 0        # 解 save_data0
py scripts\save_tool.py unpack --all           # 解全部 11 个槽
py scripts\save_tool.py pack   --tag save_data0 # 重新封装成 save_data0.new
```

依赖 `pycryptodome`（已装）。

`pack` 的关键细节：替换 `m_SaveDataClass` 后 base64 长度会变，必须把**外壳 UTF-8 字节数**重新凑到 16 的倍数——脚本先试压缩级别 9→1，必要时用 gzip 的 FEXTRA 字段微调字节数，绝不往 JSON 正文里塞字符。

## 6. 已验证 / 未验证

已验证（字节级）：

- 密钥、算法、填充模式正确
- 解包 → 打包 → 再解包，内层 JSON 与原档完全一致（500,960 字符，`_gold` / 角色名 / 车辆数全部对上）
- 外壳可被解析，`[END]` 与 NUL 补齐保留原样

**未验证**：把 `.new` 放进游戏目录后游戏能否正常读档。这一步需要实际启动游戏，属于人工验证项（任务板 #7）。

回写注意事项：

- 备份原始 `save_dataN` 再替换
- 改完的 JSON 必须是合法 JSON，且保持 UTF-16LE 写回（脚本已处理）
- `m_SaveDataHeader` 里的 `m_strtime` 决定存档列表显示的时间，改了不影响载入但会显示成别的日期
