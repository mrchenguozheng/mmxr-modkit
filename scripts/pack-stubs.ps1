# 把 refs\managed 的签名桩打成发布资源 dist\refs-stubs.zip，并写 refs\stubs.zip.sha256。
#
# 桩不进仓库之后，这个 zip 就是桩的唯一分发形态：本地新克隆、CI、以及将来要复现构建的人
# 都从 Release 上取它。zip 用固定时间戳和排序生成，同样的桩打出来哈希不变，便于核对。
#
# 用法：.\scripts\pack-stubs.ps1
#       .\scripts\pack-stubs.ps1 -Out 'D:\tmp\refs-stubs.zip'
param(
    [string]$Out
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$stubDir = Join-Path $root 'refs\managed'
if (-not (Test-Path -LiteralPath $stubDir)) { throw "桩目录不存在：$stubDir（先跑 tools\gen-stubs.ps1）" }

$dlls = @(Get-ChildItem -LiteralPath $stubDir -Filter '*.dll' -File | Sort-Object Name)
if ($dlls.Count -eq 0) { throw "桩目录里没有 dll：$stubDir" }
if (-not $Out) {
    $Out = Join-Path $root 'dist\refs-stubs.zip'
    $outDir = Split-Path -Parent $Out
    if (-not (Test-Path -LiteralPath $outDir)) { New-Item -ItemType Directory -Path $outDir | Out-Null }
}
if (Test-Path -LiteralPath $Out) { Remove-Item -LiteralPath $Out -Force }

Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [System.IO.Compression.ZipFile]::Open($Out, 'Create')
try {
    # 固定时间戳（zip 的时间戳下限是 1980-01-01）：同样的输入打出同样的字节
    $stamp = [datetimeoffset]::new([datetime]'2000-01-01T00:00:00Z')
    foreach ($d in $dlls) {
        $entry = $zip.CreateEntry($d.Name, [System.IO.Compression.CompressionLevel]::Optimal)
        $entry.LastWriteTime = $stamp
        $dst = $entry.Open()
        try {
            $src = [System.IO.File]::OpenRead($d.FullName)
            try { $src.CopyTo($dst) } finally { $src.Dispose() }
        }
        finally { $dst.Dispose() }
    }
}
finally { $zip.Dispose() }

$hash = (Get-FileHash -LiteralPath $Out -Algorithm SHA256).Hash.ToLower()
$len = (Get-Item -LiteralPath $Out).Length
$hashFile = Join-Path $root 'refs\stubs.zip.sha256'
$lines = @(
    '# refs-stubs.zip 的 sha256（由 scripts\pack-stubs.ps1 生成，勿手改）'
    "# 生成时间: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"
    "# 内容: refs\managed 下 $($dlls.Count) 个签名桩，$len 字节"
    "$hash  refs-stubs.zip"
)
Set-Content -LiteralPath $hashFile -Value ($lines -join "`n") -Encoding UTF8 -NoNewline:$false

"桩包：{0}（{1:N0} 字节，{2} 个桩）" -f $Out, $len, $dlls.Count
"sha256：$hash"
"哈希已写入 refs\stubs.zip.sha256"
"上传（需 gh 或网页操作，tag refs-v1）："
"  gh release create refs-v1 '$Out' --title 'Compile-time stubs' --notes 'BepInEx 编译期签名桩，供 CI 与无游戏机器复现构建。'"