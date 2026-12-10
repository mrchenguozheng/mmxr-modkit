# 发布前预检：只读，不编译、不部署、不下载、不碰游戏进程，几秒出结果。
#
# 目的：把「推了 tag 才在 CI 里炸」的那些检查挪到本地，尤其是改过
# docs\release\mmxr_overrides.txt 之后——pack.ps1 里对覆盖表条数与
# 分段数的断言是硬编码，改了表却忘了同步常数，过去只能等 CI 的 step 8。
#
# 用法：
#   .\scripts\check-release.ps1                       # 版本取 Directory.Build.props
#   .\scripts\check-release.ps1 -Version 1.21.58
#   .\scripts\check-release.ps1 -SkipTag              # 还没打 tag 时，只查其余项
#   .\scripts\check-release.ps1 -AllowDirty           # 开发自检用，跳过工作区干净检查
#
# 检查项：
#   1. 版本一致：Directory.Build.props / 两个 MxVersion.g.cs / 启动器 exe / 已部署 dll 指纹
#   2. 覆盖表：实际条数与分段计数，是否与 pack.ps1 里硬编码的 488 与 @(0,9,...) 一致
#   3. 覆盖表格式白名单：任何一行都要能匹配 pack.ps1 认的两种格式
#   4. tag：HEAD 上有 v<Version> 精确 tag（-SkipTag 跳过）
#   5. 工作区干净（-AllowDirty 跳过）
#
# 退出码：0 全过；1 有失败项（逐条列出）。
param(
    [string]$Version,
    [switch]$SkipTag,
    [switch]$AllowDirty
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $Version) {
    $Version = (Select-Xml -Path (Join-Path $root 'Directory.Build.props') -XPath '//MxxrVersion').Node.InnerText.Trim()
}
if (-not $Version) { throw '取不到版本号：传 -Version，或检查 Directory.Build.props 的 <MxxrVersion>' }

$fails = New-Object System.Collections.Generic.List[string]
function Report([bool]$ok, [string]$label, [string]$detail) {
    if ($ok) { "  OK   $label$detail" } else { " FAIL  $label$detail"; $script:fails.Add("$label$detail") }
}

"check-release $Version（$(if ($SkipTag) { '跳过 tag' } else { '含 tag' })）"

# ── 1. 版本一致 ───────────────────────────────────────────────────────────
$propsLine = (Select-String -Path (Join-Path $root 'Directory.Build.props') -Pattern '<MxxrVersion').Line
Report ($propsLine -match ([regex]::Escape(">$Version</MxxrVersion>"))) 'Directory.Build.props' " 期望 $Version"

foreach ($g in @('src\MMXR.Shared\MxVersion.g.cs', 'src\BootSkip\MxVersion.g.cs')) {
    $p = Join-Path $root $g
    if (-not (Test-Path -LiteralPath $p)) { Report $false $g ' 文件不存在'; continue }
    $v = [regex]::Match((Get-Content -LiteralPath $p -Raw), 'Value = "([0-9.]+)"').Groups[1].Value
    Report ($v -eq $Version) $g " 实际 $v"
}

$launcher = Join-Path $root 'dist\MMXR Launcher.exe'
if (Test-Path -LiteralPath $launcher) {
    $lv = (Get-Item -LiteralPath $launcher).VersionInfo.FileVersion
    Report ($lv -like "$Version*") 'dist\MMXR Launcher.exe' " 实际 $lv"
} else {
    "  ..    dist\MMXR Launcher.exe 尚未生成（打包前跑 build-launcher.ps1）"
}

$plugins = 'C:\My\steamapps\common\Metal Max Xeno Reborn\BepInEx\plugins'
$coreDll = Join-Path $plugins 'MMXR.Shared.dll'
if (Test-Path -LiteralPath $coreDll) {
    $stamp = (Get-Item -LiteralPath $coreDll).VersionInfo.ProductVersion
    Report ($stamp -like "$Version+*") '已部署 dll 指纹' " 实际 $stamp（不等于本次版本就先跑 deploy.ps1）"
} else {
    "  ..    $plugins 未找到 MMXR.Shared.dll，跳过指纹检查"
}

