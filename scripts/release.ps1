# 一条命令发版：改批次号 → 生成常量 → 生成文档版本串 → 守卫 → 全量编译 → 提交 → 打 tag → 推送。
#
# 唯一事实源是 Directory.Build.props 的 <MxxrVersion>；这个脚本只改这一处，其余全部生成/校验。
#
# 用法：
#   .\scripts\release.ps1 -Version 1.21.11              # 完整发版并推送 tag（触发出包 CI）
#   .\scripts\release.ps1 -Version 1.21.11 -NoPush      # 只做到本地提交 + 打 tag
#   .\scripts\release.ps1 -Version 1.21.11 -SkipBuild   # 跳过本机全量编译（CI 会编）
#
# 前置：CHANGELOG.md 里先写好「## <版本>」条目，并已提交；工作区必须干净。
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [switch]$NoPush,
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "版本号要 x.y.z，收到：$Version" }
$tag = "v$Version"

# 0) 前置检查
$dirty = git status --porcelain
if ($dirty) { throw "工作区不干净，先提交或清理：`n$dirty" }
$branch = (git rev-parse --abbrev-ref HEAD).Trim()
if ($branch -ne 'main') { throw "当前分支是 $branch，发版只在 main 上做" }
$chg = Get-Content -LiteralPath 'CHANGELOG.md' -Raw
if ($chg -notmatch "(?m)^## $([regex]::Escape($Version))\b") {
    throw "CHANGELOG.md 里还没有「## $Version」条目，先写好并提交再发版"
}
if (git tag -l $tag) { throw "$tag 已存在（本地），先删掉或换版本号" }

# 1) 改批次号（只这一处）
$props = Join-Path $root 'Directory.Build.props'
$raw = Get-Content -LiteralPath $props -Raw
$new = [regex]::Replace($raw, '(<MxxrVersion[^>]*>)[^<]+(</MxxrVersion>)', "`${1}$Version`${2}")
if ($new -eq $raw) { throw '没改到 <MxxrVersion>，检查 Directory.Build.props' }
Set-Content -LiteralPath $props -Value $new -NoNewline
"批次号 → $Version"

# 2) 生成 MxVersion.g.cs 与文档里的版本串
& python tools\mxxr.py gen-version
if ($LASTEXITCODE -ne 0) { throw 'gen-version 失败' }
& python tools\mxxr.py gen-docs
if ($LASTEXITCODE -ne 0) { throw 'gen-docs 失败' }

# 3) 守卫（G7 会校验 csproj 没再写 <Version>、特性全走 MxVersion.Value）
& python tools\mxxr.py guard
if ($LASTEXITCODE -ne 0) { throw '守卫不过，停止发版' }

# 4) 本机全量编译（CI 会再编一遍，这里先拦住编译错误）
if (-not $SkipBuild) {
    $core = Join-Path $root 'ext\bepinex\BepInEx\core'
    if (-not (Test-Path -LiteralPath (Join-Path $core 'BepInEx.dll'))) {
        throw "缺 $core\BepInEx.dll；解压 BepInEx 5.4.23.2 到 ext\bepinex，或加 -SkipBuild"
    }
    $manifest = Get-Content -LiteralPath 'plugins.json' -Raw -Encoding UTF8 | ConvertFrom-Json
    $fail = @()
    foreach ($p in $manifest.plugins) {
        $pj = "src\$($p.dir)\$($p.dir).csproj"
        $log = & dotnet build $pj -c Release -v q -nologo "-p:BepInExCore=$core" 2>&1
        if ($LASTEXITCODE -ne 0) {
            "### $($p.dir)"
            $log | Select-Object -Last 8 | Out-Host
            $fail += $p.dir
        }
    }
    if ($fail.Count -gt 0) { throw "编译失败 $($fail.Count) 个：$($fail -join '、')" }
    "全量编译通过"
}

# 5) 提交、打 tag、推送
git add -A
git commit -m "release: v$Version"
if ($LASTEXITCODE -ne 0) { throw '提交失败' }
git tag $tag
if ($LASTEXITCODE -ne 0) { throw '打 tag 失败' }
"已提交并打 tag：$tag"

if (-not $NoPush) {
    git push origin main
    if ($LASTEXITCODE -ne 0) { throw '推送 main 失败' }
    git push origin $tag
    if ($LASTEXITCODE -ne 0) { throw "推送 $tag 失败" }
    "已推送，CI 会按 tag 出完整 zip 并建 draft Release"
}
else {
    "NoPush：本地 $tag 已就绪，手动 push 后再触发 CI"
}
