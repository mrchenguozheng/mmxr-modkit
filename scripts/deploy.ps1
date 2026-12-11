# 部署整套插件（启动加载，无热重载）：
#   共享库 MMXR.Shared.dll + TeamFollow/Combat/Aggro/Dlc + MMXR.Hud/Lights/Loot/ChestGlow/Portrait/Achievements.dll
# 生效方式：重启游戏，由 BepInEx 在启动时加载。
# 用法：.\scripts\deploy.ps1 -Version 1.16.41
#       .\scripts\deploy.ps1 -Version 1.16.41 -Dev   # 连开发件一起投（AgentBridge / BootSkip / DebugMenuLoader）
#       .\scripts\deploy.ps1 -Version 1.16.41 -DebugBuild   # 本机调试：Debug 配置，MxLog.D 诊断日志才输出
param([Parameter(Mandatory = $true)][string]$Version, [switch]$Dev, [switch]$DebugBuild)

$configuration = if ($DebugBuild) { 'Debug' } else { 'Release' }

$ErrorActionPreference = 'Stop'
$root = 'C:\My\Modding Projects\Metal Max Xeno Reborn Modding'
$dst = 'C:\My\steamapps\common\Metal Max Xeno Reborn\BepInEx\plugins'

# ── 清单：唯一事实源是仓库根的 plugins.json ────────────────────────────────
# 以前这份清单在 deploy / pack / verify / 两份发行 README 里各写一遍，加插件漏一处就漏件。
$manifest = Get-Content -LiteralPath (Join-Path $root 'plugins.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$py = Get-Command python -ErrorAction SilentlyContinue
if (-not $py) { throw '找不到 python：清单守卫与文档同步都靠 tools\mxxr.py（装 Python 3 后重试）' }
# python 可能是 PATH 里的 Application，也可能被别名/包装包成 Alias——Alias 没有 .Source，
# 用它拼命令会得到空串，直接报 "expression after '&' ... not valid"。统一取可执行路径。
$pyExe = if ($py.CommandType -eq 'Application') { $py.Path }
         elseif ($py.CommandType -eq 'Alias' -and (Test-Path -LiteralPath $py.Definition)) { $py.Definition }
         else { 'python' }

# 升版只改一处：Directory.Build.props 的 <MxxrVersion>（正式件与 Shared 都继承它），
# 再让 gen-version 按它重写 MxVersion.g.cs，源码里的 [BepInPlugin] 引用的就是这个常量。
# 以前是这里循环改写 46 个文件的版本串，加一个插件就得同步一遍，已经废掉。
$props = Join-Path $root 'Directory.Build.props'
$propsRaw = Get-Content -LiteralPath $props -Raw
$propsNew = [regex]::Replace($propsRaw, '(<MxxrVersion[^>]*>)[^<]+(</MxxrVersion>)', "`${1}$Version`${2}")
if ($propsNew -ne $propsRaw) {
    Set-Content -LiteralPath $props -Value $propsNew -NoNewline
}
& $pyExe (Join-Path $root 'tools\mxxr.py') gen-version
if ($LASTEXITCODE -ne 0) { throw 'gen-version 失败：MxVersion.g.cs 没生成' }

# 逐个编译：共享库必须最先（plugins.json 里它就是第一行）
$parts = @($manifest.plugins | Where-Object { $_.kind -ne 'dev' } |
    ForEach-Object { @{ Dir = $_.dir; Out = $_.deploy } })
# 开发件：不进正式投放，只有 -Dev 才编译并复制。它们各自带自己的版本号，不参与上面的统一版本钉。
# 强制前缀 DEV_（文件名与显示名都用同一串）：目录里一眼能分出哪些是给自己验证的，
# 日志里 grep DEV_ 就能拿到全部开发件；正式包里混进一个 DEV_ 也一眼可见。
#   DEV_AgentBridge     — 进程内控制通道（截图/点击/dump）；外部模拟键鼠被 UIPI 拦死，验证只能靠它
#   DEV_DebugMenuLoader — 游戏调试面板开关，由 AgentBridge 的 debugmenu 命令反射调用
# BootSkip 已转正：它是纯收益、要跟正式包一起发，走上面的 $parts（BootSkip.dll），开发件里不再留第二份。
$DEV_PREFIX = 'DEV_'
$devParts = @($manifest.plugins | Where-Object { $_.kind -eq 'dev' } |
    ForEach-Object { @{ Dir = $_.dir; Build = $_.assembly; Out = $_.deploy } })

# ── 构建指纹 ────────────────────────────────────────────────────────────────
# 每个 dll 里写 1.18.x+<git sha>，插件启动日志会把它打出来。
# 这样「哪份 dll 在跑」不靠文件时间戳，二进制自证；手编的 dll 没有 "+"，一眼能看出来。
$gitSha = (& git -C $root rev-parse --short HEAD 2>$null)
if (-not $gitSha) { $gitSha = 'nogit' } else { $gitSha = "$gitSha".Trim() }
$stamp = "$Version+$gitSha"

# ── 守卫①：补丁目标唯一性 ──────────────────────────────────────────────────
# 同一个 (类型, 方法, 参数表) 不允许出现在两个不同的可投放插件里。
# 曾经 src\MMXR.Vehicle 是 1.17.1 的旧合并树，与 Party/Aggro/Dlc/Combat 打同一批方法；
# 它没进投放清单所以没事，但谁手滑加一行就是双补丁、Harmony 顺序说了算，静默错。
# 同一个插件内多个类打同一目标（如 HUD 的两份小地图补丁）是合法用法，不算冲突。
$srcOf = $root + '\src'
$tapTargets = @{}
foreach ($p in $parts) {
    $seen = @{}
    foreach ($cs in (Get-ChildItem -LiteralPath "$srcOf\$($p.Dir)" -Filter '*.cs' -File -Recurse)) {
        $raw = Get-Content -LiteralPath $cs.FullName -Raw
        foreach ($m in [regex]::Matches($raw, '\[HarmonyPatch\(typeof\((?<t>[\w\.]+)\),\s*"(?<n>[^"]+)"(?<par>,\s*new\s+Type\[\]\s*\{[^}]*\})?\)\]')) {
            $sig = $m.Groups['t'].Value + '#' + $m.Groups['n'].Value + (($m.Groups['par'].Value -replace '\s', ''))
            $seen[$sig] = $true
        }
    }
    foreach ($sig in $seen.Keys) {
        if ($tapTargets.ContainsKey($sig)) {
            throw "补丁目标冲突：$sig 同时由「$($tapTargets[$sig])」和「$($p.Dir)」打补丁——两份插件同时加载会叠加前缀，行为不可预期"
        }
        $tapTargets[$sig] = $p.Dir
    }
}
"守卫 OK：补丁目标唯一（$($tapTargets.Count) 个目标）"

# ── 守卫②：共享库不许认识游戏程序集 ──────────────────────────────────────
# MMXR.Shared 一旦引用 Assembly-CSharp，14 个插件就一起绑死到游戏版本。
$sharedProj = Join-Path $srcOf 'MMXR.Shared\MMXR.Shared.csproj'
if ((Get-Content -LiteralPath $sharedProj -Raw) -match '<Reference Include="Assembly-CSharp"') {
    throw '共享库越界：MMXR.Shared.csproj 引用了 Assembly-CSharp，会拖死全部插件'
}
$sharedHits = Get-ChildItem -LiteralPath "$srcOf\MMXR.Shared" -Filter '*.cs' -File | Select-String -Pattern 'using Mm24f|using Mm24f\.'
if ($sharedHits) {
    throw ('共享库越界：MMXR.Shared 里出现游戏命名空间引用 -> ' + (($sharedHits | ForEach-Object { $_.Filename + ':' + $_.LineNumber }) -join '、'))
}
"守卫 OK：共享库不引用游戏程序集"

# ── 守卫③：清单 / 代码身份 / 补丁账本 / 文档清单（tools\mxxr.py） ───────────
# 这一组以前靠人眼：新插件漏登记、补丁没进账本、PatchAll 空转、发行 README 清单缺件，
# 全是「同一事实写了两遍，改了漏一处」。现在全部由 plugins.json 驱动并在编译前 throw。
$guardOut = & python "$root\tools\mxxr.py" guard 2>&1
$guardCode = $LASTEXITCODE
$guardOut | ForEach-Object { "$_" }
if ($guardCode -ne 0) { throw "守卫未通过（见上，改完用 python tools\mxxr.py guard 复跑）" }

# BepInEx 引用：游戏目录的 BepInEx\core 可能没装全（只投放插件时就是这样），退到仓库里的 ext\bepinex
$gameRoot = Split-Path -Parent (Split-Path -Parent $dst)
$bepCore = Join-Path $gameRoot 'BepInEx\core'
if (-not (Test-Path -LiteralPath (Join-Path $bepCore 'BepInEx.dll'))) {
    $bepCore = Join-Path $root 'ext\bepinex\BepInEx\core'
}
if (-not (Test-Path -LiteralPath (Join-Path $bepCore 'BepInEx.dll'))) {
    throw "找不到 BepInEx.dll：游戏目录 BepInEx\core 与 ext\bepinex\BepInEx\core 都没有"
}

foreach ($p in $parts) {
    $pj = "$root\src\$($p.Dir)\$($p.Dir).csproj"
    $log = & dotnet build "$pj" --configuration $configuration -v minimal -p:InformationalVersion="$stamp" "-p:BepInExCore=$bepCore" $(if ($Dev) { '-p:MMXRTelemetry=1'; '-p:MMXRDevtools=1' }) 2>&1
    if (($log -join "`n") -notmatch '已成功生成|Build succeeded') {
        $log | Select-Object -Last 8 | Out-Host
        throw "编译失败：$($p.Dir)"
    }
    "编译 OK：$($p.Dir) [$stamp]"
}

# 只留一套：清掉所有历史命名（PartyVehicle.*、旧的 MMXR.Vehicle_v*、PvShared/PvHud/PvLights/PvLoot/PvTreasure，含 MMXR.Trophy/Party/Treasure.dll）
$old = Get-ChildItem -LiteralPath $dst -File | Where-Object { $_.Name -match '^(PartyVehicle.*|MMXR.*|PvShared|PvHud|PvLights|PvLoot|PvTreasure|KeyHud|DebugOverlay)\.dll$' }
$old | Remove-Item -Force
foreach ($n in @('PartyVehicle.bin', 'PvShell.dll.off', 'PvShell.dll')) {
    $f = Join-Path $dst $n
    if (Test-Path -LiteralPath $f) { Remove-Item -LiteralPath $f -Force }
}

# MMXR.Shared 必须和插件放同一目录，运行时才能解析到共享库
foreach ($p in $parts) {
    $built = "$root\src\$($p.Dir)\bin\$configuration\$($p.Out)"
    Copy-Item -LiteralPath $built -Destination (Join-Path $dst $p.Out) -Force
    "投放：$($p.Out)"
}

# 开发件强制前缀：旧的无前缀文件名先清掉，否则会和 DEV_ 版同时被 BepInEx 加载（双补丁/双 bridge）
# DEV_BootSkip.dll 一并清：BootSkip 已转正，同 guid 的旧开发件留着就是两个实例打同一补丁
foreach ($n in @('AgentBridge.dll', 'DebugMenuLoader.dll', 'DEV_BootSkip.dll')) {
    $f = Join-Path $dst $n
    if (Test-Path -LiteralPath $f) {
        Remove-Item -LiteralPath $f -Force
        "移除旧名：$n（BootSkip 已转正 / 开发件已改 DEV_ 前缀）"
    }
}

# 开发件：-Dev 时才编译 + 投放；不带 -Dev 时只查目录里有没有旧二进制，提醒版本漂移
if ($Dev) {
    foreach ($p in $devParts) {
        $pj = "$root\src\$($p.Dir)\$($p.Dir).csproj"
        $log = & dotnet build "$pj" --configuration $configuration -v minimal -p:InformationalVersion="$stamp" $(if ($Dev) { '-p:MMXRTelemetry=1'; '-p:MMXRDevtools=1' }) 2>&1
        if (($log -join "`n") -notmatch '已成功生成|Build succeeded') {
            $log | Select-Object -Last 8 | Out-Host
            throw "编译失败（开发件）：$($p.Dir)"
        }
        $built = "$root\src\$($p.Dir)\bin\$configuration\$($p.Build)"
        Copy-Item -LiteralPath $built -Destination (Join-Path $dst $p.Out) -Force
        "投放（开发件）：$($p.Out)"
    }
} else {
    $stale = Get-ChildItem -LiteralPath $dst -File | Where-Object { $devParts.Out -contains $_.Name }
    if ($stale) {
        "注意：plugins 里还有开发件旧二进制（未随本次刷新）：" + (($stale | ForEach-Object { $_.Name }) -join '、')
        "      要最新版就加 -Dev 重新投放；正式给别人玩时应当先把它们挪走。"
    }
}
# 平衡覆盖表：本地部署也带一份默认规则；目标已有就保留（那是手调过的）
$cfgDir = Join-Path (Split-Path -Parent $dst) 'config'
$ovDst = Join-Path $cfgDir 'mmxr_overrides.txt'
$ovSrc = Join-Path $root 'docs\release\mmxr_overrides.txt'
if (-not (Test-Path -LiteralPath $ovDst)) {
    New-Item -ItemType Directory -Path $cfgDir -Force | Out-Null
    Copy-Item -LiteralPath $ovSrc -Destination $ovDst -Force
    "投放：mmxr_overrides.txt（默认 470 条；本地改过的不会被覆盖）"
}

$extra = ''
if ($Dev) { $extra = "（含 $($devParts.Count) 个开发件）" }
"已部署 $($parts.Count) 个 dll（核心 $Version，构建 $stamp）$extra，重启游戏后由 BepInEx 加载生效"

# 清单外的 dll：不是我们投的，但会一起被 BepInEx 加载，先摆出来给人看（不删，可能是别人的东西）
$expect = @($parts | ForEach-Object { $_.Out })
if ($Dev) { $expect += @($devParts | ForEach-Object { $_.Out }) }
$stray = Get-ChildItem -LiteralPath $dst -Filter '*.dll' -File | Where-Object { $expect -notcontains $_.Name }
if ($stray) {
    "注意：plugins 里有清单外的 dll（BepInEx 会照常加载）：" + (($stray | ForEach-Object { $_.Name }) -join '、')
}
$junk = Get-ChildItem -LiteralPath $dst -File | Where-Object { $_.Name -match '\.(old\d*|g\d|f\d|b\d|c\d|d\d|e\d)$' }
if ($junk) {
    "注意：plugins 里有 $($junk.Count) 个手工备份副本（不会被加载，但会让人误判目录状态）"
}

# 附带的维护脚本：清理 Doorstop 每次注入留下的 doorstop_<hex>.log（游戏根目录，不轮转不清）
$cleaner = "$root\scripts\clean-doorstop-logs.ps1"
if (Test-Path -LiteralPath $cleaner) {
    Copy-Item -LiteralPath $cleaner -Destination (Join-Path $dst 'clean-doorstop-logs.ps1') -Force
    "投放：clean-doorstop-logs.ps1（保留最近 1 天与最新 20 份）"
    & $cleaner -GameDir (Split-Path -Parent (Split-Path -Parent $dst)) -Quiet
}

# 立绘套件替换已从主线剥离（2026-12-05），产物在 src\_parked\portrait-replace\，本脚本不再投放 portraits 目录。

# 配套启动器：拉起游戏 + 鼠标键/滚轮转发（不参与 BepInEx 加载，是插件之外的一层输入桥）。
# 版本占位随 -Version 一起换，保证它和 plugins 里那批 dll 是同一版。
# 开发机只投 .ahk（改一次就能看见效果）；玩家用的 .exe 由 build-launcher.ps1 / CI 编出来，随 pack.ps1 进包。
$keysAhk = "$root\scripts\MMXR-Launcher.ahk"
if (Test-Path -LiteralPath $keysAhk) {
    $gameRoot = Split-Path -Parent (Split-Path -Parent $dst)
    $ahkText = (Get-Content -LiteralPath $keysAhk -Raw) -replace '@MMXR_VERSION@', $Version
    Set-Content -LiteralPath (Join-Path $gameRoot 'MMXR-Launcher.ahk') -Value $ahkText -Encoding UTF8
    "投放：MMXR-Launcher.ahk（启动器 + 鼠标转发，AHK v2，$Version）"
}

