# 把 scripts\MMXR-Launcher.ahk 编成玩家侧的单文件 exe（自带 AHK 运行时，装了没装 AHK 都能跑）。
#
# 用法：
#   .\scripts\build-launcher.ps1                       # 版本取 csproj 里的 <Version>
#   .\scripts\build-launcher.ps1 -Version 1.21.9       # 指定版本
#   .\scripts\build-launcher.ps1 -DeployToGame         # 编完顺手放到游戏根目录，本机试跑用
#
# 依赖（缺了会自动下到 out\ahk2exe，仓库里不存二进制）：
#   Ahk2Exe.exe        ← github.com/AutoHotkey/Ahk2Exe/releases
#   AutoHotkey64.exe   ← autohotkey.com/download/ahk-v2.zip（作 base，exe = base + 脚本）
#
# 产物：dist\MMXR Launcher.exe（pack.ps1 会把它放进发布包根目录）
param(
    [string]$Version,
    [string]$Ahk2Exe,
    [string]$Base,
    [switch]$DeployToGame
)

$ErrorActionPreference = 'Stop'
# 仓库根按脚本位置推，GitHub Actions 里检出到 D:\a\... 也能直接跑
$root = Split-Path -Parent $PSScriptRoot
$game = 'C:\My\steamapps\common\Metal Max Xeno Reborn'
$cache = Join-Path $root 'out\ahk2exe'
$srcAhk = Join-Path $root 'scripts\MMXR-Launcher.ahk'
$ico = Join-Path $root 'assets\launcher\MMXR-Launcher.ico'

if (-not $Version) {
    $csproj = Join-Path $root 'src\MMXR.PhotoMode\MMXR.PhotoMode.csproj'
    $Version = ([xml](Get-Content -LiteralPath $csproj -Raw)).Project.PropertyGroup.Version
}
if (-not $Version) { throw '取不到版本号：传 -Version，或检查 csproj 里的 <Version>' }

# ── Ahk2Exe：本机装过就用装的，没装就拉官方包 ─────────────────────────────
if (-not $Ahk2Exe) {
    $cands = @(
        "$env:LOCALAPPDATA\Programs\AutoHotkey\Compiler\Ahk2Exe.exe",
        'C:\Program Files\AutoHotkey\Compiler\Ahk2Exe.exe',
        (Join-Path $cache 'Ahk2Exe.exe')
    )
    $Ahk2Exe = $cands | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}
if (-not $Ahk2Exe) {
    New-Item -ItemType Directory -Path $cache -Force | Out-Null
    $ProgressPreference = 'SilentlyContinue'
    "没找到 Ahk2Exe，下载到 $cache"
    $rel = (Invoke-RestMethod 'https://api.github.com/repos/AutoHotkey/Ahk2Exe/releases/latest' `
        -Headers @{'User-Agent' = 'mmxr-build'}).assets[0].browser_download_url
    Invoke-WebRequest $rel -OutFile (Join-Path $cache 'ahk2exe.zip') -TimeoutSec 120
    Expand-Archive (Join-Path $cache 'ahk2exe.zip') -DestinationPath $cache -Force
    $Ahk2Exe = Join-Path $cache 'Ahk2Exe.exe'
}
if ($Ahk2Exe -and -not [IO.Path]::IsPathRooted($Ahk2Exe)) { $Ahk2Exe = (Resolve-Path $Ahk2Exe).Path }
if (-not (Test-Path -LiteralPath $Ahk2Exe)) { throw "Ahk2Exe 不可用：$Ahk2Exe" }

# ── base：v2 的 AutoHotkey64.exe。编出来的 exe 就是它 + 脚本，所以位数由它决定 ──
if (-not $Base) {
    $cands = @(
        "$env:LOCALAPPDATA\Programs\AutoHotkey\v2\AutoHotkey64.exe",
        'C:\Program Files\AutoHotkey\v2\AutoHotkey64.exe',
        (Join-Path $cache 'v2\AutoHotkey64.exe')
    )
    $Base = $cands | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}
if (-not $Base) {
    New-Item -ItemType Directory -Path (Join-Path $cache 'v2') -Force | Out-Null
    $ProgressPreference = 'SilentlyContinue'
    "没找到 AutoHotkey64.exe，下载 v2 便携包到 $cache\v2"
    Invoke-WebRequest 'https://www.autohotkey.com/download/ahk-v2.zip' `
        -OutFile (Join-Path $cache 'ahk-v2.zip') -TimeoutSec 180
    Expand-Archive (Join-Path $cache 'ahk-v2.zip') -DestinationPath (Join-Path $cache 'v2') -Force
    $Base = Join-Path $cache 'v2\AutoHotkey64.exe'
}
if ($Base -and -not [IO.Path]::IsPathRooted($Base)) { $Base = (Resolve-Path $Base).Path }
if (-not (Test-Path -LiteralPath $Base)) { throw "base 不可用：$Base" }

# ── 编：版本占位换成真版本，图标放同目录（脚本里的 SetMainIcon 是相对路径） ──
$work = Join-Path $root 'out\launcher-build'
if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force }
New-Item -ItemType Directory -Path $work -Force | Out-Null

$text = (Get-Content -LiteralPath $srcAhk -Raw) -replace '@MMXR_VERSION@', $Version
$buildAhk = Join-Path $work 'MMXR-Launcher.ahk'
Set-Content -LiteralPath $buildAhk -Value $text -Encoding UTF8
Copy-Item -LiteralPath $ico -Destination (Join-Path $work 'MMXR-Launcher.ico') -Force

$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Path $dist -Force | Out-Null
$outExe = Join-Path $dist 'MMXR Launcher.exe'

& $Ahk2Exe /in $buildAhk /out $outExe /base $Base /icon (Join-Path $work 'MMXR-Launcher.ico') 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $outExe)) {
    throw "编译失败（Ahk2Exe 退出码 $LASTEXITCODE）"
}

$vi = (Get-Item -LiteralPath $outExe).VersionInfo
$size = [math]::Round((Get-Item -LiteralPath $outExe).Length / 1KB)
"编译完成：dist\MMXR Launcher.exe（$size KB）"
"  版本资源：$($vi.FileVersion)  $($vi.FileDescription)"
"  base：$Base"
"  Ahk2Exe：$Ahk2Exe"

if ($DeployToGame) {
    if (-not (Test-Path -LiteralPath $game)) { throw "游戏目录不在：$game" }
    Copy-Item -LiteralPath $outExe -Destination (Join-Path $game 'MMXR Launcher.exe') -Force
    "已投放：$game\MMXR Launcher.exe"
}
