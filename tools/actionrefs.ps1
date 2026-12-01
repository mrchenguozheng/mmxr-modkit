param(
    [Parameter(Mandatory=$true)][string[]]$Asm,
    [Parameter(Mandatory=$true)][string[]]$Names,
    [string]$Cecil = 'C:\My\steamapps\common\Metal Max Xeno Reborn\BepInEx\core\Mono.Cecil.dll'
)
# 统计每个 action 名在程序集里被 ldstr 引用的位置（谁在消费它）

Add-Type -Path $Cecil
$map = @{}
foreach ($n in $Names) { $map[$n] = New-Object System.Collections.ArrayList }

$intCalls = New-Object System.Collections.ArrayList

foreach ($path in $Asm) {
    $asmDef = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($path)
    $short = [IO.Path]::GetFileName($path)

    $script:walk = {
        param([Mono.Cecil.TypeDefinition]$t)
        foreach ($m in $t.Methods) {
            if (-not $m.HasBody) { continue }
            foreach ($i in $m.Body.Instructions) {
                if ($i.OpCode.Name -eq 'ldstr') {
                    $s = [string]$i.Operand
                    if ($map.ContainsKey($s)) {
                        [void]$map[$s].Add(('{0}  {1}::{2}' -f $short, $t.FullName, $m.Name))
                    }
                }
                elseif ($i.OpCode.Name -eq 'call' -or $i.OpCode.Name -eq 'callvirt') {
                    $mr = $i.Operand
                    if ($mr -and $mr.Name -match '^Get(Negative)?(Button|ButtonDown|Axis|AxisRaw|ButtonUp)$' -and $mr.Parameters.Count -eq 1 -and $mr.Parameters[0].ParameterType.FullName -eq 'System.Int32') {
                        [void]$intCalls.Add(('{0}  {1}::{2}  -> {3}(int)' -f $short, $t.FullName, $m.Name, $mr.Name))
                    }
                }
            }
        }
        foreach ($nt in $t.NestedTypes) { & $script:walk $nt }
    }

    foreach ($t in $asmDef.MainModule.Types) { & $script:walk $t }
    $asmDef.Dispose()
}

"=== action 引用统计 ==="
foreach ($n in $Names) {
    $c = $map[$n].Count
    $who = if ($c -eq 0) { '(无任何代码引用)' } else { ($map[$n] | Select-Object -Unique) -join ' ; ' }
    '{0,-24} {1,3} 处  {2}' -f $n, $c, $who
}

"`n=== 以 int 形式调用输入接口的位置（若有，需另查 action id） ==="
if ($intCalls.Count -eq 0) { '(无)' } else { $intCalls | Select-Object -Unique }
