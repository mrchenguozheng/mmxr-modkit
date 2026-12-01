# MasterData 表结构清单

由 `scripts/analyze_masterdata.py` 从 `out/masterdata/*.json` 自动生成。
行数组型表结构为 `{"_list": [...]}`，行字段以 `_` 开头；少数表是以 id 为键的字典。
文本字段普遍是 4 元素数组：`[日文, 英文, 繁体中文, 韩文]`。

## 总览

| 表 | 条目数 | 字段数 | 结构 | 大小 |
|---|---|---|---|---|
| itemSupplier | 5249 | 3 | 行数组 | 1473.8 KB |
| messageText | 3058 | 8 | 行数组 | 5297.8 KB |
| mapObj | 2277 | 5 | 行数组 | 997.4 KB |
| battleEffect | 1721 | 2 | 行数组 | 5821.9 KB |
| flag | 1095 | 2 | 行数组 | 238.6 KB |
| level | 999 | 2 | 行数组 | 153.0 KB |
| weaponRecipe | 752 | 9 | 行数组 | 316.1 KB |
| monsterSpawner | 599 | 2 | 行数组 | 133.9 KB |
| enemyAct | 580 | 25 | 行数组 | 697.6 KB |
| itemVehicleWeapon | 573 | 38 | 行数组 | 1322.6 KB |
| enemy | 288 | 47 | 行数组 | 1241.4 KB |
| actSpecial | 271 | 8 | 行数组 | 110.8 KB |
| itemHumanOther | 249 | 35 | 行数组 | 889.0 KB |
| itemHumanWeapon | 153 | 35 | 行数组 | 555.9 KB |
| systemConst | 153 | 2 | 行数组 | 19.0 KB |
| buff | 149 | 39 | 行数组 | 235.1 KB |
| itemHumanProtector | 140 | 24 | 行数组 | 371.6 KB |
| itemVehicleEngine | 101 | 14 | 行数组 | 197.6 KB |
| skill | 73 | 16 | 行数组 | 160.3 KB |
| itemVehicleTraitChip | 68 | 11 | 行数组 | 164.8 KB |
| humanAnimation | 59 | 2 | 行数组 | 10.1 KB |
| systemConstList | 55 | 2 | 行数组 | 8.5 KB |
| questGuide | 45 | 3 | 行数组 | 690.5 KB |
| travelPoint | 44 | 8 | 行数组 | 44.7 KB |
| trophies | 43 | 4 | 行数组 | 8.9 KB |
| wanted | 27 | 4 | 行数组 | 119.6 KB |
| record | 24 | 6 | 行数组 | 8.5 KB |
| map | 18 | 11 | 行数组 | 19.6 KB |
| chassisMount | 13 | 2 | 行数组 | 44.1 KB |
| alcohol | 12 | 4 | 行数组 | 2.8 KB |
| charaModel | 12 | 6 | 行数组 | 4.0 KB |
| character | 12 | 33 | 行数组 | 19.3 KB |
| chassis | 10 | 20 | 行数组 | 21.4 KB |
| colorPalette | 10 | 2 | 行数组 | 125.0 KB |
| bulletDamageBySpecies | 8 | 2 | 行数组 | 1.2 KB |
| job | 8 | 10 | 行数组 | 5.2 KB |
| mapObjType | 8 | 8 | 行数组 | 3.2 KB |
| skillTree | 8 | 2 | 行数组 | 61.6 KB |
| bulletAccuracyByDefenceType | 7 | 2 | 行数组 | 1.1 KB |
| strategy | 5 | 2 | 行数组 | 1.9 KB |
| shop | 2 | 2 | 行数组 | 30.8 KB |
| mapPath | 0 | 0 | — | 0.0 KB |
| mapPathPoint | 0 | 0 | — | 0.0 KB |

## 各表字段

### itemSupplier

5249 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_itemSupplierId` | str | 5249/5249 | DUMMY_ENEMY_DROP |
| `_countRates` | list[int] | 5249/5249 | [4] 10/50/30/10 |
| `_itemLots` | list/list[dict] | 5249/5249 | [5] {'_itemId': 'HWID_44_MAGNUM', '_lotRate': 1}/{'_itemId': 'HPID_SARATOGA_SUIT', '_lotRate': 1}/{'_itemId': 'HOID_HEAL_CAPSULE', '_lotRate': 1}/{'_itemId': 'VWID_S_AT_MISSILE<1-5>', '_lotRate': 1} |

字典字段 `_dict`：5249 条目，示例键 `DUMMY_ENEMY_DROP`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_itemSupplierId` | str | 5249/5249 | DUMMY_ENEMY_DROP |
| `_countRates` | list[int] | 5249/5249 | [4] 10/50/30/10 |
| `_itemLots` | list/list[dict] | 5249/5249 | [5] {'_itemId': 'HWID_44_MAGNUM', '_lotRate': 1}/{'_itemId': 'HPID_SARATOGA_SUIT', '_lotRate': 1}/{'_itemId': 'HOID_HEAL_CAPSULE', '_lotRate': 1}/{'_itemId': 'VWID_S_AT_MISSILE<1-5>', '_lotRate': 1} |

### messageText

3058 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_msgId` | str | 3058/3058 | ui_000_00_0000 |
| `_texts` | list[str] | 3058/3058 | [4] 人間/Humanity/人類/인간 |
| `_characterId` | str | 3058/3058 |  |
| `_msgType` | str | 3058/3058 | NOT_MESSAGE |
| `_imageId` | str | 3058/3058 |  |
| `_imageIdForPs4` | str | 3058/3058 |  |
| `_partyFlags` | str | 3058/3058 |  |
| `_voiceLabel` | str | 3058/3058 |  |

字典字段 `<Interface>k__BackingField`：3058 条目，示例键 `ui_000_00_0000`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_msgId` | str | 3058/3058 | ui_000_00_0000 |
| `_texts` | list[str] | 3058/3058 | [4] 人間/Humanity/人類/인간 |
| `_characterId` | str | 3058/3058 |  |
| `_msgType` | str | 3058/3058 | NOT_MESSAGE |
| `_imageId` | str | 3058/3058 |  |
| `_imageIdForPs4` | str | 3058/3058 |  |
| `_partyFlags` | str | 3058/3058 |  |
| `_voiceLabel` | str | 3058/3058 |  |

字典字段 `_dict`：3058 条目，示例键 `ui_000_00_0000`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_msgId` | str | 3058/3058 | ui_000_00_0000 |
| `_texts` | list[str] | 3058/3058 | [4] 人間/Humanity/人類/인간 |
| `_characterId` | str | 3058/3058 |  |
| `_msgType` | str | 3058/3058 | NOT_MESSAGE |
| `_imageId` | str | 3058/3058 |  |
| `_imageIdForPs4` | str | 3058/3058 |  |
| `_partyFlags` | str | 3058/3058 |  |
| `_voiceLabel` | str | 3058/3058 |  |

### mapObj

2277 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_objId` | str | 2277/2277 | OBJ_CHERBOURG_1 |
| `_objType` | str | 2277/2277 | Treasure_DONT_CLEAR |
| `_dropFirst` | str | 2277/2277 |  |
| `_dropDif` | list[str] | 2277/2277 | [5] SUP_CHERBOURG_1/SUP_CHERBOURG_1/SUP_CHERBOURG_1/SUP_CHERBOURG_1 |
| `_flagName` | str | 2277/2277 |  |

字典字段 `_dict`：2277 条目，示例键 `OBJ_CHERBOURG_1`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_objId` | str | 2277/2277 | OBJ_CHERBOURG_1 |
| `_objType` | str | 2277/2277 | Treasure_DONT_CLEAR |
| `_dropFirst` | str | 2277/2277 |  |
| `_dropDif` | list[str] | 2277/2277 | [5] SUP_CHERBOURG_1/SUP_CHERBOURG_1/SUP_CHERBOURG_1/SUP_CHERBOURG_1 |
| `_flagName` | str | 2277/2277 |  |

### battleEffect

1721 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_fxId` | str | 1721/1721 | FX_DUMMY_VC_BROKEN |
| `_effectRecords` | list[dict] | 1721/1721 | [7] {'_frameType': 'BROKEN_1_TRIGGER', '_origin': 'WEAPON', '_locator': '', '_isChild': True, '_assetName': 'FX_Damage_Trigger_00', '_sound': '', '_position': {'x': 0, 'y': 3, 'z': -3}, '_rotation': {'x': 0, 'y': 0, 'z': 0}, '_scale': {'x': 5, 'y': 5, 'z': 5}, '_delayTime': 0, '_colorTag': 1, '_destroyDelayTime': 0}/{'_frameType': 'BROKEN_1_LOOP', '_origin': 'WEAPON', '_locator': '', '_isChild': True, '_assetName': 'FX_Damage_Smoke_00_White', '_sound': '', '_position': {'x': 0, 'y': 3, 'z': -3}, '_rotation': {'x': 0, 'y': 0, 'z': 0}, '_scale': {'x': 1, 'y': 1, 'z': 1}, '_delayTime': 0, '_colorTag': 1, '_destroyDelayTime': 0}/{'_frameType': 'BROKEN_2_TRIGGER', '_origin': 'WEAPON', '_locator': '', '_isChild': True, '_assetName': 'FX_Damage_Trigger_00', '_sound': '', '_position': {'x': 0, 'y': 3, 'z': -3}, '_rotation': {'x': 0, 'y': 0, 'z': 0}, '_scale': {'x': 5, 'y': 5, 'z': 5}, '_delayTime': 0, '_colorTag': 1, '_destroyDelayTime': 0}/{'_frameType': 'BROKEN_2_LOOP', '_origin': 'WEAPON', '_locator': '', '_isChild': True, '_assetName': 'FX_Damage_Body_00', '_sound': '', '_position': {'x': 0, 'y': 3, 'z': -3}, '_rotation': {'x': 0, 'y': 0, 'z': 0}, '_scale': {'x': 1, 'y': 1, 'z': 1}, '_delayTime': 0, '_colorTag': 1, '_destroyDelayTime': 0} |

字典字段 `_dict`：1721 条目，示例键 `FX_DUMMY_VC_BROKEN`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_fxId` | str | 1721/1721 | FX_DUMMY_VC_BROKEN |
| `_effectRecords` | list[dict] | 1721/1721 | [7] {'_frameType': 'BROKEN_1_TRIGGER', '_origin': 'WEAPON', '_locator': '', '_isChild': True, '_assetName': 'FX_Damage_Trigger_00', '_sound': '', '_position': {'x': 0, 'y': 3, 'z': -3}, '_rotation': {'x': 0, 'y': 0, 'z': 0}, '_scale': {'x': 5, 'y': 5, 'z': 5}, '_delayTime': 0, '_colorTag': 1, '_destroyDelayTime': 0}/{'_frameType': 'BROKEN_1_LOOP', '_origin': 'WEAPON', '_locator': '', '_isChild': True, '_assetName': 'FX_Damage_Smoke_00_White', '_sound': '', '_position': {'x': 0, 'y': 3, 'z': -3}, '_rotation': {'x': 0, 'y': 0, 'z': 0}, '_scale': {'x': 1, 'y': 1, 'z': 1}, '_delayTime': 0, '_colorTag': 1, '_destroyDelayTime': 0}/{'_frameType': 'BROKEN_2_TRIGGER', '_origin': 'WEAPON', '_locator': '', '_isChild': True, '_assetName': 'FX_Damage_Trigger_00', '_sound': '', '_position': {'x': 0, 'y': 3, 'z': -3}, '_rotation': {'x': 0, 'y': 0, 'z': 0}, '_scale': {'x': 5, 'y': 5, 'z': 5}, '_delayTime': 0, '_colorTag': 1, '_destroyDelayTime': 0}/{'_frameType': 'BROKEN_2_LOOP', '_origin': 'WEAPON', '_locator': '', '_isChild': True, '_assetName': 'FX_Damage_Body_00', '_sound': '', '_position': {'x': 0, 'y': 3, 'z': -3}, '_rotation': {'x': 0, 'y': 0, 'z': 0}, '_scale': {'x': 1, 'y': 1, 'z': 1}, '_delayTime': 0, '_colorTag': 1, '_destroyDelayTime': 0} |

### flag

1095 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_flagId` | str | 1095/1095 | F_MAIN_EVENT_0010_0010 |
| `_flagPatterns` | list[int] | 1095/1095 | [14] 0/-1/3/-1 |

字典字段 `_dict`：1095 条目，示例键 `F_MAIN_EVENT_0010_0010`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_flagId` | str | 1095/1095 | F_MAIN_EVENT_0010_0010 |
| `_flagPatterns` | list[int] | 1095/1095 | [14] 0/-1/3/-1 |

### level

999 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_level` | int | 999/999 | 1 |
| `_requiredExp` | list[int] | 999/999 | [5] 0/0/0/0 |

字典字段 `_dict`：999 条目，示例键 `1`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_level` | int | 999/999 | 1 |
| `_requiredExp` | list[int] | 999/999 | [5] 0/0/0/0 |

### weaponRecipe

752 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_recipeId` | str | 752/752 | WRID_TEST |
| `_weaponId` | str | 752/752 | test01 |
| `_ironScrap` | float/int | 752/752 | 1 |
| `_highTechScrap` | float/int | 752/752 | 1 |
| `_materialA` | str | 752/752 | item_id01 |
| `_numA` | int | 752/752 | 1 |
| `_materialB` | str | 752/752 | item_id01 |
| `_numB` | int | 752/752 | 1 |
| `_money` | int | 752/752 | 1000 |

字典字段 `_dict`：752 条目，示例键 `WRID_TEST`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_recipeId` | str | 752/752 | WRID_TEST |
| `_weaponId` | str | 752/752 | test01 |
| `_ironScrap` | float/int | 752/752 | 1 |
| `_highTechScrap` | float/int | 752/752 | 1 |
| `_materialA` | str | 752/752 | item_id01 |
| `_numA` | int | 752/752 | 1 |
| `_materialB` | str | 752/752 | item_id01 |
| `_numB` | int | 752/752 | 1 |
| `_money` | int | 752/752 | 1000 |

### monsterSpawner

599 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_spawnSetId` | str | 599/599 | Z1_EZ001_0010 |
| `_candidates` | list[dict] | 599/599 | [1] {'_monsterId': 'EC00010', '_start': 0, '_length': 24, '_weight': 1} |

