# 补丁地图（游戏侧改动一览）

回答「原版是什么行为」之前先看这里：目标在表里就说明插件改过，不能按原版答。
由 `python tools\gen-index.py` 扫描 `src` 下所有 `HarmonyPatch` 与 `AccessTools` 调用生成。

| 游戏侧目标 | 方法/字段 | 插件 | 补丁类 | 位置 |
| --- | --- | --- | --- | --- |
| `ActionDetector` | `Action` | MMXR.VehicleFollow | BoardingInteractPatch | src/MMXR.VehicleFollow/BoardingInteract.cs:25 |
| `ActionMenuInformation` | `Initialize` | MMXR.Hud | PatchEnemyPhysicalResist | src/MMXR.Hud/ResistGaugeFix.cs:142 |
| `ActionMenuInformation` | `SetGaugeFill` | MMXR.Hud | PatchResistGaugeFill | src/MMXR.Hud/ResistGaugeFix.cs:24 |
| `ActionMenuInformation` | `_buttonText (字段)` | MMXR.Hud | NativeEnemyInfoPanel | src/MMXR.Hud/NativeEnemyInfoPanel.cs:497 |
| `ActionMenuInformation` | `_gaugeBlue (字段)` | MMXR.Hud | PatchResistGaugeFill | src/MMXR.Hud/ResistGaugeFix.cs:88 |
| `ActionMenuInformation` | `_gaugeTextStrong (字段)` | MMXR.Hud | PatchEnemyPhysicalResist | src/MMXR.Hud/ResistGaugeFix.cs:186 |
| `ActionMenuRoot` | `_InformationComponent (字段)` | MMXR.Hud | NativeEnemyInfoPanel | src/MMXR.Hud/NativeEnemyInfoPanel.cs:677 |
| `AimView` | `Update` | MMXR.PhotoMode | PatchAimViewUpdate | src/MMXR.PhotoMode/PhotoInputFreeze.cs:112 |
| `AimView` | `_activeWeapon (字段)` | MMXR.Hud | TargetDistanceTag | src/MMXR.Hud/TargetDistanceTag.cs:163 |
| `AimViewMarker` | `UpdatePosition` | MMXR.Hud | PatchAimDistanceAlways | src/MMXR.Hud/AimDistance.cs:22 |
| `AkSoundEngine` | `PostEvent` | MMXR.TitleBgm | PatchPostEventName | src/MMXR.TitleBgm/PatchPostEventName.cs:12 |
| `BattleCalculator` | `DamageToAttributeResistance` | MMXR.Combat | PatchCriticalZeroDamage | src/MMXR.Combat/CritZeroFix.cs:20 |
| `BattleManager` | `CleanUp` | MMXR.Combat | PatchBattleCleanUp | src/MMXR.Combat/SeVolley.cs:586 |
| `BattleManager` | `OnBattleIn` | MMXR.Combat | PatchBattleIn | src/MMXR.Combat/SeVolley.cs:563 |
| `BattleManager` | `OnBattleOut` | MMXR.Combat | PatchBattleOut | src/MMXR.Combat/SeVolley.cs:573 |
| `BattleManager` | `Update` | MMXR.PhotoMode | PatchBattleManagerUpdate | src/MMXR.PhotoMode/PhotoInputFreeze.cs:85 |
| `CamController` | `Update` | MMXR.FreeLook | MouseLookPatch | src/MMXR.FreeLook/MouseLookPatch.cs:24 |
| `CamController` | `_aimViewPov (字段)` | MMXR.FreeLook | MouseLookPatch | src/MMXR.FreeLook/MouseLookPatch.cs:48 |
| `CamController` | `_currentVirtualCamera (字段)` | MMXR.FreeLook | MouseLookPatch | src/MMXR.FreeLook/MouseLookPatch.cs:46 |
| `CamController` | `_lockUserControl (字段)` | MMXR.FreeLook | MouseLookPatch | src/MMXR.FreeLook/MouseLookPatch.cs:47 |
| `CompanyLogo` | `Start` | BootSkip | PatchCompanyLogoStart | src/BootSkip/Plugin.cs:52 |
| `CompanyLogo` | `_end (字段)` | BootSkip | PatchCompanyLogoStart | src/BootSkip/Plugin.cs:64 |
| `EnemyAiController` | `IsInEyesightDistance` | MMXR.AggroRange | PatchAggroRangeByLevel | src/MMXR.AggroRange/AggroRange.cs:32 |
| `EnemyAiController` | `SetState` | MMXR.AggroRange | NoAggroMode | src/MMXR.AggroRange/NoAggro.cs:31 |
| `EnemyAiController` | `UpdateCausionLevel` | MMXR.AggroRange | AggroRangePlugin | src/MMXR.AggroRange/AggroRangePlugin.cs:49 |
| `EnemyAiController` | `_battleBrain (字段)` | MMXR.AggroRange | PatchAggroRangeByLevel | src/MMXR.AggroRange/AggroRange.cs:37 |
| `EnemyAiController` | `_brain (字段)` | MMXR.AggroRange | PatchAggroRangeByLevel | src/MMXR.AggroRange/AggroRange.cs:35 |
| `EnemyAiController` | `_cautionLevel (字段)` | MMXR.AggroRange | NoAggroMode | src/MMXR.AggroRange/NoAggro.cs:28 |
| `EnemyAiController` | `_entity (字段)` | MMXR.AggroRange | PatchAggroRangeByLevel | src/MMXR.AggroRange/AggroRange.cs:36 |
| `GameManager` | `InitializeAsNewGame` | MMXR.Portrait | PatchNewGameVisual | src/MMXR.Portrait/PortraitPatches.cs:23 |
| `GameManager` | `PostInitializeSaveData` | MMXR.Achievements | PatchSaveReadyMeta | src/MMXR.Achievements/AchievementsPlugin.cs:162 |
| `GameManager` | `UnlockTrophy` | MMXR.Achievements | PatchUnlockTrophyMeta | src/MMXR.Achievements/AchievementsPlugin.cs:149 |
| `GameManager` | `Update` | MMXR.PhotoMode | PatchGameManagerUpdate | src/MMXR.PhotoMode/PhotoInputFreeze.cs:94 |
| `HumanBattleBrain` | `OnFired` | MMXR.Combat | PatchHumanOnFired | src/MMXR.Combat/TeamIntercept.cs:519 |
| `HumanSpotlight` | `Update` | MMXR.Headlamp | PatchHumanLampAim | src/MMXR.Headlamp/HumanLampAim.cs:21 |
| `ItemSupplier` | `(运行时解析)` | MMXR.RarityBoost | PatchDropRarity | src/MMXR.RarityBoost/ForceBestRarity.cs:116 |
| `ItemSupplier` | `GetItemEntity` | MMXR.RarityBoost | PatchDropRarity | src/MMXR.RarityBoost/ForceBestRarity.cs:116 |
| `ItemVehicleEngineEntity` | `Create` | MMXR.RarityBoost | PatchShopEngineCreate | src/MMXR.RarityBoost/ForceBestRarity.cs:331 |
| `ItemVehicleWeaponEntity` | `Create` | MMXR.RarityBoost | PatchShopWeaponCreate | src/MMXR.RarityBoost/ForceBestRarity.cs:313 |
| `MenuCursor` | `Update` | MMXR.PhotoMode | PatchMenuCursorUpdate | src/MMXR.PhotoMode/PhotoInputFreeze.cs:103 |
| `MiniMapController` | `Update` | MMXR.Hud | PatchMiniMapSolid | src/MMXR.Hud/MiniMapSolidToggle.cs:18 |
| `MiniMapController` | `UpdateOne` | MMXR.Hud | PatchMiniMapEnemyIcons | src/MMXR.Hud/EnemyMiniMapIcons.cs:30 |
| `MiniMapController` | `UpdateOne` | MMXR.Hud | PatchMiniMapPartyIcons | src/MMXR.Hud/MiniMapPartyIcons.cs:24 |
| `MiniMapController` | `m_MiniMapImage (字段)` | MMXR.Hud | PatchMiniMapSolid | src/MMXR.Hud/MiniMapSolidToggle.cs:88 |
| `MiniMapController` | `m_canvasGroup (字段)` | MMXR.Hud | PatchMiniMapSolid | src/MMXR.Hud/MiniMapSolidToggle.cs:87 |
| `Rewired.Integration.UnityUI.RewiredStandaloneInputModule` | `(运行时解析)` | MMXR.BackgroundInput | BackgroundInputPlugin | src/MMXR.BackgroundInput/BackgroundInputPlugin.cs:45 |
| `Rewired.ReInput` | `(运行时解析)` | MMXR.BackgroundInput | RewiredInput | src/MMXR.BackgroundInput/BackgroundInputPlugin.cs:171 |
| `SaveManager.SaveDataHeader` | `CheckDLC` | MMXR.DlcGate | PatchDlcSaveGate | src/MMXR.DlcGate/DlcSaveGate.cs:20 |
| `ShopMenu` | `BuyExecution` | MMXR.RarityBoost | PatchShopBuyWindow | src/MMXR.RarityBoost/ForceBestRarity.cs:282 |
| `StatusVehicleDescription` | `(动态)` | MMXR.RarityBoost | PatchPreviewRarity | src/MMXR.RarityBoost/ForceBestRarity.cs:237 |
| `TitleController` | `SetRomTypeLanguage` | MMXR.LanguageFix | PatchSetRomTypeLanguage | src/MMXR.LanguageFix/LanguageFixPlugin.cs:53 |
| `VehicleAiInput` | `GetTransition` | MMXR.VehicleFollow | PatchGetTransition | src/MMXR.VehicleFollow/DrivePatches.cs:22 |
| `VehicleAiInput` | `UpdateFollowState` | MMXR.VehicleFollow | PatchUpdateFollowState | src/MMXR.VehicleFollow/FollowStatePatch.cs:22 |
| `VehicleAiInput` | `_agent (字段)` | MMXR.VehicleFollow | PatchUpdateFollowState | src/MMXR.VehicleFollow/FollowStatePatch.cs:480 |
| `VehicleAiInput` | `_behavior (字段)` | MMXR.VehicleFollow | PatchUpdateFollowState | src/MMXR.VehicleFollow/FollowStatePatch.cs:483 |
| `VehicleAiInput` | `_bodyCollider (字段)` | MMXR.VehicleFollow | PatchUpdateFollowState | src/MMXR.VehicleFollow/FollowStatePatch.cs:482 |
| `VehicleAiInput` | `_brain (字段)` | MMXR.VehicleFollow | PatchUpdateFollowState | src/MMXR.VehicleFollow/FollowStatePatch.cs:481 |
| `VehicleAiInput` | `_rigidbody (字段)` | MMXR.VehicleFollow | PatchUpdateFollowState | src/MMXR.VehicleFollow/FollowStatePatch.cs:479 |
| `VehicleBattleBrain` | `OnFired` | MMXR.Combat | PatchVehicleOnFired | src/MMXR.Combat/TeamIntercept.cs:486 |
| `VehicleFxController` | `EmitIntercepter` | MMXR.Combat | PatchEmitIntercepter | src/MMXR.Combat/TeamIntercept.cs:551 |
| `VehicleBehavior` | `CapSpeed` | MMXR.VehicleFollow | PatchCapSpeed | src/MMXR.VehicleFollow/DrivePatches.cs:139 |
| `VehicleBehavior` | `RotateTurret` | MMXR.TurretFollow | PatchTurretFollow | src/MMXR.TurretFollow/TurretFollowPatch.cs:18 |
| `VehicleBehavior` | `StopWhileNoDriver` | MMXR.VehicleFollow | PatchStopWhileNoDriver | src/MMXR.VehicleFollow/DrivePatches.cs:110 |
| `VehicleBrain` | `AttackCoroutine` | MMXR.Combat | PatchSeVolley | src/MMXR.Combat/SeVolley.cs:447 |
| `VehicleBrain` | `AttackCoroutine` | MMXR.Combat | PatchSeVolley | src/MMXR.Combat/SeVolley.cs:508 |
| `VehicleBrain` | `RashAttack` | MMXR.Combat | SeVolley | src/MMXR.Combat/SeVolley.cs:274 |
| `WeaponCustomMenu` | `ResultCustom` | MMXR.RarityBoost | PatchResultPanelRarity | src/MMXR.RarityBoost/ForceBestRarity.cs:197 |
| `WeaponCustomMenu` | `_resultEntity (字段)` | MMXR.RarityBoost | PatchResultPanelRarity | src/MMXR.RarityBoost/ForceBestRarity.cs:210 |
| `WeaponRecipe` | `CreateExecute` | MMXR.RarityBoost | PatchCraftRarity | src/MMXR.RarityBoost/ForceBestRarity.cs:125 |
| `WeaponRecipe` | `CreateExecute` | MMXR.RarityBoost | PatchForgeUpRarity | src/MMXR.RarityBoost/ForceBestRarity.cs:146 |
