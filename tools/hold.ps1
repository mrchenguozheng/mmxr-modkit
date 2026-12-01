param(
  [Parameter(Mandatory=$true)][string]$Key,
  [int]$HoldMs = 0,
  [int]$Times = 1,
  [int]$DelayMs = 120
)

# 通过 PostMessage 给 METAL MAX Xeno Reborn 的 Unity 窗口直投按键。
# 用法：.\tools\hold.ps1 W -HoldMs 1500     按住 W 1.5 秒
#      .\tools\hold.ps1 D -Times 2          点两下 D

Add-Type -Namespace Win32 -Name Key -MemberDefinition @'
[DllImport("user32.dll", CharSet=CharSet.Unicode)]
public static extern IntPtr FindWindow(string cls, string win);
[DllImport("user32.dll")]
public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
'@

$h = [Win32.Key]::FindWindow('UnityWndClass', 'METAL MAX Xeno Reborn')
if ($h -eq [IntPtr]::Zero) { Write-Output 'window not found'; exit 1 }

$vk = [int][char]($Key.ToUpper())
for ($i = 0; $i -lt $Times; $i++) {
  [void][Win32.Key]::PostMessage($h, 0x0100, [IntPtr]$vk, [IntPtr]1)
  if ($HoldMs -gt 0) {
    $t = 0
    while ($t -lt $HoldMs) {
      Start-Sleep -Milliseconds 40
      [void][Win32.Key]::PostMessage($h, 0x0100, [IntPtr]$vk, [IntPtr]1)
      $t += 40
    }
  }
  Start-Sleep -Milliseconds 60
  [void][Win32.Key]::PostMessage($h, 0x0101, [IntPtr]$vk, [IntPtr]([int64]0xC0000001))
  Start-Sleep -Milliseconds $DelayMs
}
Write-Output ("posted {0} x{1} hold={2}ms" -f $Key, $Times, $HoldMs)
