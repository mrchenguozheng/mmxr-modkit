# 清理游戏根目录下的 Doorstop 注入日志。
#
# 为什么要清：Doorstop 4.x 每注入一次就往游戏根目录写一个 doorstop_<十六进制>.log，
# 文件名是开机毫秒数，且既不做轮转也不做保留上限；反复重启（尤其是启动中途被杀、重试）
# 会让数量涨得很快——本机 4 天就攒了 950 多份、约 1.8 MB。文件只是注入过程记录，
# 删除不影响 BepInEx 与任何插件的加载，下次启动会照常生成新的。
#
# 用法（脚本放在 BepInEx\plugins 下，会自动认 上两级 = 游戏根目录）：
#   .\clean-doorstop-logs.ps1                 # 删 1 天前的，但无论如何保留最新 20 份
#   .\clean-doorstop-logs.ps1 -KeepDays 0     # 只留最新 20 份
#   .\clean-doorstop-logs.ps1 -KeepDays 7 -KeepNew 50
#   .\clean-doorstop-logs.ps1 -WhatIf         # 只看会删哪些，不动手
#   .\clean-doorstop-logs.ps1 -GameDir 'D:\Games\METAL MAX Xeno Reborn'

param(
    [string]$GameDir = '',
    [int]$KeepDays = 1,
    [int]$KeepNew = 20,
    [switch]$WhatIf,
    [switch]$Quiet
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrEmpty($GameDir)) {
    if (-not $PSScriptRoot) {
        throw '无法推断游戏目录，请用 -GameDir 指定。'
    }
    # ...\BepInEx\plugins -> ...\BepInEx -> 游戏根目录
    $GameDir = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
}

if (-not (Test-Path -LiteralPath $GameDir)) {
    throw "游戏目录不存在：$GameDir"
}

$logs = Get-ChildItem -LiteralPath $GameDir -Filter 'doorstop_*.log' -File -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending

if (-not $logs) {
    if (-not $Quiet) { "没有 doorstop 日志：$GameDir" }
    return
}

# 最新 $KeepNew 份永远保留（给排障留样本），其余按天数淘汰
$protect = @()
if ($KeepNew -gt 0) {
    $protect = @($logs | Select-Object -First $KeepNew | ForEach-Object { $_.FullName })
}

$cutoff = (Get-Date).AddDays(-[math]::Max(0, $KeepDays))
$victims = @($logs | Where-Object {
    $_.LastWriteTime -lt $cutoff -and ($protect -notcontains $_.FullName)
})

$bytes = ($victims | Measure-Object Length -Sum).Sum
if (-not $bytes) { $bytes = 0 }

if ($WhatIf) {
    "会删除 $($victims.Count) 份 / $([math]::Round($bytes / 1KB, 1)) KB，保留 $($logs.Count - $victims.Count) 份"
    $victims | Select-Object -First 5 | ForEach-Object { "  预览：" + $_.Name }
    return
}

foreach ($v in $victims) {
    Remove-Item -LiteralPath $v.FullName -Force -ErrorAction SilentlyContinue
}

$left = @(Get-ChildItem -LiteralPath $GameDir -Filter 'doorstop_*.log' -File -ErrorAction SilentlyContinue)
if (-not $Quiet) {
    "已删除 $($victims.Count) 份 / $([math]::Round($bytes / 1KB, 1)) KB；现存 $($left.Count) 份"
}
