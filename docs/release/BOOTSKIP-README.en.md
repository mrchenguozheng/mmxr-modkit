# MMXR BootSkip — skip the startup logo

A single BepInEx plugin for **METAL MAX Xeno Reborn** (Steam). It skips the
publisher logo sequence (KADOKAWA / 24frame) at launch, so the title screen
comes up in 9-11 seconds instead of ~16 on the test machine (the logo
movie is where those seconds go).

One DLL. No shared library, no config file, no hotkey, no save modification.

## Requirements

- Windows x64, Steam version of the game
- BepInEx 5.4.x (x64, Mono) installed in the game folder

## Install

Extract this archive into the game root, so that the file lands here:

```
...\Metal Max Xeno Reborn\BepInEx\plugins\BootSkip.dll
```

Start the game. There is nothing to configure.

## Uninstall

Delete `BepInEx\plugins\BootSkip.dll`. The logo sequence comes back.

## How it works

The startup flow waits on a single static field, `CompanyLogo._end`, which the
game only sets at the end of its `Exec` coroutine. The plugin patches
`CompanyLogo.Start` and sets that field immediately, disables the logo host
object, and skips starting the coroutine — so the whole movie
(`MenuIn → kadokawa → 24frame → MenuOut`) never runs. No polling, no per-frame
reflection.

## Note on the full MMXR pack

This plugin is also included in the full **MMXR** pack. Do not install both:
both place the same `BootSkip.dll` with the same plugin GUID. If you already run
MMXR, you already have this feature — installing this package on top just
overwrites the same file with the same build.

## Known issues

None specific to this plugin. If the game still plays the logo, check that
`BepInEx\plugins\BootSkip.dll` exists and that the log contains:

```
Loading [MMXR 开机跳过 ...]
开机 Logo 已跳过：不启动 Exec，_end 直接置 true
```

## License

Code MIT. Fan-made; no game assets are redistributed. Not affiliated with
KADOKAWA Games / PQube.
