# Nexus 上传用文案（MMXR BootSkip 独立包）

## 短描述（≤255 字符）

One DLL, one job: skip the KADOKAWA / 24frame logo at startup so METAL MAX Xeno Reborn reaches the title screen in ~9 s. No config, no hotkey, no save modification. Requires BepInEx 5.4.x. Already included in the full MMXR pack — do not install both.

## 完整描述（BBCode）

[center][size=5][b]MMXR BootSkip[/b][/size]
[size=3]skip the startup logo, nothing else[/size][/center]

A single BepInEx plugin for METAL MAX Xeno Reborn. The publisher logo sequence (KADOKAWA / 24frame) is skipped, so the title screen arrives in [b]9-11 seconds[/b] instead of ~16 — those are the seconds the logo movie eats.

[b]What it does not do:[/b] no gameplay changes, no config file, no hotkey, no save modification, no extra DLLs. Just one plugin that neutralises the logo movie.

[size=4][b]Install[/b][/size]
[list=1]
[*]Install BepInEx 5.4.x (x64, Mono) into the game folder if you haven't already.
[*]Extract this archive into the game root — the file lands in [b]BepInEx\\plugins\\BootSkip.dll[/b].
[*]Start the game.
[/list]

[size=4][b]Uninstall[/b][/size]
Delete [b]BepInEx\\plugins\\BootSkip.dll[/b]. The logo sequence returns.

[size=4][b]How it works[/b][/size]
Startup waits on a single static field, [i]CompanyLogo._end[/i], which the game sets only at the end of its [i]Exec[/i] coroutine. The plugin patches [i]CompanyLogo.Start[/i], sets that field immediately, disables the logo host and never starts the coroutine — so [i]MenuIn → kadokawa → 24frame → MenuOut[/i] never plays. No polling, no per-frame reflection.

[size=4][b]Note[/b][/size]
This plugin is also part of the full [b]MMXR[/b] pack. [b]Do not install both[/b]: same file name, same plugin GUID. If you already run MMXR, you already have it.

[size=4][b]Verify it worked[/b][/size]
In [b]%USERPROFILE%\\AppData\\LocalLow\\KADOKAWA GAMES\\METAL MAX Xeno Reborn\\Player.log[/b] you should see:

[code]Loading [MMXR 开机跳过 ...]
开机 Logo 已跳过：不启动 Exec，_end 直接置 true[/code]

[b]License:[/b] code MIT. Fan-made, no game assets redistributed, not affiliated with KADOKAWA Games / PQube.
