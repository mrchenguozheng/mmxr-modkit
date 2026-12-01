# 导出 Assembly-CSharp.dll 的类型与成员清单，供逆向和 mod 定位使用
# 用法: pwsh -File .\export-metadata.ps1 [-Dll <路径>] [-OutDir <目录>]

param(
    [string]$Dll    = 'C:\My\steamapps\common\Metal Max Xeno Reborn\METAL MAX Xeno Reborn_Data\Managed\Assembly-CSharp.dll',
    [string]$OutDir = 'C:\My\Modding Projects\Metal Max Xeno Reborn Modding\docs'
)

Add-Type -AssemblyName System.Reflection.Metadata

if (-not (Test-Path -LiteralPath $Dll)) { throw "找不到程序集: $Dll" }
if (-not (Test-Path -LiteralPath $OutDir)) { New-Item -ItemType Directory -Path $OutDir | Out-Null }

$stream = [IO.File]::OpenRead($Dll)
$pe     = [System.Reflection.PortableExecutable.PEReader]::new($stream)
$md     = [System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)

$typeLines   = [System.Collections.Generic.List[string]]::new()
$memberLines = [System.Collections.Generic.List[string]]::new()
$nsCount     = @{}
$total       = 0
$totalMethods = 0
$totalFields  = 0

$typeLines.Add("namespace`ttype`tmethods`tfields")

foreach ($h in $md.TypeDefinitions) {
    $td = $md.GetTypeDefinition($h)
    $ns = $md.GetString($td.Namespace)
    $nm = $md.GetString($td.Name)

    $methods = @()
    foreach ($mh in $td.GetMethods()) { $methods += $md.GetString($md.GetMethodDefinition($mh).Name) }
    $fields  = @()
    foreach ($fh in $td.GetFields())  { $fields  += $md.GetString($md.GetFieldDefinition($fh).Name) }

    $typeLines.Add(('{0}`t{1}`t{2}`t{3}' -f $ns, $nm, $methods.Count, $fields.Count))
    foreach ($m in $methods) { $memberLines.Add("$ns`t$nm`tM`t$m") }
    foreach ($f in $fields)  { $memberLines.Add("$ns`t$nm`tF`t$f") }

    if (-not $nsCount.ContainsKey($ns)) { $nsCount[$ns] = 0 }
    $nsCount[$ns]++

    $total++
    $totalMethods += $methods.Count
    $totalFields  += $fields.Count
}

$memberLines.Insert(0, "namespace`ttype`tkind`tmember")

$typesFile   = Join-Path $OutDir 'assembly-types.txt'
$membersFile = Join-Path $OutDir 'assembly-members.txt'
$typeLines   | Out-File -LiteralPath $typesFile   -Encoding utf8
$memberLines | Out-File -LiteralPath $membersFile -Encoding utf8

Write-Output "类型 $total 个，方法 $totalMethods 个，字段 $totalFields 个"
Write-Output "已写出: $typesFile"
Write-Output "已写出: $membersFile"
Write-Output "== 命名空间 Top 15 =="
$nsCount.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First 15 |
    ForEach-Object { '{0,5}  {1}' -f $_.Value, $(if ($_.Key) { $_.Key } else { '(全局)' }) }

$pe.Dispose()
$stream.Dispose()
