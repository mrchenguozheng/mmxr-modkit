# MMXR — Metal Max Xeno Reborn mod pack

[English](#english) · [日本語](#日本語) · [한국어](#한국어) · 中文：[README.zh-CN.md](README.zh-CN.md)

---

## English

### What this is

A BepInEx 5 plugin suite for **METAL MAX Xeno Reborn** (Steam, 1.0.x): 25 plugins, 26 DLLs (including the shared `MMXR.Shared.dll`). It goes after what the PC port lacks — no mouse support, keys you cannot rebind, a camera that locks onto a target for you, a HUD that says very little.

Every change is a runtime Harmony patch: `Assembly-CSharp.dll` is never replaced, no game file is modified, no save is written. Uninstalling means deleting the DLLs, so it coexists with texture/model-only mods. It does **not** coexist with mods that replace `Assembly-CSharp.dll` as a whole file — those overwrite exactly the methods this pack patches.

### What it does

Same order as the Nexus page and the F1 panel: what you see first, then what you go looking for, then what quietly fixes something in the background.

**Mouse and keyboard**

- **Mouse look** (`MMXR.FreeLook`) — mouse motion drives the free-look camera in normal play; sensitivity in `mmxr-tuning.json`.
- **Mouse buttons** (`MMXR Launcher.exe`) — binds the buttons the game never bound; the full map is under *How to use* below.
- **Field of view** (`MMXR.Fov`) — F6 toggles comfort (vertical FOV 35° → 50.75°) or vanilla; motion blur is forced off in both.

**What the HUD tells you**

- **Enemy info** (`MMXR.Hud`) — F2 cycles four steps: `距离` / `不显示` / `信息卡` / `全部`, HP numbers only in the last one. The card shows HP, five resistances, the distance band and a `迎` mark when the target has an attack you can intercept.
- **Minimap** (`MMXR.Hud`) — F3 cycles vanilla / solid / hidden; solid adds enemy blips and ally arrows, and the crosshair reports range to whatever it is on.
- **Button bar** (`MMXR.Hud`) — the native on-screen strip gets eight extra slots for plugin keys, so the hints the game shows match what the plugins bind.

**Panels, logs and menus**

- **F1 panel** (`MMXR.Shared`) — every vanilla key and every plugin key on one screen. Shared is not a plugin: it is the panel, the key registry, the log buffer and the service registry the other 24 load against.
- **Key hints** (`KeyHints`) — the vanilla context key map, drawn into the top of the F1 panel instead of over the game.
- **Log view** (`LogView`) — MMXR's own log lines in a capped buffer; Ctrl+F8 replays, Ctrl+F9 exports (both need the F1 panel open).
- **Garage sort memory** (`MMXR.CustomSort`) — the four upgrade pages remember the sort step you last picked with Y.

**Photo mode**

- **Photo mode** (`MMXR.PhotoMode`) — F5 pauses and takes over the main camera; F9 writes a native-resolution PNG to `BepInEx\photos`; PageUp/PageDown shift in-game time one step without crossing a day.

**Teammates and combat**

- **Ally vehicles** (`MMXR.VehicleFollow`) — teammate tanks hold a line behind your heading instead of hiding in terrain; walk within ~20 m on foot and press interact to board. Default stop distance 4.5 m (`NativeStopDist`, vanilla 3).
- **Combat** (`MMXR.Combat`) — one active SE rides along after the main gun fires, SE magazines refill at battle start and end, and party members cover each other's intercepts (`mmxr-intercept.json`).
- **Turret** (`MMXR.TurretFollow`) — in free look the main gun mount follows the camera horizontally and the machine gun follows the mount; no independent rotation.
- **Awareness** (`MMXR.AggroRange`) — eyesight distance scaled by how threatening that enemy is against your durability, not by level: weak trash 65% of vanilla distance on foot, 45% in a vehicle, anything as tough as you unchanged; flying enemies and enemies already in battle are exempt.

**Balance, loot and looks**

- **Balance table** (`MasterOverrides`) — 470 MasterData rules in `mmxr_overrides.txt`, applied at load; delete the file and everything is vanilla.
- **Loot rarity** (`MMXR.RarityBoost`) — +1/+2/+3/+4 stars at 30% / 10% / 5% / 2%, single item capped at ★5.
- **Chest glow** (`MMXR.ChestGlow`) — vanilla glow on the nearest item chest only; resource nodes untouched.
- **Headlamps** (`MMXR.Headlamp`) — F4 cycles three throw distances, plus an independent lamp that ignores the day-night switch.
- **Portraits** (`MMXR.Portrait`) — new saves start on the odanon redrawn bust-ups; existing saves keep their own value. Vanilla only shows its portrait toggle after a difficulty is unlocked (a clear), so a normal save has no in-game switch — `ForceOdanon=false` in `mmxr.portrait.cfg` keeps the vanilla art.
- **Title screen** (`MMXR.TitleCamera`, `MMXR.TitleBgm`) — the vehicle and characters rotate on a turntable while the camera stays put, and the 24 jukebox tracks rotate as title music.
- **Vehicle radio** (`MMXR.VehicleRadio`) — riding swaps map BGM for jukebox tracks; leaving, entering combat or changing scene hands audio back to vanilla. F7 next track, F8 on/off.

**Start-up, background and fixes**

- **Boot skip** (`BootSkip`) — vendor logos and the intro are skipped, about 9 s to the title. The one plugin that does not use `MMXR.Shared`, so it also works alone.
- **Language fix** (`MMXR.LanguageFix`) — stops the FULL region build from forcing English on every launch.
- **Achievements** (`MMXR.Achievements`) — awards the 43rd achievement the vanilla build never gives.
- **DLC gate** (`MMXR.DlcGate`) — DLC flags are checked against the save's own marker, so a save loads when the ownership marker disagrees. A compatibility fix, not an unlock.
- **Background fps** (`MMXR.BackgroundFps`) — 20 fps (floor 10) while unfocused or minimised; the in-game clock integrates real time, so timers and day-night do not drift.
- **Background input** (`MMXR.BackgroundInput`) — nothing is fed to Rewired while the window is unfocused, so alt-tabbing cannot click through the title menu.

### What's inside

```
Metal Max Xeno Reborn\
├─ winhttp.dll                 UnityDoorstop injector proxy
├─ .doorstop_version           Doorstop version marker
├─ doorstop_config.ini         points at BepInEx\core
├─ MMXR Launcher.exe           launcher (see install step 3, don't skip it)
├─ MMXR-Launcher.ahk           launcher source (AHK v2; run this if you have AutoHotkey, one or the other)
├─ README.md / README.zh-CN.md in the archive: EN/JA/KO (renamed from README.en.md) / Chinese
└─ BepInEx\
   ├─ core\                    BepInEx runtime (version table below)
   ├─ plugins\                 25 plugins + MMXR.Shared.dll
   └─ config\mmxr_overrides.txt  470 balance rules
```

The plugin DLLs:

<!-- dll-list:begin 由 plugins.json 生成，勿手改：python tools\mxxr.py gen-docs -->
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

`mmxr_overrides.txt` holds 470 rules in six groups: 9 intercept SEs with infinite ammo, 9 with 0.6× weight, 18 with absolute durability, 141 vehicle SEs at 0.55× weight, 141 at 1.5× magazine, 152 at 0.3× price. Player-usable gear only — the set of enemy shells that can be intercepted stays exactly as vanilla. Delete the file to restore vanilla values.

Per-plugin settings live in `BepInEx\config\mmxr.<short>.cfg` (keys, toggles, numbers); `mmxr-tuning.json`, `mmxr-aggro.json` and `mmxr-intercept.json` hold global handling values.

### How to install

Bundled BepInEx means no separate install:

Bundled runtime:

<!-- versions:begin 由 versions.json 生成，勿手改：python tools\mxxr.py gen-docs -->
| Item | Version |
| --- | --- |
| BepInEx (bundled, x64 / Mono) | 5.4.23.6 |
| UnityDoorstop (bundled) | 4.6.0 |
| Accepted BepInEx | 5.4.23.x (5.4.23.2 or newer) |

<!-- versions:end -->


1. Quit the game completely, including the `MMXR Launcher` tray process.
2. Extract the archive into the **game root** (`...\steamapps\common\Metal Max Xeno Reborn\`), overwriting existing files.
3. Start the game with `MMXR Launcher.exe` in the package root (it launches the Steam build itself). Don't launch from Steam directly: the plugins still load, but the mouse mapping is gone and menu clicks, list scrolling and throttle/brake fall back to the keyboard, about the same as vanilla.

Already have your own BepInEx? Copy only the DLLs into `BepInEx\plugins\` — do not overwrite `BepInEx\core` or the `winhttp.dll` in the game root. This pack injects through `winhttp.dll`; if another injector proxy (say a `version.dll` left from an earlier attempt) is still in the root, remove it — two injection chains must not coexist.

**Verify:** `%USERPROFILE%\AppData\LocalLow\KADOKAWA GAMES\METAL MAX Xeno Reborn\Player.log` should contain a line starting with `插件声明 完成` (it is printed in Chinese). The count on that line reads 24 because `BootSkip` does not declare through the shared library; the DLL count is still 26. If the line is missing, the DLLs were not loaded. Pressing **F1** in game should show the full-screen plugin list.

**Uninstall:** delete the DLLs listed above from `BepInEx\plugins\`. Config files can stay — nothing reads them once the plugins are gone.

**Launcher (required):** `MMXR Launcher.exe` starts the game and forwards mouse buttons the game does not bind — middle = command menu, left = confirm/interact, right = cancel, wheel up/down = menu up/down, holding W/S also presses O/P for throttle/brake. It only forwards while the game window is in the foreground. Skip it and the mouse only gives you the free camera; menu clicks, list scrolling and throttle/brake stay on the keyboard.

### How to use

All keys are rebindable in `BepInEx\config\mmxr.<short>.cfg`; the F1 panel always shows the set that is currently active.

| Key | What it does |
|---|---|
| F1 | full-screen plugin list (press again to close, pages if long) |
| F2 | enemy info, 4 steps: distance / hidden / info panel / full (HP numbers only in the last step) |
| F3 | minimap, 3 steps: vanilla / solid / hidden |
| F4 | headlamps, 3 steps: vanilla / farther / high beam |
| F5 | photo mode on/off |
| F6 | camera FOV, 2 steps: comfort / vanilla |
| F7 / F8 | radio next track / on-off (in a vehicle) |
| F9 | take a photo (native-resolution PNG into `BepInEx\photos`) |

Photo mode: mouse turns the camera, wheel zooms, Q/E zoom, WASD pans, Space/Ctrl raises or lowers, Shift ×8, R resets the rig, H hides your side (people and vehicle), `[` `]` or PageUp/PageDown shift the in-game time by one step without crossing a day.

Party vehicles follow in single file behind your heading with no key involved; walk within ~20 m of a party vehicle and press interact to board. Weapon-mod menu sorting (cannon / machine gun / SE / engine) is remembered per page — the index lives in that plugin's cfg under `[排序记忆]`.

Edits to `mmxr_overrides.txt` take effect after a game restart — it is read once at startup.

### The UI is in Chinese

The plugin UI and hints are Chinese, whatever language your game runs in, and there is no English build. This was not skipped translation work:

- The plugin panels are the pack's own IMGUI, and their cards and labels are fixed-size, sized against the Chinese strings. Swap in English and the metrics move — text runs out of the card or truncates.
- Redoing the vanilla HUD for another language is heavier: every control has to be re-measured inside the running game — real widths, truncation points, button spacing. Judging it from pixel counts or font metrics does not hold. That work was not done, so no other language is claimed.
- And the plain reason: the author writes Chinese. Putting the UI into English or Japanese would mean shipping wording nobody can vouch for — a machine-translated menu reads worse than a UI that is consistently Chinese.

Useful mappings:

| On screen | Meaning |
|---|---|
| `快捷键` | F1 panel title |
| `[开]` / `[关]` | on / off |
| `距离` / `不显示` / `信息卡` / `全部` | distance / hidden / info panel / full |
| `原版` / `实心` / `隐藏` | vanilla / solid / hidden |
| `原版` / `更远` / `远光` | vanilla / farther / high beam |
| `舒适` / `原版` | comfort / vanilla |
| `物` `火` `电` `音` `冷` `光` | physical / fire / electric / sound / cold / light |
| `吸` / `抗` / `弱` | absorb (heals it) / resist / weak |
| `迎` | this enemy has an interceptable attack |
| `拍照模式：…` | photo-mode notice |

About this translation: the English text here, and the Japanese and Korean sections below, were translated from the Chinese original with AI. The in-game UI is Chinese only, so this affects documentation wording, not anything you play with. If a sentence reads off, say so and it gets fixed.

### Compatibility

- **BepInEx**: written and tested on the bundled build in the version table below. Other patches in the same 5.4.23 series load the same assemblies — no strong-name binding, and every BepInEx / 0Harmony member these DLLs use is still present. The injector it ships with is the one this release was verified on.
- Does not touch saves, does not phone home, no telemetry.
- Works alongside texture/model-only mods.
- Conflicts with mods that replace `Assembly-CSharp.dll` as a whole file (for example "Easy to change illustrations", "Endless Hell Mod" on Nexus). Use one approach or the other.

---

## 日本語

『METAL MAX Xeno Reborn』（Steam 版 1.0.x）向けの BepInEx 5 プラグイン集です。プラグイン 25 個、dll 26 個（共有ライブラリ `MMXR.Shared.dll` を含む）。

※ この日本語と下の韓国語、上の英語は、中国語の原文を AI で翻訳したものです。ゲーム内の表示は中国語のみなので、影響するのは説明文の wording だけです。不自然な箇所があれば指摘してください。

### これは何か

本編に足りない部分を、Nexus ページと F1 パネルと同じ順で補います。まず**マウスとキー**（視点・ボタン・視野角）、次に**画面の情報**（敵情報カード・距離表示・ミニマップ・ボタン列の増設）、**パネルとログ**（F1 一覧・キーガイド・ログの再生と書き出し・改造メニューの並び記憶）、**写真モード**、**味方と戦闘**（戦車の追従・SE の追加発射と全隊迎撃・砲塔追従・警戒視距）、**数値と見た目**（バランス表 470 条・レアドロップ・宝箱の発光・ヘッドライト・立ち絵・タイトル演出・車載ラジオ）、最後に**起動と不具合側**（ロゴスキップ・言語固定の解除・43 個目の実績・DLC 判定・背景のフレーム制限と入力遮断）。

変更はすべて実行時の Harmony パッチです。`Assembly-CSharp.dll` は置き換えず、ゲームファイルもセーブデータも触りません。アンインストールは dll を削除するだけなので、テクスチャ / モデルだけを差し替える MOD とは共存できます。逆に `Assembly-CSharp.dll` を丸ごと差し替える MOD とは併用できません（このパッケージがパッチするメソッドを上書きしてしまうため）。

### 収録内容

- プラグイン 25 個 + 共有ライブラリ（dll 26 個）
- 注入プロキシ `winhttp.dll`（UnityDoorstop）と BepInEx（x64 / Mono。版は下の表）を同梱
- `BepInEx\config\mmxr_overrides.txt`：バランス調整 470 条（SE の無限弾 9 件 / 重量 0.6 倍 9 件 / 耐久 18 件 / 車両 SE 重量 0.55 倍 141 件 / 弾倉 1.5 倍 141 件 / 価格 0.3 倍 152 件）。迎撃できる敵弾の範囲は本編どおり変更しません。削除すると本編の値に戻ります
- 各プラグインの設定は `BepInEx\config\mmxr.<短名>.cfg`、全体の操作感は `mmxr-tuning.json` など

### インストール

BepInEx は同梱されているので別途導入は不要です。

1. ゲームを完全に終了する（タスクトレイの `MMXR Launcher` も終了）。
2. アーカイブを**ゲームのルート**（`...\steamapps\common\Metal Max Xeno Reborn\`）に解凍し、同名ファイルを上書きする。
3. パッケージ直下の `MMXR Launcher.exe` から起動する（Steam 版をそのまま立ち上げる）。Steam から直接起動してもプラグインは読み込まれるが、マウス割り当てが効かず、メニュー操作はキーボードに戻る。

すでに自前の BepInEx を入れている場合は `BepInEx\plugins\` の dll だけをコピーし、`BepInEx\core` とルートの `winhttp.dll` は上書きしないでください。ルートに別の注入プロキシ（以前の `version.dll` など）が残っている場合は削除してください（2 つの注入経路は併用できません）。

**確認：** `%USERPROFILE%\AppData\LocalLow\KADOKAWA GAMES\METAL MAX Xeno Reborn\Player.log` に `插件声明 完成` で始まる行があれば読み込み成功です（この行は中国語で出力されます）。ゲーム内で **F1** を押すとプラグイン一覧が全画面で出ます。

**アンインストール：** `BepInEx\plugins\` から上記の dll を削除するだけです。設定ファイルは残しても読まれません。

**ランチャー（実質必須）：** `MMXR Launcher.exe` はゲームを起動し、ゲームが割り当てていないマウス操作をキーに変換します（中ボタン = コマンドメニュー、左 = 決定 / 調査、右 = キャンセル、ホイール = メニュー上下、W/S 押下中は O/P も押してアクセル / ブレーキ）。ゲームウィンドウが前面にある間だけ動作します。これがないとマウスは視点だけになり、メニューのクリックやホイール、アクセル / ブレーキはキーボードのままです。

### 使い方

キーは `BepInEx\config\mmxr.<短名>.cfg` で変更できます。F1 パネルには現在有効な割り当てが表示されます。

| キー | 動作 |
|---|---|
| F1 | プラグイン一覧（全画面、もう一度押すと閉じる、長い場合はページ送り） |
| F2 | 敵情報 4 段階：距離 / 非表示 / 情報パネル / 全部（HP 数値は最後の段階のみ） |
| F3 | ミニマップ 3 段階：本編 / 塗りつぶし / 非表示 |
| F4 | ヘッドライト 3 段階：本編 / 遠め / ハイビーム |
| F5 | 写真モードの入退場 |
| F6 | 視野角 2 段階：快適 / 本編 |
| F7 / F8 | 車載ラジオ：次の曲 / オン・オフ（乗車中のみ） |
| F9 | 撮影（`BepInEx\photos` に元の解像度の PNG） |

写真モード中はマウスで視点、ホイール / Q・E でズーム、WASD で平行移動、Space / Ctrl で昇降、Shift で 8 倍、R で機材リセット、H で自軍（人と車）を隠す、`[` `]` または PageUp / PageDown でゲーム内時間を 1 段階進退（日付はまたぎません）。

味方戦車はキー操作なしで縦一列に追従します。徒歩で味方車の約 20 m 以内に寄って調査キーを押すと乗車できます。武器改造メニューの並び順（大砲 / 機銃 / SE / エンジン）はページごとに記憶され、設定は該当プラグインの cfg の `[排序记忆]` 段にあります。

`mmxr_overrides.txt` の変更はゲーム再起動後に反映されます（起動時に一度だけ読み込みます）。

### 互換性と画面表記

セーブデータは読み取りのみ、通信なし、テレメトリなし（CSV 出力は開発ビルドのみ）。テクスチャ / モデルだけの MOD とは共存可能、`Assembly-CSharp.dll` を丸ごと差し替える MOD とは併用不可です。

BepInEx は下の表の同梱版で動作確認済み。同じ 5.4.23 系の他のパッチも同じアセンブリを読み込めます（強名なし・使用メンバーは全て存在）。同梱の UnityDoorstop もこの経路で検証済みです。

画面表記は中国語のみです（ゲームの言語設定には追随しません）。プラグインの UI は自前の IMGUI で、カードやラベルは中国語の文字列に合わせた固定幅なので、ほかの言語を差し込むと文字幅が変わって枠からはみ出すか切れます。本編 HUD を別言語向けに組み直すのはさらに重く、各コントロールの実幅・切れ目・間隔を実際のゲーム内で一つずつ測る必要があります（ピクセル数やフォントの寸法から見積もる方法は当てになりません）。そこまでは行っていないため、ほかの言語はうたっていません。もう一つは単純な話で、作者は中国語話者であり、英語・日本語に堪能ではありません。自分で書いても誰も保証できない文言になるため、UI は書き慣れた言語のままにしています。

画面の文字は中国語です。`[开]` はオン、`[关]` はオフ、`快捷键` は F1 パネルの見出し、`迎` は迎撃可能な攻撃を持つ敵、`吸` / `抗` / `弱` はそれぞれ属性吸収 / 耐性 / 弱点を表します。詳しい対応表は英語セクションの "The UI is in Chinese" を参照してください。

---

## 한국어

『METAL MAX Xeno Reborn』(Steam 1.0.x)용 BepInEx 5 플러그인 모음입니다. 플러그인 25개, dll 26개(공유 라이브러리 `MMXR.Shared.dll` 포함).

※ 이 한국어와 위의 영어·일본어는 중국어 원문을 AI로 번역한 것입니다. 게임 내 표시는 중국어뿐이므로 영향을 받는 것은 설명 문구뿐입니다. 어색한 부분이 있으면 알려 주세요.

### 이게 뭔가

本편에 없는 부분을 Nexus 페이지, F1 패널과 같은 순서로 채웁니다. 먼저 **마우스와 키**(시점·버튼·시야각), 다음으로 **화면 정보**(적 정보 카드·거리 표시·미니맵·버튼 줄 확장), **패널과 로그**(F1 목록·키 안내·로그 재생과 내보내기·개조 메뉴 정렬 기억), **사진 모드**, **아군과 전투**(전차 추종·SE 추가 발사와 전대 요격·포탑 추종·경계 시거리), **수치와 겉모습**(밸런스 표 470개·레어 드롭·상자 발광·헤드램프·일러스트·타이틀 연출·차량 라디오), 마지막으로 **시작과 버그 수정**(로고 스킵·언어 고정 해제·43번째 업적·DLC 판정·백그라운드 프레임 제한과 입력 차단).

모든 변경은 실행 중 Harmony 패치입니다. `Assembly-CSharp.dll`을 교체하지 않고 게임 파일과 세이브를 건드리지 않습니다. 제거는 dll 삭제로 끝나므로 텍스처/모델만 바꾸는 모드와 함께 쓸 수 있습니다. 반대로 `Assembly-CSharp.dll`을 통째로 교체하는 모드와는 함께 쓸 수 없습니다.

### 포함된 것

- 플러그인 25개 + 공유 라이브러리(dll 26개)
- 주입 프록시 `winhttp.dll`(UnityDoorstop)과 BepInEx(x64/Mono, 버전은 아래 표) 포함
- `BepInEx\config\mmxr_overrides.txt`: 밸런스 규칙 470개(SE 무한탄 9개 / 무게 0.6배 9개 / 내구 18개 / 차량 SE 무게 0.55배 141개 / 탄창 1.5배 141개 / 가격 0.3배 152개). 요격 가능한 적 탄환 범위는 본편 그대로 둡니다. 파일을 지우면 본편 값으로 돌아갑니다
- 플러그인별 설정은 `BepInEx\config\mmxr.<짧은이름>.cfg`, 전체 조작감은 `mmxr-tuning.json` 등

### 설치 방법

BepInEx가 포함되어 있어 따로 설치할 필요가 없습니다.

1. 게임을 완전히 종료합니다(트레이의 `MMXR Launcher`도 종료).
2. 압축을 **게임 루트**(`...\steamapps\common\Metal Max Xeno Reborn\`)에 풀고 같은 이름 파일을 덮어씁니다.
3. 패키지 루트의 `MMXR Launcher.exe`로 실행합니다(Steam 판을 그대로 띄웁니다). Steam에서 바로 실행해도 플러그인은 로드되지만 마우스 매핑이 빠져 메뉴 조작, 휠, 액셀/브레이크가 키보드로 돌아갑니다.

이미 BepInEx가 있다면 `BepInEx\plugins\`의 dll만 복사하고 `BepInEx\core`와 루트의 `winhttp.dll`은 덮어쓰지 마세요. 루트에 다른 주입 프록시(예전 `version.dll` 등)가 남아 있다면 삭제하세요(두 주입 경로는 함께 쓸 수 없습니다).

**확인:** `%USERPROFILE%\AppData\LocalLow\KADOKAWA GAMES\METAL MAX Xeno Reborn\Player.log`에 `插件声明 完成`로 시작하는 줄이 있으면 정상입니다(이 줄은 중국어로 출력됩니다). 게임에서 **F1**을 누르면 전체 화면 플러그인 목록이 나옵니다.

**제거:** `BepInEx\plugins\`에서 위 dll들을 지우면 됩니다. 설정 파일은 남겨도 읽히지 않습니다.

**런처(사실상 필수):** `MMXR Launcher.exe`는 게임을 실행하고 게임이 지정하지 않은 마우스 조작을 키로 바꿉니다(가운데 = 명령 메뉴, 왼쪽 = 결정/조사, 오른쪽 = 취소, 휠 = 메뉴 위아래, W/S 누르는 동안 O/P도 눌러 가속/제동). 게임 창이 앞에 있을 때만 동작합니다. 이게 없으면 마우스는 시점만 담당하고, 메뉴 클릭·휠·액셀/브레이크는 키보드로 남습니다.

### 사용법

키는 `BepInEx\config\mmxr.<짧은이름>.cfg`에서 바꿀 수 있고, F1 패널에 현재 적용된 키가 표시됩니다.

| 키 | 동작 |
|---|---|
| F1 | 플러그인 목록(전체 화면, 다시 누르면 닫힘, 길면 페이지 넘김) |
| F2 | 적 정보 4단계: 거리 / 숨김 / 정보 패널 / 전체(HP 숫자는 마지막 단계만) |
| F3 | 미니맵 3단계: 본편 / 채움 / 숨김 |
| F4 | 헤드램프 3단계: 본편 / 더 멀리 / 하이빔 |
| F5 | 사진 모드 켜기/끄기 |
| F6 | 시야각 2단계: 편안함 / 본편 |
| F7 / F8 | 차량 라디오: 다음 곡 / 켜기·끄기(탑승 중에만) |
| F9 | 촬영(`BepInEx\photos`에 원본 해상도 PNG) |

사진 모드에서는 마우스로 시점, 휠/Q·E로 줌, WASD로 이동, Space/Ctrl로 상하, Shift로 8배, R로 리셋, H로 아군(사람과 차량) 숨김, `[` `]` 또는 PageUp/PageDown으로 게임 시간을 한 단계 앞뒤로(날짜는 넘지 않음).

아군 전차는 키 없이 일렬로 따라옵니다. 걸어서 아군 차량 약 20 m 안에 붙어 조사 키를 누르면 탑승합니다. 무기 개조 메뉴 정렬(대포 / 기관총 / SE / 엔진)은 페이지별로 기억되며 설정은 해당 플러그인 cfg의 `[排序记忆]` 절에 있습니다.

`mmxr_overrides.txt` 수정은 게임을 다시 시작해야 적용됩니다(시작할 때 한 번만 읽습니다).

### 호환성과 화면 표기

세이브는 읽기만 하고 통신·텔레메트리가 없습니다(CSV 출력은 개발 빌드에만 있음). 텍스처/모델만 바꾸는 모드와는 함께 쓸 수 있고, `Assembly-CSharp.dll`을 통째로 교체하는 모드와는 함께 쓸 수 없습니다.

BepInEx는 아래 표의 동봉 버전에서 검증했습니다. 같은 5.4.23 계열의 다른 패치도 같은 어셈블리를 읽습니다(강한 이름 없음, 사용하는 멤버 모두 존재). 동봉된 UnityDoorstop도 이 경로로 검증했습니다.

화면 표기는 중국어뿐입니다(게임 언어 설정을 따라가지 않습니다). 플러그인 UI는 자체 IMGUI로, 카드와 라벨이 중국어 문자열에 맞춰 고정 폭이라 다른 언어를 넣으면 글자 폭이 달라져 카드 밖으로 넘치거나 잘립니다. 본편 HUD를 다른 언어용으로 다시 짜는 일은 더 무거워서, 각 컨트롤의 실제 폭·잘리는 지점·간격을 실제 게임 안에서 하나씩 재야 합니다(픽셀 수나 폰트 치수로 미리 판단하는 방식은 맞지 않습니다). 그 작업은 하지 않았으므로 다른 언어를 내세우지 않습니다.마지막 이유는 단순합니다. 만든 사람이 중국어 사용자이고 영어·일본어에 능하지 않습니다. 직접 써도 아무도 보증할 수 없는 문구가 되므로 UI는 익숙한 언어 그대로 둡니다.

화면 글자는 중국어입니다. `[开]`는 켜짐, `[关]`는 꺼짐, `快捷键`는 F1 패널 제목, `迎`은 요격 가능한 공격을 가진 적, `吸`/`抗`/`弱`은 각각 속성 흡수/내성/약점입니다. 자세한 대응표는 영어 섹션의 "The UI is in Chinese"를 보세요.

---

玩家自制，与 KADOKAWA Games / PQube 无关；包内不含任何游戏资源。代码许可 MIT，见 `LICENSE`。
