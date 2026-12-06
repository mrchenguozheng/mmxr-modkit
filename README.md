# Metal Max Xeno Reborn Modding

Steam 版《METAL MAX Xeno Reborn / 重装机兵 Xeno Reborn》的逆向、数据编辑与 mod 工作区。

本仓库只放自己写的插件源码、脚本与分析笔记，**不含游戏本体文件、模型贴图与反编译实现代码**；插件需自备正版游戏才能运行。游戏名称、商标与素材版权归 KADOKAWA GAMES / Clouded Leopard Entertainment / 24Frame 所有。

## 环境事实

| 项目 | 值 |
|---|---|
| 商店 / AppID | Steam `1637230` |
| 发售 | 欧美 2022-06-10，日版 2020-09-10 |
| 开发 / 发行 | 24Frame + 角川游戏 / PQube（欧美）、Clouded Leopard（日） |
| 引擎 | Unity `2019.3.10f1`，Mono 运行时（非 IL2CPP） |
| 主程序 | `METAL MAX Xeno Reborn.exe`，PE machine `0x8664`（x64） |
| 游戏实际路径 | `C:\My\steamapps\common\Metal Max Xeno Reborn` |
| Steam 侧映射 | `C:\Program Files (x86)\Steam\steamapps` → `C:\My\steamapps`（Junction，单层） |
| 体积 | 7,462,814,574 字节 / 5615 文件（与 Steam `SizeOnDisk` 完全一致） |
| 存档 | `%USERPROFILE%\AppData\LocalLow\KADOKAWA GAMES\METAL MAX Xeno Reborn\save_data0..10` |
| 反作弊 | 无 EAC / BattlEye；`Plugins\x86_64\steam_api64.dll` 为标准 Steamworks |

## 目录约定

```
docs/            分析文档与导出的程序集清单
  assembly-types.txt      类型清单（命名空间 / 类名 / 方法数 / 字段数）
  assembly-members.txt    全量方法名与字段名（本地取证，不入库）
  technical-overview.md   引擎、资源、存档、本地化结构说明
  masterdata-tables.txt   MasterData 数据表清单
  save-format.md          存档容器与内层字段（已破解，含可改清单）
scripts/         可复现的分析脚本（每个脚本必须能独立重跑）
  export-metadata.ps1     程序集元数据导出
  save_tool.py            存档解包 / 回写（unpack / pack）
  clean-doorstop-logs.ps1 清理 doorstop_*.log（部署时随插件一起投放）
src/             BepInEx 插件源码
refs/managed/    游戏程序集的签名桩（只含类型与成员签名，供 CI 编译，不可运行）
assets/          解包出的表、文本、贴图等工作素材
out/             构建产物与中间输出
```

## 版本管理

仓库从 2026-12-02 起用 git 管理（`main` 分支，本地库，无远端）。