字典字段 `_dict`：599 条目，示例键 `Z1_EZ001_0010`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_spawnSetId` | str | 599/599 | Z1_EZ001_0010 |
| `_candidates` | list[dict] | 599/599 | [1] {'_monsterId': 'EC00010', '_start': 0, '_length': 24, '_weight': 1} |

### enemyAct

580 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_itemId` | str | 580/580 | 巨大アリかじる |
| `_effectId` | str | 580/580 | EZ013_00_BITE |
| `_price` | int | 580/580 | 14976 |
| `_motionNumber` | int | 580/580 | 0 |
| `_rangeException` | str | 580/580 | NONE |
| `_attack` | int | 580/580 | 0 |
| `_rangeShapeType` | str | 580/580 | SINGLE |
| `_rangeSize` | int | 580/580 | 0 |
| `_rangePickType` | str | 580/580 | LOT |
| `_aimCount` | int | 580/580 | 1 |
| `_aimEach` | bool | 580/580 | True |
| `_aimInterval` | float/int | 580/580 | 0.5 |
| `_fireCount` | int | 580/580 | 1 |
| `_fireInterval` | float/int | 580/580 | 0 |
| `_attackAttribute` | str | 580/580 | PHYSICAL |
| `_attackType` | str | 580/580 |  |
| `_attackTypeParam1` | int | 580/580 | 0 |
| `_attackTypeParam2` | int | 580/580 | 0 |
| `_bulletType` | str | 580/580 | 打撃 |
| `_rangeDistance` | int | 580/580 | 10 |
| `_accuracy` | int | 580/580 | 40 |
| `_antiaircraft` | bool | 580/580 | False |
| `_interceptable` | bool | 580/580 | False |
| `_variousActs` | list[str] | 580/580 | [3] // |
| `_changeIdTo` | str | 580/580 |  |

字典字段 `_dict`：580 条目，示例键 `巨大アリかじる`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_itemId` | str | 580/580 | 巨大アリかじる |
| `_effectId` | str | 580/580 | EZ013_00_BITE |
| `_price` | int | 580/580 | 14976 |
| `_motionNumber` | int | 580/580 | 0 |
| `_rangeException` | str | 580/580 | NONE |
| `_attack` | int | 580/580 | 0 |
| `_rangeShapeType` | str | 580/580 | SINGLE |
| `_rangeSize` | int | 580/580 | 0 |
| `_rangePickType` | str | 580/580 | LOT |
| `_aimCount` | int | 580/580 | 1 |
| `_aimEach` | bool | 580/580 | True |
| `_aimInterval` | float/int | 580/580 | 0.5 |
| `_fireCount` | int | 580/580 | 1 |
| `_fireInterval` | float/int | 580/580 | 0 |
| `_attackAttribute` | str | 580/580 | PHYSICAL |
| `_attackType` | str | 580/580 |  |
| `_attackTypeParam1` | int | 580/580 | 0 |
| `_attackTypeParam2` | int | 580/580 | 0 |
| `_bulletType` | str | 580/580 | 打撃 |
| `_rangeDistance` | int | 580/580 | 10 |
| `_accuracy` | int | 580/580 | 40 |
| `_antiaircraft` | bool | 580/580 | False |
| `_interceptable` | bool | 580/580 | False |
| `_variousActs` | list[str] | 580/580 | [3] // |
| `_changeIdTo` | str | 580/580 |  |

### itemVehicleWeapon

573 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_itemId` | str | 573/573 | VWID_C_PL_CANNON |
| `_publicNames` | list[str] | 573/573 | [4] PLTキャノン/PLT Cannon /PLT加農/PTL 캐넌 |
| `_sortNames` | list[str] | 573/573 | [4] PLきゃのん/PLT Cannon /0 PLT jia1 nong2/PTL 캐넌 |
| `_assetName` | str | 573/573 | TWEP_C004_l_00 |
| `_iconFocusName` | str | 573/573 | subIcon_cannon_black |
| `_iconDefocusName` | str | 573/573 | subIcon_cannon_white |
| `_descriptions` | list[str] | 573/573 | [4] /// |
| `_attackEffectId` | str | 573/573 | VEHICLE_CANNON_SAMPLE_0001 |
| `_brokenEffectId` | str | 573/573 | VW_BROKEN_C_PL_CANNON |
| `_effectScale` | int | 573/573 | 1 |
| `_bulletBehaviorName` | str | 573/573 |  |
| `_price` | int | 573/573 | 1800 |
| `_type` | str | 573/573 | CANNON |
| `_customType` | str | 573/573 | NORMAL_CANNON |
| `_weight` | float/int | 573/573 | 2.0999999046325684 |
| `_attack` | int | 573/573 | 330 |
| `_rangeShapeType` | str | 573/573 | SINGLE |
| `_rangeSize` | int | 573/573 | 0 |
| `_rangePickType` | str | 573/573 | LOT |
| `_aimCount` | int | 573/573 | 1 |
| `_aimEach` | bool | 573/573 | True |
| `_aimInterval` | float/int | 573/573 | 0.5 |
| `_fireCount` | int | 573/573 | 1 |
| `_fireInterval` | float/int | 573/573 | 0 |
| `_attackAttribute` | str | 573/573 | PHYSICAL |
| `_attackType` | str | 573/573 |  |
| `_attackTypeParam1` | int | 573/573 | 0 |
| `_attackTypeParam2` | int | 573/573 | 0 |
| `_bulletType` | str | 573/573 | 大弾 |
| `_rangeDistance` | int | 573/573 | 80 |
| `_accuracy` | int | 573/573 | 28 |
| `_criticalRate` | int | 573/573 | 3 |
| `_magazine` | int | 573/573 | 24 |
| `_defence` | int | 573/573 | 21 |
| `_defenceMax` | int | 573/573 | 300 |
| `_rarity` | int | 573/573 | 0 |
| `_antiaircraft` | bool | 573/573 | False |
| `_interceptable` | bool | 573/573 | False |

