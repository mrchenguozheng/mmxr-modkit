param(
    [Parameter(Mandatory=$true)][string[]]$Asm,
    [string]$Cecil = 'C:\My\steamapps\common\Metal Max Xeno Reborn\BepInEx\core\Mono.Cecil.dll'
)
# 找出所有“读输入”的调用点，并把参数来源还原成 action 名（ldstr 或 ldsfld 常量字段）

Add-Type -Path $Cecil
$out = New-Object System.Collections.ArrayList

foreach ($path in $Asm) {
    $asmDef = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($path)
    $short = [IO.Path]::GetFileName($path)
    $mod = $asmDef.MainModule

    $script:walk = {
        param([Mono.Cecil.TypeDefinition]$t)
        foreach ($m in $t.Methods) {
            if (-not $m.HasBody) { continue }
            $ins = $m.Body.Instructions
            for ($k = 0; $k -lt $ins.Count; $k++) {
                $i = $ins[$k]
                if ($i.OpCode.Name -ne 'call' -and $i.OpCode.Name -ne 'callvirt') { continue }
                $mr = $i.Operand
                if (-not $mr) { continue }
                $decl = $mr.DeclaringType.FullName
                $nm = $mr.Name
                # 只看带单个 String 参数的输入读取
                if ($mr.Parameters.Count -ne 1) { continue }
                if ($mr.Parameters[0].ParameterType.FullName -ne 'System.String') { continue }
                if ($nm -notmatch '^(GetButton|GetButtonDown|GetButtonUp|GetNegativeButton|GetNegativeButtonDown|GetAxis|GetAxisRaw|GetAnyButtonDown)$') { continue }
                if ($decl -ne 'Input' -and $decl -ne 'Rewired.Player') { continue }

                # 往前找参数来源
                $src = '(?)'
                for ($b = $k - 1; $b -ge 0 -and $b -ge $k - 3; $b--) {
                    $p = $ins[$b]
                    if ($p.OpCode.Name -eq 'ldstr') { $src = [string]$p.Operand; break }
                    if ($p.OpCode.Name -eq 'ldsfld') {
                        $f = $p.Operand
                        # 尝试取常量字段的初始值（static readonly string 由 cctor 赋值，取不到就打印字段名）
                        $src = '<field> ' + $f.DeclaringType.FullName + '::' + $f.Name
                        break
                    }
                }
                [void]$out.Add(('{0}|{1}|{2}::{3}|{4}|{5}' -f $src, $nm, $t.FullName, $m.Name, $decl, $short))
            }
        }
        foreach ($nt in $t.NestedTypes) { & $script:walk $nt }
    }

    foreach ($t in $mod.Types) { & $script:walk $t }
    $asmDef.Dispose()
}

# 去掉 Rewired 自带示例/UI 模块的噪声
$noise = 'Rewired\.Demos|Rewired\.Integration|Rewired\.UI\.ControlMapper|Rewired\.UnityUI'
$real = $out | Where-Object { $_ -notmatch ('\|[^|]*\|' + $noise) }

"=== 游戏代码实际读取的输入名（去重，排除 Rewired 示例） ==="
$real | ForEach-Object { $p = $_.Split('|'); $p[0] } | Sort-Object -Unique | ForEach-Object { $_ }
"`n=== 明细 ==="
$real | Sort-Object | ForEach-Object { $_ }
