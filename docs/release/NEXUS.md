# Nexus 上传用文案（MMXR）

## 短描述（≤255 字符，粘贴进 "Short description"）

25 BepInEx plugins for METAL MAX Xeno Reborn: boot skip, party follow, HUD, loot rarity, portrait set, platinum trophy, master-table tweaks. Never replaces Assembly-CSharp.dll — uninstall is deleting the DLLs. Bundles its own BepInEx 5.4.23; start the game with MMXR Launcher.exe.

## 完整描述（BBCode）

[center][size=5][b]MMXR — Metal Max Xeno Reborn mod pack[/b][/size][/center]

26 DLLs / 25 plugins, bundling [b]BepInEx 5.4.23[/b] and its injector. Everything is a runtime Harmony patch: [b]Assembly-CSharp.dll is never touched[/b], so the game stays vanilla on disk and uninstalling means deleting the DLLs.

[size=4][b]Highlights[/b][/size]
[list]
[*][b]BootSkip[/b] — skip the publisher logo and intro, title screen in ~9 s.
*[b]Teammate vehicle follow[/b] — teammate-driven vehicles keep formation behind you instead of hiding in the terrain; walking members trail-follow.
[*][b]Combat tuning[/b] — SE volley and team intercept behaviour, both configurable; the archive also ships [b]BepInEx\\config\\mmxr_overrides.txt[/b] with 488 balance rules (SE prices ×0.3, magazines ×1.5, SE weight ×0.55, intercept SEs lighter with no ammo cost and higher durability, 18 enemy attacks made interceptable). Intercept accuracy stays vanilla. Delete the file for vanilla values.
[*][b]Aggro[/b] — awareness ranges per enemy rank, plus a temporary suppression toggle.
[*][b]HUD[/b] — enemy HP bars, minimap enemy/party icons, target distance tag, enemy-info cycle.
[*][b]Loot[/b] — drop / craft / shop output has a chance to roll one tier higher (+1/+2/+3/+4 at 30/10/5/2%, capped at ★5).
*[b]Treasure[/b] — replaces/adds the chest glow: the vanilla FX_MAP_Treasure_Scrap_01 prefab on the nearest chest only (resource nodes untouched).
[*][b]Lights[/b] — three headlamp ranges (vanilla / farther / high beam), independent of day-night.
[*][b]Portrait[/b] — new games start on the original (Oda Non) portrait set; the in-game visual-mode setting still works.
*[b]Achievements[/b] — restores the platinum achievement the vanilla build never unlocks (Steam stays at 42/43); no other achievement is touched.
[*][b]DLC gate[/b] — a save still loads when DLC ownership flags disagree.
[*][b]Master Overrides[/b] — edit MasterData tables from a text file, no repacking.
[*][b]KeyHints / LogView[/b] — the original-game keys for the current situation are drawn inside the F1 panel; LogView shows MMXR's own log with a hard cache cap and text export.
[/list]

[size=4][b]Install[/b][/size]
[list=1]
[*]Extract this archive into the game root, overwriting existing files. It bundles BepInEx 5.4.23 and its injector — no separate BepInEx install.
[*]Start the game with [b]MMXR Launcher.exe[/b] from the package root. Starting from Steam loads the plugins but loses the mouse mapping (menu clicks, wheel and throttle/brake go back to the keyboard).
[*]Press F1 in game for the hotkey panel. No config editing needed.
[/list]

[size=4][b]Hotkeys[/b][/size]
F1 opens the in-game panel: every hotkey, its current binding, and whether it only responds while the panel is open. Bindings are per plugin in [b]BepInEx\\config\\mmxr.<plugin>.cfg[/b]; the default table is in [b]README.zh-CN.md[/b].

[size=4][b]Safety[/b][/size]
[list]
[*]No save modification, no network, no anti-cheat, no telemetry at all.
[*]No game assets redistributed; fan-made, not affiliated with KADOKAWA/PQube.
[*]BepInEx 6 / IL2CPP is explicitly rejected at load time (each plugin declares a 5.4 dependency).
[/list]

[size=4][b]Conflicts[/b][/size]
Mods that replace the whole [b]Assembly-CSharp.dll[/b] (e.g. "Easy to change illustrations", "Endless Hell Mod") overwrite the exact methods this pack patches. Pick one approach — this pack, or a DLL swap. Texture/model-only replacers coexist fine.

[size=4][b]Known issues[/b][/size]
[list]
[*][i]LOOT 补丁暂挂 PatchShopBuyWindow[/i] — one shop patch is skipped on this build; all other patches load.
[*]Minimap icons for follower vehicles are implemented but not yet verified with a vehicle-owning save.
[/list]

Logs: [b]%USERPROFILE%\\AppData\\LocalLow\\KADOKAWA GAMES\\METAL MAX Xeno Reborn\\Player.log[/b] — the pack prints a build fingerprint line ([i]插件声明 完成 … 构建 x.y.z+sha[/i]). Include it in bug reports.

Source and full changelog: see the GitHub release link in the description / credits.

## Permissions 建议

- 允许他人用本包做补丁/衍生并转载，需注明来源（MIT 代码）。
- 禁止把本包重新打包进收费内容；禁止再分发游戏本体资源（本包不含）。
