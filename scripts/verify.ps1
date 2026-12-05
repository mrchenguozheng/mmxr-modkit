# 启动自检：把「重启 → 截图 → grep 日志」这套人肉验收固化成一条命令。
#
#   1. 杀掉游戏、跑 deploy（默认带 -Dev，验证要用 bridge）
#   2. 拉起游戏，用 bridge 的 scene 命令轮询到 title_bg（超时算 FAIL）
#   3. 断言 Player.log 里的关键行：插件数、依赖 0 不满足、服务登记/启用数、构建指纹、无意外异常
#   4. 断言 plugins 目录只有清单里的 dll
#   5. 截一张 title 画面到 bridge\shots\verify.png
#
# 用法：.\scripts\verify.ps1                     # 用当前源码版本，默认投放开发件
#       .\scripts\verify.ps1 -Version 1.18.16
#       .\scripts\verify.ps1 -NoDeploy -NoLaunch  # 只查已部署目录与最后一份日志
param(
    [string]$Version = '',
    [switch]$NoDeploy,
    [switch]$NoLaunch,
    [switch]$NoDev
)

$ErrorActionPreference = 'Stop'
$root = 'C:\My\Modding Projects\Metal Max Xeno Reborn Modding'
# 不写死默认版本：取共享库 csproj 当前的 <Version>（deploy 每次会把全工程版本统一改写）
if (-not $Version) {
    $v = [regex]::Match((Get-Content -LiteralPath "$root\src\MMXR.Shared\MMXR.Shared.csproj" -Raw), '<Version>([^<]+)</Version>')
    if (-not $v.Success) { throw '读不到 MMXR.Shared.csproj 的 <Version>' }
    $Version = $v.Groups[1].Value
}
$game = 'C:\My\steamapps\common\Metal Max Xeno Reborn'
$dst = "$game\BepInEx\plugins"
$log = "$env:USERPROFILE\AppData\LocalLow\KADOKAWA GAMES\METAL MAX Xeno Reborn\Player.log"
$bridge = "$root\bridge"
$fails = New-Object System.Collections.Generic.List[string]
$warns = New-Object System.Collections.Generic.List[string]

function Add-Fail([string]$m) { $script:fails.Add($m); "FAIL  $m" }
function Add-Warn([string]$m) { $script:warns.Add($m); "WARN  $m" }

# ── 1. 部署 ────────────────────────────────────────────────────────────────
if (-not $NoDeploy) {
    Get-Process | Where-Object { $_.Path -like '*Metal Max Xeno Reborn*' } | Stop-Process -Force
    Start-Sleep -Seconds 3
    if ($NoDev) {
        $out = & "$root\scripts\deploy.ps1" -Version $Version 2>&1
    } else {
        $out = & "$root\scripts\deploy.ps1" -Version $Version -Dev 2>&1
    }
    $out | Select-Object -Last 3 | ForEach-Object { "      $_" }
    if (($out -join "`n") -notmatch '已部署') { Add-Fail '部署脚本没有输出「已部署」' }
}

