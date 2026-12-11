# 校验 refs\managed 的签名桩：与 refs\MANIFEST.txt 的哈希一致，且不含任何方法体实现。
#
# CI 与本地共用。桩不进仓库（见 .gitignore），唯一的事实源是 MANIFEST.txt：
# 它同时记了「游戏原件的哈希」和「桩的哈希」，所以既能核对桩属于哪份游戏安装，
# 也能证明桩本身没有被替换。
#
# 用法：.\scripts\check-stubs.ps1
#       .\scripts\check-stubs.ps1 -StubDir refs\managed -SkipIl   # 只核哈希，不读 IL
param(
    [string]$StubDir,
    [switch]$SkipIl
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $StubDir) { $StubDir = Join-Path $root 'refs\managed' }
if (-not (Test-Path -LiteralPath $StubDir)) { throw "桩目录不存在：$StubDir" }

$manifestPath = Join-Path $root 'refs\MANIFEST.txt'
if (-not (Test-Path -LiteralPath $manifestPath)) { throw "缺清单：$manifestPath" }

# 行格式：<name>  src=<sha256> <len>  stub=<sha256> <len>
$re = '^(?<name>\S+)\s+src=(?<src>[0-9a-fA-F]{64})\s+(?<srclen>\d+)\s+stub=(?<stub>[0-9a-fA-F]{64})\s+(?<stublen>\d+)\s*$'
$rows = @()
foreach ($line in (Get-Content -LiteralPath $manifestPath)) {
    if ($line -match $re) {
        $rows += [pscustomobject]@{
            Name    = $Matches.name
            Stub    = $Matches.stub.ToLower()
            StubLen = [long]$Matches.stublen
        }
    }
}
if ($rows.Count -eq 0) { throw "清单里没有可解析的条目：$manifestPath" }

$bad = @()
foreach ($r in $rows) {
    $p = Join-Path $StubDir $r.Name
    if (-not (Test-Path -LiteralPath $p)) { $bad += "$($r.Name) 缺失"; continue }
    $len = (Get-Item -LiteralPath $p).Length
    if ($len -ne $r.StubLen) { $bad += "$($r.Name) 体积 $len ≠ 清单 $($r.StubLen)"; continue }
    $h = (Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLower()
    if ($h -ne $r.Stub) { $bad += "$($r.Name) 哈希不符（清单 $($r.Stub.Substring(0,16))…，实际 $($h.Substring(0,16))…）" }
}

# 清单之外的 dll 一律视为异常：多出来的文件没有哈希可核，等于绕过校验
$extra = @(Get-ChildItem -LiteralPath $StubDir -Filter '*.dll' |
    Where-Object { $rows.Name -notcontains $_.Name } | ForEach-Object { $_.Name })
foreach ($e in $extra) { $bad += "$e 不在清单里" }

if ($bad.Count -gt 0) {
    $bad | ForEach-Object { "  - $_" }
    throw "桩与清单不符，$($bad.Count) 处"
}
"{0} 个桩与 refs\MANIFEST.txt 一致" -f $rows.Count

if ($SkipIl) { return }

# 哈希只能证明「文件没变」，不能证明「文件里没有实现」——真正的判据在 IL 上
Push-Location $root
try {
    & dotnet run --project 'tools\StubGen' -c Release -- verify $StubDir
    if ($LASTEXITCODE -ne 0) { throw "StubGen verify 失败：桩里存在方法体实现" }
}
finally { Pop-Location }