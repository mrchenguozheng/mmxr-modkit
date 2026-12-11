# MMXR — Metal Max Xeno Reborn mod pack

[English](#english) · [日本語](#日本語) · [한국어](#한국어) · 中文：[README.zh-CN.md](README.zh-CN.md)

---

## English

A BepInEx 5 plugin suite for **METAL MAX Xeno Reborn** (Steam, 1.0.x): 25 plugins, 26 DLLs (including the shared `MMXR.Shared.dll`).

### What this is

It fills in what the vanilla game lacks: enemy HP bars and distance tags, minimap markers, a photo mode, party-vehicle following, mouse free-look, key hints, and a balance table you can edit without repacking the game (SE weight, magazine, price, interceptable enemy attacks).

Every change is a runtime Harmony patch: `Assembly-CSharp.dll` is never replaced, no game file is modified, no save is written. Uninstalling means deleting the DLLs, so it coexists with texture/model-only mods. It does **not** coexist with mods that replace `Assembly-CSharp.dll` as a whole file — those overwrite exactly the methods this pack patches.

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
   ├─ core\                    BepInEx 5.4.23 runtime
   ├─ plugins\                 25 plugins + MMXR.Shared.dll
   └─ config\mmxr_overrides.txt  488 balance rules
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

`mmxr_overrides.txt` holds 488 rules in seven groups: 9 intercept SEs with infinite ammo, 9 with 0.6× weight, 18 with absolute durability, 141 vehicle SEs at 0.55× weight, 141 at 1.5× magazine, 152 at 0.3× price, and 18 enemy attacks made interceptable. Delete the file to restore vanilla values.

Per-plugin settings live in `BepInEx\config\mmxr.<short>.cfg` (keys, toggles, numbers); `mmxr-tuning.json`, `mmxr-aggro.json` and `mmxr-intercept.json` hold global handling values.

### How to install

Bundled BepInEx means no separate install:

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
| Ctrl+F10 | freeze enemy aggro (debug) |

Photo mode: mouse turns the camera, wheel zooms, Q/E zoom, WASD pans, Space/Ctrl raises or lowers, Shift ×8, R resets the rig, H hides your side (people and vehicle), `[` `]` or PageUp/PageDown shift the in-game time by one step without crossing a day.

Party vehicles follow in single file behind your heading with no key involved; walk within ~20 m of a party vehicle and press interact to board. Weapon-mod menu sorting (cannon / machine gun / SE / engine) is remembered per page — the index lives in that plugin's cfg under `[排序记忆]`.

Edits to `mmxr_overrides.txt` take effect after a game restart — it is read once at startup.

### The UI is in Chinese

The plugin UI and hints are Chinese. Useful mappings:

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

### Compatibility

- Does not touch saves, does not phone home, no telemetry (CSV logging exists only in dev builds).
- Works alongside texture/model-only mods.
- Conflicts with mods that replace `Assembly-CSharp.dll` as a whole file (for example "Easy to change illustrations", "Endless Hell Mod" on Nexus). Use one approach or the other.

---

## 日本語

『METAL MAX Xeno Reborn』（Steam 版 1.0.x）向けの BepInEx 5 プラグイン集です。プラグイン 25 個、dll 26 個（共有ライブラリ `MMXR.Shared.dll` を含む）。

### これは何か

本編に足りない部分を補います：敵の HP バーと距離表示、ミニマップのマーカー、写真モード、味方戦車の追従、マウスによるフリー視点、キーガイド、そしてゲームを再パッケージせずに数値を変えられるバランス表（SE の重量・弾倉・価格、迎撃可能な敵攻撃）。

変更はすべて実行時の Harmony パッチです。`Assembly-CSharp.dll` は置き換えず、ゲームファイルもセーブデータも触りません。アンインストールは dll を削除するだけなので、テクスチャ / モデルだけを差し替える MOD とは共存できます。逆に `Assembly-CSharp.dll` を丸ごと差し替える MOD とは併用できません（このパッケージがパッチするメソッドを上書きしてしまうため）。

### 収録内容

- プラグイン 25 個 + 共有ライブラリ（dll 26 個）
- 注入プロキシ `winhttp.dll`（UnityDoorstop）と BepInEx 5.4.23（x64 / Mono）を同梱
- `BepInEx\config\mmxr_overrides.txt`：バランス調整 488 条（SE の無限弾 9 件 / 重量 0.6 倍 9 件 / 耐久 18 件 / 車両 SE 重量 0.55 倍 141 件 / 弾倉 1.5 倍 141 件 / 価格 0.3 倍 152 件 / 迎撃可能な敵攻撃 18 条）。削除すると本編の値に戻ります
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
| Ctrl+F10 | 敵の警戒を停止（デバッグ用） |

写真モード中はマウスで視点、ホイール / Q・E でズーム、WASD で平行移動、Space / Ctrl で昇降、Shift で 8 倍、R で機材リセット、H で自軍（人と車）を隠す、`[` `]` または PageUp / PageDown でゲーム内時間を 1 段階進退（日付はまたぎません）。

味方戦車はキー操作なしで縦一列に追従します。徒歩で味方車の約 20 m 以内に寄って調査キーを押すと乗車できます。武器改造メニューの並び順（大砲 / 機銃 / SE / エンジン）はページごとに記憶され、設定は該当プラグインの cfg の `[排序记忆]` 段にあります。

`mmxr_overrides.txt` の変更はゲーム再起動後に反映されます（起動時に一度だけ読み込みます）。

### 互換性と画面表記

セーブデータは読み取りのみ、通信なし、テレメトリなし（CSV 出力は開発ビルドのみ）。テクスチャ / モデルだけの MOD とは共存可能、`Assembly-CSharp.dll` を丸ごと差し替える MOD とは併用不可です。

画面の文字は中国語です。`[开]` はオン、`[关]` はオフ、`快捷键` は F1 パネルの見出し、`迎` は迎撃可能な攻撃を持つ敵、`吸` / `抗` / `弱` はそれぞれ属性吸収 / 耐性 / 弱点を表します。詳しい対応表は英語セクションの "The UI is in Chinese" を参照してください。

---

## 한국어

『METAL MAX Xeno Reborn』(Steam 1.0.x)용 BepInEx 5 플러그인 모음입니다. 플러그인 25개, dll 26개(공유 라이브러리 `MMXR.Shared.dll` 포함).

### 이게 뭔가

본편에 없는 부분을 채웁니다: 적 HP 바와 거리 표시, 미니맵 마커, 사진 모드, 아군 전차 추종, 마우스 자유 시점, 키 안내, 그리고 게임을 다시 패키징하지 않고 수치를 바꿀 수 있는 밸런스 표(SE 무게·탄창·가격, 요격 가능한 적 공격).

모든 변경은 실행 중 Harmony 패치입니다. `Assembly-CSharp.dll`을 교체하지 않고 게임 파일과 세이브를 건드리지 않습니다. 제거는 dll 삭제로 끝나므로 텍스처/모델만 바꾸는 모드와 함께 쓸 수 있습니다. 반대로 `Assembly-CSharp.dll`을 통째로 교체하는 모드와는 함께 쓸 수 없습니다.

### 포함된 것

- 플러그인 25개 + 공유 라이브러리(dll 26개)
- 주입 프록시 `winhttp.dll`(UnityDoorstop)과 BepInEx 5.4.23(x64/Mono) 포함
- `BepInEx\config\mmxr_overrides.txt`: 밸런스 규칙 488개(SE 무한탄 9개 / 무게 0.6배 9개 / 내구 18개 / 차량 SE 무게 0.55배 141개 / 탄창 1.5배 141개 / 가격 0.3배 152개 / 요격 가능해진 적 공격 18개). 파일을 지우면 본편 값으로 돌아갑니다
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
| Ctrl+F10 | 적 경계 정지(디버그용) |

사진 모드에서는 마우스로 시점, 휠/Q·E로 줌, WASD로 이동, Space/Ctrl로 상하, Shift로 8배, R로 리셋, H로 아군(사람과 차량) 숨김, `[` `]` 또는 PageUp/PageDown으로 게임 시간을 한 단계 앞뒤로(날짜는 넘지 않음).

아군 전차는 키 없이 일렬로 따라옵니다. 걸어서 아군 차량 약 20 m 안에 붙어 조사 키를 누르면 탑승합니다. 무기 개조 메뉴 정렬(대포 / 기관총 / SE / 엔진)은 페이지별로 기억되며 설정은 해당 플러그인 cfg의 `[排序记忆]` 절에 있습니다.

`mmxr_overrides.txt` 수정은 게임을 다시 시작해야 적용됩니다(시작할 때 한 번만 읽습니다).

### 호환성과 화면 표기

세이브는 읽기만 하고 통신·텔레메트리가 없습니다(CSV 출력은 개발 빌드에만 있음). 텍스처/모델만 바꾸는 모드와는 함께 쓸 수 있고, `Assembly-CSharp.dll`을 통째로 교체하는 모드와는 함께 쓸 수 없습니다.

화면 글자는 중국어입니다. `[开]`는 켜짐, `[关]`는 꺼짐, `快捷键`는 F1 패널 제목, `迎`은 요격 가능한 공격을 가진 적, `吸`/`抗`/`弱`은 각각 속성 흡수/내성/약점입니다. 자세한 대응표는 영어 섹션의 "The UI is in Chinese"를 보세요.

---

玩家自制，与 KADOKAWA Games / PQube 无关；包内不含任何游戏资源。代码许可 MIT，见 `LICENSE`。
