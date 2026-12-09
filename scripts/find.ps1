param([Parameter(Mandatory = $true)][string]$Q)
# 一次搜三处：游戏反编译、插件源码、文档。定位代码先跑这个，别逐类 ilspycmd。
$ErrorActionPreference = 'Continue'
$root = 'C:\My\Modding Projects\Metal Max Xeno Reborn Modding'
$game = Join-Path $root 'out\game-code\Assembly-CSharp.decompiled.cs'

function Show($title, $items, $limit) {
    Write-Output ("### " + $title)
    if (-not $items) { Write-Output "  (无)"; return }
    $items | Select-Object -First $limit | ForEach-Object {
        $p = $_.Path.Replace($root + '\', '')
        Write-Output ("  " + $p + ":" + $_.LineNumber + "  " + $_.Line.Trim())
    }
}

if (Test-Path $game) {
    Show "游戏代码" (Select-String -Path $game -Pattern $Q) 25
} else {
    Write-Output "### 游戏代码"
    Write-Output "  (缺 out\game-code\Assembly-CSharp.decompiled.cs，见 AGENTS.md「查代码的标准路径」)"
}

$srcFiles = Get-ChildItem (Join-Path $root 'src') -Recurse -Filter '*.cs' -File
Show "插件源码" (Select-String -Path $srcFiles.FullName -Pattern $Q) 25

$docFiles = Get-ChildItem (Join-Path $root 'docs') -Filter '*.md' -File
Show "文档" (Select-String -Path $docFiles.FullName -Pattern $Q) 15