# ── 2. 覆盖表计数与 pack.ps1 常数 ─────────────────────────────────────────
$ovPath = Join-Path $root 'docs\release\mmxr_overrides.txt'
$ovText = Get-Content -LiteralPath $ovPath -Raw
$ovRules = @($ovText -split "`n" | Where-Object { $_.Trim() -ne '' -and -not $_.Trim().StartsWith('#') } | ForEach-Object { $_.Trim() })
$groups = @(
    @($ovRules | Where-Object { $_ -match '^itemVehicleWeapon\|_itemId\|VWID_.+\|_accuracy\|[0-9]+$' }).Count
    @($ovRules | Where-Object { $_ -match '\|_magazine\|0$' }).Count
    @($ovRules | Where-Object { $_ -match '\|_weight\|\*0\.6$' }).Count
    @($ovRules | Where-Object { $_ -match '\|_defence(Max)?\|[0-9]+$' }).Count
    @($ovRules | Where-Object { $_ -match '\|_weight\|\*0\.55$' }).Count
    @($ovRules | Where-Object { $_ -match '^itemVehicleWeapon\|_itemId\|VWID_.+\|_magazine\|[1-9][0-9]*$' }).Count
    @($ovRules | Where-Object { $_ -match '^itemVehicleWeapon\|_itemId\|VWID_.+\|_price\|[0-9]+$' }).Count
    @($ovRules | Where-Object { $_ -match '^enemyAct\|' }).Count
)

$packRaw = Get-Content -LiteralPath (Join-Path $root 'scripts\pack.ps1') -Raw
$packTotal = [int][regex]::Match($packRaw, '\([^)]*Count\)\s*-ne\s+(\d+)').Groups[1].Value
if ($packTotal -le 0) { $packTotal = [int][regex]::Match($packRaw, '-ne\s+(\d+)\s*\)\s*\{').Groups[1].Value }
Report ($packTotal -eq $ovRules.Count) 'pack.ps1 总条数常数' " pack=$packTotal 实际=$($ovRules.Count)"

$packExpectRaw = [regex]::Match($packRaw, '\$ovExpect\s*=\s*@\(([^)]*)\)').Groups[1].Value
$packExpect = @($packExpectRaw -split ',' | Where-Object { $_.Trim() -ne '' } | ForEach-Object { [int]$_.Trim() })
if ($packExpect.Count -ne 8) {
    Report $false 'pack.ps1 分段常数' " 只解析到 $($packExpect.Count) 项（应为 8）"
} else {
    $diff = @(for ($i = 0; $i -lt 8; $i++) { if ($packExpect[$i] -ne $groups[$i]) { "$($i): pack=$($packExpect[$i]) 实际=$($groups[$i])" } })
    Report ($diff.Count -eq 0) 'pack.ps1 分段常数' (" " + (($groups -join '/') + $(if ($diff) { ' 差异 ' + ($diff -join '; ') } else { '' })))
}

# ── 3. 格式白名单（与 pack.ps1 L204-205 同口径）────────────────────────────
$bad = @($ovRules | Where-Object {
    $_ -notmatch '^itemVehicleWeapon\|_itemId\|VWID_.+\|_(accuracy|magazine|weight|defence|defenceMax|price)\|.+$' -and
    $_ -notmatch '^enemyAct\|_itemId\|.+\|_interceptable\|true$'
})
Report ($bad.Count -eq 0) '覆盖表格式白名单' " 违规 $($bad.Count) 行$(if ($bad.Count) { '：' + ($bad[0]) })"

# ── 4. tag 与工作区 ───────────────────────────────────────────────────────
if (-not $SkipTag) {
    $tag = (& git -C $root describe --tags --exact-match HEAD 2>$null)
    Report ($tag -and $tag.Trim() -eq "v$Version") 'HEAD 精确 tag' " 实际 $(if ($tag) { $tag.Trim() } else { '无' })"
}
if (-not $AllowDirty) {
    $dirty = @(& git -C $root status --porcelain)
    Report ($dirty.Count -eq 0) '工作区干净' " 未提交 $($dirty.Count) 项"
}

""
if ($fails.Count -eq 0) {
    "预检通过：可以打 tag / 打包。"
    exit 0
} else {
    "预检失败 $($fails.Count) 项："
    foreach ($f in $fails) { "  - $f" }
    exit 1
}
