# MMXR — Metal Max Xeno Reborn mod pack

A BepInEx 5 plugin suite for **METAL MAX Xeno Reborn** (Steam, 1.0.x).
24 plugins, 25 DLLs (including the shared `MMXR.Shared.dll`). **It never overwrites `Assembly-CSharp.dll`** — every
change is a runtime Harmony patch, so the game files stay untouched and
uninstalling is just deleting the DLLs.

Version in this package: see the release page.

## Requirements

- Windows x64
- METAL MAX Xeno Reborn on Steam
- **No separate BepInEx install needed** — BepInEx 5.4.23 (x64, Mono build) and its
  injector are bundled
  - Not tested with BepInEx 6 / IL2CPP. Each plugin declares a BepInEx 5.4 dependency, and BepInEx will refuse to load them on an incompatible runtime.

## Install

1. Extract this archive **into the game root** (`...\Metal Max Xeno Reborn\`),
   overwriting existing files.
2. Double-click `MMXR Launcher.exe` in the package root, or start the game from Steam.

If you already have BepInEx installed yourself, extract only the DLLs into
`BepInEx\plugins\` — do not overwrite `BepInEx\core` or the root `version.dll`.

Injection goes through `version.dll` (UnityDoorstop 4.3.0) in the game root. If
you previously used the `winhttp.dll` setup, keep only one injection chain:
delete `winhttp.dll`, keep `version.dll`.

Nothing else is required: no config editing, no game file backup. Launching from
the Steam library works too.

## Launcher (optional)

The archive root also ships **`MMXR Launcher.exe`**. Double-click it instead of
the Steam button and it starts the game and adds the mouse bindings the game
never had:

| Mouse | Sends | Action |
|---|---|---|
| Middle | I | Command menu |
| Left | Space | Interact / confirm |
| Right | H | Cancel |
| Wheel up/down | ↑ / ↓ | Menu and list navigation |
| Hold W / S | also holds O / P | Vehicle accel / brake (walking stays W/S) |

It only forwards while the game window is in the foreground. When the game exits
it pauses forwarding and asks once what to do: quit the launcher, restart the game
through Steam, or keep it in the tray and let the next launch reconnect. The tray
menu also has "退出" / Exit. Starting from Steam works exactly the same, just
without these mouse mappings — delete the exe if you'd rather not keep a
background process.

Launching does not hard-require Steam: if the Steam client is running it goes
through Steam (achievements, DLC checks and updates behave normally); if not, it
runs the game exe in the same folder and only falls back to `steam://` if that
does not come up.

The archive root also has an uncompiled **`MMXR-Launcher.ahk`** (AutoHotkey v2
script). If you have AutoHotkey installed, double-click that instead — it is a
fallback when antivirus blocks the exe, and it is easy to remap. Use one or the
other, not both.

## Uninstall

Delete the files listed below from `BepInEx\plugins\`:

<!-- dll-list:begin generated from plugins.json, do not edit: python tools\mxxr.py gen-docs -->
```
MMXR.VehicleFollow.dll    MMXR.Combat.dll           MMXR.AggroRange.dll       MMXR.DlcGate.dll
MMXR.Hud.dll              MMXR.Headlamp.dll         MMXR.RarityBoost.dll      MMXR.CustomSort.dll
MMXR.TurretFollow.dll     MMXR.PhotoMode.dll        MMXR.ChestGlow.dll        MMXR.Portrait.dll
MMXR.Achievements.dll     MasterOverrides.dll       BootSkip.dll              KeyHints.dll
LogView.dll               MMXR.LanguageFix.dll      MMXR.FreeLook.dll         MMXR.TitleBgm.dll
MMXR.TitleCamera.dll      MMXR.Fov.dll              MMXR.BackgroundFps.dll    MMXR.BackgroundInput.dll
MMXR.VehicleRadio.dll
```
<!-- dll-list:end -->

Your configs in `BepInEx\config` can be left in place; they are ignored when
the plugins are gone.

## Hotkeys

Press **F1** in game: the panel lists every MMXR hotkey with its current binding,
and marks the ones that only respond while the panel is open. The default table is
in `README.zh-CN.md`; per-plugin bindings live in `BepInEx\config\mmxr.<plugin>.cfg`.

## What it does

- **BootSkip** — skips the publisher logo / intro movie. Title screen in ~9 s.
- **Teammate vehicle follow (`MMXR.VehicleFollow`)** — teammate-driven vehicles keep following you in formation
  instead of hiding in the terrain once combat ends; walking party members trail-follow. Default stop distance is
  4.5 m (`NativeStopDist` in `mmxr-tuning.json`, vanilla 3).
- **Combat tuning (`MMXR.Combat`)** — after a main-cannon shot the vehicle fires one
  extra active SE (reusing vanilla `RashAttack`; one SE only, machine guns and SE
  actions do not chain), and SE ammo is refilled at battle start and end. Both are
  fixed behaviour with no config switch. Team intercept behaviour stays adjustable
  via `mmxr-intercept.json`.
  The package ships `mmxr_overrides.txt` (488 balance rules): 9 intercept SEs get
  zero ammo cost, 0.6× weight and 338–1350 durability (accuracy stays vanilla
  18–65); 141 vehicle SEs get 0.55× weight, 141 get 1.5× magazine, 152 get 0.6×
  price; 18 enemy attacks that vanilla cannot intercept become interceptable.
  Delete the file to restore vanilla.
- **Aggro (`MMXR.AggroRange`)** — enemy awareness distances per rank, plus a temporary suppression toggle.
- **HUD (`MMXR.Hud`)** — enemy HP bars, minimap enemy/party icons, target
  distance tag, enemy info cycle.
- **Loot (`MMXR.RarityBoost`)** — drop / craft / shop output has a chance to roll one tier higher (+1/+2/+3/+4 at 30/10/5/2%, capped at ★5).
- **Treasure (`MMXR.ChestGlow`)** — replaces / adds the chest glow: instantiates the vanilla
  `FX_MAP_Treasure_Scrap_01` prefab on the nearest chest only (resource nodes untouched).
- **Lights (`MMXR.Headlamp`)** — three headlamp ranges (vanilla / farther / high beam), independent of the day-night switch.
- **Portrait (`MMXR.Portrait`)** — new games start on the original (Oda Non) portrait set;
  the in-game visual-mode setting still works and older saves keep their own value.
  No game bundle is touched.
- **Achievements (`MMXR.Achievements`)** — restores the platinum achievement the vanilla build never unlocks
  (Steam stays at 42/43 forever). Only that one is granted; no other achievement is touched.
- **DLC gate (`MMXR.DlcGate`)** — lets a save load when DLC ownership flags differ.
- **Master Overrides** — tweak MasterData tables from
  `BepInEx\config\mmxr_overrides.txt` (one rule per line), no repacking.
- **KeyHints** — the original-game key sheet for the current situation, drawn inside the F1 panel.
- **LogView** — history of MMXR's own log only, with a hard cache cap and text export.

## Config files (`BepInEx\config`)

`mmxr_overrides.txt`, `mmxr-tuning.json`, `mmxr-aggro.json`,
`mmxr-intercept.json`, `mmxr_keys.txt`, `mmxr_keys_defaults.txt`. All are
created on demand with sane defaults; delete a file to reset that part.
`mmxr_overrides.txt` and `mmxr_keys_defaults.txt` are the two shipped with
content. The first holds 488 balance rules (infinite ammo / weight / durability
+ 141 SE weight cuts + 141 SE magazine boosts + 152 SE price cuts + 18
interceptable enemy attacks);
delete it to restore vanilla values. The second is the vanilla key-binding
snapshot — the key sheet at the top of the F1 panel reads only this file, so
without it that block does not render at all (it is not regenerated on the next
launch; just unzip that one file again from the archive).

## Compatibility

- **No save modification.** Saves are read, never written; no anti-cheat, no
  network, no telemetry (CSV telemetry exists only in dev builds).
- Works alongside texture/model replays that only replace assets.
- **Conflicts with `Assembly-CSharp.dll` replacement mods** such as
  "Easy to change illustrations" and "Endless Hell Mod": those replace the
  whole managed assembly, which changes the very methods this pack patches.
  Expect failed patches or doubled behaviour. Use one approach at a time.

## Known issues

- `LOOT 补丁暂挂 PatchShopBuyWindow: HarmonyException IL Compile Error` — one
  shop patch is skipped on this game build; everything else loads. Harmless.
- Party-vehicle icons on the minimap are implemented but not yet verified with
  a save that actually has follower vehicles.

## Troubleshooting

Check `%USERPROFILE%\AppData\LocalLow\KADOKAWA GAMES\METAL MAX Xeno Reborn\Player.log`.
The pack logs a build fingerprint line:

```
插件声明 完成：共 23 个插件，共享库 MMXR.Shared X.Y.Z（构建 X.Y.Z+<sha>）
```

If that line is missing, BepInEx did not load the DLLs (wrong folder, wrong
BepInEx build, or a duplicate GUID from an older install). Include that line and
the first 30 lines of `Player.log` in any bug report.

## Credits

Fan-made. Not affiliated with KADOKAWA Games / PQube. No game assets are
redistributed. Code: MIT (see `LICENSE`).
