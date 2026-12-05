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
# 所有插件一起升版：源码里的 [BepInPlugin] 版本串 + 各自 csproj 的 <Version> 统一钉成本次发布号。
# 这样 MxDeps.Provide 声明出来的版本号必然等于实际投放的 dll 版本，不会出现「插件说 1.0.0、实际 1.16.70」。
$pluginDirs = @(
    'MMXR.VehicleFollow', 'MMXR.Combat', 'MMXR.AggroRange', 'MMXR.DlcGate', 'MMXR.Hud', 'MMXR.Headlamp', 'MMXR.RarityBoost',
    'MMXR.TurretFollow', 'MMXR.PhotoMode', 'MMXR.ChestGlow', 'MMXR.Portrait', 'MMXR.Achievements', 'MasterOverrides', 'BootSkip', 'KeyHints', 'LogView', 'MMXR.LanguageFix', 'MMXR.FreeLook', 'MMXR.Fov', 'MMXR.TitleBgm', 'MMXR.TitleCamera', 'MMXR.VehicleRadio'
)
foreach ($d in $pluginDirs) {
    $dir = "$root\src\$d"
    foreach ($cs in (Get-ChildItem -LiteralPath $dir -Filter '*.cs' -File)) {
        $raw = Get-Content -LiteralPath $cs.FullName -Raw
        $raw = [regex]::Replace($raw, '(\[BepInPlugin\([^,]+, "[^"]+", ")\d+\.\d+\.\d+("\)\])', "`${1}$Version`${2}")
        Set-Content -LiteralPath $cs.FullName -Value $raw -NoNewline
    }
    $pj = "$dir\$d.csproj"
    if (Test-Path -LiteralPath $pj) {
        $pjRaw = Get-Content -LiteralPath $pj -Raw
        $pjRaw = [regex]::Replace($pjRaw, '<Version>[^<]+</Version>', "<Version>$Version</Version>")
        Set-Content -LiteralPath $pj -Value $pjRaw -NoNewline
    }
}

# 插件启动日志里的版本号一律取 Info.Metadata.Version，不再往源码里写死字面量（这里无需改源码）

# 共享库：它的程序集版本就是依赖声明里 "mmxr.shared" 的版本，必须跟着一起升
$sharedProj = "$root\src\MMXR.Shared\MMXR.Shared.csproj"
$sharedRaw = Get-Content -LiteralPath $sharedProj -Raw
$sharedRaw = [regex]::Replace($sharedRaw, '<Version>[^<]+</Version>', "<Version>$Version</Version>")
Set-Content -LiteralPath $sharedProj -Value $sharedRaw -NoNewline

# 八个工程逐个编译：共享库必须最先
$parts = @(
    @{ Dir = 'MMXR.Shared';   Out = 'MMXR.Shared.dll' },
    @{ Dir = 'MMXR.VehicleFollow';    Out = 'MMXR.VehicleFollow.dll' },
    @{ Dir = 'MMXR.Combat';   Out = 'MMXR.Combat.dll' },
    @{ Dir = 'MMXR.AggroRange';    Out = 'MMXR.AggroRange.dll' },
    @{ Dir = 'MMXR.DlcGate';      Out = 'MMXR.DlcGate.dll' },
    @{ Dir = 'MMXR.Hud';      Out = 'MMXR.Hud.dll' },
    @{ Dir = 'MMXR.Headlamp';   Out = 'MMXR.Headlamp.dll' },
    @{ Dir = 'MMXR.RarityBoost';     Out = 'MMXR.RarityBoost.dll' },
    @{ Dir = 'MMXR.TurretFollow';    Out = 'MMXR.TurretFollow.dll' },
    @{ Dir = 'MMXR.PhotoMode';      Out = 'MMXR.PhotoMode.dll' },
    @{ Dir = 'MMXR.ChestGlow'; Out = 'MMXR.ChestGlow.dll' },
    @{ Dir = 'MMXR.Portrait'; Out = 'MMXR.Portrait.dll' },
    @{ Dir = 'MMXR.Achievements';   Out = 'MMXR.Achievements.dll' },
    @{ Dir = 'MasterOverrides'; Out = 'MasterOverrides.dll' },
    @{ Dir = 'BootSkip';      Out = 'BootSkip.dll' },
    @{ Dir = 'KeyHints';        Out = 'KeyHints.dll' },
    @{ Dir = 'LogView';  Out = 'LogView.dll' },
    @{ Dir = 'MMXR.LanguageFix'; Out = 'MMXR.LanguageFix.dll' },
    @{ Dir = 'MMXR.FreeLook'; Out = 'MMXR.FreeLook.dll' },
    @{ Dir = 'MMXR.TitleBgm'; Out = 'MMXR.TitleBgm.dll' },
    @{ Dir = 'MMXR.TitleCamera'; Out = 'MMXR.TitleCamera.dll' },
    @{ Dir = 'MMXR.Fov'; Out = 'MMXR.Fov.dll' },
    @{ Dir = 'MMXR.VehicleRadio'; Out = 'MMXR.VehicleRadio.dll' }
)
# 开发件：不进正式投放，只有 -Dev 才编译并复制。它们各自带自己的版本号，不参与上面的 1.18.x 版本钉。
# 强制前缀 DEV_（文件名与显示名都用同一串）：目录里一眼能分出哪些是给自己验证的，
# 日志里 grep DEV_ 就能拿到全部开发件；正式包里混进一个 DEV_ 也一眼可见。
#   DEV_AgentBridge     — 进程内控制通道（截图/点击/dump）；外部模拟键鼠被 UIPI 拦死，验证只能靠它
#   DEV_DebugMenuLoader — 游戏调试面板开关，由 AgentBridge 的 debugmenu 命令反射调用
# BootSkip 已转正：它是纯收益、要跟正式包一起发，走上面的 $parts（BootSkip.dll），开发件里不再留第二份。
$DEV_PREFIX = 'DEV_'
$devParts = @(
    @{ Dir = 'AgentBridge';     Build = 'AgentBridge.dll';     Out = 'DEV_AgentBridge.dll' },
    @{ Dir = 'DebugMenuLoader'; Build = 'DebugMenuLoader.dll'; Out = 'DEV_DebugMenuLoader.dll' }
)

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
if ((Get-Content -LiteralPath $sharedProj -Raw) -match '<Reference Include="Assembly-CSharp"') {
    throw '共享库越界：MMXR.Shared.csproj 引用了 Assembly-CSharp，会拖死全部插件'
}
$sharedHits = Get-ChildItem -LiteralPath "$srcOf\MMXR.Shared" -Filter '*.cs' -File | Select-String -Pattern 'using Mm24f|using Mm24f\.'
if ($sharedHits) {
    throw ('共享库越界：MMXR.Shared 里出现游戏命名空间引用 -> ' + (($sharedHits | ForEach-Object { $_.Filename + ':' + $_.LineNumber }) -join '、'))
}
"守卫 OK：共享库不引用游戏程序集"

