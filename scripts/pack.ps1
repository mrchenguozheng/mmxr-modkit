# 发布包打包：本机模式下只从"已验证的部署目录"取件，不重新拼一份自己的 bin 产物。
# 这样「发布包 = verify.ps1 验过的那批 dll」，不会出现包里的二进制和自检过的不是同一份。
#
# 本机（默认）：HEAD 必须已经打了 tag v<Version>，且工作区干净。
#   git tag -a v1.19.0 -m "..."
#   .\scripts\pack.ps1 -Version 1.19.0                # 停游戏 → 部署（含三道守卫）→ 取件 → 校验 → 出 zip
#   .\scripts\pack.ps1 -Version 1.19.0 -SkipDeploy    # 用当前 plugins 目录已有的件（已自行 verify 过）
#
# CI（没有游戏安装）：dll 取编译产物，运行时取解压好的 BepInEx 官方包，tag 与工作区检查交给 workflow。
#   .\scripts\pack.ps1 -Version 1.19.0 -SkipDeploy -PluginsSource dist\plugins `
#       -RuntimeRoot ext\bepinex -SourceCommit <短 sha>
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [switch]$SkipDeploy,
    # CI 用：没有游戏安装，dll 直接取编译产物，运行时取解压好的 BepInEx 官方包
    [string]$PluginsSource,
    [string]$RuntimeRoot,
    # CI 用：以该 commit 作构建指纹基准，tag 与工作区检查交给 workflow
    [string]$SourceCommit,
    # 另外出一个独立包：只含 BootSkip.dll（不背 MMXR.Shared），给"只要跳 Logo"的人用
    [switch]$Standalone
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$game = 'C:\My\steamapps\common\Metal Max Xeno Reborn'
$plugins = if ($PluginsSource) { (Resolve-Path -LiteralPath $PluginsSource).Path } else { Join-Path $game 'BepInEx\plugins' }
$rt = if ($RuntimeRoot) { (Resolve-Path -LiteralPath $RuntimeRoot).Path } else { $game }
$dist = Join-Path $root 'dist'
$docDir = Join-Path $root 'docs\release'

