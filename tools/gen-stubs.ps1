# 重新生成 refs\managed（公开仓库用的签名桩）。
#
# 背景：插件编译期必须看到 Assembly-CSharp 与各 Unity 模块，那些是游戏本体的私有程序集，
# 不能进仓库。这里把本地游戏安装里的副本剥成「只含签名」的引用程序集——方法体全部替换成
# `ldnull; throw`，私有成员删掉——产物不含任何实现，只能当编译期引用用。
#
# 何时需要重跑：游戏本体更新、或新增插件引用了新的 Unity 模块。其余时候产物直接复用。
# 用法：.\tools\gen-stubs.ps1            # 全量重建
#       .\tools\gen-stubs.ps1 -GameDir 'D:\Steam\steamapps\common\Metal Max Xeno Reborn'
param(
    [string]$GameDir = 'C:\My\steamapps\common\Metal Max Xeno Reborn'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$managed = Join-Path $GameDir 'METAL MAX Xeno Reborn_Data\Managed'
if (-not (Test-Path -LiteralPath $managed)) { throw "找不到游戏程序集目录：$managed" }

$stubDir = Join-Path $root 'refs\managed'
if (-not (Test-Path -LiteralPath $stubDir)) { New-Item -ItemType Directory -Path $stubDir | Out-Null }

# 清单直接从各 csproj 的 $(GameManaged) 引用收集，避免再造一份手写列表
$names = [System.Collections.Generic.SortedSet[string]]::new()
foreach ($csproj in (Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.csproj' -Recurse)) {
    $xml = [xml](Get-Content -LiteralPath $csproj.FullName -Raw)
    foreach ($r in $xml.Project.ItemGroup.Reference) {
        if ($r.HintPath -and $r.HintPath -match '\$\(GameManaged\)') {
            [void]$names.Add((Split-Path ($r.HintPath -replace '\\', '/') -Leaf))
        }
    }
}
if ($names.Count -eq 0) { throw '没有从 csproj 里收集到任何 $(GameManaged) 引用' }
"需要桩的程序集：$($names.Count) 个"

# 按引用清单编译工具
& dotnet build (Join-Path $root 'tools\StubGen\StubGen.csproj') -c Release -v quiet --nologo
if ($LASTEXITCODE -ne 0) { throw 'StubGen 编译失败' }
$exe = Join-Path $root 'tools\StubGen\bin\Release\StubGen.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw "找不到 $exe" }

# Unity.Postprocessing.Runtime 的自定义特性构造会让 Cecil 写回失败，单独用 --strip-attributes 处理
$special = @('Unity.Postprocessing.Runtime.dll')
$plain = @($names | Where-Object { $special -notcontains $_ })

& $exe $managed $stubDir ($plain -join ';')
if ($LASTEXITCODE -ne 0) { throw 'StubGen 生成失败（见上）' }
foreach ($n in $special) {
    & $exe $managed $stubDir $n --strip-attributes
    if ($LASTEXITCODE -ne 0) { throw "StubGen 生成失败：$n" }
}

# 清单：记录源文件与桩各自的 sha256，证明桩对应哪份游戏安装，且不含实现
$lines = @(
    '# refs\managed 内容清单（由 tools\gen-stubs.ps1 生成，勿手改）'
    "# 生成时间: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"
    '# 生成工具: tools\StubGen（Mono.Cecil 0.11.6）'
    "# 源目录: $managed"
    '# 桩内容: 仅类型/成员签名；方法体全部替换为 ldnull; throw；私有成员已删'
    '# 用途: 公开仓库与 CI 的编译期引用，不可运行'
    ''
)
foreach ($n in ($names + $special | Select-Object -Unique | Sort-Object)) {
    $src = Join-Path $managed $n
    $dst = Join-Path $stubDir $n
    if (-not (Test-Path -LiteralPath $dst)) { throw "缺桩：$n" }
    $sh = (Get-FileHash -LiteralPath $src -Algorithm SHA256).Hash.ToLower()
    $dh = (Get-FileHash -LiteralPath $dst -Algorithm SHA256).Hash.ToLower()
    $lines += ('{0,-40} src={1} {2,10}  stub={3} {4,9}' -f $n, $sh, (Get-Item $src).Length, $dh, (Get-Item $dst).Length)
}
$manifestPath = Join-Path $root 'refs\MANIFEST.txt'
Set-Content -LiteralPath $manifestPath -Value ($lines -join "`r`n") -Encoding UTF8

$stubs = Get-ChildItem -LiteralPath $stubDir -Filter '*.dll'
"完成：{0} 个桩，{1:N0} 字节；清单 -> refs\MANIFEST.txt" -f $stubs.Count, ($stubs | Measure-Object Length -Sum).Sum

# 桩不入库，所以生成完必须重新打包：dist\refs-stubs.zip + refs\stubs.zip.sha256。
# 发版资源要跟着换（refs-v1 tag 上的 refs-stubs.zip），否则 CI 取到的还是旧桩。
& (Join-Path $PSScriptRoot '..\scripts\pack-stubs.ps1')
"下一步：把 dist\refs-stubs.zip 传到 refs-v1 的发布资源上（或新建该 tag）"
