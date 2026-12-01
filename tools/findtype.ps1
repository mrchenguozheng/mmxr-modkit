param(
    [Parameter(Mandatory=$true)][string]$Asm,
    [Parameter(Mandatory=$true)][string]$Pattern,
    [string]$Cecil = 'C:\My\steamapps\common\Metal Max Xeno Reborn\BepInEx\core\Mono.Cecil.dll'
)
Add-Type -Path $Cecil
$asmDef = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($Asm)
function Walk([Mono.Cecil.TypeDefinition]$t) {
    if ($t.FullName -match $Pattern) { $t.FullName }
    foreach ($nt in $t.NestedTypes) { Walk $nt }
}
foreach ($t in $asmDef.MainModule.Types) { Walk $t }
$asmDef.Dispose()