- **入库的**：`src/`（插件源码与 csproj，不含 `bin/`、`obj/`）、`scripts/`、`docs/`、`tools/` 里的脚本与 `items.tsv`、根目录的 `README.md`、`CHANGELOG.md`、`启动带MOD.*`。
- **不入库的**：`out/`（反编译、解包、探测脚本、旧 dll 备份，全部可重生成）、`bridge/shots|dumps|out.txt`（运行期截图与 dump）、`keys/`（存档 AES 密钥）、`assets/saves/`（用户存档）、`tools/UnityDoorstop/` 与 `*.exe`、`*.bak`；以及游戏本体的反编译材料（`bridge/decomp_all/`、`bridge/gamemanager.cs` 等单文件、`docs/assembly-members.txt`）——版权归原厂，只作本地取证。
- **子目录约定**：一次性探测脚本统一放 `out\_scratch\`（不在 `out\` 根散落）、旧 dll 与配置备份放 `out\_backup\`；反编译材料的本地副本留在仓库外的 `..\_mmxr-local-only\`，`.gitignore` 已拦住原路径；`bridge\shots` 是 CHANGELOG 的证据链，不清理；`bridge\dumps` 属可重生成的中间物，需要时用 `bridge dump` 重跑。
- 行尾：`.gitattributes` 声明 `* text=auto`，仓库内存 LF，工作区检出 CRLF（`core.autocrlf=true`）。
- 提交粒度按「一个可验证的改动」走：插件行为变更 + 部署版本号 + `CHANGELOG` 条目一起提交，文档滞后不单独开提交。

## 已定决策

1. **不做简体中文补丁。** 用户可读繁体中文，游戏已有 `CHN` 槽位（`Mm24f.Master.Language` 仅有 `JPN / ENG / CHN / KOR`）。本地化相关改动仅限必要修正，不新增第五个语言值。
2. **loader 用 BepInEx 5.4.23.2（Windows x64）**，已装。注入代理用自编的 `version.dll`（doorstop 4.3.0 源码编译），`doorstop_config.ini` 里 `ignore_disable_switch = true`，Steam 客户端直接启动也能注入。
3. **不动 `C:\Program Files (x86)\Steam\steamapps` 这个 Junction。** 拆链接只能用 `cmd /c rmdir`，禁止递归删除，否则会连带清空 `C:\My\steamapps` 里的 93.88 GB 数据。
4. 所有工具一律使用真实路径 `C:\My\steamapps\common\...`，不走 Program Files 那条链接路径。
5. **代理是自编的带日志 doorstop，会往游戏根目录写 `doorstop_<hex>.log`，每次启动一份、不轮转不留上限。** 频繁重启（尤其启动中途被杀、重复拉起）会让数量快速上涨——四天攒到 952 份、约 1.8 MB，多数停在 `Hooks installed`。这些只是注入记录，删掉不影响加载。维护脚本 `scripts\clean-doorstop-logs.ps1` 会随部署投放到 `BepInEx\plugins\`，默认删 1 天前、保留最新 20 份；细节见 `docs/bepinex-notes.md`。

6. **插件 guid 是身份，不是描述：`mmxr.` + 8 位十六进制（哈希源名的 SHA-256 前 4 字节）。** 显示名、用途、代号都可以随功能改，guid 不改、不复用；功能拆分给新插件分配新哈希。代码一律引用 `MMXR.Shared\MxId.cs` 的常量，登记表在 `docs\plugin-center-registry.md`。F1 一览按「中文功能名 / 灰字用途 / 键位」显示，插件必须 `Provide` 用途，被动插件用 `RegisterPassive` 声明。
7. **F1 一览的外观走主题表。** 颜色、缩进、行高集中在 `src\MMXR.Shared\MxTheme.cs`；行高、三档缩进、最小标签宽、右侧留白、标题高可通过 `mmxr-tuning.json` 的 `PanelRowH` / `PanelGroupX` / `PanelPurposeX` / `PanelEntryX` / `PanelMinLabel` / `PanelRightPad` / `PanelHeaderH` 热改，下一次重建布局即生效（颜色是常量，`MxTuning` 只解析数字键）。文字宽度走 `src\MMXR.Shared\MxText.cs` 的字符宽度缓存（每字符量一次、之后累加），裁字先用累加值定位再用真实测量确认，最坏 2–3 次 `CalcSize`。

8. **F1 一览不滚动，改成预排页 + F1 翻页。** 内容在 `MxHotkeyHost.BuildLayout` 里按“屏幕高度能放几行”算页数、按等分位置吸附到最近的组名行切开（不把同一个插件劈到两页），结果缓存进 `_pageStarts`；`DrawPanel` 每帧只画当前页，面板高度随本页行数变化。F1 语义：收起 → 显示第 1 页；非末页 → 下一页；末页 → 收起。滚轮、滚动条、缓动全部移除，不再有滚动相关调参项。


9. **跨插件共用的数据走 `MxService`，不进 Shared 的代码层。** 共享库只放接口与注册表（`Provide / Demand / Release / Active`），真正取数的仍是普通插件（当前是 `MMXR 信息界面` 提供的 `hud.enemy.targets`）；`Shared` 不引用 `Assembly-CSharp`，这条不能破，否则全部插件一起绑死到游戏版本。有消费者才跑、归零即停，状态在 F1 的"MMXR 服务"区块里显性化。反过来，纯 Harmony 补丁件（如成就）只声明依赖与 guid，不进 F1 一览。

10. **`MxService` 的数据槽契约。** 快照是 `object`（`Publish` 放、`Fetch` 取、消费方 cast），共享库不认游戏类型；快照里是活组件引用，只用一轮，整份每秒换新，跨场景靠下一轮覆盖，不留长时间引用；消费者可以在提供方之前 `Demand`（先记 `_pending`、`Provide` 时补账）。目前两项服务：`hud.enemy.targets`（3 个消费者）、`world.vehicles`（2 个消费者，跨插件）。

11. **开发件与正式投放分家：`deploy.ps1` 默认只投正式件（`MMXR.Shared` + 全部 core 插件，清单见 `plugins.json`），`-Dev` 才多带 `DEV_AgentBridge / DEV_DebugMenuLoader`。** 开发件强制 `DEV_` 前缀，文件名与 `[BepInPlugin]` 显示名同一串：目录里一眼分得清，日志里 `grep DEV_` 拿全套；核心件不许带这个前缀，部署守卫会拦。两个开发件各自带版本号、不跟 1.18.x 版本钉走；不带 `-Dev` 时脚本只检查目录里有没有旧二进制并提示版本漂移，不覆盖，同时无条件清掉无前缀旧名（否则会和 `DEV_` 版重复加载）。**BootSkip 是正式件不是开发件**：开机跳 Logo 对所有人都是纯收益，以 `BootSkip.dll`（显示名 `MMXR 开机跳过`）随包发放；`DEV_BootSkip` 已退役，留着就是两个实例打同一补丁。理由：开发件是给自己验证用的——bridge 是唯一输入通道（`127.0.0.1:7391`），DebugMenuLoader 是 bridge 的 `debugmenu` 反射目标——别人拿到包里不该有这些。顺带定了纯补丁口径：不留 `Update`、不轮询场景、不每帧反射；BootSkip 只在 `CompanyLogo.Start` 前缀里做三件事（`_end = true`、关宿主、`return false`），实测标题时间 9 秒级，旧版 Logo 轮询版是 56–66 秒。

12. **构建路径与工程边界都在 `Directory.Build.props` + `deploy.ps1` 里，代码不再自带绝对路径。** 三条硬约束：① 游戏路径只写一处（`GameDir`），改一次全工程生效；② `MMXR.Shared` 不许引用 `Assembly-CSharp`、不许 `using Mm24f`——否则全部插件一起绑死游戏版本；③ 同一个 `HarmonyPatch` 目标不许出现在两个可投放插件里，否则两份前缀叠加、行为取决于 Harmony 顺序。后两条由 `deploy.ps1` 在编译前 `throw`，不是注释纪律。验收交给 `scripts\verify.ps1`（部署 → 启动 → 断言日志与目录 → 截图），人只看最后一行「通过 / 失败 N 条」。

13. **源码树即投放清单，归档件单独放。** `src\` 下每个目录要么在 `deploy.ps1` 的 `$parts`/`$devParts` 里，要么在 `src\_parked\`。长期不投放的工程（旧合并树、试验面板、一次性验证）不留在 `src\` 根下——`MMXR.Vehicle` 这种旧合并树最危险：它和四个在用插件打同一批方法，一旦有人把它加回清单就是静默双补丁。
14. **公开发布只走 Nexus + GitHub Release，包由 `pack.ps1` 从已验证的部署目录出。** 发布包 = `verify.ps1` 验过的那 18 个 dll，不另拼一份 bin；强校验 tag 精确指向 HEAD、`ProductVersion == 版本+sha`、包内无 `DEV_`、二进制无双扫到本机路径。Thunderstore 不上：该游戏没有 BepInExPack 依赖包，得先自己发一个，收益与成本不匹配。文案与图标在 `docs\release\`，`NEXUS.md` 里的短描述按 255 字符上限写。
15. **游戏动作读 Rewired，不读 `UnityEngine.Input`。** 当前 build 的 Unity `InputManager` 只有 512 个默认/手柄轴，没有 `Turret Rotate R/L`、`Vehicle Accel`、`Aim ZoomIn` 这类动作名；`VehicleBehavior.RotateTurret` 里的 `Input.GetButton` 是死路径。新插件读动作走 `ReInput.players.GetPlayer(0).GetButton("Turret Rotate R/L")`，才能跟随游戏内改键和手柄；`Input.GetKey(KeyCode.L/K)` 只能做临时验证或兜底。详见 `docs\input-pitfalls.md`。
16. **临时诊断走 `MxLog.D`，不写进 Release。** `MxLog.D` 标了 `[Conditional("DEBUG")]`，Release 编译时调用点整条消失，所以排查完不必回头删代码；需要看诊断时 `.\scripts\deploy.ps1 -Version X -DebugBuild` 投 Debug 配置，日志里带 `[dbg]` 前缀。诊断方法本身（如 `NativeKeyBar.Diag`）也标同样的特性，免得 Release 里留一个空调用。注意 `[Conditional]` 只裁调用点，参数表达式照旧要能编译。
17. **CI 靠 `refs\managed` 的签名桩编插件，游戏本体不上传。** `plugins.json` 的 27 个工程里有 23 个在编译期直接引用 `Assembly-CSharp.dll`，其余引用 Unity 模块，这些都是原厂私有程序集。`tools\StubGen` 把它们剥成只含签名的引用程序集（方法体统一 `ldnull; throw`，私有成员删掉，20 个文件共 2.63 MB），入库后 CI 用 `-p:GameManaged=refs\managed -p:BepInExCore=<下载的 BepInEx core>` 就能全量编译，不需要游戏安装。两点纪律：桩**只在游戏本体更新或新增 Unity 模块引用时**用 `tools\gen-stubs.ps1` 重建（清单与 SHA256 落在 `refs\MANIFEST.txt`）；桩只能当编译期引用，绝不进发布包、绝不部署到游戏目录。BepInEx 与 Harmony 不在桩里，CI 直接下载官方 release（LGPL 允许）。

## 已完成

- **存档加密完全破解**：AES-128-CBC（无填充）+ 两层 gzip/base64，密钥与 IV 取自 `Mm24f.Library.Crypt` 的编译期常量。解包 → 回写闭环已验证，内层 JSON 与原档逐字符一致。详见 `docs/save-format.md`，工具 `scripts/save_tool.py`。
- **Steam 启动注入已打通**：长期「从 Steam 客户端启动时 BepInEx 完全不初始化」的根因是 doorstop 读到环境变量 `DOORSTOP_DISABLE` 后自行禁用，`ignore_disable_switch = true` 解决。代理从 `winhttp.dll` 换成自编 `version.dll`。详见 `docs/bepinex-notes.md`。
- **Agent 可直接看和操作游戏**：`AgentBridge` 插件在进程内开命令通道，主通道是 TCP `127.0.0.1:7391`（文本行或 JSON 两种模式，schema v1 见 `docs\bridge-protocol.md`），文件通道 `bridge\cmd.txt` → `bridge\out.txt` 保留做兼容。支持截图、EventSystem 点击、`MenuCursor` 驱动、UI 层级 dump。外部模拟键鼠被 UIPI 拦死，这是唯一可行路径。详见 `docs/agent-bridge.md`。
- **「Continue 卡在 Now Loading」根因已定位：坏存档，不是插件。** 2026-11-28 16:24:03 那份自动存档（`save_data9`）的 header 地点是 `DEBUG`，读它会让游戏进入无效地点，随后 `Player.log` 出现 8 条 `Failed to create agent ... not close enough to the NavMesh`，紧接着 95 条 `float.NaN has been passed into WaitForSeconds which will result in an infinite wait time`。NaN 进 `WaitForSeconds` 就是无限等待，画面永远停在 `Now Loading …`。同一会话里走 `New Game`（NaN 0，正常进图）和 `Load` 选 14:06 Tokyo Desert（NaN 0，正常进图）都不复现；把这份档移走后 `Continue` 立刻正常。那份 DEBUG 档备份在 `out\save_data9.debug.bak`，不要再放回存档目录。
- **`save_data10` 不是坏档，是系统设置槽（重要更正）。** 它固定约 420 字节，解包后是一份 `_config_*` 配置 JSON：`_config_language` / `_config_resolution` / `_config_screenMode` / 三条音量 / 亮度 / `_config_swapDecideAndCancel` / `_selectMaxDifficulty`。语言和分辨率档位就存在这里，分辨率/全屏模式的另一份在注册表 `HKCU\Software\KADOKAWA GAMES\METAL MAX Xeno Reborn` 的 `Screenmanager Resolution Width_h182942802` / `Height_h2627697771` / `Fullscreen mode_h3630240806`。之前把它当「空壳」移走是误判，移走后游戏读不到配置就回落默认值——这是「设置改完下次启动又变回去」的成因之一；另一个成因是用 `Stop-Process` 强杀，跳过了退出时的写盘。
- **「每次启动界面变英文」根因已定位并修复。** 原版 `TitleController.SetRomTypeLanguage()` 在 `FULL` 区域按 `_newInDefaultConstructor` 强制 `ChangeLanguageType("ENG")`；该标志是 `[NonSerialized]`，每次 `JsonUtility.FromJson` 都会被私有构造置回 `true`，所以存档里的 `CHN` 每次启动都被覆盖。`MMXR.LanguageFix` 只在 `save_data10` 已存在时、于原方法执行前清掉该标志，保留玩家已保存的语言；首次启动无系统设置槽时保持原版。实测标题菜单恢复为繁体中文。
- **PartyVehicle 插件（`src\MMXR.Vehicle`，2026-11-29，v1.8.0）**：原版 `VehicleAiInput.GetTransition()` 把「有司机、司机不是领队」的车在非战斗时送进 `HIDING`（渐隐 + 关物理 + 关 AI + 每帧贴到玩家身上），所以只有开打才看得到队友的车。插件把这个分支改成 `FOLLOW`，非战斗时接管驱动，且**用刚体速度推进而不是直写 transform**——`VehicleBehavior.CurrentSpeed` 读的就是 `rigidbody.velocity`，履带滚动和蜘蛛脚 walk/idle 全靠它，直写 transform 会让车"滑行"（v1.3 的实测问题）。v1.6.x：碰撞完全恢复（不再 `IgnoreCollision`，不挤压靠选位下限 + 接管首帧摆位）、转向按底盘分（`Trail_C` 蜘蛛脚原地转身，`Trail_A` 履带弧线）、编队点按玩家运动方向过滤（前进不占车头前、倒车不占车尾后、优先正侧方 10~19 m）、目标点在车尾 20 m 内时直接倒车、停稳后车头对齐玩家朝向。v1.7.0：转弯半径按每辆车的 `m_NormalMaxSteering` / `m_SteeringReactionRate` 算（实测 PLT 40.1° → 半径 10 m），"掉队即刷"改成离点 > 45 m 持续 3 s（镜头内放宽到 60 m），玩家急转时位置直接贴向目标、车头慢摆。v1.8.0：起步跟随随机延迟 1.5~4 s，行驶时只占左后/右后（±110/±130/±150，评分偏 120°），停车后找位限 2.5~4.5 s 到期就地冻结，倒车时 `|a|<100°` 整片让出。静止时清速度并关掉 `VehicleBehavior.enabled`，履带与脚完全冻结。进战斗前把 `NavMeshAgent` 内部位置 `Warp` 对齐再交还原版。玩家自己的车按 `leader.GetVehicle()` 显式锁在 `MANUAL`。详见 `docs/party-vehicle.md`。

## 下一步队列

1. 实机验证：把 `assets\saves\save_data0.new` 放进存档目录启动游戏，确认能读档
2. 挖 `Mm24f.DebugMenu` 的正式版入口（19 个调试菜单类都在，缺的是开关）
3. 定位 `MasterData` 所在的 Addressables bundle，建立表的解包与回包流程
4. `Assembly-CSharp.dll` 静态补丁路线（Mono.Cecil）作为「完全不依赖代理」的备选
5. 第一个功能插件：`GameManager` 层的 QoL（文字速度、队伍上限、跳过动画）
