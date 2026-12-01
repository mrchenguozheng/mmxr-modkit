# 带 MOD 启动 Metal Max Xeno Reborn
# 从 Steam 库点"开始游戏"时 doorstop 不生效（BepInEx 不注入），必须走这条路径。

$root = 'C:\My\steamapps\common\Metal Max Xeno Reborn'
$exe  = Join-Path $root 'METAL MAX Xeno Reborn.exe'

if (-not (Test-Path -LiteralPath $exe)) {
    Write-Host "找不到游戏：$exe" -ForegroundColor Red
    exit 1
}

Get-Process -Name 'METAL MAX Xeno Reborn' -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2

$env:SteamAppId  = '1637230'
$env:SteamGameId = '1637230'

Start-Process -FilePath $exe -WorkingDirectory $root
