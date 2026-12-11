# Nexus 上传用文案（MMXR 1.21.62）

Nexus 描述框只认 BBCode，不解析 Markdown。完整描述不在本文件里，单独放在 `docs\release\NEXUS.bbcode.txt`，整份贴进描述框即可。

改文案的两种方式：直接改 `NEXUS.bbcode.txt`；或在别处写 Markdown 草稿，跑 `python scripts\md2nexus_bbcode.py <草稿.md>` 生成（脚本会处理标题、加粗、列表、链接，并把 `[开]` 这类中文方括号换成全角）。

## 短描述（纯文本，252 字符，粘贴进 "Short description"）

Needs BepInEx 5.4.23.x (x64); tested on 5.4.23.6. 25 plugins for METAL MAX Xeno Reborn: mouse look and buttons, enemy info, minimap, turret tracking, party vehicles, photo mode, 470 balance rules, loot rarity, language fix, boot skip, 43rd achievement.

## 备注（发帖前删掉）

- 正文文件是 `docs\release\NEXUS.bbcode.txt`，从 `[size=6][b]MMXR Modkit[/b][/size]` 起，到 Permissions 的 `[/list]` 止，中间不要漏。
- 列表用 `[list]` + `[*]`，条目不空行；`[list]` 开始标签不算换行，所以列表前面要留一个空行，否则首条会黏在上一段句尾。
- 粘贴时别从段落中间开始选：一旦漏掉列表头几条，页面上就会出现「上一段句尾直接接第三条」的样子（"Why it stayed that way:A half-translated UI…" 就是这么来的 —— 源文没有多余的 A，是前两条没粘进去）。
- 界面里的中文方括号一律全角 ［开］ / ［鼠标视角］。半角的 `[开]` 会被当成未知标签，轻则原样吐出，重则整段被吃。
- 主文件是仅插件包，包里没有 `MMXR Launcher.exe`：正文只提 `MMXR-Launcher.ahk` 源码（可自行用 AutoHotkey v2 运行或 Ahk2Exe 编译），预编译 exe 指向 GitHub release。别再把 exe 写成包内件。
- 这一版按「仅插件包当主文件」写：开头第二段是加粗的前置声明（要装 BepInEx 5.4.23.x（实测 5.4.23.6）、本包只含插件），Install 三步也按这个顺序。若最后把含 BepInEx 的整包当主文件，这条声明整段删掉，否则自相矛盾。
- 短描述 252 字符，前置条件放最前；要再塞功能只能换词，不能加句。
- 分区按「第一眼能看见的 → 要专门去看的 → 后台修 bug 的」排：鼠标键位、HUD、面板、拍照、队友与战斗、数值与外观，最后是启动 / 后台 / 修复。`DLC gate` 是读档兼容不是战斗功能，已在最后一节，条目里写明 A save-compatibility fix, not a content unlock。
- 版本口径一律写「5.4.23.x（x64），实测 5.4.23.6」，不要写成只认某个补丁号。5.4.23.6 是包内自带的那版，注入器跟着升到 UnityDoorstop 4.6.0。
- 界面语言单独成节放在 What it is 之后：三条技术理由（IMGUI 定宽卡片 / 原版 HUD 每控件须实测 / 半翻更糟）加一条实话（作者是中国人，英日都不熟，不做没人担保的措辞），最后给术语对照。README 四种语言同步了同一套理由。
- 同一节末尾要写明：本页英文与英/日/韩三份 README 都是中文原文经 AI 翻译的；界面只有中文，所以译文只影响说明文字。别把这条删掉，否则与上一段「不做没人担保的措辞」读起来像矛盾。
- 平衡表口径：470 条，只动玩家可获得的装备；哪些敌方弹药能迎击一律按原版（那 18 条 `enemyAct._interceptable` 已整组删除）。
- DLL 名单不再单列一节：每个功能条目开头就是 DLL 名加方括号里的 F1 面板名（`MMXR.Hud.dll` ［信息界面］），七个分区合计 25 条插件 + 1 条 `MMXR.Shared.dll` 说明 + 1 条启动器说明。对着 `plugins.json` 核过，26 个文件都在。加插件、删件、改键位都要同步，否则页面说的和包里的对不上。
- 兼容性只写「程序集层面能加载」：41 个 BepInEx/0Harmony 成员在 .3–.6 都在，26 个 dll 在 .6 上装载 26/26 通过。没写「在游戏里跑过 .5/.6」，因为确实没跑 —— doorstop 从 4.3.0 涨到 4.6.0，注入层是另一条链路。