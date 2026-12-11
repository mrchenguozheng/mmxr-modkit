# Nexus 上传用文案（MMXR 1.21.61）

## 短描述（≤255 字符，粘贴进 "Short description"）

25 BepInEx plugins for METAL MAX Xeno Reborn: mouse and keyboard control, enemy info panel, minimap blips, photo mode, 488 balance rules. BepInEx 5.4.23 included — unzip to the game root, start with MMXR Launcher.exe, press F1 in game.

## 完整描述（BBCode）

[center][size=5][b]MMXR Modkit[/b][/size]
[size=3]for METAL MAX Xeno Reborn (Steam, 1.0.x)[/size][/center]

[b]What it is[/b]
The PC port shipped without mouse support, with keys you can't rebind, a combat camera that locks onto a target for you, and a HUD that tells you very little. This pack goes after that: 25 plugins, 26 DLLs, and a 488-entry balance table, all runtime Harmony patches. [b]Assembly-CSharp.dll is never replaced[/b], no game file is modified, no save is written. Uninstalling means deleting the DLLs.

[b]What's inside[/b]
[list]
[*][b]Mouse and keys[/b] — mouse look in normal play, all keys rebindable per plugin. The bundled [b]MMXR Launcher.exe[/b] forwards the mouse buttons the game never bound: middle = command menu, left = interact/confirm, right = cancel, wheel = menu scroll, and holding W/S also presses O/P for throttle/brake. Launch through it; starting from Steam still loads the plugins but drops that mapping.
[*][b]Enemy info[/b] — F2 cycles four steps: distance / off / info card / everything. HP bar, resistances, attack elements, and a marker when the target has a move you can intercept.
[*][b]Minimap[/b] — F3 cycles vanilla / solid / hidden. Solid adds enemy blips and ally markers.
[*][b]Headlamps[/b] — F4 cycles vanilla / farther / high beam, plus a second lamp that ignores the day-night switch.
[*][b]Field of view[/b] — F6 toggles comfort or vanilla. Comfort widens the vertical FOV from 35° to 50.75°; motion blur stays off.
[*][b]Photo mode[/b] — F5 to enter, free camera and zoom, your character and vehicle hidden, F9 writes a 1920×1080 PNG to BepInEx\photos.
[*][b]Ally vehicles[/b] — teammate-driven vehicles keep formation behind you and stay after combat. Walk within about 20 m and press interact to get in.
[*][b]Radio[/b] — F7 next track, F8 on/off while driving.
[*][b]SE changes[/b] — prices ×0.3, magazines ×1.5, lighter parts, and intercept SEs can cover an ally's intercept. 488 rules in total; delete mmxr_overrides.txt for vanilla values.
[*][b]Gear sort memory[/b] — the four garage pages (cannon / machine gun / SE / engine) each remember the sort step you last picked with Y.
[*][b]Smaller fixes[/b] — boot logo skip (about 9 s to the title), chest glow on the nearest chest only, loot rarity rolling one to four stars higher, title-screen turntable with a 24-track jukebox, language kept instead of forced back to English, the 43rd achievement Steam never unlocks, background frame cap, background input isolation, DLC save gate.
[*][b]F1 panel[/b] — every vanilla key and every plugin key on one screen. Ctrl+F8 replays the plugin log, Ctrl+F9 exports it, Ctrl+F10 suppresses enemy awareness.
[/list]

[b]Install[/b]
[list=1]
[*]Quit the game, including the MMXR Launcher tray icon.
[*]Extract the archive into the game root (...\steamapps\common\Metal Max Xeno Reborn\), overwriting existing files. BepInEx 5.4.23 and its injector are inside — do not install BepInEx separately.
[*]Start the game with [b]MMXR Launcher.exe[/b]. Press F1 in game for the key list.
[/list]

[b]Notes[/b]
[list]
[*]Plugin UI and docs are Chinese only. Re-laying out the vanilla UI for other languages meant measuring every control width by hand, so it wasn't done. Code and tables are MIT, open source.
[*]The game gets no official updates any more, so patches target this build's structure directly. No runtime version probing.
[*]BepInEx 6 / IL2CPP is refused at load time.
[/list]

[b]Conflicts[/b]
Fine with texture and model replacers. Not fine with mods that replace [b]Assembly-CSharp.dll[/b] as a whole file — those overwrite the exact methods this pack patches. Pick one.

[b]Known limits[/b]
[list]
[*]The photo-mode timing bar and one shop patch (PatchShopBuyWindow) are skipped on this build; everything else loads.
[*]Minimap icons for follower vehicles are implemented but not yet checked against a save that owns a vehicle.
[/list]

[b]Logs[/b]
%USERPROFILE%\AppData\LocalLow\KADOKAWA GAMES\METAL MAX Xeno Reborn\Player.log — the pack prints a build fingerprint ([i]插件声明 完成 … 构建 x.y.z+sha[/i]). Please include that line in bug reports.

Source, changelog and downloads: [url=https://github.com/mrchenguozheng/mmxr-modkit]github.com/mrchenguozheng/mmxr-modkit[/url]

[hr]

[b]Permissions[/b]
[list]
[*]Patches, forks and reposts are fine under MIT; credit the source.
[*]No repacking into paid content, no redistributing game assets (none are included).
[/list]

## Permissions 建议

- 允许他人用本包做补丁/衍生并转载，需注明来源（MIT 代码）。
- 禁止把本包重新打包进收费内容；禁止再分发游戏本体资源（本包不含）。
