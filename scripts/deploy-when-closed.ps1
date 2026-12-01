param([Parameter(Mandatory = $true)][string]$Version)
# 游戏运行时 dll 被映射，deploy 会因文件锁失败；这里等进程退出后再部署。
# 游戏若被重新启动，就继续等到下一次退出再试，最多等 40 分钟。

$ErrorActionPreference = 'Stop'
$root = 'C:\My\Modding Projects\Metal Max Xeno Reborn Modding'
$deadline = (Get-Date).AddMinutes(40)

function Get-GameProcesses {
    Get-Process | Where-Object { $_.Path -like '*Metal Max Xeno Reborn*' }
}

while ((Get-Date) -lt $deadline) {
    if (Get-GameProcesses) {
        Start-Sleep -Seconds 15
        continue
    }
    Start-Sleep -Seconds 3
    try {
        & (Join-Path $root 'scripts\deploy.ps1') -Version $Version 2>&1 |
            Tee-Object -FilePath (Join-Path $root 'out\deploy-when-closed.log') -Append
        Write-Host "部署完成 $Version"
        exit 0
    }
    catch {
        Start-Sleep -Seconds 8
    }
}
Write-Host '超时未部署'
exit 1