# ── 守卫③：开发件强制 DEV_ 前缀，核心件不许带 ──────────────────────────────
# 文件名与 [BepInPlugin] 显示名必须同一串前缀：plugins\ 里一眼分得清，日志里 grep DEV_ 拿全套。
function Get-BepName([string]$dir) {
    foreach ($cs in (Get-ChildItem -LiteralPath (Join-Path $srcOf $dir) -Filter '*.cs' -File -Recurse)) {
        $m = [regex]::Match((Get-Content -LiteralPath $cs.FullName -Raw), '\[BepInPlugin\("[^"]*",\s*"([^"]+)"')
        if ($m.Success) { return $m.Groups[1].Value }
    }
    return $null
}
foreach ($p in $devParts) {
    $n = Get-BepName $p.Dir
    if (-not $n) { throw "开发件「$($p.Dir)」找不到 BepInPlugin 显示名" }
    if (-not $n.StartsWith($DEV_PREFIX)) { throw "开发件命名违规：$($p.Dir) 的显示名「$n」缺 $DEV_PREFIX 前缀" }
    if (-not $p.Out.StartsWith($DEV_PREFIX)) { throw "开发件命名违规：$($p.Dir) 的投放文件名「$($p.Out)」缺 $DEV_PREFIX 前缀" }
}
foreach ($p in $parts) {
    $n = Get-BepName $p.Dir
    if ($n -and $n.StartsWith($DEV_PREFIX)) { throw "核心件命名违规：$($p.Dir) 的显示名「$n」带了 $DEV_PREFIX，核心件不许带开发前缀" }
}
"守卫 OK：开发件 $DEV_PREFIX 前缀齐全（$($devParts.Count) 个），核心件无开发前缀"

foreach ($p in $parts) {
    $pj = "$root\src\$($p.Dir)\$($p.Dir).csproj"
    $log = & dotnet build "$pj" --configuration $configuration -v minimal -p:InformationalVersion="$stamp" $(if ($Dev) { '-p:MMXRTelemetry=1' }) 2>&1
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
        $log = & dotnet build "$pj" --configuration $configuration -v minimal -p:InformationalVersion="$stamp" $(if ($Dev) { '-p:MMXRTelemetry=1' }) 2>&1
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

# 立绘：规格表与说明跟着一起投放（守卫和 tools\portrait-skin.ps1 共用同一份）
$portraits = Join-Path (Split-Path -Parent $dst) 'portraits'
$specTsv = "$root\data\portrait-spec.tsv"
$portraitReadme = "$root\data\portrait-README.txt"
if (Test-Path -LiteralPath $specTsv) {
    New-Item -ItemType Directory -Force -Path $portraits | Out-Null
    Copy-Item -LiteralPath $specTsv -Destination (Join-Path $portraits 'sprite-spec.tsv') -Force
    $n = (Get-Content -LiteralPath $specTsv | Measure-Object -Line).Lines - 1
    "投放：portraits\sprite-spec.tsv（$n 条规格）"
}
if (Test-Path -LiteralPath $portraitReadme) {
    Copy-Item -LiteralPath $portraitReadme -Destination (Join-Path $portraits 'README.txt') -Force
    "投放：portraits\README.txt"
}

# 配套 AHK：鼠标键/滚轮转发（不参与 BepInEx 加载，是插件之外的一层输入桥）。
# 版本占位随 -Version 一起换，保证它和 plugins 里那批 dll 是同一版。
$keysAhk = "$root\scripts\MMXR-MouseKeys.ahk"
if (Test-Path -LiteralPath $keysAhk) {
    $gameRoot = Split-Path -Parent (Split-Path -Parent $dst)
    $ahkText = (Get-Content -LiteralPath $keysAhk -Raw) -replace '@MMXR_VERSION@', $Version
    Set-Content -LiteralPath (Join-Path $gameRoot 'MMXR-MouseKeys.ahk') -Value $ahkText -Encoding UTF8
    "投放：MMXR-MouseKeys.ahk（AHK v2 配套，$Version）"
}