# ── 2. 启动并等到标题 ──────────────────────────────────────────────────────
if (-not $NoLaunch) {
    if (-not (Test-Path -LiteralPath $bridge)) { Add-Fail "找不到 bridge 目录：$bridge" }
    # bridge 的应答是追加写进 out.txt 的，先清空：否则会把「上一轮启动」的 title_bg 当成本轮的，误判成 2 秒到标题
    Remove-Item -LiteralPath "$bridge\out.txt" -Force -ErrorAction SilentlyContinue
    Start-Process 'steam://rungameid/1637230'
    $sw = [Diagnostics.Stopwatch]::StartNew()

    # 先等进程真起来，再开始问 bridge
    $up = $false
    for ($i = 0; $i -lt 30; $i++) {
        Start-Sleep -Seconds 2
        if (Get-Process | Where-Object { $_.Path -like '*Metal Max Xeno Reborn*' }) { $up = $true; break }
    }
    if (-not $up) { Add-Fail '60 秒内游戏进程没起来（Steam 没响应？）' }

    $reached = $false
    for ($i = 0; $i -lt 45; $i++) {
        Start-Sleep -Seconds 2
        try {
            Set-Content -LiteralPath "$bridge\cmd.txt" -Value 'scene' -Encoding utf8
            Start-Sleep -Milliseconds 400
            $tail = Get-Content -LiteralPath "$bridge\out.txt" -Tail 6 -ErrorAction SilentlyContinue
            if (($tail -join "`n") -match 'title_bg') { $reached = $true; break }
        } catch { }
    }
    if ($reached) {
        "      到 title_bg：$([math]::Round($sw.Elapsed.TotalSeconds,1)) s"
    } else {
        Add-Fail '90 秒内没到 title_bg（bridge 可能没起来，或启动被卡住）'
    }

    # 日志是 flush 出来的，对账行可能比 title 晚一两秒
    for ($i = 0; $i -lt 15; $i++) {
        if ((Test-Path -LiteralPath $log) -and ((Get-Content -LiteralPath $log -Raw) -match '服务检查 完成')) { break }
        Start-Sleep -Seconds 2
    }

    try {
        Set-Content -LiteralPath "$bridge\cmd.txt" -Value 'shot verify' -Encoding utf8
        Start-Sleep -Seconds 5
    } catch { }
}

# ── 3. 日志断言 ────────────────────────────────────────────────────────────
if (-not (Test-Path -LiteralPath $log)) {
    Add-Fail "找不到 Player.log：$log"
} else {
    $lines = Get-Content -LiteralPath $log
    $text = $lines -join "`n"

    $m = [regex]::Match($text, '插件声明 完成：共 (\d+) 个插件，共享库 MMXR\.Shared (\d+\.\d+\.\d+)')
    if (-not $m.Success) {
        Add-Fail '日志里没有「插件声明 完成」行'
    } else {
        # 不写死插件数：拿日志里「插件 已声明：」的行数自洽校验，增删插件不用改这里
        $declared = ($lines | Where-Object { $_ -match '插件 已声明：' }).Count
        if ([int]$m.Groups[1].Value -ne $declared) { Add-Fail "插件数 $($m.Groups[1].Value) ≠ 已声明行数 $declared" }
        if ($m.Groups[2].Value -ne $Version) { Add-Fail "共享库版本 $($m.Groups[2].Value) ≠ 期望 $Version" }

        $stampLine = [regex]::Match($text, '共享库 MMXR\.Shared \d+\.\d+\.\d+（构建 ([\w\.\+\-]+)）')
        if (-not $stampLine.Success) {
            Add-Fail '构建指纹缺失（dll 是手编的，或 deploy 没传 -p:InformationalVersion）'
        } else {
            "      构建指纹：$($stampLine.Groups[1].Value)"
        }
    }

    $dep = [regex]::Match($text, '依赖检查 完成：声明 (\d+) 条，不满足 (\d+) 条')
    if (-not $dep.Success) { Add-Fail '日志里没有「依赖检查 完成」行' }
    elseif ([int]$dep.Groups[2].Value -ne 0) { Add-Fail "依赖不满足 $($dep.Groups[2].Value) 条" }

    $svc = [regex]::Match($text, '服务检查 完成：登记 (\d+) 项，启用 (\d+) 项，跳过 (\d+) 项')
    if (-not $svc.Success) { Add-Fail '日志里没有「服务检查 完成」行' }
    else {
        "      服务：登记 $($svc.Groups[1].Value)，启用 $($svc.Groups[2].Value)，跳过 $($svc.Groups[3].Value)"
        if ([int]$svc.Groups[2].Value -lt 1) { Add-Fail '一个服务都没启用（消费者没登记？）' }
        if ($text -match '无提供方：') { Add-Fail '有服务被 Demand 了但没有任何提供方' }
    }

    # 服务断言：不许出现越权取数 / 丢弃快照 / 登记冲突
    foreach ($pat in @('服务 越权取数', '服务 丢弃快照', '服务 登记冲突')) {
        if ($text -match $pat) { Add-Fail "服务断言触发：$pat" }
    }

    # 异常：排除已知的两类（Mono 回退加载器的 Fallback handler、LOOT 的已知 HarmonyException）
    $bad = $lines | Where-Object {
        $_ -match 'Exception' -and
        $_ -notmatch 'Fallback handler could not load library' -and
        $_ -notmatch 'LOOT 补丁暂挂'
    }
    if ($bad) { Add-Fail "日志里有意外异常：$($bad[0])" }

    if ($text -notmatch '开机 Logo 已跳过') { Add-Warn '没看到 BootSkip 的跳过日志（BootSkip.dll 是正式件，没生效？）' }
}

