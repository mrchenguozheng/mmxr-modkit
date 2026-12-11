# 仅插件包：给已经自己装好 BepInEx 的人，也给 Nexus 上传用。
# 只含 BepInEx\plugins 下的 dll + 配置 + 文档，**不含** winhttp.dll、BepInEx\core、启动器 exe。
# 带运行时的整包由 pack.ps1 出；两条线互不影响，清单同源（plugins.json，kind -ne dev）。
#
#   .\scripts\pack-plugins-only.ps1                      # 版本取 Directory.Build.props
#   .\scripts\pack-plugins-only.ps1 -Version 1.21.65 -SkipDeploy
param(
    [string]$Version,
    [switch]$SkipDeploy,
    [string]$PluginsSource
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$game = 'C:\My\steamapps\common\Metal Max Xeno Reborn'
$plugins = if ($PluginsSource) { (Resolve-Path -LiteralPath $PluginsSource).Path } else { Join-Path $game 'BepInEx\plugins' }
$dist = Join-Path $root 'dist'
$docDir = Join-Path $root 'docs\release'

if (-not $Version) {
    $Version = (Select-Xml -Path (Join-Path $root 'Directory.Build.props') -XPath '//MxxrVersion').Node.InnerText.Trim()
}

# ── 0. 前提：二进制必须来自 tag 那一次提交 ──
# 不要求 HEAD 正好停在 tag 上（打完 tag 补个打包脚本很正常），但部署件的指纹 sha
# 必须等于 tag v<Version> 的提交，否则包里的 dll 和源码对不上。
$tagSha = (& git -C $root rev-parse --short "v$Version" 2>$null)
if (-not $tagSha) { throw "没有 tag v$Version，包无法回溯到源码。" }
$dirty = (& git -C $root status --porcelain)
if ($dirty) { throw ("工作区有未提交改动，包会和 tag 对不上：`n" + (($dirty | Select-Object -First 8) -join "`n")) }
"前提 OK：tag v$Version → $($tagSha.Trim())，工作区干净"

# ── 1. 清单：plugins.json 里非 dev 的投放名 ──
$manifest = Get-Content -LiteralPath (Join-Path $root 'plugins.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$parts = @($manifest.plugins | Where-Object { $_.kind -ne 'dev' } | ForEach-Object { $_.deploy })
if ($parts.Count -ne 26) { throw "清单里正式件是 $($parts.Count) 个，预期 26 个" }

if (-not $SkipDeploy) {
    $fp = (Get-Item -LiteralPath (Join-Path $plugins 'MMXR.Shared.dll')).VersionInfo.ProductVersion
    $fpSha = ($fp -split '\+')[-1]
    if ($fp -notlike "$Version+*") { throw "已部署件是 $fp，不是 $Version：先跑 deploy.ps1 -Version $Version" }
    if ($fpSha -ne $tagSha.Trim()) { throw "已部署件来自 $fpSha，tag v$Version 是 $($tagSha.Trim())：二进制和源码对不上，先重新部署" }
    "取件来源：$plugins（指纹 $fp）"
}

# ── 2. 暂存目录 ──
$stage = Join-Path $dist "MMXR-Modkit-$Version-plugins-only"
if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
$stagePlugins = Join-Path $stage 'BepInEx\plugins'
$stageConfig = Join-Path $stage 'BepInEx\config'
New-Item -ItemType Directory -Path $stagePlugins -Force | Out-Null
New-Item -ItemType Directory -Path $stageConfig -Force | Out-Null

foreach ($n in $parts) {
    $src = Join-Path $plugins $n
    if (-not (Test-Path -LiteralPath $src)) { throw "缺件：$n（先跑 deploy.ps1 -Version $Version）" }
    Copy-Item -LiteralPath $src -Destination (Join-Path $stagePlugins $n) -Force
}
$stagedDlls = @(Get-ChildItem -LiteralPath $stagePlugins -Filter *.dll)
if ($stagedDlls.Count -ne 26) { throw "暂存目录里是 $($stagedDlls.Count) 个 dll，预期 26 个" }
$badVer = @($stagedDlls | Where-Object { $_.VersionInfo.ProductVersion -ne "$Version+$($tagSha.Trim())" })
if ($badVer) { throw ("这些 dll 版本不是 $Version ：" + (($badVer | ForEach-Object { "$($_.Name) $($_.VersionInfo.ProductVersion)" }) -join '，')) }
"插件 OK：26 个 dll，全部 $Version+$($tagSha.Trim())"

# ── 3. 配置（我们自己的数据，不含第三方二进制）──
foreach ($cfg in @('mmxr_overrides.txt', 'mmxr_keys_defaults.txt')) {
    $src = Join-Path $docDir $cfg
    if (-not (Test-Path -LiteralPath $src)) { throw "缺配置：$cfg" }
    Copy-Item -LiteralPath $src -Destination (Join-Path $stageConfig $cfg) -Force
}
$ov = Get-Content -LiteralPath (Join-Path $stageConfig 'mmxr_overrides.txt') -Raw
$ovRows = @($ov -split "`n" | Where-Object { $_.Trim() -and -not $_.TrimStart().StartsWith('#') })
if ($ovRows.Count -ne 470) { throw "覆盖表是 $($ovRows.Count) 条，预期 470 条" }
"配置 OK：mmxr_overrides.txt（470 条）+ mmxr_keys_defaults.txt"

# ── 4. 文档 ──
Copy-Item -LiteralPath (Join-Path $docDir 'README.en.md') -Destination (Join-Path $stage 'README.md') -Force
Copy-Item -LiteralPath (Join-Path $docDir 'README.zh-CN.md') -Destination (Join-Path $stage 'README.zh-CN.md') -Force
Copy-Item -LiteralPath (Join-Path $docDir 'LICENSE') -Destination (Join-Path $stage 'LICENSE') -Force
Copy-Item -LiteralPath (Join-Path $docDir 'THIRD-PARTY-NOTICES.plugins-only.txt') -Destination (Join-Path $stage 'THIRD-PARTY-NOTICES.txt') -Force

# 启动器源码：随包给的是能读懂、能自己重编的那份，版本占位符换成当前版
$ahkSrc = Join-Path $root 'scripts\MMXR-Launcher.ahk'
if (-not (Test-Path -LiteralPath $ahkSrc)) { throw '缺启动器源码 scripts\MMXR-Launcher.ahk' }
$ahkText = (Get-Content -LiteralPath $ahkSrc -Raw -Encoding UTF8).Replace('@MMXR_VERSION@', $Version)
if ($ahkText -match '@MMXR_VERSION@') { throw '启动器源码里还留着版本占位符' }
Set-Content -LiteralPath (Join-Path $stage 'MMXR-Launcher.ahk') -Value $ahkText -Encoding UTF8 -NoNewline

# 仅插件包的开头加一段放置说明：Nexus 上这份是主文件，玩家看到的第一屏就得知道要先有 BepInEx
$readme = Join-Path $stage 'README.md'
$head = @"
> **This archive contains the plugins only.** No BepInEx, no UnityDoorstop injector, no compiled launcher.
> Install BepInEx 5.4.23.x (x64 / Mono) first — built and tested against 5.4.23.6 — unpack this
> archive over the game root, and the DLLs land in ``BepInEx\plugins``.
> The keyboard/mouse forwarding launcher is included as plain AutoHotkey v2 source
> (``MMXR-Launcher.ahk``, same code the shipped EXE is built from); no compiled EXE here.
> Where the README below says ``MMXR Launcher.exe`` sits in the package root, it does not: run or
> compile the .ahk, or take the prebuilt EXE from the GitHub release.

"@ + "`r`n"
Set-Content -LiteralPath $readme -Value ($head + (Get-Content -LiteralPath $readme -Raw)) -Encoding UTF8 -NoNewline
"文档 OK：README.md（含仅插件说明）/ README.zh-CN.md / LICENSE / THIRD-PARTY-NOTICES.txt / MMXR-Launcher.ahk"

# ── 5. 边界断言：不许混进运行时与可执行文件 ──
$leak = @(Get-ChildItem -LiteralPath $stage -Recurse -File |
    Where-Object { $_.Extension -in @('.exe', '.dll.tmp', '.ini') -or $_.Name -in @('winhttp.dll', 'version.dll', '.doorstop_version') })
if ($leak) { throw ("仅插件包里出现了不该有的文件：" + (($leak | ForEach-Object { $_.FullName.Substring($stage.Length + 1) }) -join '，')) }
if (Test-Path -LiteralPath (Join-Path $stage 'BepInEx\core')) { throw '仅插件包里出现了 BepInEx\core' }
"边界 OK：无 winhttp.dll / core / 编译后的 exe / .ini"

# ── 6. 出包 ──
$zip = Join-Path $dist "MMXR-Modkit-$Version-plugins-only.zip"
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -CompressionLevel Optimal
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLower()
Set-Content -LiteralPath "$zip.sha256" -Value "$hash  MMXR-Modkit-$Version-plugins-only.zip" -Encoding ASCII -NoNewline
$bytes = (Get-Item -LiteralPath $zip).Length

""
"包：$zip"
"大小：$bytes B"
"SHA-256：$hash"
"包内：BepInEx\plugins（26 dll）+ BepInEx\config（2 份 txt）+ 4 份文档 + 启动器 ahk 源码"