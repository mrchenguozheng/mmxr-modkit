# 把签名桩取到 refs\managed。
#
# 桩是 PE（只是没有实现），不适合躺在源码树里——仓库和源码包都会被打上
# 「含可执行文件」的标签，公开分发时解释成本很高。所以桩改成发布资源：
# 打包由 scripts\pack-stubs.ps1 产出 dist\refs-stubs.zip，挂到 refs-v1 这个 tag 上；
# 本地新克隆和 CI 都跑本脚本把它拉回来，落盘前逐件核对 refs\MANIFEST.txt 的哈希。
#
# 用法：.\scripts\fetch-stubs.ps1                       # 从 Release 下
#       .\scripts\fetch-stubs.ps1 -ZipPath dist\refs-stubs.zip   # 从本地 zip 装（首次发布前用）
param(
    [string]$Repo = 'mrchenguozheng/mmxr-modkit',
    [string]$Tag = 'refs-v1',
    [string]$ZipPath,
    [string]$Dest,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $Dest) { $Dest = Join-Path $root 'refs\managed' }

$hashFile = Join-Path $root 'refs\stubs.zip.sha256'
if (-not (Test-Path -LiteralPath $hashFile)) { throw "缺桩包哈希：$hashFile（跑 scripts\pack-stubs.ps1 生成）" }
$want = (Get-Content -LiteralPath $hashFile | Where-Object { $_ -notmatch '^\s*#' -and $_.Trim() } | Select-Object -First 1).Split()[0].ToLower()
if ($want -notmatch '^[0-9a-f]{64}$') { throw "refs\stubs.zip.sha256 里没有 sha256" }

if ((Test-Path -LiteralPath $Dest) -and -not $Force) {
    $have = @(Get-ChildItem -LiteralPath $Dest -Filter '*.dll').Count
    if ($have -gt 0) { "桩已存在（$have 个），跳过下载；要重装加 -Force" ; return }
}

$tmp = Join-Path ([IO.Path]::GetTempPath()) ("mmxr-stubs-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null
try {
    if ($ZipPath) {
        $zip = (Resolve-Path -LiteralPath $ZipPath).Path
        "使用本地桩包：$zip"
    }
    else {
        $zip = Join-Path $tmp 'refs-stubs.zip'
        $url = "https://github.com/$Repo/releases/download/$Tag/refs-stubs.zip"
        "下载：$url"
        # 直链取，不碰 api.github.com：未认证 API 的配额是按共享出口 IP 算的
        Invoke-WebRequest -Uri $url -OutFile $zip -UseBasicParsing
        "<{0}> {1:N0} 字节" -f $Tag, (Get-Item -LiteralPath $zip).Length
    }

    $got = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLower()
    if ($got -ne $want) { throw "桩包哈希不符：期望 $want，实际 $got" }

    Expand-Archive -LiteralPath $zip -DestinationPath $tmp -Force
    if (-not (Test-Path -LiteralPath $Dest)) { New-Item -ItemType Directory -Path $Dest | Out-Null }
    $dlls = @(Get-ChildItem -LiteralPath $tmp -Filter '*.dll' -File)
    if ($dlls.Count -eq 0) { throw "桩包里没有 dll" }
    foreach ($d in $dlls) { Copy-Item -LiteralPath $d.FullName -Destination (Join-Path $Dest $d.Name) -Force }
    "落盘 {0} 个桩 -> {1}" -f $dlls.Count, $Dest
}
finally {
    Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
}

# 落盘后的复核：哈希与 IL 两道
& (Join-Path $PSScriptRoot 'check-stubs.ps1') -StubDir $Dest