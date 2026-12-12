# 查原版行为先读 out\game-code\Assembly-CSharp.decompiled.cs（见 AGENTS.md「查代码的标准路径」），
# 本脚本只在源码缺失、或需要看类型是否存在/嵌套结构时用。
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
