param(
    [Parameter(Mandatory=$true)][string]$Asm,
    [Parameter(Mandatory=$true)][string]$Type,
    [string]$Method = '',
    [string]$Cecil = 'C:\My\steamapps\common\Metal Max Xeno Reborn\BepInEx\core\Mono.Cecil.dll'
)
# 打印某个类型的全部（或指定）方法 IL，含操作数
# 查原版行为先读 out\game-code\Assembly-CSharp.decompiled.cs（见 AGENTS.md「查代码的标准路径」），
# 本脚本只用于源码看不出来的细节：迭代器/协程状态机、编译器内联、泛型实例化、真伪分支的 IL 级差异。

Add-Type -Path $Cecil
$asmDef = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($Asm)

function FindType([Mono.Cecil.TypeDefinition]$t, [string]$full) {
    if ($t.FullName -eq $full) { return $t }
    foreach ($nt in $t.NestedTypes) {
        $r = FindType $nt $full
        if ($r) { return $r }
    }
    return $null
}

$td = $null
foreach ($t in $asmDef.MainModule.Types) { $c = FindType $t $Type; if ($c) { $td = $c; break } }
if (-not $td) { "type not found: $Type"; $asmDef.Dispose(); exit 1 }

foreach ($m in $td.Methods) {
    if ($Method -ne '' -and $m.Name -ne $Method) { continue }
    "--- $($td.FullName)::$($m.Name)($( ($m.Parameters | ForEach-Object { $_.ParameterType.Name }) -join ', ' )) ---"
    if (-not $m.HasBody) { "  (no body)"; continue }
    foreach ($i in $m.Body.Instructions) {
        $opnd = ''
        if ($i.Operand -ne $null) {
            if ($i.Operand -is [string]) { $opnd = '"' + $i.Operand + '"' }
            else { $opnd = $i.Operand.ToString() }
        }
        "  IL_{0:x4}  {1,-12} {2}" -f $i.Offset, $i.OpCode.Name, $opnd
    }
    ""
}
$asmDef.Dispose()
