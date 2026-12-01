param(
    [Parameter(Mandatory=$true)][string]$Asm,
    [Parameter(Mandatory=$true)][string[]]$Needles,
    [string]$Cecil = 'C:\My\steamapps\common\Metal Max Xeno Reborn\BepInEx\core\Mono.Cecil.dll'
)
# 扫程序集里所有 ldstr（以及 ldc.i4 常量附近的栈效果不做），打印命中字符串的所在方法

Add-Type -Path $Cecil
$asmDef = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($Asm)

$hits = New-Object System.Collections.ArrayList

function Walk([Mono.Cecil.TypeDefinition]$t) {
    foreach ($m in $t.Methods) {
        if (-not $m.HasBody) { continue }
        foreach ($i in $m.Body.Instructions) {
            $op = $i.OpCode.Name
            if ($op -ne 'ldstr') { continue }
            $s = [string]$i.Operand
            foreach ($n in $Needles) {
                if ($s -eq $n) {
                    [void]$hits.Add(('{0}::{1}  @IL_{2:x4}  [{3}]' -f $t.FullName, $m.Name, $i.Offset, $s))
                }
            }
        }
    }
    foreach ($nt in $t.NestedTypes) { Walk $nt }
}

foreach ($t in $asmDef.MainModule.Types) { Walk $t }

"=== $([IO.Path]::GetFileName($Asm)) : $($hits.Count) hit(s) ==="
$hits | ForEach-Object { $_ }
$asmDef.Dispose()
