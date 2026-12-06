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
# 不写死默认版本：取 Directory.Build.props 的 <MxxrVersion>（正式件与 Shared 都继承它）
if (-not $Version) {
    $v = [regex]::Match((Get-Content -LiteralPath "$root\Directory.Build.props" -Raw), '<MxxrVersion[^>]*>([^<]+)</MxxrVersion>')
    if (-not $v.Success) { throw '读不到 Directory.Build.props 的 <MxxrVersion>' }
    $Version = $v.Groups[1].Value.Trim()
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

# ── 3. 日志断言（规则见 tools\verify-rules.json：未豁免的告警一律算失败） ──
$logArgs = @("$root\tools\mxxr.py", 'check-log', '--log', $log, '--version', $Version)
if (-not $NoDev) { $logArgs += '--dev' }
$logOut = & python @logArgs 2>&1
$logCode = $LASTEXITCODE
$logOut | ForEach-Object { "$_" }
if ($logCode -ne 0) { $fails.Add('日志断言未通过（见上）') }

# ── 4. 目录清单（来自 plugins.json：shared + core，-Dev 再加 dev） ──────────
$manifest = Get-Content -LiteralPath (Join-Path $root 'plugins.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$expect = @($manifest.plugins | Where-Object { $_.kind -ne 'dev' } | ForEach-Object { $_.deploy })
if (-not $NoDev) { $expect += @($manifest.plugins | Where-Object { $_.kind -eq 'dev' } | ForEach-Object { $_.deploy }) }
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
