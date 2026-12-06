# 把 scripts\MMXR-Launcher.ahk 编成玩家侧的单文件 exe（自带 AHK 运行时，装了没装 AHK 都能跑）。
#
# 用法：
#   .\scripts\build-launcher.ps1                       # 版本取 csproj 里的 <Version>
#   .\scripts\build-launcher.ps1 -Version 1.21.9       # 指定版本
#   .\scripts\build-launcher.ps1 -DeployToGame         # 编完顺手放到游戏根目录，本机试跑用
#
# 依赖（版本与哈希锁在 tools\ahk2exe.lock.json，仓库里不存二进制）：
#   Ahk2Exe.exe        ← github.com/AutoHotkey/Ahk2Exe/releases（1.1.37.02a2）
#   AutoHotkey64.exe   ← github.com/AutoHotkey/AutoHotkey/releases（v2.0.33，作 base，exe = base + 脚本）
#
# 缺了按 lock 里的固定 URL 下到 out\ahk2exe 并校验 sha256；本机装过但版本不是锁定的那一版，
# 会被跳过改用缓存，不让「装了什么就用什么」把版本漂移带进发布包。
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

# ── 依赖：Ahk2Exe 与 AHK v2 base，版本从 tools\ahk2exe.lock.json 来 ──────────
$lockPath = Join-Path $root 'tools\ahk2exe.lock.json'
$lock = Get-Content -LiteralPath $lockPath -Raw | ConvertFrom-Json

function Test-Pinned {
    param([string]$Path, [long]$Size, [string]$Sha256)
    if (-not (Test-Path -LiteralPath $Path)) { return $false }
    if ($Size -gt 0 -and (Get-Item -LiteralPath $Path).Length -ne $Size) { return $false }
    return ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -eq $Sha256.ToUpperInvariant())
}

function Resolve-Pinned {
    param([string]$Key, [string]$Label, [string]$Override, [string[]]$LocalCandidates)
    $p = $lock.$Key
    $dest = if ($Key -eq 'ahk') { Join-Path $cache 'v2' } else { $cache }
    $exe = Join-Path $dest $p.exeRelPath

    if ($Override) {
        if (-not (Test-Pinned $Override $p.exeSize $p.exeSha256)) {
            throw "$Label 与锁定版本不符（期望 $($p.version)，sha256 $($p.exeSha256)）：$Override"
        }
        return (Resolve-Path -LiteralPath $Override).Path
    }

    # 本机装过且恰好是锁定版本才用；装的是别的版本就跳过，免得「锁了等于没锁」
    foreach ($cand in $LocalCandidates) {
        if (Test-Pinned $cand $p.exeSize $p.exeSha256) { return $cand }
    }
    if (Test-Pinned $exe $p.exeSize $p.exeSha256) { return $exe }

    New-Item -ItemType Directory -Path $dest -Force | Out-Null
    $zip = Join-Path $cache ("$Key.zip")
    $ProgressPreference = 'SilentlyContinue'
    # 必须走 Write-Host：裸字符串会进函数输出流，把返回的 exe 路径拼成「提示 + 路径」
    Write-Host "没找到 $Label $($p.version)，按 lock 下载 $($p.url)"
    Invoke-WebRequest $p.url -OutFile $zip -TimeoutSec 180
    if (-not (Test-Pinned $zip $p.zipSize $p.zipSha256)) {
        Remove-Item -LiteralPath $zip -Force -ErrorAction SilentlyContinue
        throw "下载的 $Label 校验失败（期望 sha256 $($p.zipSha256)）"
    }
    # 先解到临时目录，校验通过后只把需要的那一个 exe 搬进缓存：
    # AHK 便携包解压出来十几个文件、十几 MB，而编译只用到 base 这一个二进制；
    # 缓存目录要进 GitHub Actions（out\ahk2exe），没必要把整包和 zip 一起存。
    $stage = Join-Path $cache "_stage_$Key"
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
    Expand-Archive -LiteralPath $zip -DestinationPath $stage -Force
    # 上游两个包的内部层级不一样，递归找同名的那个 exe，再按大小 + sha256 认人
    $leaf = Split-Path $p.exeRelPath -Leaf
    $staged = Get-ChildItem -LiteralPath $stage -Recurse -File -Filter $leaf -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $staged -or -not (Test-Pinned $staged.FullName $p.exeSize $p.exeSha256)) {
        throw "$Label 解压后找不到校验通过的 $leaf（期望 sha256 $($p.exeSha256)）"
    }
    Copy-Item -LiteralPath $staged.FullName -Destination $exe -Force
    Remove-Item -LiteralPath $stage -Recurse -Force
    Remove-Item -LiteralPath $zip -Force
    if (-not (Test-Pinned $exe $p.exeSize $p.exeSha256)) {
        throw "$Label 落地后校验失败：$exe（期望 sha256 $($p.exeSha256)）"
    }
    return $exe
}

$Ahk2Exe = Resolve-Pinned -Key 'ahk2exe' -Label 'Ahk2Exe' -Override $Ahk2Exe -LocalCandidates @(
    "$env:LOCALAPPDATA\Programs\AutoHotkey\Compiler\Ahk2Exe.exe",
    'C:\Program Files\AutoHotkey\Compiler\Ahk2Exe.exe'
)
$Base = Resolve-Pinned -Key 'ahk' -Label 'AutoHotkey v2 base' -Override $Base -LocalCandidates @(
    "$env:LOCALAPPDATA\Programs\AutoHotkey\v2\AutoHotkey64.exe",
    'C:\Program Files\AutoHotkey\v2\AutoHotkey64.exe'
)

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