# ── 4. 目录清单 ────────────────────────────────────────────────────────────
$expect = @(
    'MMXR.Shared.dll', 'MMXR.VehicleFollow.dll', 'MMXR.Combat.dll', 'MMXR.AggroRange.dll', 'MMXR.DlcGate.dll',
    'MMXR.Hud.dll', 'MMXR.Headlamp.dll', 'MMXR.RarityBoost.dll', 'MMXR.TurretFollow.dll', 'MMXR.PhotoMode.dll', 'MMXR.ChestGlow.dll', 'MMXR.Portrait.dll', 'MMXR.Achievements.dll',
    'MasterOverrides.dll', 'BootSkip.dll', 'KeyHints.dll', 'LogView.dll', 'MMXR.LanguageFix.dll',
    'MMXR.FreeLook.dll', 'MMXR.Fov.dll', 'MMXR.TitleBgm.dll', 'MMXR.TitleCamera.dll', 'MMXR.VehicleRadio.dll'
)
if (-not $NoDev) { $expect += @('DEV_AgentBridge.dll', 'DEV_DebugMenuLoader.dll') }
foreach ($n in $expect) {
    if (-not (Test-Path -LiteralPath (Join-Path $dst $n))) { Add-Fail "缺少 dll：$n" }
}
$actual = Get-ChildItem -LiteralPath $dst -Filter '*.dll' -File | ForEach-Object { $_.Name }
$extra = $actual | Where-Object { $expect -notcontains $_ }
if ($extra) { Add-Warn ('plugins 里有清单外的 dll：' + ($extra -join '、')) }

# 开发件强制前缀：旧的无前缀名一旦残留，会和 DEV_ 版同时加载（双 bridge）；DEV_BootSkip 与正式 BootSkip 同 guid 更会打两遍补丁；三个改名前的 dll 与新版同 guid，也必须清掉
foreach ($legacy in @('AgentBridge.dll', 'DebugMenuLoader.dll', 'DEV_BootSkip.dll', 'MMXR.Trophy.dll', 'MMXR.Party.dll', 'MMXR.Treasure.dll', 'MMXR.TeamFollow.dll', 'MMXR.ShopRarity.dll', 'MMXR.Aggro.dll', 'MMXR.Lights.dll', 'MMXR.Dlc.dll', 'KeyHud.dll', 'DebugOverlay.dll')) {
    if (Test-Path -LiteralPath (Join-Path $dst $legacy)) { Add-Fail "旧名残留：$legacy（会与 DEV_ 版 / 正式件重复加载）" }
}

# ── 5. 汇总 ────────────────────────────────────────────────────────────────
''
if ($fails.Count -eq 0) {
    "通过：$($expect.Count) 个 dll 在位，日志断言全过$(if ($warns.Count) { "（$($warns.Count) 条警告）" })。截图 bridge\shots\verify.png"
    exit 0
}
"失败：$($fails.Count) 条"
$fails | ForEach-Object { "  - $_" }
exit 1