# 正式包清单来自 plugins.json（唯一事实源）：shared + core 的投放名，顺序同清单。
# 开发件（kind=dev，DEV_ 前缀）不在其中——它们靠 127.0.0.1 通道控制游戏，不该出现在别人的机器上。
$manifest = Get-Content -LiteralPath (Join-Path $root 'plugins.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$parts = @($manifest.plugins | Where-Object { $_.kind -ne 'dev' } | ForEach-Object { $_.deploy })

# ── 0. 发布前提：tag 与工作区状态 ───────────────────────────────────────────
if ($SourceCommit) {
    # CI：commit 由 workflow 的 tag 事件保证，指纹用同一个短 sha
    $sha = $SourceCommit.Trim()
    "发布前提 OK：CI 构建，指纹基准 $sha（tag 与工作区由 workflow 校验）"
}
else {
    $sha = (& git -C $root rev-parse --short HEAD).Trim()
    $tag = (& git -C $root describe --tags --exact-match HEAD 2>$null)
    if (-not $tag) {
        throw "HEAD（$sha）没有精确 tag。先 git tag -a v$Version -m `"MMXR $Version`"，否则发布包无法回溯到源码。"
    }
    if ($tag.Trim() -ne "v$Version") {
        throw "tag 不匹配：HEAD 上是 $($tag.Trim())，本次要打 $Version。"
    }
    $dirty = (& git -C $root status --porcelain)
    if ($dirty) {
        throw ("工作区有未提交改动，发布包会和 tag 对不上：`n" + (($dirty | Select-Object -First 8) -join "`n"))
    }
    "发布前提 OK：tag $($tag.Trim())，HEAD $sha，工作区干净"
}

# ── 1. 部署（部署脚本自带三道守卫 + 构建指纹），或直接使用已验证的现有件 ──
if (-not $SkipDeploy) {
    Get-Process | Where-Object { $_.Path -like '*Metal Max Xeno Reborn*' } | Stop-Process -Force -ErrorAction SilentlyContinue
    & (Join-Path $root 'scripts\deploy.ps1') -Version $Version
}

# ── 2. 取件到 dist\MMXR-<ver>\BepInEx\plugins（只拷白名单） ───────────────
$stage = Join-Path $dist "MMXR-Modkit-$Version"
if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
$stagePlugins = Join-Path $stage 'BepInEx\plugins'
New-Item -ItemType Directory -Path $stagePlugins -Force | Out-Null

foreach ($n in $parts) {
    $src = Join-Path $plugins $n
    if (-not (Test-Path -LiteralPath $src)) { throw "部署目录缺件：$n（先跑 deploy.ps1 -Version $Version）" }
    Copy-Item -LiteralPath $src -Destination (Join-Path $stagePlugins $n) -Force
}
"取件完成：$($parts.Count) 个 dll"

# ── 2.5 运行时：BepInEx + UnityDoorstop（LGPL-2.1，随包分发；补丁号只认 versions.json） ──
# 玩家拿到 zip 解压到游戏根目录就能跑，不用先自己装 BepInEx。
# 只取 dll，core 里的 .xml 文档不带；doorstop_config.ini 另行生成——
# 本机那份的 target_assembly 写死了 Steam 绝对路径、还开着 debug_enabled，
# 直接拷出去，别人装到别的盘就是启动即崩。
# ignore_disable_switch 必须是 true：注入成功后 Doorstop 会往进程环境写
# DOORSTOP_DISABLE=TRUE，凡是继承过这个环境的宿主（启动器、资源管理器、
# 某些 shell）再拉起游戏就会被整条禁用，表现为「插件全灭但 AHK 转发还在」。
$proxy = @('version.dll', 'winhttp.dll') | Where-Object { Test-Path -LiteralPath (Join-Path $rt $_) } | Select-Object -First 1
if (-not $proxy) { throw "运行时根没有注入代理（version.dll / winhttp.dll）：$rt" }
Copy-Item -LiteralPath (Join-Path $rt $proxy) -Destination (Join-Path $stage $proxy) -Force
# Doorstop 版本跟着运行时走：不同 BepInEx 包带不同 Doorstop，写死会在换包时对不上。
$doorVersion = if (Test-Path -LiteralPath (Join-Path $rt '.doorstop_version')) {
    (Get-Content -LiteralPath (Join-Path $rt '.doorstop_version') -Raw).Trim()
} else { throw "运行时根没有 .doorstop_version：$rt" }
if ($doorVersion -notmatch '^\d+\.\d+\.\d+$') { throw "Doorstop 版本格式不对：$doorVersion" }

# 运行时实际版本必须等于 versions.json：这是唯一事实源，别处不许再抄补丁号
$facts = Get-Content -LiteralPath (Join-Path $root 'versions.json') -Raw | ConvertFrom-Json
$coreDllVersion = (Get-Item -LiteralPath (Join-Path $rt 'BepInEx\core\BepInEx.dll')).VersionInfo.ProductVersion
if ($coreDllVersion -notlike "$($facts.bepinex)*") {
    throw "运行时 BepInEx 是 $coreDllVersion，versions.json 写的是 $($facts.bepinex)：先把运行时换成同一版，或改 versions.json"
}
if ($doorVersion -ne $facts.doorstop) {
    throw "运行时 Doorstop 是 $doorVersion，versions.json 写的是 $($facts.doorstop)：两者要一致"
}
"运行时版本对齐 versions.json：BepInEx $($facts.bepinex) / Doorstop $($facts.doorstop)"
Set-Content -LiteralPath (Join-Path $stage '.doorstop_version') -Value $doorVersion -NoNewline -Encoding ASCII

$coreSrc = Join-Path $rt 'BepInEx\core'
$coreDst = Join-Path $stage 'BepInEx\core'
New-Item -ItemType Directory -Path $coreDst -Force | Out-Null
$coreDlls = @(Get-ChildItem -LiteralPath $coreSrc -Filter '*.dll' -File)
foreach ($f in $coreDlls) { Copy-Item -LiteralPath $f.FullName -Destination (Join-Path $coreDst $f.Name) -Force }
if ($coreDlls.Count -lt 12) { throw "BepInEx core 只取到 $($coreDlls.Count) 个 dll，不像完整运行时" }

$ini = @'
[General]
enabled = true
target_assembly=BepInEx\core\BepInEx.Preloader.dll
redirect_output_log = false
ignore_disable_switch = true

[UnityMono]
dll_search_path_override =
debug_enabled = false
debug_address = 127.0.0.1:10000
debug_suspend = false
'@
Set-Content -LiteralPath (Join-Path $stage 'doorstop_config.ini') -Value $ini -Encoding UTF8
$iniText = Get-Content -LiteralPath (Join-Path $stage 'doorstop_config.ini') -Raw
if ($iniText.Contains('C:\') -or $iniText.Contains('steamapps')) { throw 'doorstop_config.ini 里出现本机绝对路径' }
if ($iniText -notmatch 'target_assembly=BepInEx\\core\\BepInEx\.Preloader\.dll') { throw 'doorstop_config.ini 的 target_assembly 不是相对路径' }
if ($iniText -match 'debug_enabled = true') { throw 'doorstop_config.ini 还开着 debug_enabled' }
if ($iniText -notmatch 'ignore_disable_switch = true') { throw 'doorstop_config.ini 的 ignore_disable_switch 不是 true，会被 DOORSTOP_DISABLE 整条禁用注入' }
"运行时 OK：$proxy + .doorstop_version + core $($coreDlls.Count) 个 dll + 干净的 doorstop_config.ini"

# ── 3. 校验（任一失败即中止，不产出 zip） ────────────────────────────────
$files = Get-ChildItem -LiteralPath $stagePlugins -Filter '*.dll' -File
if ($files.Count -ne $parts.Count) {
    throw "包内 dll 数 $($files.Count) != $($parts.Count)：$((($files | ForEach-Object { $_.Name }) -join '、'))"
}
foreach ($f in $files) {
    if ($f.Name -like 'DEV_*') { throw "开发件混进发布包：$($f.Name)" }
    if ($f.Length -lt 1024) { throw "文件过小，可能是空壳：$($f.Name)" }
}
"校验 OK：$($files.Count) 个 dll，无 DEV_ 前缀件"

# 3.1 构建指纹必须对得上本次 tag：ProductVersion 形如 1.19.0+<sha>
$badStamp = @()
foreach ($n in $parts) {
    $vi = (Get-Item -LiteralPath (Join-Path $stagePlugins $n)).VersionInfo
    $pv = $vi.ProductVersion
    if (-not $pv -or $pv -notmatch ('^' + [regex]::Escape($Version) + '\+' + [regex]::Escape($sha) + '$')) {
        $badStamp += "$n -> '$pv'"
    }
}
if ($badStamp.Count -gt 0) {
    throw ("构建指纹不符（手编 dll 或旧构建混入）：`n" + ($badStamp -join "`n"))
}
"校验 OK：$($parts.Count) 个 dll 的构建指纹均为 $Version+$sha"

# 3.2 二进制里不许出现本机敏感路径 / bridge 通道 / 开发件痕迹（UTF-16 字符串常量也要扫）
# 说明：每个 dll 的 CodeView 记录会带编译期 PDB 路径（形如 C:\My\Modding Projects\<仓库>\obj\...），
# 那是 .NET SDK 的正常产物、不含用户目录，所以只放行仓库根，其余个人目录/游戏目录一律拦。
$forbidden = @('C:\Users\', 'C:\My\steamapps', 'DEV_AgentBridge', 'bridge\cmd.txt', 'bridge\out.txt')
$hits = @()
foreach ($n in $parts) {
    $bytes = [IO.File]::ReadAllBytes((Join-Path $stagePlugins $n))
    $ascii = [Text.Encoding]::ASCII.GetString($bytes)
    $utf16 = [Text.Encoding]::Unicode.GetString($bytes)
    foreach ($p in $forbidden) {
        if ($ascii.Contains($p) -or $utf16.Contains($p)) { $hits += "$n 含「$p」" }
    }
}
if ($hits.Count -gt 0) {
    throw ("发布包里出现本机路径/开发件痕迹：`n" + ($hits -join "`n"))
}
"校验 OK：无本机路径、无 bridge 通道、无开发件引用"

# ── 4. 文档随包走 ─────────────────────────────────────────────────────────
Copy-Item -LiteralPath (Join-Path $docDir 'README.en.md') -Destination (Join-Path $stage 'README.md') -Force
Copy-Item -LiteralPath (Join-Path $docDir 'README.zh-CN.md') -Destination (Join-Path $stage 'README.zh-CN.md') -Force
Copy-Item -LiteralPath (Join-Path $docDir 'LICENSE') -Destination (Join-Path $stage 'LICENSE') -Force
Copy-Item -LiteralPath (Join-Path $docDir 'THIRD-PARTY-NOTICES.txt') -Destination (Join-Path $stage 'THIRD-PARTY-NOTICES.txt') -Force
"文档 OK：README.md / README.zh-CN.md / LICENSE / THIRD-PARTY-NOTICES.txt"

# ── 4.2 启动器：exe 放包根，玩家解压后双击它进游戏（顺带接管鼠标键） ──────
# 没编过就先编一份；版本资源与本次 tag 对齐，路径/开发件痕迹同样扫一遍。
$launcher = Join-Path $dist 'MMXR Launcher.exe'
if (-not (Test-Path -LiteralPath $launcher)) {
    & (Join-Path $root 'scripts\build-launcher.ps1') -Version $Version
}
if (-not (Test-Path -LiteralPath $launcher)) { throw '启动器没编出来：dist\MMXR Launcher.exe' }
$lvi = (Get-Item -LiteralPath $launcher).VersionInfo
if ($lvi.FileVersion -ne "$Version.0") {
    throw "启动器版本资源是 $($lvi.FileVersion)，本次要发 $Version（重跑 scripts\build-launcher.ps1）"
}
$lbytes = [IO.File]::ReadAllBytes($launcher)
$lascii = [Text.Encoding]::ASCII.GetString($lbytes)
$lutf16 = [Text.Encoding]::Unicode.GetString($lbytes)
foreach ($p in $forbidden) {
    if ($lascii.Contains($p) -or $lutf16.Contains($p)) { throw "启动器里含「$p」" }
}
Copy-Item -LiteralPath $launcher -Destination (Join-Path $stage 'MMXR Launcher.exe') -Force
"启动器 OK：MMXR Launcher.exe（$([math]::Round((Get-Item -LiteralPath $launcher).Length / 1KB)) KB，$($lvi.FileVersion)）"

# 4.3 同时带未编译的 .ahk：装了 AHK v2 的人可以直接跑（AHK 编译产物常被当壳，exe 被拦时这个是退路），
#     也能自己核对/改键位。版本占位同样替换。
$ahkSrc = Join-Path $root 'scripts\MMXR-Launcher.ahk'
$ahkText = (Get-Content -LiteralPath $ahkSrc -Raw) -replace '@MMXR_VERSION@', $Version
Set-Content -LiteralPath (Join-Path $stage 'MMXR-Launcher.ahk') -Value $ahkText -Encoding UTF8
"启动器源码 OK：MMXR-Launcher.ahk（AHK v2，未编译，$Version）"

# 4.1 平衡覆盖 ← 随包带一份默认配置（MasterOverrides 启动时读 BepInEx\config\mmxr_overrides.txt）
$stageConfig = Join-Path $stage 'BepInEx\config'
New-Item -ItemType Directory -Path $stageConfig -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $docDir 'mmxr_overrides.txt') -Destination (Join-Path $stageConfig 'mmxr_overrides.txt') -Force
$ovText = Get-Content -LiteralPath (Join-Path $stageConfig 'mmxr_overrides.txt') -Raw
$ovRules = @($ovText -split "`n" | Where-Object { $_.Trim() -ne '' -and -not $_.Trim().StartsWith('#') } | ForEach-Object { $_.Trim() })
if ($ovRules.Count -ne 470) { throw "平衡覆盖规则应为 470 条，实际 $($ovRules.Count) 条" }
$ovBad = @($ovRules | Where-Object {
    $_ -notmatch '^itemVehicleWeapon\|_itemId\|VWID_.+\|_(accuracy|magazine|weight|defence|defenceMax|price)\|.+$'
})
if ($ovBad.Count -gt 0) { throw ("平衡覆盖规则格式不对：`n" + (($ovBad | Select-Object -First 3) -join "`n")) }
$ovPlus6 = @($ovRules | Where-Object { $_ -match '^\|?\s*itemVehicleWeapon.*_accuracy\|\+6' }).Count
if ($ovPlus6 -gt 0) { throw "命中 +6 那组没有随包，不该出现在发布配置里" }
$ovGroups = [ordered]@{
    '迎击命中率' = @($ovRules | Where-Object { $_ -match '^itemVehicleWeapon\|_itemId\|VWID_.+\|_accuracy\|[0-9]+$' }).Count
    '迎击无限弹' = @($ovRules | Where-Object { $_ -match '\|_magazine\|0$' }).Count
    '迎击减重×0.6' = @($ovRules | Where-Object { $_ -match '\|_weight\|\*0\.6$' }).Count
    '迎击耐久' = @($ovRules | Where-Object { $_ -match '\|_defence(Max)?\|[0-9]+$' }).Count
    'SE 减重×0.55' = @($ovRules | Where-Object { $_ -match '\|_weight\|\*0\.55$' }).Count
    'SE 弹仓绝对值' = @($ovRules | Where-Object { $_ -match '^itemVehicleWeapon\|_itemId\|VWID_.+\|_magazine\|[1-9][0-9]*$' }).Count
    'SE 价格绝对值' = @($ovRules | Where-Object { $_ -match '^itemVehicleWeapon\|_itemId\|VWID_.+\|_price\|[0-9]+$' }).Count
}
$ovExpect = @(0, 9, 9, 18, 141, 141, 152)
$ovNow = @($ovGroups.Values)
for ($i = 0; $i -lt $ovExpect.Count; $i++) {
    if ($ovNow[$i] -ne $ovExpect[$i]) { throw "平衡覆盖分段数量不对：$(@($ovGroups.Keys)[$i]) 应为 $($ovExpect[$i])，实际 $($ovNow[$i])" }
}
if ($ovText.Contains('C:\Users') -or $ovText.Contains('steamapps')) { throw '平衡覆盖文件里出现本机路径' }
"配置 OK：BepInEx\config\mmxr_overrides.txt（470 条；命中0/弹0-9/减重9/耐久18/SE减重141/SE弹仓141/SE价格152）"

# 4.4 原版键位快照 ← F1 面板顶部那块按键图的数据源
#     KeyHints 只认 BepInEx\config\mmxr_keys_defaults.txt，文件不在就整块不画。
#     这份快照原来只由开发件 AgentBridge 生成，发布包里没人写，玩家按 F1 看到的是空面板。
$keysSrc = Join-Path $docDir 'mmxr_keys_defaults.txt'
if (-not (Test-Path -LiteralPath $keysSrc)) { throw "缺默认键位快照：$keysSrc（进游戏让 AgentBridge 生成一份再拷过来）" }
Copy-Item -LiteralPath $keysSrc -Destination (Join-Path $stageConfig 'mmxr_keys_defaults.txt') -Force
$keysText = Get-Content -LiteralPath (Join-Path $stageConfig 'mmxr_keys_defaults.txt') -Raw
$keysRows = @($keysText -split "`n" | Where-Object { $_.Trim() -ne '' -and -not $_.Trim().StartsWith('#') })
if ($keysRows.Count -lt 60) { throw "默认键位快照行数不对：$($keysRows.Count) 条，至少应有 60 条" }
foreach ($need in @('name=Move Vertical key=W', 'name=Interact', 'name=Turret Rotate L')) {
    if (-not $keysText.Contains($need)) { throw "默认键位快照缺关键绑定：$need" }
}
if ($keysText.Contains('C:\Users') -or $keysText.Contains('steamapps')) { throw '默认键位快照里出现本机路径' }
"配置 OK：BepInEx\config\mmxr_keys_defaults.txt（$($keysRows.Count) 条绑定，F1 面板键位图用）"

# ── 5. 出 zip + 校验和 ────────────────────────────────────────────────────
$zip = Join-Path $dist "MMXR-Modkit-$Version.zip"
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -CompressionLevel Optimal
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLower()
$size = [math]::Round((Get-Item -LiteralPath $zip).Length / 1MB, 2)
Set-Content -LiteralPath (Join-Path $dist "MMXR-Modkit-$Version.sha256") -Value "$hash  MMXR-Modkit-$Version.zip" -NoNewline

""
"发布包：dist\MMXR-Modkit-$Version.zip（$size MB）"
"SHA256：$hash"
"包内结构："
Get-ChildItem -LiteralPath $stage -Name | ForEach-Object { "  $_" }
"          BepInEx\plugins\  ($($files.Count) 个 dll)"
"下一步：Nexus 上传 zip（描述贴 docs\release\NEXUS.bbcode.txt，短描述见 NEXUS.md）；GitHub Release 附件 zip + sha256。"

# ── 6. 独立包：BootSkip（单 dll，不背共享库） ────────────────────────────
# 唯一一个能真正单飞的插件：csproj 不引 MMXR.Shared、源码不调 Mx API，
# 装不装主包互不影响（同 guid 同文件，README 里写明二选一）。
if ($Standalone) {
    $bstage = Join-Path $dist "MMXR-Modkit-BootSkip-$Version"
    if (Test-Path -LiteralPath $bstage) { Remove-Item -LiteralPath $bstage -Recurse -Force }
    $bsPlugins = Join-Path $bstage 'BepInEx\plugins'
    New-Item -ItemType Directory -Path $bsPlugins -Force | Out-Null

    Copy-Item -LiteralPath (Join-Path $stagePlugins 'BootSkip.dll') -Destination (Join-Path $bsPlugins 'BootSkip.dll') -Force

    # 校验：恰好一个 dll，且不能把共享库拖进来
    $bsFiles = Get-ChildItem -LiteralPath $bsPlugins -Filter '*.dll' -File
    if ($bsFiles.Count -ne 1 -or $bsFiles[0].Name -ne 'BootSkip.dll') {
        throw "独立包内容不对：应为且仅为 BootSkip.dll，实际 $(($bsFiles | ForEach-Object { $_.Name }) -join '、')"
    }
    $vi = (Get-Item -LiteralPath (Join-Path $bsPlugins 'BootSkip.dll')).VersionInfo
    if (-not $vi.ProductVersion -or $vi.ProductVersion -notmatch ('^' + [regex]::Escape($Version) + '\+' + [regex]::Escape($sha) + '$')) {
        throw "独立包构建指纹不符：$($vi.ProductVersion)，预期 $Version+$sha"
    }
    $bytes = [IO.File]::ReadAllBytes((Join-Path $bsPlugins 'BootSkip.dll'))
    $ascii = [Text.Encoding]::ASCII.GetString($bytes)
    $utf16 = [Text.Encoding]::Unicode.GetString($bytes)
    foreach ($p in $forbidden) {
        if ($ascii.Contains($p) -or $utf16.Contains($p)) { throw "独立包 BootSkip.dll 含「$p」" }
    }
    if ($ascii.Contains('MMXR.Shared') -or $utf16.Contains('MMXR.Shared')) {
        throw '独立包引用了 MMXR.Shared，说明 BootSkip 已经不是零依赖件了'
    }
    "独立包校验 OK：单 dll、指纹 $Version+$sha、不依赖 MMXR.Shared"

    Copy-Item -LiteralPath (Join-Path $docDir 'BOOTSKIP-README.en.md') -Destination (Join-Path $bstage 'README.md') -Force
    Copy-Item -LiteralPath (Join-Path $docDir 'BOOTSKIP-README.zh-CN.md') -Destination (Join-Path $bstage 'README.zh-CN.md') -Force
    Copy-Item -LiteralPath (Join-Path $docDir 'LICENSE') -Destination (Join-Path $bstage 'LICENSE') -Force

    $bzip = Join-Path $dist "MMXR-Modkit-BootSkip-$Version.zip"
    if (Test-Path -LiteralPath $bzip) { Remove-Item -LiteralPath $bzip -Force }
    Compress-Archive -Path (Join-Path $bstage '*') -DestinationPath $bzip -CompressionLevel Optimal
    $bhash = (Get-FileHash -LiteralPath $bzip -Algorithm SHA256).Hash.ToLower()
    Set-Content -LiteralPath (Join-Path $dist "MMXR-Modkit-BootSkip-$Version.sha256") -Value "$bhash  MMXR-Modkit-BootSkip-$Version.zip" -NoNewline

    ""
    "独立包：dist\MMXR-Modkit-BootSkip-$Version.zip（$([math]::Round((Get-Item -LiteralPath $bzip).Length / 1KB, 1)) KB）"
    "SHA256：$bhash"
    "包内：BepInEx\plugins\BootSkip.dll + README.md / README.zh-CN.md / LICENSE"
    "下一步：Nexus 单独开一个 mod 页（文案 docs\release\BOOTSKIP-NEXUS.md）。"
}