字典字段 `_dict`：573 条目，示例键 `VWID_C_PL_CANNON`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_itemId` | str | 573/573 | VWID_C_PL_CANNON |
| `_publicNames` | list[str] | 573/573 | [4] PLTキャノン/PLT Cannon /PLT加農/PTL 캐넌 |
| `_sortNames` | list[str] | 573/573 | [4] PLきゃのん/PLT Cannon /0 PLT jia1 nong2/PTL 캐넌 |
| `_assetName` | str | 573/573 | TWEP_C004_l_00 |
| `_iconFocusName` | str | 573/573 | subIcon_cannon_black |
| `_iconDefocusName` | str | 573/573 | subIcon_cannon_white |
| `_descriptions` | list[str] | 573/573 | [4] /// |
| `_attackEffectId` | str | 573/573 | VEHICLE_CANNON_SAMPLE_0001 |
| `_brokenEffectId` | str | 573/573 | VW_BROKEN_C_PL_CANNON |
| `_effectScale` | int | 573/573 | 1 |
| `_bulletBehaviorName` | str | 573/573 |  |
| `_price` | int | 573/573 | 1800 |
| `_type` | str | 573/573 | CANNON |
| `_customType` | str | 573/573 | NORMAL_CANNON |
| `_weight` | float/int | 573/573 | 2.0999999046325684 |
| `_attack` | int | 573/573 | 330 |
| `_rangeShapeType` | str | 573/573 | SINGLE |
| `_rangeSize` | int | 573/573 | 0 |
| `_rangePickType` | str | 573/573 | LOT |
| `_aimCount` | int | 573/573 | 1 |
| `_aimEach` | bool | 573/573 | True |
| `_aimInterval` | float/int | 573/573 | 0.5 |
| `_fireCount` | int | 573/573 | 1 |
| `_fireInterval` | float/int | 573/573 | 0 |
| `_attackAttribute` | str | 573/573 | PHYSICAL |
| `_attackType` | str | 573/573 |  |
| `_attackTypeParam1` | int | 573/573 | 0 |
| `_attackTypeParam2` | int | 573/573 | 0 |
| `_bulletType` | str | 573/573 | 大弾 |
| `_rangeDistance` | int | 573/573 | 80 |
| `_accuracy` | int | 573/573 | 28 |
| `_criticalRate` | int | 573/573 | 3 |
| `_magazine` | int | 573/573 | 24 |
| `_defence` | int | 573/573 | 21 |
| `_defenceMax` | int | 573/573 | 300 |
| `_rarity` | int | 573/573 | 0 |
| `_antiaircraft` | bool | 573/573 | False |
| `_interceptable` | bool | 573/573 | False |

### enemy

288 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_enemyId` | str | 288/288 | EC00010 |
| `_onenessId` | str | 288/288 | EC00010 |
| `_names` | list[str] | 288/288 | [4] 巨大アリ/Gargant/巨大螞蟻/거대 개미 |
| `_assetName` | str | 288/288 | EZ013_00 |
| `_scaleMin` | float/int | 288/288 | 1.75 |
| `_scaleMax` | float/int | 288/288 | 3 |
| `_baseColor` | dict | 288/288 | {'r': 0, 'g': 0, 'b': 0, 'a': 1} |
| `_effectId` | str | 288/288 | EC00010 |
| `_battleBGM` | str | 288/288 |  |
| `_hpMax` | int | 288/288 | 50 |
| `_attack` | int | 288/288 | 30 |
| `_defend` | int | 288/288 | 30 |
| `_neutralizeAttackThreshold` | int | 288/288 | 0 |
| `_agility` | int | 288/288 | 12 |
| `_accuracy` | int | 288/288 | 0 |
| `_criticalRate` | int | 288/288 | 1 |
| `_dodge` | int | 288/288 | 0 |
| `_species` | str | 288/288 | バイオ |
| `_defenceType` | str | 288/288 | 地上 |
| `_sonz` | bool | 288/288 | False |
| `_physicalResistance` | int | 288/288 | 0 |
| `_fireResistance` | int | 288/288 | 0 |
| `_beamResistance` | int | 288/288 | 0 |
| `_lightningResistance` | int | 288/288 | 0 |
| `_sonicResistance` | int | 288/288 | 0 |
| `_coldResistance` | int | 288/288 | -20 |
| `_instadeathResistance` | int | 288/288 | 0 |
| `_battleInAttackType` | str | 288/288 |  |
| `_eyesightDistance` | int | 288/288 | 50 |
| `_eyesightAngle` | int | 288/288 | 20 |
| `_sightlessKeepTime` | float/int | 288/288 | 0.30000001192092896 |
| `_distancingLimit` | int | 288/288 | 30 |
| `_cautionTimeBySecond` | float/int | 288/288 | 15 |
| `_neverBattle` | bool | 288/288 | False |
| `_noncooperative` | bool | 288/288 | False |
| `_seekHelp` | bool | 288/288 | False |
| `_actPattern` | str | 288/288 | KANZEN_K |
| `_enemyActIds` | list[str] | 288/288 | [6] 巨大アリかじる/// |
| `_dynamicFlagId` | str | 288/288 |  |
| `_dynamicEnemyIds` | list[str] | 288/288 | [5] /// |
| `_exp` | int | 288/288 | 3 |
| `_gold` | int | 288/288 | 2 |
| `_itemSupplierId` | list[str] | 288/288 | [3] SUP_EC00010_N/SUP_EC00010_N/SUP_EC00010_H |
| `_libraryPosition` | dict | 288/288 | {'x': 0, 'y': 0, 'z': 0} |
| `_libraryScale` | float/int | 288/288 | 5 |
| `_libraryRotation` | dict | 288/288 | {'x': 0.44249898195266724, 'y': 0.05… |
| `_descriptions` | list[str] | 288/288 | [4] 遺伝子操作されたアリが、 汚染された地上で変異を繰り返して 巨大化し、狂暴化した。/Ants mutated by toxic soil. As violent as they are large./被操作了基因的螞蟻 在遭到汙染的地面經過重複變異， 變得巨大且狂暴。/유전자 조작된 개미가 오염된 지상에서 변이를 반복하여 거대, 광포해졌다. |

字典字段 `_dict`：288 条目，示例键 `EC00010`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_enemyId` | str | 288/288 | EC00010 |
| `_onenessId` | str | 288/288 | EC00010 |
| `_names` | list[str] | 288/288 | [4] 巨大アリ/Gargant/巨大螞蟻/거대 개미 |
| `_assetName` | str | 288/288 | EZ013_00 |
| `_scaleMin` | float/int | 288/288 | 1.75 |
| `_scaleMax` | float/int | 288/288 | 3 |
| `_baseColor` | dict | 288/288 | {'r': 0, 'g': 0, 'b': 0, 'a': 1} |
| `_effectId` | str | 288/288 | EC00010 |
| `_battleBGM` | str | 288/288 |  |
| `_hpMax` | int | 288/288 | 50 |
| `_attack` | int | 288/288 | 30 |
| `_defend` | int | 288/288 | 30 |
| `_neutralizeAttackThreshold` | int | 288/288 | 0 |
| `_agility` | int | 288/288 | 12 |
| `_accuracy` | int | 288/288 | 0 |
| `_criticalRate` | int | 288/288 | 1 |
| `_dodge` | int | 288/288 | 0 |
| `_species` | str | 288/288 | バイオ |
| `_defenceType` | str | 288/288 | 地上 |
| `_sonz` | bool | 288/288 | False |
| `_physicalResistance` | int | 288/288 | 0 |
| `_fireResistance` | int | 288/288 | 0 |
| `_beamResistance` | int | 288/288 | 0 |
| `_lightningResistance` | int | 288/288 | 0 |
| `_sonicResistance` | int | 288/288 | 0 |
| `_coldResistance` | int | 288/288 | -20 |
| `_instadeathResistance` | int | 288/288 | 0 |
| `_battleInAttackType` | str | 288/288 |  |
| `_eyesightDistance` | int | 288/288 | 50 |
| `_eyesightAngle` | int | 288/288 | 20 |
| `_sightlessKeepTime` | float/int | 288/288 | 0.30000001192092896 |
| `_distancingLimit` | int | 288/288 | 30 |
| `_cautionTimeBySecond` | float/int | 288/288 | 15 |
| `_neverBattle` | bool | 288/288 | False |
| `_noncooperative` | bool | 288/288 | False |
| `_seekHelp` | bool | 288/288 | False |
| `_actPattern` | str | 288/288 | KANZEN_K |
| `_enemyActIds` | list[str] | 288/288 | [6] 巨大アリかじる/// |
| `_dynamicFlagId` | str | 288/288 |  |
| `_dynamicEnemyIds` | list[str] | 288/288 | [5] /// |
| `_exp` | int | 288/288 | 3 |
| `_gold` | int | 288/288 | 2 |
| `_itemSupplierId` | list[str] | 288/288 | [3] SUP_EC00010_N/SUP_EC00010_N/SUP_EC00010_H |
| `_libraryPosition` | dict | 288/288 | {'x': 0, 'y': 0, 'z': 0} |
| `_libraryScale` | float/int | 288/288 | 5 |
| `_libraryRotation` | dict | 288/288 | {'x': 0.44249898195266724, 'y': 0.05… |
| `_descriptions` | list[str] | 288/288 | [4] 遺伝子操作されたアリが、 汚染された地上で変異を繰り返して 巨大化し、狂暴化した。/Ants mutated by toxic soil. As violent as they are large./被操作了基因的螞蟻 在遭到汙染的地面經過重複變異， 變得巨大且狂暴。/유전자 조작된 개미가 오염된 지상에서 변이를 반복하여 거대, 광포해졌다. |

### actSpecial

271 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_attackTypeId` | str | 271/271 | NO_ATK |
| `_actVoiceId` | str | 271/271 |  |
| `_voiceId` | str | 271/271 |  |
| `_voiceId2` | str | 271/271 |  |
| `_percent` | int | 271/271 | 100 |
| `_buffId` | list[str] | 271/271 | [3] // |
| `_target` | list[bool] | 271/271 | [3] False/False/False |
| `_timing` | list[bool] | 271/271 | [3] False/False/False |

字典字段 `_dict`：271 条目，示例键 `NO_ATK`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_attackTypeId` | str | 271/271 | NO_ATK |
| `_actVoiceId` | str | 271/271 |  |
| `_voiceId` | str | 271/271 |  |
| `_voiceId2` | str | 271/271 |  |
| `_percent` | int | 271/271 | 100 |
| `_buffId` | list[str] | 271/271 | [3] // |
| `_target` | list[bool] | 271/271 | [3] False/False/False |
| `_timing` | list[bool] | 271/271 | [3] False/False/False |

### itemHumanOther

249 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_itemId` | str | 249/249 | HOID_MUZZLE_S |
| `_publicNames` | list[str] | 249/249 | [4] 小型キャノンマズル/Small Cannon Muzzle/小型加農砲口/소형 캐넌 머즐 |
| `_sortNames` | list[str] | 249/249 | [4] こがたきゃのんまずる/Small Cannon Muzzle/xiao3 xing2 jia1 nong2 pao4 kou3/소형 캐넌 머즐 |
| `_proxyWeaponId` | str | 249/249 |  |
| `_iconFocusName` | str | 249/249 | subIcon_material_black |
| `_iconDefocusName` | str | 249/249 | subIcon_material_white |
| `_descriptions` | list[str] | 249/249 | [4] パーツの生産に必要な素材。 この世界では、モンスターの残骸も 貴重な資源となる。/Component. In this world, monster remains are valuable resources./生產零件所需的材料。 在這個世界，怪物的殘骸 也是寶貴的資源。/파츠 생산에 필요한 소재. 이 세계에서는 몬스터의 잔해도 귀중한 자원이 된다. |
| `_customFlag` | str | 249/249 | SF_MATERIAL_FIRST_TIME |
| `_effectId` | str | 249/249 | DUMMY_ITEM_CURE |
| `_effectScale` | int | 249/249 | 1 |
| `_price` | int | 249/249 | 350 |
| `_motionId` | str | 249/249 | アイテム使用 |
| `_type` | str | 249/249 | MATERIAL |
| `_targetType` | str | 249/249 | NONE |
| `_processType` | str | 249/249 | FLAG_ITEM |
| `_params` | list[float]/list[int] | 249/249 | [2] 0/0 |
| `_attack` | int | 249/249 | 100 |
| `_rangeShapeType` | str | 249/249 | NOT_WEAPON |
| `_rangeSize` | int | 249/249 | 0 |
| `_rangePickType` | str | 249/249 | LOT |
| `_aimCount` | int | 249/249 | 1 |
| `_aimEach` | bool | 249/249 | True |
| `_aimInterval` | float/int | 249/249 | 0.5 |
| `_fireCount` | int | 249/249 | 1 |
| `_fireInterval` | int | 249/249 | 0 |
| `_attackAttribute` | str | 249/249 | PHYSICAL |
| `_attackType` | str | 249/249 |  |
| `_attackTypeParam1` | int | 249/249 | 0 |
| `_attackTypeParam2` | int | 249/249 | 0 |
| `_bulletType` | str | 249/249 | 大弾 |
| `_rangeDistance` | int | 249/249 | 1 |
| `_accuracy` | int | 249/249 | 1 |
| `_interceptable` | bool | 249/249 | False |
| `_skills` | list[bool] | 249/249 | [6] False/False/False/False |
| `_aiPatterns` | list[str] | 249/249 | [3] // |

字典字段 `_dict`：249 条目，示例键 `HOID_MUZZLE_S`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_itemId` | str | 249/249 | HOID_MUZZLE_S |
| `_publicNames` | list[str] | 249/249 | [4] 小型キャノンマズル/Small Cannon Muzzle/小型加農砲口/소형 캐넌 머즐 |
| `_sortNames` | list[str] | 249/249 | [4] こがたきゃのんまずる/Small Cannon Muzzle/xiao3 xing2 jia1 nong2 pao4 kou3/소형 캐넌 머즐 |
| `_proxyWeaponId` | str | 249/249 |  |
| `_iconFocusName` | str | 249/249 | subIcon_material_black |
| `_iconDefocusName` | str | 249/249 | subIcon_material_white |
| `_descriptions` | list[str] | 249/249 | [4] パーツの生産に必要な素材。 この世界では、モンスターの残骸も 貴重な資源となる。/Component. In this world, monster remains are valuable resources./生產零件所需的材料。 在這個世界，怪物的殘骸 也是寶貴的資源。/파츠 생산에 필요한 소재. 이 세계에서는 몬스터의 잔해도 귀중한 자원이 된다. |
| `_customFlag` | str | 249/249 | SF_MATERIAL_FIRST_TIME |
| `_effectId` | str | 249/249 | DUMMY_ITEM_CURE |
| `_effectScale` | int | 249/249 | 1 |
| `_price` | int | 249/249 | 350 |
| `_motionId` | str | 249/249 | アイテム使用 |
| `_type` | str | 249/249 | MATERIAL |
| `_targetType` | str | 249/249 | NONE |
| `_processType` | str | 249/249 | FLAG_ITEM |
| `_params` | list[float]/list[int] | 249/249 | [2] 0/0 |
| `_attack` | int | 249/249 | 100 |
| `_rangeShapeType` | str | 249/249 | NOT_WEAPON |
| `_rangeSize` | int | 249/249 | 0 |
| `_rangePickType` | str | 249/249 | LOT |
| `_aimCount` | int | 249/249 | 1 |
| `_aimEach` | bool | 249/249 | True |
| `_aimInterval` | float/int | 249/249 | 0.5 |
| `_fireCount` | int | 249/249 | 1 |
| `_fireInterval` | int | 249/249 | 0 |
| `_attackAttribute` | str | 249/249 | PHYSICAL |
| `_attackType` | str | 249/249 |  |
| `_attackTypeParam1` | int | 249/249 | 0 |
| `_attackTypeParam2` | int | 249/249 | 0 |
| `_bulletType` | str | 249/249 | 大弾 |
| `_rangeDistance` | int | 249/249 | 1 |
| `_accuracy` | int | 249/249 | 1 |
| `_interceptable` | bool | 249/249 | False |
| `_skills` | list[bool] | 249/249 | [6] False/False/False/False |
| `_aiPatterns` | list[str] | 249/249 | [3] // |

### itemHumanWeapon

153 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_itemId` | str | 153/153 | HUMAN_WEAPON_SUDE |
| `_publicNames` | list[str] | 153/153 | [4] すで/Unarmed/徒手/맨손 |
| `_sortNames` | list[str] | 153/153 | [4] すで/Unarmed/tu2 shou3/맨손 |
| `_assetName` | str | 153/153 | PWEP_W700_00 |
| `_iconFocusName` | str | 153/153 | listIcon_weapon_black |
| `_iconDefocusName` | str | 153/153 | listIcon_weapon |
| `_descriptions` | list[str] | 153/153 | [4] /// |
| `_effectId` | str | 153/153 | HUMAN_WEAPON_SUDE |
| `_locatorName` | str | 153/153 | __R_WEAPON |
| `_effectScale` | float/int | 153/153 | 1 |
| `_price` | int | 153/153 | 500 |
| `_motionId` | str | 153/153 | パンチ |
| `_type` | str | 153/153 | 10_パンチ |
| `_forDogsOnly` | bool | 153/153 | False |
| `_profession` | str | 153/153 |  |
| `_attack` | int | 153/153 | 0 |
| `_rangeShapeType` | str | 153/153 | SINGLE |
| `_rangeSize` | int | 153/153 | 0 |
| `_rangePickType` | str | 153/153 | LOT |
| `_aimCount` | int | 153/153 | 1 |
| `_aimEach` | bool | 153/153 | True |
| `_aimInterval` | float/int | 153/153 | 0.5 |
| `_fireCount` | int | 153/153 | 1 |
| `_fireInterval` | float | 153/153 | 0.10000000149011612 |
| `_attackAttribute` | str | 153/153 | PHYSICAL |
| `_attackType` | str | 153/153 |  |
| `_attackTypeParam1` | int | 153/153 | 0 |
| `_attackTypeParam2` | int | 153/153 | 0 |
| `_bulletType` | str | 153/153 | 大弾 |
| `_rangeDistance` | int | 153/153 | 1 |
| `_accuracy` | int | 153/153 | 1 |
| `_criticalRate` | int | 153/153 | 1 |
| `_criticalRateJobBonus` | int | 153/153 | 0 |
| `_antiaircraft` | bool | 153/153 | False |
| `_interceptable` | bool | 153/153 | False |

字典字段 `_dict`：153 条目，示例键 `HUMAN_WEAPON_SUDE`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_itemId` | str | 153/153 | HUMAN_WEAPON_SUDE |
| `_publicNames` | list[str] | 153/153 | [4] すで/Unarmed/徒手/맨손 |
| `_sortNames` | list[str] | 153/153 | [4] すで/Unarmed/tu2 shou3/맨손 |
| `_assetName` | str | 153/153 | PWEP_W700_00 |
| `_iconFocusName` | str | 153/153 | listIcon_weapon_black |
| `_iconDefocusName` | str | 153/153 | listIcon_weapon |
| `_descriptions` | list[str] | 153/153 | [4] /// |
| `_effectId` | str | 153/153 | HUMAN_WEAPON_SUDE |
| `_locatorName` | str | 153/153 | __R_WEAPON |
| `_effectScale` | float/int | 153/153 | 1 |
| `_price` | int | 153/153 | 500 |
| `_motionId` | str | 153/153 | パンチ |
| `_type` | str | 153/153 | 10_パンチ |
| `_forDogsOnly` | bool | 153/153 | False |
| `_profession` | str | 153/153 |  |
| `_attack` | int | 153/153 | 0 |
| `_rangeShapeType` | str | 153/153 | SINGLE |
| `_rangeSize` | int | 153/153 | 0 |
| `_rangePickType` | str | 153/153 | LOT |
| `_aimCount` | int | 153/153 | 1 |
| `_aimEach` | bool | 153/153 | True |
| `_aimInterval` | float/int | 153/153 | 0.5 |
| `_fireCount` | int | 153/153 | 1 |
| `_fireInterval` | float | 153/153 | 0.10000000149011612 |
| `_attackAttribute` | str | 153/153 | PHYSICAL |
| `_attackType` | str | 153/153 |  |
| `_attackTypeParam1` | int | 153/153 | 0 |
| `_attackTypeParam2` | int | 153/153 | 0 |
| `_bulletType` | str | 153/153 | 大弾 |
| `_rangeDistance` | int | 153/153 | 1 |
| `_accuracy` | int | 153/153 | 1 |
| `_criticalRate` | int | 153/153 | 1 |
| `_criticalRateJobBonus` | int | 153/153 | 0 |
| `_antiaircraft` | bool | 153/153 | False |
| `_interceptable` | bool | 153/153 | False |

### systemConst

153 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_name` | str | 153/153 | SECONDS_IN_DAY |
| `_value` | float/int | 153/153 | 900 |

字典字段 `_dict`：153 条目，示例键 `SECONDS_IN_DAY`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_name` | str | 153/153 | SECONDS_IN_DAY |
| `_value` | float/int | 153/153 | 900 |

### buff

149 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_buffId` | str | 149/149 | BF_GUARD_PG |
| `_buffGroup` | str | 149/149 | GUARD |
| `_text` | str | 149/149 |  |
| `_textColorId` | str | 149/149 |  |
| `_duplicateRule` | int | 149/149 | 20 |
| `_min` | int | 149/149 | 1 |
| `_max` | int | 149/149 | 1 |
| `_attack` | int | 149/149 | 0 |
| `_defence` | int | 149/149 | 0 |
| `_agility` | int | 149/149 | 0 |
| `_accuracy` | int | 149/149 | 0 |
| `_criticalRate` | int | 149/149 | 0 |
| `_dodgeRate` | int | 149/149 | 0 |
| `_physicalResistance` | int | 149/149 | 0 |
| `_fireResistance` | int | 149/149 | 0 |
| `_beamResistance` | int | 149/149 | 0 |
| `_lightningResistance` | int | 149/149 | 0 |
| `_sonicResistance` | int | 149/149 | 0 |
| `_coldResistance` | int | 149/149 | 0 |
| `_instadeathResistance` | int | 149/149 | 0 |
| `_damageCoef` | float/int | 149/149 | 0.5 |
| `_damageAdd` | int | 149/149 | 0 |
| `_physicalDamageMin` | int | 149/149 | 0 |
| `_physicalDamageMax` | int | 149/149 | 0 |
| `_fireDamageMin` | int | 149/149 | 0 |
| `_fireDamageMax` | int | 149/149 | 0 |
| `_beamDamageMin` | int | 149/149 | 0 |
| `_beamDamageMax` | int | 149/149 | 0 |
| `_lightningDamageMin` | int | 149/149 | 0 |
| `_lightningDamageMax` | int | 149/149 | 0 |
| `_sonicDamageMin` | int | 149/149 | 0 |
| `_sonicDamageMax` | int | 149/149 | 0 |
| `_coldDamageMin` | int | 149/149 | 0 |
| `_coldDamageMax` | int | 149/149 | 0 |
| `_instadeathDamageMin` | int | 149/149 | 0 |
| `_instadeathDamageMax` | int | 149/149 | 0 |
| `_continuousEffect` | str | 149/149 |  |
| `_invokeEffect` | str | 149/149 |  |
| `_uiEffect` | str | 149/149 |  |

字典字段 `_dict`：149 条目，示例键 `BF_GUARD_PG`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_buffId` | str | 149/149 | BF_GUARD_PG |
| `_buffGroup` | str | 149/149 | GUARD |
| `_text` | str | 149/149 |  |
| `_textColorId` | str | 149/149 |  |
| `_duplicateRule` | int | 149/149 | 20 |
| `_min` | int | 149/149 | 1 |
| `_max` | int | 149/149 | 1 |
| `_attack` | int | 149/149 | 0 |
| `_defence` | int | 149/149 | 0 |
| `_agility` | int | 149/149 | 0 |
| `_accuracy` | int | 149/149 | 0 |
| `_criticalRate` | int | 149/149 | 0 |
| `_dodgeRate` | int | 149/149 | 0 |
| `_physicalResistance` | int | 149/149 | 0 |
| `_fireResistance` | int | 149/149 | 0 |
| `_beamResistance` | int | 149/149 | 0 |
| `_lightningResistance` | int | 149/149 | 0 |
| `_sonicResistance` | int | 149/149 | 0 |
| `_coldResistance` | int | 149/149 | 0 |
| `_instadeathResistance` | int | 149/149 | 0 |
| `_damageCoef` | float/int | 149/149 | 0.5 |
| `_damageAdd` | int | 149/149 | 0 |
| `_physicalDamageMin` | int | 149/149 | 0 |
| `_physicalDamageMax` | int | 149/149 | 0 |
| `_fireDamageMin` | int | 149/149 | 0 |
| `_fireDamageMax` | int | 149/149 | 0 |
| `_beamDamageMin` | int | 149/149 | 0 |
| `_beamDamageMax` | int | 149/149 | 0 |
| `_lightningDamageMin` | int | 149/149 | 0 |
| `_lightningDamageMax` | int | 149/149 | 0 |
| `_sonicDamageMin` | int | 149/149 | 0 |
| `_sonicDamageMax` | int | 149/149 | 0 |
| `_coldDamageMin` | int | 149/149 | 0 |
| `_coldDamageMax` | int | 149/149 | 0 |
| `_instadeathDamageMin` | int | 149/149 | 0 |
| `_instadeathDamageMax` | int | 149/149 | 0 |
| `_continuousEffect` | str | 149/149 |  |
| `_invokeEffect` | str | 149/149 |  |
| `_uiEffect` | str | 149/149 |  |

### itemHumanProtector

140 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_itemId` | str | 140/140 | HPID_EMERGENCY_COWL |
| `_publicNames` | list[str] | 140/140 | [4] 防災ずきん/Emergency hood/防災頭巾/방재 두건 |
| `_sortNames` | list[str] | 140/140 | [4] ぼうさいずきん/Emergency hood/fang2 zai1 tou2 jin1/방재 두건 |
| `_assetName` | str | 140/140 | HUMANPROTECTER_SAMPLE_001 |
| `_iconFocusName` | str | 140/140 | listIcon_head_black |
| `_iconDefocusName` | str | 140/140 | listIcon_head |
| `_descriptions` | list[str] | 140/140 | [4] 災害に備えて備蓄されていた 防災用の頭装備。 簡素なクッションで頭部を守る。/Disaster-prevention headgear. Has a simple internal cushion./為了災害所儲備的 防災用頭部裝備。 利用簡樸的軟墊保護頭部。/재해를 대비해 비축되어 있던 방재용 머리 장비. 간소한 쿠션으로 머리를 보호한다. |
| `_price` | int | 140/140 | 30 |
| `_type` | str | 140/140 | HEAD |
| `_forDogsOnly` | bool | 140/140 | False |
| `_defence` | int | 140/140 | 6 |
| `_dodge` | int | 140/140 | 2 |
| `_physicalResistance` | int | 140/140 | 0 |
| `_fireResistance` | int | 140/140 | 0 |
| `_beamResistance` | int | 140/140 | 0 |
| `_lightningResistance` | int | 140/140 | 0 |
| `_sonicResistance` | int | 140/140 | 0 |
| `_coldResistance` | int | 140/140 | 0 |
| `_instadeathResistance` | int | 140/140 | 0 |
| `_strengthGrowth` | int | 140/140 | 0 |
| `_staminaGrowth` | int | 140/140 | 0 |
| `_agilityGrowth` | int | 140/140 | 0 |
| `_accuracyGrowth` | int | 140/140 | 0 |
| `_criticalRateGrowth` | int | 140/140 | 0 |

字典字段 `_dict`：140 条目，示例键 `HPID_EMERGENCY_COWL`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_itemId` | str | 140/140 | HPID_EMERGENCY_COWL |
| `_publicNames` | list[str] | 140/140 | [4] 防災ずきん/Emergency hood/防災頭巾/방재 두건 |
| `_sortNames` | list[str] | 140/140 | [4] ぼうさいずきん/Emergency hood/fang2 zai1 tou2 jin1/방재 두건 |
| `_assetName` | str | 140/140 | HUMANPROTECTER_SAMPLE_001 |
| `_iconFocusName` | str | 140/140 | listIcon_head_black |
| `_iconDefocusName` | str | 140/140 | listIcon_head |
| `_descriptions` | list[str] | 140/140 | [4] 災害に備えて備蓄されていた 防災用の頭装備。 簡素なクッションで頭部を守る。/Disaster-prevention headgear. Has a simple internal cushion./為了災害所儲備的 防災用頭部裝備。 利用簡樸的軟墊保護頭部。/재해를 대비해 비축되어 있던 방재용 머리 장비. 간소한 쿠션으로 머리를 보호한다. |
| `_price` | int | 140/140 | 30 |
| `_type` | str | 140/140 | HEAD |
| `_forDogsOnly` | bool | 140/140 | False |
| `_defence` | int | 140/140 | 6 |
| `_dodge` | int | 140/140 | 2 |
| `_physicalResistance` | int | 140/140 | 0 |
| `_fireResistance` | int | 140/140 | 0 |
| `_beamResistance` | int | 140/140 | 0 |
| `_lightningResistance` | int | 140/140 | 0 |
| `_sonicResistance` | int | 140/140 | 0 |
| `_coldResistance` | int | 140/140 | 0 |
| `_instadeathResistance` | int | 140/140 | 0 |
| `_strengthGrowth` | int | 140/140 | 0 |
| `_staminaGrowth` | int | 140/140 | 0 |
| `_agilityGrowth` | int | 140/140 | 0 |
| `_accuracyGrowth` | int | 140/140 | 0 |
| `_criticalRateGrowth` | int | 140/140 | 0 |

### itemVehicleEngine

101 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_itemId` | str | 101/101 | ENGINE_RUSTED_ENGINE |
| `_publicNames` | list[str] | 101/101 | [4] さびたエンジン/Rusty Engine/鏽蝕引擎/녹슨 엔진 |
| `_sortNames` | list[str] | 101/101 | [4] さびたえんじん/Rusty Engine/xiu4 shi2 yin3 qing2/녹슨 엔진 |
| `_assetName` | str | 101/101 | VEHICLEENGINE_SAMPLE_001 |
| `_iconFocusName` | str | 101/101 | subIcon_engine_black |
| `_iconDefocusName` | str | 101/101 | subIcon_engine_white |
| `_descriptions` | list[str] | 101/101 | [4] アイテムの説明を入力してください/アイテムの説明を入力してください/アイテムの説明を入力してください/アイテムの説明を入力してください |
| `_price` | int | 101/101 | 100 |
| `_weight` | float/int | 101/101 | 0.699999988079071 |
| `_defence` | int | 101/101 | 5 |
| `_defenceMax` | int | 101/101 | 135 |
| `_engineTrait` | str | 101/101 | ノーマル |
| `_loadCapability` | float/int | 101/101 | 3.5 |
| `_rarity` | int | 101/101 | 1 |

字典字段 `_dict`：101 条目，示例键 `ENGINE_RUSTED_ENGINE`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_itemId` | str | 101/101 | ENGINE_RUSTED_ENGINE |
| `_publicNames` | list[str] | 101/101 | [4] さびたエンジン/Rusty Engine/鏽蝕引擎/녹슨 엔진 |
| `_sortNames` | list[str] | 101/101 | [4] さびたえんじん/Rusty Engine/xiu4 shi2 yin3 qing2/녹슨 엔진 |
| `_assetName` | str | 101/101 | VEHICLEENGINE_SAMPLE_001 |
| `_iconFocusName` | str | 101/101 | subIcon_engine_black |
| `_iconDefocusName` | str | 101/101 | subIcon_engine_white |
| `_descriptions` | list[str] | 101/101 | [4] アイテムの説明を入力してください/アイテムの説明を入力してください/アイテムの説明を入力してください/アイテムの説明を入力してください |
| `_price` | int | 101/101 | 100 |
| `_weight` | float/int | 101/101 | 0.699999988079071 |
| `_defence` | int | 101/101 | 5 |
| `_defenceMax` | int | 101/101 | 135 |
| `_engineTrait` | str | 101/101 | ノーマル |
| `_loadCapability` | float/int | 101/101 | 3.5 |
| `_rarity` | int | 101/101 | 1 |

### skill

73 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_skillId` | str | 73/73 | SCENT_OF_PREY |
| `_publicNames` | list[str] | 73/73 | [4] 獲物の匂い/Prey Scent/獵物的氣味/사냥감의 냄새 |
| `_skillType` | str | 73/73 | ACTIVE_ONLY_OUT_BATTLE |
| `_condition` | str | 73/73 | HUMAN_VEHICLE |
| `_selectItem` | str | 73/73 | NONE |
| `_targetType` | str | 73/73 | NONE |
| `_selfBuff` | str | 73/73 |  |
| `_targetsBuff` | str | 73/73 |  |
| `_params` | list[int] | 73/73 | [5] 100/200/400/600 |
| `_counts` | list[int] | 73/73 | [5] 1/3/5/7 |
| `_voiceId` | str | 73/73 |  |
| `_motionId` | str | 73/73 | アイテム使用 |
| `_effectId` | str | 73/73 | HUMAN_SKILL_SCENT_OF_PREY |
| `_effectScale` | int | 73/73 | 1 |
| `_descriptions` | list[str] | 73/73 | [4] 自分の半径<VALUE>メートルに どんなモンスターが出現するかを、 一瞬でかぎわける。/Detect any monster within a <VALUE> meter radius of you./自己半徑<VALUE>公尺之內 出現了什麼樣的怪物， 變得能瞬間一目了然。/자신의 반경 <VALUE>미터에 어떤 몬스터가 출현할지를 순식간에 분간한다. |
| `_aiPatterns` | list[str] | 73/73 | [3] 使わない/味方HP90%以下/ランダムで使う |

字典字段 `_dict`：73 条目，示例键 `SCENT_OF_PREY`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_skillId` | str | 73/73 | SCENT_OF_PREY |
| `_publicNames` | list[str] | 73/73 | [4] 獲物の匂い/Prey Scent/獵物的氣味/사냥감의 냄새 |
| `_skillType` | str | 73/73 | ACTIVE_ONLY_OUT_BATTLE |
| `_condition` | str | 73/73 | HUMAN_VEHICLE |
| `_selectItem` | str | 73/73 | NONE |
| `_targetType` | str | 73/73 | NONE |
| `_selfBuff` | str | 73/73 |  |
| `_targetsBuff` | str | 73/73 |  |
| `_params` | list[int] | 73/73 | [5] 100/200/400/600 |
| `_counts` | list[int] | 73/73 | [5] 1/3/5/7 |
| `_voiceId` | str | 73/73 |  |
| `_motionId` | str | 73/73 | アイテム使用 |
| `_effectId` | str | 73/73 | HUMAN_SKILL_SCENT_OF_PREY |
| `_effectScale` | int | 73/73 | 1 |
| `_descriptions` | list[str] | 73/73 | [4] 自分の半径<VALUE>メートルに どんなモンスターが出現するかを、 一瞬でかぎわける。/Detect any monster within a <VALUE> meter radius of you./自己半徑<VALUE>公尺之內 出現了什麼樣的怪物， 變得能瞬間一目了然。/자신의 반경 <VALUE>미터에 어떤 몬스터가 출현할지를 순식간에 분간한다. |
| `_aiPatterns` | list[str] | 73/73 | [3] 使わない/味方HP90%以下/ランダムで使う |

### itemVehicleTraitChip

68 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_itemId` | str | 68/68 | VCID_DOUBLE_RUSH |
| `_publicNames` | list[str] | 68/68 | [4] ダブルラッシュ/Double Rush/雙重猛攻/더블 러시 |
| `_sortNames` | list[str] | 68/68 | [4] だぶるらっしゅ/Double Rush/shuang1 zhong4 meng3 gong1/더블 러시 |
| `_iconFocusName` | str | 68/68 | subIcon_characteristic_black |
| `_iconDefocusName` | str | 68/68 | subIcon_characteristic_white |
| `_descriptions` | list[str] | 68/68 | [4] シャシーのソケットに差しこんで 特性を付与するマイクロチップ。 穴１穴２の兵器を同時発射する。/A microchip that allows you to fire weapons from ports 1 and 2 at the same time./插入底盤插槽， 賦予特性的微型晶片。 同時發射孔１、孔２的兵器。/섀시의 소켓에 장착해 특성을 부여하는 마이크로칩. 구멍1~2의 병기를 동시에 발사한다. |
| `_price` | int | 68/68 | 30000 |
| `_useTiming` | str | 68/68 | ACTIVE_ALWAYS |
| `_processType` | str | 68/68 | RASH |
| `_params` | list[float]/list[int] | 68/68 | [4] 2/0/0/0 |
| `_aiPatterns` | list[str] | 68/68 | [3] // |

字典字段 `_dict`：68 条目，示例键 `VCID_DOUBLE_RUSH`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_itemId` | str | 68/68 | VCID_DOUBLE_RUSH |
| `_publicNames` | list[str] | 68/68 | [4] ダブルラッシュ/Double Rush/雙重猛攻/더블 러시 |
| `_sortNames` | list[str] | 68/68 | [4] だぶるらっしゅ/Double Rush/shuang1 zhong4 meng3 gong1/더블 러시 |
| `_iconFocusName` | str | 68/68 | subIcon_characteristic_black |
| `_iconDefocusName` | str | 68/68 | subIcon_characteristic_white |
| `_descriptions` | list[str] | 68/68 | [4] シャシーのソケットに差しこんで 特性を付与するマイクロチップ。 穴１穴２の兵器を同時発射する。/A microchip that allows you to fire weapons from ports 1 and 2 at the same time./插入底盤插槽， 賦予特性的微型晶片。 同時發射孔１、孔２的兵器。/섀시의 소켓에 장착해 특성을 부여하는 마이크로칩. 구멍1~2의 병기를 동시에 발사한다. |
| `_price` | int | 68/68 | 30000 |
| `_useTiming` | str | 68/68 | ACTIVE_ALWAYS |
| `_processType` | str | 68/68 | RASH |
| `_params` | list[float]/list[int] | 68/68 | [4] 2/0/0/0 |
| `_aiPatterns` | list[str] | 68/68 | [3] // |

### humanAnimation

59 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_animationId` | str | 59/59 | 待機 |
| `_motionCode` | int | 59/59 | 10010 |

字典字段 `_dict`：59 条目，示例键 `待機`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_animationId` | str | 59/59 | 待機 |
| `_motionCode` | int | 59/59 | 10010 |

### systemConstList

55 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_name` | str | 55/55 | BUFFCOLOR_010_10_0010 |
| `_value` | list[int] | 55/55 | [6] 247/109/109/254 |

字典字段 `_dict`：55 条目，示例键 `BUFFCOLOR_010_10_0010`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_name` | str | 55/55 | BUFFCOLOR_010_10_0010 |
| `_value` | list[int] | 55/55 | [6] 247/109/109/254 |

### questGuide

45 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_questId` | str | 45/45 | QUEST_MAIN_0010 |
| `_questType` | str | 45/45 | MAIN |
| `_checkPoints` | list[dict] | 45/45 | [5] {'_bit': 0, '_indoorScene': '', '_indoorTarget': '', '_questNames': ['過去からの通信', 'Message from the past', '來自過去的通訊', '과거에서 온 통신'], '_descriptions': ['砂漠にそびえ立つ巨大な建造物から\n繰り返し流れるアナウンス。\n\n誰かが、モンスター・ハンターを\n探しているようだ。\n\n戦車を駆ってモンスターをぶっ倒す\n人類最後の賞金稼ぎを！', "A massive structure in the desert broadcasts a looping message...\n\nSomeone is seeking monster hunters.\n\nRiding tanks as chariots... Slaying monsters with overwhelming firepower. Mankind's final hope.", '從聳立於沙漠中的巨大建築物裡\n傳來了不斷重複的廣播聲響。\n\n似乎是有人正在尋求\n怪物獵人的樣子。\n\n駕駛戰車打倒怪物，\n成為人類最後的獎金獵人吧！', '사막에 우뚝 치솟은 거대한 건조물에서\n계속 흘러나오는 안내방송.\n\n누군가, 몬스터 헌터를\n찾고 있는 것 같다,\n\n전차로 몬스터를 쓰러트리는\n인류 최후의 현상금 사냥꾼을!'], '_rewards': [{'_money': 1000, '_exp': 20, '_item': ''}, {'_money': 0, '_exp': 0, '_item': ''}], '_autoClearSystemFlagName': '', '_autoClearSystemFlagValue': 0, '_menuIconPosID': ''}/{'_bit': 1, '_indoorScene': '', '_indoorTarget': '', '_questNames': ['ハンターとしての能力を証明する', 'Prove your worth', '證明身為獵人的能力', '헌터의 능력을 증명한다'], '_descriptions': ['自身がモンスターハンターである事を\n証明するためには\nアイアンベースの周辺で\nモンスターを何匹か\n撃破してみせる必要があるようだ。\n\nモンスターを３匹撃破すべし。', 'I need to prove myself a capable hunter by fighting monsters around Iron Base.\n\nThree kills should do it.', '為了證明自己是怪物獵人，\n似乎必須在鋼鐵基地周邊\n擊破幾隻怪物來展現實力。\n\n擊破３隻怪物吧。', '자신이 몬스터 헌터라는 것을\n증명하기 위해서는\n아이언 베이스의 주변에\n몬스터를 몇 마리\n격파해 보일 필요가 있어 보인다.\n\n몬스터를 3마리 격파할 것.'], '_rewards': [{'_money': 0, '_exp': 0, '_item': ''}, {'_money': 0, '_exp': 0, '_item': ''}], '_autoClearSystemFlagName': '', '_autoClearSystemFlagValue': 0, '_menuIconPosID': 'M_QM_MAIN_0010_0010'}/{'_bit': 2, '_indoorScene': 'Z01', '_indoorTarget': 'M_QM_MAIN_0010_0020', '_questNames': ['アイアンベースに報告する', 'Report to Iron Base', '向鋼鐵基地報告', '아이언 베이스에 보고한다'], '_descriptions': ['モンスターを３体撃破した。\n\nアナウンスを流している連中に\nモンスター・ハンターが来たことを\n教えてやらねばならない。\n\nアイアンベースに行こう。', "Three monsters down.\n\nThere's an announcement summoning any would-be monster hunters. I should head back to Iron Base.", '順利擊破了３隻怪物。\n\n得向放送廣播的那群傢伙\n證明怪物獵人來救他們了。\n\n前往鋼鐵基地吧。', '몬스터를 3마리 격파했다.\n\n안내 방송을 흘려보내는 놈들에게\n몬스터 헌터가 왔다는 것을\n가르쳐줘야겠다.\n\n아이언 베이스로 향하자.'], '_rewards': [{'_money': 0, '_exp': 0, '_item': ''}, {'_money': 0, '_exp': 0, '_item': ''}], '_autoClearSystemFlagName': '', '_autoClearSystemFlagValue': 0, '_menuIconPosID': 'M_QM_MAIN_0010_0020'}/{'_bit': 3, '_indoorScene': 'IB', '_indoorTarget': 'M_QM_MAIN_0010_0030', '_questNames': ['清潔なベッドで体を休める', 'Clean up and get some rest', '在乾淨的床舖上休息', '청결한 침대에서 휴식한다'], '_descriptions': ['アイアンベースは、そこらの\n生存者キャンプに建っている\nほったて小屋とはわけがちがう。\nおそらく、かつては何らかの\n軍事施設だったに違いない。\n\nまずは割り当てられた個室に行き、\nベッドの寝心地を確かめてみよう。', "Iron Base isn't like a regular refugee camp. It must have been a military installation in the distant past.\n\nI'll check out my private quarters and see how comfy the bed is.", '鋼鐵基地看起來與一般\n以簡陋小屋組合而成的\n倖存者營地不同，\n過去肯定是某種軍事設施。\n\n總之先前往被分配到的房間，\n確認床鋪好不好睡吧。', '아이언 베이스는, 근방의\n생존자 캠프에 세워져 있는\n판잣집과는 격이 다르다.\n아마 예전엔 무언가의\n군사 시설이었던 게 분명하다.\n\n우선은 할당받은 개인실에 가서\n침대의 푹신함을 느껴보자.'], '_rewards': [{'_money': 0, '_exp': 0, '_item': ''}, {'_money': 0, '_exp': 0, '_item': ''}], '_autoClearSystemFlagName': '', '_autoClearSystemFlagValue': 0, '_menuIconPosID': 'M_QM_MAIN_0010_0030'} |

字典字段 `<Interface>k__BackingField`：45 条目，示例键 `QUEST_MAIN_0010`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_questId` | str | 45/45 | QUEST_MAIN_0010 |
| `_questType` | str | 45/45 | MAIN |
| `_checkPoints` | list[dict] | 45/45 | [5] {'_bit': 0, '_indoorScene': '', '_indoorTarget': '', '_questNames': ['過去からの通信', 'Message from the past', '來自過去的通訊', '과거에서 온 통신'], '_descriptions': ['砂漠にそびえ立つ巨大な建造物から\n繰り返し流れるアナウンス。\n\n誰かが、モンスター・ハンターを\n探しているようだ。\n\n戦車を駆ってモンスターをぶっ倒す\n人類最後の賞金稼ぎを！', "A massive structure in the desert broadcasts a looping message...\n\nSomeone is seeking monster hunters.\n\nRiding tanks as chariots... Slaying monsters with overwhelming firepower. Mankind's final hope.", '從聳立於沙漠中的巨大建築物裡\n傳來了不斷重複的廣播聲響。\n\n似乎是有人正在尋求\n怪物獵人的樣子。\n\n駕駛戰車打倒怪物，\n成為人類最後的獎金獵人吧！', '사막에 우뚝 치솟은 거대한 건조물에서\n계속 흘러나오는 안내방송.\n\n누군가, 몬스터 헌터를\n찾고 있는 것 같다,\n\n전차로 몬스터를 쓰러트리는\n인류 최후의 현상금 사냥꾼을!'], '_rewards': [{'_money': 1000, '_exp': 20, '_item': ''}, {'_money': 0, '_exp': 0, '_item': ''}], '_autoClearSystemFlagName': '', '_autoClearSystemFlagValue': 0, '_menuIconPosID': ''}/{'_bit': 1, '_indoorScene': '', '_indoorTarget': '', '_questNames': ['ハンターとしての能力を証明する', 'Prove your worth', '證明身為獵人的能力', '헌터의 능력을 증명한다'], '_descriptions': ['自身がモンスターハンターである事を\n証明するためには\nアイアンベースの周辺で\nモンスターを何匹か\n撃破してみせる必要があるようだ。\n\nモンスターを３匹撃破すべし。', 'I need to prove myself a capable hunter by fighting monsters around Iron Base.\n\nThree kills should do it.', '為了證明自己是怪物獵人，\n似乎必須在鋼鐵基地周邊\n擊破幾隻怪物來展現實力。\n\n擊破３隻怪物吧。', '자신이 몬스터 헌터라는 것을\n증명하기 위해서는\n아이언 베이스의 주변에\n몬스터를 몇 마리\n격파해 보일 필요가 있어 보인다.\n\n몬스터를 3마리 격파할 것.'], '_rewards': [{'_money': 0, '_exp': 0, '_item': ''}, {'_money': 0, '_exp': 0, '_item': ''}], '_autoClearSystemFlagName': '', '_autoClearSystemFlagValue': 0, '_menuIconPosID': 'M_QM_MAIN_0010_0010'}/{'_bit': 2, '_indoorScene': 'Z01', '_indoorTarget': 'M_QM_MAIN_0010_0020', '_questNames': ['アイアンベースに報告する', 'Report to Iron Base', '向鋼鐵基地報告', '아이언 베이스에 보고한다'], '_descriptions': ['モンスターを３体撃破した。\n\nアナウンスを流している連中に\nモンスター・ハンターが来たことを\n教えてやらねばならない。\n\nアイアンベースに行こう。', "Three monsters down.\n\nThere's an announcement summoning any would-be monster hunters. I should head back to Iron Base.", '順利擊破了３隻怪物。\n\n得向放送廣播的那群傢伙\n證明怪物獵人來救他們了。\n\n前往鋼鐵基地吧。', '몬스터를 3마리 격파했다.\n\n안내 방송을 흘려보내는 놈들에게\n몬스터 헌터가 왔다는 것을\n가르쳐줘야겠다.\n\n아이언 베이스로 향하자.'], '_rewards': [{'_money': 0, '_exp': 0, '_item': ''}, {'_money': 0, '_exp': 0, '_item': ''}], '_autoClearSystemFlagName': '', '_autoClearSystemFlagValue': 0, '_menuIconPosID': 'M_QM_MAIN_0010_0020'}/{'_bit': 3, '_indoorScene': 'IB', '_indoorTarget': 'M_QM_MAIN_0010_0030', '_questNames': ['清潔なベッドで体を休める', 'Clean up and get some rest', '在乾淨的床舖上休息', '청결한 침대에서 휴식한다'], '_descriptions': ['アイアンベースは、そこらの\n生存者キャンプに建っている\nほったて小屋とはわけがちがう。\nおそらく、かつては何らかの\n軍事施設だったに違いない。\n\nまずは割り当てられた個室に行き、\nベッドの寝心地を確かめてみよう。', "Iron Base isn't like a regular refugee camp. It must have been a military installation in the distant past.\n\nI'll check out my private quarters and see how comfy the bed is.", '鋼鐵基地看起來與一般\n以簡陋小屋組合而成的\n倖存者營地不同，\n過去肯定是某種軍事設施。\n\n總之先前往被分配到的房間，\n確認床鋪好不好睡吧。', '아이언 베이스는, 근방의\n생존자 캠프에 세워져 있는\n판잣집과는 격이 다르다.\n아마 예전엔 무언가의\n군사 시설이었던 게 분명하다.\n\n우선은 할당받은 개인실에 가서\n침대의 푹신함을 느껴보자.'], '_rewards': [{'_money': 0, '_exp': 0, '_item': ''}, {'_money': 0, '_exp': 0, '_item': ''}], '_autoClearSystemFlagName': '', '_autoClearSystemFlagValue': 0, '_menuIconPosID': 'M_QM_MAIN_0010_0030'} |

字典字段 `_dict`：45 条目，示例键 `QUEST_MAIN_0010`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_questId` | str | 45/45 | QUEST_MAIN_0010 |
| `_questType` | str | 45/45 | MAIN |
| `_checkPoints` | list[dict] | 45/45 | [5] {'_bit': 0, '_indoorScene': '', '_indoorTarget': '', '_questNames': ['過去からの通信', 'Message from the past', '來自過去的通訊', '과거에서 온 통신'], '_descriptions': ['砂漠にそびえ立つ巨大な建造物から\n繰り返し流れるアナウンス。\n\n誰かが、モンスター・ハンターを\n探しているようだ。\n\n戦車を駆ってモンスターをぶっ倒す\n人類最後の賞金稼ぎを！', "A massive structure in the desert broadcasts a looping message...\n\nSomeone is seeking monster hunters.\n\nRiding tanks as chariots... Slaying monsters with overwhelming firepower. Mankind's final hope.", '從聳立於沙漠中的巨大建築物裡\n傳來了不斷重複的廣播聲響。\n\n似乎是有人正在尋求\n怪物獵人的樣子。\n\n駕駛戰車打倒怪物，\n成為人類最後的獎金獵人吧！', '사막에 우뚝 치솟은 거대한 건조물에서\n계속 흘러나오는 안내방송.\n\n누군가, 몬스터 헌터를\n찾고 있는 것 같다,\n\n전차로 몬스터를 쓰러트리는\n인류 최후의 현상금 사냥꾼을!'], '_rewards': [{'_money': 1000, '_exp': 20, '_item': ''}, {'_money': 0, '_exp': 0, '_item': ''}], '_autoClearSystemFlagName': '', '_autoClearSystemFlagValue': 0, '_menuIconPosID': ''}/{'_bit': 1, '_indoorScene': '', '_indoorTarget': '', '_questNames': ['ハンターとしての能力を証明する', 'Prove your worth', '證明身為獵人的能力', '헌터의 능력을 증명한다'], '_descriptions': ['自身がモンスターハンターである事を\n証明するためには\nアイアンベースの周辺で\nモンスターを何匹か\n撃破してみせる必要があるようだ。\n\nモンスターを３匹撃破すべし。', 'I need to prove myself a capable hunter by fighting monsters around Iron Base.\n\nThree kills should do it.', '為了證明自己是怪物獵人，\n似乎必須在鋼鐵基地周邊\n擊破幾隻怪物來展現實力。\n\n擊破３隻怪物吧。', '자신이 몬스터 헌터라는 것을\n증명하기 위해서는\n아이언 베이스의 주변에\n몬스터를 몇 마리\n격파해 보일 필요가 있어 보인다.\n\n몬스터를 3마리 격파할 것.'], '_rewards': [{'_money': 0, '_exp': 0, '_item': ''}, {'_money': 0, '_exp': 0, '_item': ''}], '_autoClearSystemFlagName': '', '_autoClearSystemFlagValue': 0, '_menuIconPosID': 'M_QM_MAIN_0010_0010'}/{'_bit': 2, '_indoorScene': 'Z01', '_indoorTarget': 'M_QM_MAIN_0010_0020', '_questNames': ['アイアンベースに報告する', 'Report to Iron Base', '向鋼鐵基地報告', '아이언 베이스에 보고한다'], '_descriptions': ['モンスターを３体撃破した。\n\nアナウンスを流している連中に\nモンスター・ハンターが来たことを\n教えてやらねばならない。\n\nアイアンベースに行こう。', "Three monsters down.\n\nThere's an announcement summoning any would-be monster hunters. I should head back to Iron Base.", '順利擊破了３隻怪物。\n\n得向放送廣播的那群傢伙\n證明怪物獵人來救他們了。\n\n前往鋼鐵基地吧。', '몬스터를 3마리 격파했다.\n\n안내 방송을 흘려보내는 놈들에게\n몬스터 헌터가 왔다는 것을\n가르쳐줘야겠다.\n\n아이언 베이스로 향하자.'], '_rewards': [{'_money': 0, '_exp': 0, '_item': ''}, {'_money': 0, '_exp': 0, '_item': ''}], '_autoClearSystemFlagName': '', '_autoClearSystemFlagValue': 0, '_menuIconPosID': 'M_QM_MAIN_0010_0020'}/{'_bit': 3, '_indoorScene': 'IB', '_indoorTarget': 'M_QM_MAIN_0010_0030', '_questNames': ['清潔なベッドで体を休める', 'Clean up and get some rest', '在乾淨的床舖上休息', '청결한 침대에서 휴식한다'], '_descriptions': ['アイアンベースは、そこらの\n生存者キャンプに建っている\nほったて小屋とはわけがちがう。\nおそらく、かつては何らかの\n軍事施設だったに違いない。\n\nまずは割り当てられた個室に行き、\nベッドの寝心地を確かめてみよう。', "Iron Base isn't like a regular refugee camp. It must have been a military installation in the distant past.\n\nI'll check out my private quarters and see how comfy the bed is.", '鋼鐵基地看起來與一般\n以簡陋小屋組合而成的\n倖存者營地不同，\n過去肯定是某種軍事設施。\n\n總之先前往被分配到的房間，\n確認床鋪好不好睡吧。', '아이언 베이스는, 근방의\n생존자 캠프에 세워져 있는\n판잣집과는 격이 다르다.\n아마 예전엔 무언가의\n군사 시설이었던 게 분명하다.\n\n우선은 할당받은 개인실에 가서\n침대의 푹신함을 느껴보자.'], '_rewards': [{'_money': 0, '_exp': 0, '_item': ''}, {'_money': 0, '_exp': 0, '_item': ''}], '_autoClearSystemFlagName': '', '_autoClearSystemFlagValue': 0, '_menuIconPosID': 'M_QM_MAIN_0010_0030'} |

### travelPoint

44 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_travelPointId` | str | 44/44 | IB_T010 |
| `_publicNames` | list[str] | 44/44 | [4] アイアンベース 内観デッキ/Iron Base Inner Deck/鋼鐵基地 車庫甲板/아이언 베이스 내관 덱 |
| `_sortNum` | int | 44/44 | 110 |
| `_sceneName` | str | 44/44 | IB |
| `_mapPointName` | str | 44/44 | IB_0010 |
| `_flagName` | str | 44/44 | F_IB_T010_OPEN |
| `_vehicleScene` | str | 44/44 |  |
| `_vehiclePlaces` | list[dict] | 44/44 | [3] {'_posX': 0, '_posY': 0, '_posZ': 0, '_rotY': 0}/{'_posX': 0, '_posY': 0, '_posZ': 0, '_rotY': 0}/{'_posX': 0, '_posY': 0, '_posZ': 0, '_rotY': 0} |

字典字段 `_dict`：44 条目，示例键 `IB_T010`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_travelPointId` | str | 44/44 | IB_T010 |
| `_publicNames` | list[str] | 44/44 | [4] アイアンベース 内観デッキ/Iron Base Inner Deck/鋼鐵基地 車庫甲板/아이언 베이스 내관 덱 |
| `_sortNum` | int | 44/44 | 110 |
| `_sceneName` | str | 44/44 | IB |
| `_mapPointName` | str | 44/44 | IB_0010 |
| `_flagName` | str | 44/44 | F_IB_T010_OPEN |
| `_vehicleScene` | str | 44/44 |  |
| `_vehiclePlaces` | list[dict] | 44/44 | [3] {'_posX': 0, '_posY': 0, '_posZ': 0, '_rotY': 0}/{'_posX': 0, '_posY': 0, '_posZ': 0, '_rotY': 0}/{'_posX': 0, '_posY': 0, '_posZ': 0, '_rotY': 0} |

### trophies

43 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_trophyId` | str | 43/43 | MMXR_WSRGG1SQ |
| `_grade` | str | 43/43 | PLATINUM |
| `_idForPs4` | int | 43/43 | 0 |
| `_idForSteam` | str | 43/43 | ACH_METAL_TO_THE_MAX |

字典字段 `_dict`：43 条目，示例键 `MMXR_WSRGG1SQ`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_trophyId` | str | 43/43 | MMXR_WSRGG1SQ |
| `_grade` | str | 43/43 | PLATINUM |
| `_idForPs4` | int | 43/43 | 0 |
| `_idForSteam` | str | 43/43 | ACH_METAL_TO_THE_MAX |

### wanted

27 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_enemyId` | str | 27/27 | EC02510 |
| `_flagName` | str | 27/27 | F_WANTED_EC02510 |
| `_prizeMoney` | int | 27/27 | 23000 |
| `_descriptions` | list[str] | 27/27 | [4] ＜ハンターたちの過去ログ＞ 名無し：飛行する殺人ドローンだと？　聞いてねーって！ H０８６：トヨミの井戸近くを飛んでるのを見た。 H０９１：対空兵器がないと、攻撃を当てることすら難しいな。 名無し：ビビったけどよ、けっこうあっさり逃げられたぜ。 　　　　　まさかオレたちの性能を偵察してやがるのか？/<Hunter's Log> Nameless: A killer drone? I dunno... H086: It's real, I tell ya. Spotted around the Toyomi Well. H091: Damn it. Can't hit that thing without anti-air capability. Nameless: That's was pretty scary... But it fled. Was it spying on us?/＜獵人們的過去紀錄＞ 無名氏：飛行的殺人無人機？聽都沒聽過──！ H０８６：我看見它在豐海水井附近飛行。 H０９１：如果沒有對空兵器，就連想擊中它都難啊。 無名氏：雖然怕得要命，不過它意外乾脆地就逃了。 　　　　該不會是來偵察咱們的性能吧？/<헌터들의 과거 로그> 이름 없음: 날아다니는 살인 드론? 그런 거 못 들었다고! H086: 도요미 우물 근처를 날고 있던 걸 봤어. H091: 대공 병기가 없으면, 공격을 맞추는 건 어렵겠어. 이름 없음: 겁먹었지만, 꽤 쉽게 도망칠 수 있었다고. 　　　　　 설마 우리들의 성능을 정찰하는 건가? |

字典字段 `_dict`：27 条目，示例键 `EC02510`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_enemyId` | str | 27/27 | EC02510 |
| `_flagName` | str | 27/27 | F_WANTED_EC02510 |
| `_prizeMoney` | int | 27/27 | 23000 |
| `_descriptions` | list[str] | 27/27 | [4] ＜ハンターたちの過去ログ＞ 名無し：飛行する殺人ドローンだと？　聞いてねーって！ H０８６：トヨミの井戸近くを飛んでるのを見た。 H０９１：対空兵器がないと、攻撃を当てることすら難しいな。 名無し：ビビったけどよ、けっこうあっさり逃げられたぜ。 　　　　　まさかオレたちの性能を偵察してやがるのか？/<Hunter's Log> Nameless: A killer drone? I dunno... H086: It's real, I tell ya. Spotted around the Toyomi Well. H091: Damn it. Can't hit that thing without anti-air capability. Nameless: That's was pretty scary... But it fled. Was it spying on us?/＜獵人們的過去紀錄＞ 無名氏：飛行的殺人無人機？聽都沒聽過──！ H０８６：我看見它在豐海水井附近飛行。 H０９１：如果沒有對空兵器，就連想擊中它都難啊。 無名氏：雖然怕得要命，不過它意外乾脆地就逃了。 　　　　該不會是來偵察咱們的性能吧？/<헌터들의 과거 로그> 이름 없음: 날아다니는 살인 드론? 그런 거 못 들었다고! H086: 도요미 우물 근처를 날고 있던 걸 봤어. H091: 대공 병기가 없으면, 공격을 맞추는 건 어렵겠어. 이름 없음: 겁먹었지만, 꽤 쉽게 도망칠 수 있었다고. 　　　　　 설마 우리들의 성능을 정찰하는 건가? |

### record

24 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_itemId` | str | 24/24 | HOID_RECORD_010 |
| `_flagId` | str | 24/24 | SF_JUKEBOX_RECORDE_010 |
| `_defaultOpen` | bool | 24/24 | True |
| `_playBGM` | str | 24/24 | Play_BGM01_THEME |
| `_stopBGM` | str | 24/24 | Stop_BGM01_THEME |
| `_msgId` | str | 24/24 | ui_900_00_0001 |

字典字段 `_dict`：24 条目，示例键 `HOID_RECORD_010`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_itemId` | str | 24/24 | HOID_RECORD_010 |
| `_flagId` | str | 24/24 | SF_JUKEBOX_RECORDE_010 |
| `_defaultOpen` | bool | 24/24 | True |
| `_playBGM` | str | 24/24 | Play_BGM01_THEME |
| `_stopBGM` | str | 24/24 | Stop_BGM01_THEME |
| `_msgId` | str | 24/24 | ui_900_00_0001 |

### map

18 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_mapId` | str | 18/18 | D01 |
| `_publicNames` | list[str] | 18/18 | [4] ビッグ・アトリウム/Big Atrium/巨錐展示場/빅 아트리움 |
| `_subNames` | list[str] | 18/18 | [4] Atrium/Big Atrium/Atrium/Atrium |
| `_bgmName` | str | 18/18 | NONE |
| `_mainAsset` | str | 18/18 | NONE |
| `_miniMapInfo` | list[dict] | 18/18 | [1] {'_assetName': 'miniMap_D01.png', '_layer': 0, '_drawScale': 0.5, '_mapScale': 1.7000000476837158, '_ofs_x': 892, '_ofs_y': 844} |
| `_flashlight` | str | 18/18 | ALWAYS |
| `_isActionMenuBanned` | bool | 18/18 | False |
| `_flagName` | str | 18/18 | NONE |
| `_indoor` | bool | 18/18 | True |
| `_dungeonCamera` | bool | 18/18 | True |

字典字段 `_dict`：18 条目，示例键 `D01`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_mapId` | str | 18/18 | D01 |
| `_publicNames` | list[str] | 18/18 | [4] ビッグ・アトリウム/Big Atrium/巨錐展示場/빅 아트리움 |
| `_subNames` | list[str] | 18/18 | [4] Atrium/Big Atrium/Atrium/Atrium |
| `_bgmName` | str | 18/18 | NONE |
| `_mainAsset` | str | 18/18 | NONE |
| `_miniMapInfo` | list[dict] | 18/18 | [1] {'_assetName': 'miniMap_D01.png', '_layer': 0, '_drawScale': 0.5, '_mapScale': 1.7000000476837158, '_ofs_x': 892, '_ofs_y': 844} |
| `_flashlight` | str | 18/18 | ALWAYS |
| `_isActionMenuBanned` | bool | 18/18 | False |
| `_flagName` | str | 18/18 | NONE |
| `_indoor` | bool | 18/18 | True |
| `_dungeonCamera` | bool | 18/18 | True |

### chassisMount

13 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_chassisId` | str | 13/13 | DUMMY_CHASSIS_C |
| `_mountRecords` | list[dict] | 13/13 | [5] {'_hallTypes': [{'_cannon': 'DEFAULT', '_machineGun': 'ENABLE', '_se': 'ENABLE'}, {'_cannon': 'DEFAULT', '_machineGun': 'ENABLE', '_se': 'ENABLE'}, {'_cannon': 'DEFAULT', '_machineGun': 'ENABLE', '_se': 'ENABLE'}, {'_cannon': 'DEFAULT', '_machineGun': 'ENABLE', '_se': 'ENABLE'}, {'_cannon': 'DEFAULT', '_machineGun': 'ENABLE', '_se': 'ENABLE'}], '_traitChips': 1}/{'_hallTypes': [{'_cannon': 'DEFAULT', '_machineGun': 'ENABLE', '_se': 'ENABLE'}, {'_cannon': 'ENABLE', '_machineGun': 'DEFAULT', '_se': 'ENABLE'}, {'_cannon': 'DISABLE', '_machineGun': 'DISABLE', '_se': 'DISABLE'}, {'_cannon': 'DISABLE', '_machineGun': 'DISABLE', '_se': 'DISABLE'}, {'_cannon': 'DISABLE', '_machineGun': 'DISABLE', '_se': 'DISABLE'}], '_traitChips': 2}/{'_hallTypes': [{'_cannon': 'DEFAULT', '_machineGun': 'ENABLE', '_se': 'ENABLE'}, {'_cannon': 'ENABLE', '_machineGun': 'DEFAULT', '_se': 'ENABLE'}, {'_cannon': 'ENABLE', '_machineGun': 'ENABLE', '_se': 'DEFAULT'}, {'_cannon': 'DISABLE', '_machineGun': 'DISABLE', '_se': 'DISABLE'}, {'_cannon': 'DISABLE', '_machineGun': 'DISABLE', '_se': 'DISABLE'}], '_traitChips': 3}/{'_hallTypes': [{'_cannon': 'DEFAULT', '_machineGun': 'ENABLE', '_se': 'ENABLE'}, {'_cannon': 'ENABLE', '_machineGun': 'DEFAULT', '_se': 'ENABLE'}, {'_cannon': 'ENABLE', '_machineGun': 'ENABLE', '_se': 'DEFAULT'}, {'_cannon': 'DEFAULT', '_machineGun': 'ENABLE', '_se': 'ENABLE'}, {'_cannon': 'DISABLE', '_machineGun': 'DISABLE', '_se': 'DISABLE'}], '_traitChips': 4} |

字典字段 `_dict`：13 条目，示例键 `DUMMY_CHASSIS_C`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_chassisId` | str | 13/13 | DUMMY_CHASSIS_C |
| `_mountRecords` | list[dict] | 13/13 | [5] {'_hallTypes': [{'_cannon': 'DEFAULT', '_machineGun': 'ENABLE', '_se': 'ENABLE'}, {'_cannon': 'DEFAULT', '_machineGun': 'ENABLE', '_se': 'ENABLE'}, {'_cannon': 'DEFAULT', '_machineGun': 'ENABLE', '_se': 'ENABLE'}, {'_cannon': 'DEFAULT', '_machineGun': 'ENABLE', '_se': 'ENABLE'}, {'_cannon': 'DEFAULT', '_machineGun': 'ENABLE', '_se': 'ENABLE'}], '_traitChips': 1}/{'_hallTypes': [{'_cannon': 'DEFAULT', '_machineGun': 'ENABLE', '_se': 'ENABLE'}, {'_cannon': 'ENABLE', '_machineGun': 'DEFAULT', '_se': 'ENABLE'}, {'_cannon': 'DISABLE', '_machineGun': 'DISABLE', '_se': 'DISABLE'}, {'_cannon': 'DISABLE', '_machineGun': 'DISABLE', '_se': 'DISABLE'}, {'_cannon': 'DISABLE', '_machineGun': 'DISABLE', '_se': 'DISABLE'}], '_traitChips': 2}/{'_hallTypes': [{'_cannon': 'DEFAULT', '_machineGun': 'ENABLE', '_se': 'ENABLE'}, {'_cannon': 'ENABLE', '_machineGun': 'DEFAULT', '_se': 'ENABLE'}, {'_cannon': 'ENABLE', '_machineGun': 'ENABLE', '_se': 'DEFAULT'}, {'_cannon': 'DISABLE', '_machineGun': 'DISABLE', '_se': 'DISABLE'}, {'_cannon': 'DISABLE', '_machineGun': 'DISABLE', '_se': 'DISABLE'}], '_traitChips': 3}/{'_hallTypes': [{'_cannon': 'DEFAULT', '_machineGun': 'ENABLE', '_se': 'ENABLE'}, {'_cannon': 'ENABLE', '_machineGun': 'DEFAULT', '_se': 'ENABLE'}, {'_cannon': 'ENABLE', '_machineGun': 'ENABLE', '_se': 'DEFAULT'}, {'_cannon': 'DEFAULT', '_machineGun': 'ENABLE', '_se': 'ENABLE'}, {'_cannon': 'DISABLE', '_machineGun': 'DISABLE', '_se': 'DISABLE'}], '_traitChips': 4} |

### alcohol

12 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_itemId` | str | 12/12 | HOID_ALCOHOL_010 |
| `_flagId` | str | 12/12 | SF_NOHIN_ALCOHOL_010 |
| `_defaultOpen` | bool | 12/12 | True |
| `_msgId` | str | 12/12 | ui_800_00_0001 |

字典字段 `_dict`：12 条目，示例键 `HOID_ALCOHOL_010`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_itemId` | str | 12/12 | HOID_ALCOHOL_010 |
| `_flagId` | str | 12/12 | SF_NOHIN_ALCOHOL_010 |
| `_defaultOpen` | bool | 12/12 | True |
| `_msgId` | str | 12/12 | ui_800_00_0001 |

### charaModel

12 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_charaModelId` | str | 12/12 | PC000 |
| `_assetName` | str | 12/12 | PC000_00 |
| `_bodyScale` | float/int | 12/12 | 1.0700000524520874 |
| `_headScale` | float/int | 12/12 | 0.9300000071525574 |
| `_imageMenuTop` | str | 12/12 | taris_status |
| `_imageStatusTop` | str | 12/12 | BustUp_PC000_00 |

字典字段 `_dict`：12 条目，示例键 `PC000`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_charaModelId` | str | 12/12 | PC000 |
| `_assetName` | str | 12/12 | PC000_00 |
| `_bodyScale` | float/int | 12/12 | 1.0700000524520874 |
| `_headScale` | float/int | 12/12 | 0.9300000071525574 |
| `_imageMenuTop` | str | 12/12 | taris_status |
| `_imageStatusTop` | str | 12/12 | BustUp_PC000_00 |

### character

12 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_pcId` | str | 12/12 | PC000 |
| `_publicNames` | list[str] | 12/12 | [4] タリス/Talis/泰利斯/탈리스 |
| `_jobId` | str | 12/12 | HUNTER |
| `_sex` | str | 12/12 | MAN |
| `_levelType` | str | 12/12 | NORMAL |
| `_species` | str | 12/12 | バイオ |
| `_charaModelId` | str | 12/12 | PC000 |
| `_baseLevelPeak` | int | 12/12 | 0 |
| `_baseLevelMax` | int | 12/12 | 5 |
| `_baseLevelMin` | int | 12/12 | 5 |
| `_baseHp` | int | 12/12 | 120 |
| `_baseStrength` | int | 12/12 | 12 |
| `_baseStamina` | int | 12/12 | 12 |
| `_baseAgility` | int | 12/12 | 12 |
| `_baseAccuracy` | int | 12/12 | 8 |
| `_baseCriticalRate` | int | 12/12 | 0 |
| `_baseDodge` | int | 12/12 | 7 |
| `_hpGrowth` | float/int | 12/12 | 88 |
| `_strengthGrowth` | float/int | 12/12 | 1.0625 |
| `_staminaGrowth` | float/int | 12/12 | 1.0625 |
| `_agilityGrowth` | float/int | 12/12 | 1.0625 |
| `_accuracyGrowth` | float/int | 12/12 | 0 |
| `_criticalRateGrowth` | float/int | 12/12 | 0 |
| `_dodgeGrowth` | float/int | 12/12 | 0 |
| `_baseWeapon1` | str | 12/12 |  |
| `_baseWeapon2` | str | 12/12 | HWID_SURVIVAL_KNIFE |
| `_baseProtectorHead` | str | 12/12 |  |
| `_baseProtectorBody` | str | 12/12 | HPID_WANDERER_GARB |
| `_baseProtectorArm` | str | 12/12 |  |
| `_baseProtectorLeg` | str | 12/12 | HPID_WANDERER_SHOES |
| `_baseProtectorAcce1` | str | 12/12 | HPID_MEMENTO_MOTHER |
| `_baseProtectorAcce2` | str | 12/12 |  |
| `_initialSkillIds` | list/list[dict] | 12/12 | [1] {'_skillId': 'HAND_OF_REVENGE', '_level': 1} |

字典字段 `_dict`：12 条目，示例键 `PC000`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_pcId` | str | 12/12 | PC000 |
| `_publicNames` | list[str] | 12/12 | [4] タリス/Talis/泰利斯/탈리스 |
| `_jobId` | str | 12/12 | HUNTER |
| `_sex` | str | 12/12 | MAN |
| `_levelType` | str | 12/12 | NORMAL |
| `_species` | str | 12/12 | バイオ |
| `_charaModelId` | str | 12/12 | PC000 |
| `_baseLevelPeak` | int | 12/12 | 0 |
| `_baseLevelMax` | int | 12/12 | 5 |
| `_baseLevelMin` | int | 12/12 | 5 |
| `_baseHp` | int | 12/12 | 120 |
| `_baseStrength` | int | 12/12 | 12 |
| `_baseStamina` | int | 12/12 | 12 |
| `_baseAgility` | int | 12/12 | 12 |
| `_baseAccuracy` | int | 12/12 | 8 |
| `_baseCriticalRate` | int | 12/12 | 0 |
| `_baseDodge` | int | 12/12 | 7 |
| `_hpGrowth` | float/int | 12/12 | 88 |
| `_strengthGrowth` | float/int | 12/12 | 1.0625 |
| `_staminaGrowth` | float/int | 12/12 | 1.0625 |
| `_agilityGrowth` | float/int | 12/12 | 1.0625 |
| `_accuracyGrowth` | float/int | 12/12 | 0 |
| `_criticalRateGrowth` | float/int | 12/12 | 0 |
| `_dodgeGrowth` | float/int | 12/12 | 0 |
| `_baseWeapon1` | str | 12/12 |  |
| `_baseWeapon2` | str | 12/12 | HWID_SURVIVAL_KNIFE |
| `_baseProtectorHead` | str | 12/12 |  |
| `_baseProtectorBody` | str | 12/12 | HPID_WANDERER_GARB |
| `_baseProtectorArm` | str | 12/12 |  |
| `_baseProtectorLeg` | str | 12/12 | HPID_WANDERER_SHOES |
| `_baseProtectorAcce1` | str | 12/12 | HPID_MEMENTO_MOTHER |
| `_baseProtectorAcce2` | str | 12/12 |  |
| `_initialSkillIds` | list/list[dict] | 12/12 | [1] {'_skillId': 'HAND_OF_REVENGE', '_level': 1} |

### chassis

10 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_chassisId` | str | 10/10 | CHASSIS_TYPE10_005 |
| `_publicNames` | list[str] | 10/10 | [4] １０式改/Type-10 2.0/１０式改/10식 R |
| `_sortNames` | list[str] | 10/10 | [4] １０しきかい/Type-10 2.0/10 shi4 gai3/10식 R |
| `_holePatternId` | str | 10/10 | HALL_TYPE10 |
| `_assetName` | str | 10/10 | TANK010_00 |
| `_iconFocusName` | str | 10/10 | sidemenu_tank_black |
| `_iconDefocusName` | str | 10/10 | sidemenu_tank_white |
| `_descriptions` | list[str] | 10/10 | [4] アイテムの説明を入力してください/アイテムの説明を入力してください/アイテムの説明を入力してください/アイテムの説明を入力してください |
| `_brokenEffectId` | str | 10/10 | VC_BROKEN_TYPE10 |
| `_weight` | int | 10/10 | 12 |
| `_baseHp` | int | 10/10 | 800 |
| `_defence` | int | 10/10 | 165 |
| `_defenceMax` | int | 10/10 | 200 |
| `_agility` | int | 10/10 | 0 |
| `_dodge` | int | 10/10 | 3 |
| `_speed` | int | 10/10 | 60 |
| `_baseEngine` | list[str] | 10/10 | [2] ENGINE_BULL/ |
| `_baseWeapon` | list[str] | 10/10 | [5] VWID_C_88MM_CANNON/// |
| `_baseTraitChip` | list[str] | 10/10 | [5] /// |
| `_defaultColor` | int | 10/10 | 0 |

字典字段 `_dict`：10 条目，示例键 `CHASSIS_TYPE10_005`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_chassisId` | str | 10/10 | CHASSIS_TYPE10_005 |
| `_publicNames` | list[str] | 10/10 | [4] １０式改/Type-10 2.0/１０式改/10식 R |
| `_sortNames` | list[str] | 10/10 | [4] １０しきかい/Type-10 2.0/10 shi4 gai3/10식 R |
| `_holePatternId` | str | 10/10 | HALL_TYPE10 |
| `_assetName` | str | 10/10 | TANK010_00 |
| `_iconFocusName` | str | 10/10 | sidemenu_tank_black |
| `_iconDefocusName` | str | 10/10 | sidemenu_tank_white |
| `_descriptions` | list[str] | 10/10 | [4] アイテムの説明を入力してください/アイテムの説明を入力してください/アイテムの説明を入力してください/アイテムの説明を入力してください |
| `_brokenEffectId` | str | 10/10 | VC_BROKEN_TYPE10 |
| `_weight` | int | 10/10 | 12 |
| `_baseHp` | int | 10/10 | 800 |
| `_defence` | int | 10/10 | 165 |
| `_defenceMax` | int | 10/10 | 200 |
| `_agility` | int | 10/10 | 0 |
| `_dodge` | int | 10/10 | 3 |
| `_speed` | int | 10/10 | 60 |
| `_baseEngine` | list[str] | 10/10 | [2] ENGINE_BULL/ |
| `_baseWeapon` | list[str] | 10/10 | [5] VWID_C_88MM_CANNON/// |
| `_baseTraitChip` | list[str] | 10/10 | [5] /// |
| `_defaultColor` | int | 10/10 | 0 |

### colorPalette

10 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_targetChassisId` | str | 10/10 | CHASSIS_TYPE10_005 |
| `_colorInfos` | list[dict] | 10/10 | [16] {'_albedoColorR': 99, '_albedoColorG': 123, '_albedoColorB': 104, '_albedoColor': None, '_albedoColorDarkR': 2, '_albedoColorDarkG': 47, '_albedoColorDarkB': 51, '_albedoColorDark': None, '_camoHue': 1, '_camoSaturation': 1, '_camoValue': 1, '_brokenColorR': 109, '_brokenColorG': 113, '_brokenColorB': 115, '_brokenColor': None, '_uiColorR': 99, '_uiColorG': 123, '_uiColorB': 104, '_uiColor': None}/{'_albedoColorR': 123, '_albedoColorG': 107, '_albedoColorB': 78, '_albedoColor': None, '_albedoColorDarkR': 36, '_albedoColorDarkG': 18, '_albedoColorDarkB': 0, '_albedoColorDark': None, '_camoHue': 0.9700000286102295, '_camoSaturation': 1, '_camoValue': 0.8999999761581421, '_brokenColorR': 109, '_brokenColorG': 113, '_brokenColorB': 115, '_brokenColor': None, '_uiColorR': 123, '_uiColorG': 107, '_uiColorB': 78, '_uiColor': None}/{'_albedoColorR': 90, '_albedoColorG': 111, '_albedoColorB': 126, '_albedoColor': None, '_albedoColorDarkR': 0, '_albedoColorDarkG': 23, '_albedoColorDarkB': 29, '_albedoColorDark': None, '_camoHue': 0.44999998807907104, '_camoSaturation': 1, '_camoValue': 0.699999988079071, '_brokenColorR': 109, '_brokenColorG': 113, '_brokenColorB': 115, '_brokenColor': None, '_uiColorR': 90, '_uiColorG': 111, '_uiColorB': 126, '_uiColor': None}/{'_albedoColorR': 190, '_albedoColorG': 168, '_albedoColorB': 80, '_albedoColor': None, '_albedoColorDarkR': 77, '_albedoColorDarkG': 41, '_albedoColorDarkB': 0, '_albedoColorDark': None, '_camoHue': 0.9599999785423279, '_camoSaturation': 1, '_camoValue': 1.5, '_brokenColorR': 109, '_brokenColorG': 113, '_brokenColorB': 115, '_brokenColor': None, '_uiColorR': 190, '_uiColorG': 168, '_uiColorB': 80, '_uiColor': None} |

字典字段 `_dict`：10 条目，示例键 `CHASSIS_TYPE10_005`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_targetChassisId` | str | 10/10 | CHASSIS_TYPE10_005 |
| `_colorInfos` | list[dict] | 10/10 | [16] {'_albedoColorR': 99, '_albedoColorG': 123, '_albedoColorB': 104, '_albedoColor': None, '_albedoColorDarkR': 2, '_albedoColorDarkG': 47, '_albedoColorDarkB': 51, '_albedoColorDark': None, '_camoHue': 1, '_camoSaturation': 1, '_camoValue': 1, '_brokenColorR': 109, '_brokenColorG': 113, '_brokenColorB': 115, '_brokenColor': None, '_uiColorR': 99, '_uiColorG': 123, '_uiColorB': 104, '_uiColor': None}/{'_albedoColorR': 123, '_albedoColorG': 107, '_albedoColorB': 78, '_albedoColor': None, '_albedoColorDarkR': 36, '_albedoColorDarkG': 18, '_albedoColorDarkB': 0, '_albedoColorDark': None, '_camoHue': 0.9700000286102295, '_camoSaturation': 1, '_camoValue': 0.8999999761581421, '_brokenColorR': 109, '_brokenColorG': 113, '_brokenColorB': 115, '_brokenColor': None, '_uiColorR': 123, '_uiColorG': 107, '_uiColorB': 78, '_uiColor': None}/{'_albedoColorR': 90, '_albedoColorG': 111, '_albedoColorB': 126, '_albedoColor': None, '_albedoColorDarkR': 0, '_albedoColorDarkG': 23, '_albedoColorDarkB': 29, '_albedoColorDark': None, '_camoHue': 0.44999998807907104, '_camoSaturation': 1, '_camoValue': 0.699999988079071, '_brokenColorR': 109, '_brokenColorG': 113, '_brokenColorB': 115, '_brokenColor': None, '_uiColorR': 90, '_uiColorG': 111, '_uiColorB': 126, '_uiColor': None}/{'_albedoColorR': 190, '_albedoColorG': 168, '_albedoColorB': 80, '_albedoColor': None, '_albedoColorDarkR': 77, '_albedoColorDarkG': 41, '_albedoColorDarkB': 0, '_albedoColorDark': None, '_camoHue': 0.9599999785423279, '_camoSaturation': 1, '_camoValue': 1.5, '_brokenColorR': 109, '_brokenColorG': 113, '_brokenColorB': 115, '_brokenColor': None, '_uiColorR': 190, '_uiColorG': 168, '_uiColorB': 80, '_uiColor': None} |

### bulletDamageBySpecies

8 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_bulletType` | str | 8/8 | 大弾 |
| `_damageCoefs` | list[int] | 8/8 | [3] 50/100/75 |

字典字段 `_dict`：8 条目，示例键 `大弾`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_bulletType` | str | 8/8 | 大弾 |
| `_damageCoefs` | list[int] | 8/8 | [3] 50/100/75 |

### job

8 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_jobId` | str | 8/8 | HUNTER |
| `_publicNames` | list[str] | 8/8 | [4] ハンター/Hunter/獵人/헌터 |
| `_hpGrowth` | float/int | 8/8 | 38.5 |
| `_strengthGrowth` | float | 8/8 | 2.4791667461395264 |
| `_staminaGrowth` | float | 8/8 | 2.4791667461395264 |
| `_agilityGrowth` | float | 8/8 | 2.9749999046325684 |
| `_accuracyGrowth` | int | 8/8 | 0 |
| `_criticalRateGrowth` | int | 8/8 | 0 |
| `_dodgeGrowth` | int | 8/8 | 0 |
| `_imageMenuTop` | str | 8/8 | hunter_icon |

字典字段 `_dict`：8 条目，示例键 `HUNTER`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_jobId` | str | 8/8 | HUNTER |
| `_publicNames` | list[str] | 8/8 | [4] ハンター/Hunter/獵人/헌터 |
| `_hpGrowth` | float/int | 8/8 | 38.5 |
| `_strengthGrowth` | float | 8/8 | 2.4791667461395264 |
| `_staminaGrowth` | float | 8/8 | 2.4791667461395264 |
| `_agilityGrowth` | float | 8/8 | 2.9749999046325684 |
| `_accuracyGrowth` | int | 8/8 | 0 |
| `_criticalRateGrowth` | int | 8/8 | 0 |
| `_dodgeGrowth` | int | 8/8 | 0 |
| `_imageMenuTop` | str | 8/8 | hunter_icon |

### mapObjType

8 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_objTypeId` | str | 8/8 | Treasure |
| `_IconAsset` | str | 8/8 | miniMapIcon_Treasure |
| `_DrawFlag` | str | 8/8 |  |
| `_EnableFlag` | str | 8/8 |  |
| `_Repop` | bool | 8/8 | False |
| `_Metal` | bool | 8/8 | False |
| `_Rate` | int | 8/8 | 100 |
| `_dontReplenishOnGameCompleted` | bool | 8/8 | False |

字典字段 `_dict`：8 条目，示例键 `Treasure`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_objTypeId` | str | 8/8 | Treasure |
| `_IconAsset` | str | 8/8 | miniMapIcon_Treasure |
| `_DrawFlag` | str | 8/8 |  |
| `_EnableFlag` | str | 8/8 |  |
| `_Repop` | bool | 8/8 | False |
| `_Metal` | bool | 8/8 | False |
| `_Rate` | int | 8/8 | 100 |
| `_dontReplenishOnGameCompleted` | bool | 8/8 | False |

### skillTree

8 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_skillTreeId` | str | 8/8 | STID_DRIVE |
| `_nodes` | list[dict] | 8/8 | [11] {'_skillId': 'NERVE_PLUS', '_restrictType': 'NOT_RESTRICTED', '_restrictedTo': '', '_masteringStep': 5, '_requiredPoints': [3, 1, 2, 3, 4], '_requiredLevels': [1, 1, 1, 1, 1], '_preconditions': [], '_showCondition': 'SOME', '_cache': None}/{'_skillId': 'SNIPE', '_restrictType': 'NOT_RESTRICTED', '_restrictedTo': '', '_masteringStep': 5, '_requiredPoints': [4, 2, 3, 4, 5], '_requiredLevels': [1, 1, 1, 1, 1], '_preconditions': [{'_skillId': 'NERVE_PLUS', '_step': 1}], '_showCondition': 'SOME', '_cache': None}/{'_skillId': 'SKY_SPEAR', '_restrictType': 'NOT_RESTRICTED', '_restrictedTo': '', '_masteringStep': 5, '_requiredPoints': [4, 2, 3, 4, 5], '_requiredLevels': [1, 1, 1, 1, 1], '_preconditions': [{'_skillId': 'NERVE_PLUS', '_step': 2}], '_showCondition': 'SOME', '_cache': None}/{'_skillId': 'BABEL_BLAST', '_restrictType': 'CHARACTER', '_restrictedTo': 'PC000', '_masteringStep': 5, '_requiredPoints': [5, 3, 4, 5, 6], '_requiredLevels': [1, 1, 1, 1, 1], '_preconditions': [{'_skillId': 'SNIPE', '_step': 3}], '_showCondition': 'SOME', '_cache': None} |

字典字段 `_dict`：8 条目，示例键 `STID_DRIVE`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_skillTreeId` | str | 8/8 | STID_DRIVE |
| `_nodes` | list[dict] | 8/8 | [11] {'_skillId': 'NERVE_PLUS', '_restrictType': 'NOT_RESTRICTED', '_restrictedTo': '', '_masteringStep': 5, '_requiredPoints': [3, 1, 2, 3, 4], '_requiredLevels': [1, 1, 1, 1, 1], '_preconditions': [], '_showCondition': 'SOME', '_cache': None}/{'_skillId': 'SNIPE', '_restrictType': 'NOT_RESTRICTED', '_restrictedTo': '', '_masteringStep': 5, '_requiredPoints': [4, 2, 3, 4, 5], '_requiredLevels': [1, 1, 1, 1, 1], '_preconditions': [{'_skillId': 'NERVE_PLUS', '_step': 1}], '_showCondition': 'SOME', '_cache': None}/{'_skillId': 'SKY_SPEAR', '_restrictType': 'NOT_RESTRICTED', '_restrictedTo': '', '_masteringStep': 5, '_requiredPoints': [4, 2, 3, 4, 5], '_requiredLevels': [1, 1, 1, 1, 1], '_preconditions': [{'_skillId': 'NERVE_PLUS', '_step': 2}], '_showCondition': 'SOME', '_cache': None}/{'_skillId': 'BABEL_BLAST', '_restrictType': 'CHARACTER', '_restrictedTo': 'PC000', '_masteringStep': 5, '_requiredPoints': [5, 3, 4, 5, 6], '_requiredLevels': [1, 1, 1, 1, 1], '_preconditions': [{'_skillId': 'SNIPE', '_step': 3}], '_showCondition': 'SOME', '_cache': None} |

### bulletAccuracyByDefenceType

7 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_bulletTypeId` | str | 7/7 | 大弾 |
| `_accuracyCoefs` | list[int] | 7/7 | [3] 100/20/10 |

字典字段 `_dict`：7 条目，示例键 `大弾`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_bulletTypeId` | str | 7/7 | 大弾 |
| `_accuracyCoefs` | list[int] | 7/7 | [3] 100/20/10 |

### strategy

5 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_strategyId` | str | 5/5 | SuicideAttack |
| `_publicNames` | list[str] | 5/5 | [4] 特攻型/特攻型/特攻型/特攻型 |

字典字段 `_dict`：5 条目，示例键 `SuicideAttack`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_strategyId` | str | 5/5 | SuicideAttack |
| `_publicNames` | list[str] | 5/5 | [4] 特攻型/特攻型/特攻型/特攻型 |

### shop

2 行。

| 字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_shopId` | str | 2/2 | DEFAULT_SHOP_ID |
| `_shopItems` | list[dict] | 2/2 | [241] {'_itemId': 'HOID_METAL_DETECTOR', '_rarity': -1, '_flag': ''}/{'_itemId': 'HOID_DOG_FOOD', '_rarity': -1, '_flag': ''}/{'_itemId': 'HOID_HEAL_CAPSULE', '_rarity': -1, '_flag': ''}/{'_itemId': 'HOID_HEAL_DRINK', '_rarity': -1, '_flag': ''} |

字典字段 `_dict`：2 条目，示例键 `DEFAULT_SHOP_ID`。

| 内层字段 | 类型 | 出现 | 示例 |
|---|---|---|---|
| `_shopId` | str | 2/2 | DEFAULT_SHOP_ID |
| `_shopItems` | list[dict] | 2/2 | [241] {'_itemId': 'HOID_METAL_DETECTOR', '_rarity': -1, '_flag': ''}/{'_itemId': 'HOID_DOG_FOOD', '_rarity': -1, '_flag': ''}/{'_itemId': 'HOID_HEAL_CAPSULE', '_rarity': -1, '_flag': ''}/{'_itemId': 'HOID_HEAL_DRINK', '_rarity': -1, '_flag': ''} |

### mapPath（无数据）

### mapPathPoint（无数据）
