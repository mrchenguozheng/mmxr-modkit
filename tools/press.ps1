param(
  [Parameter(Mandatory=$true)][string]$Key,
  [int]$Times = 1,
  [int]$DelayMs = 120,
  [switch]$NoRelease
)

# 通过 PostMessage 给 METAL MAX Xeno Reborn 的 Unity 窗口直投按键。
# 用法：.\tools\press.ps1 E  /  .\tools\press.ps1 D -Times 2
# 只支持单字符（字母/数字），映射到 VK 码后先 WM_KEYDOWN 再 WM_KEYUP。

Add-Type -Namespace Win32 -Name Api -MemberDefinition @'
[DllImport("user32.dll", CharSet=CharSet.Unicode)]
public static extern IntPtr FindWindow(string cls, string win);
[DllImport("user32.dll")]
public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
[DllImport("user32.dll", CharSet=CharSet.Unicode)]
public static extern IntPtr GetWindowText(IntPtr h);
'@

$h = [Win32.Api]::FindWindow('UnityWndClass', 'METAL MAX Xeno Reborn')
if ($h -eq [IntPtr]::Zero) { Write-Output 'window not found'; exit 1 }

$k = $Key.ToUpper()
$vk = [int][char]$k

$down = [IntPtr]0x0100
$up   = [IntPtr]0x0101
$l    = [IntPtr]1
for ($i = 0; $i -lt $Times; $i++) {
  [void][Win32.Api]::PostMessage($h, 0x0100, [IntPtr]$vk, $l)
  Start-Sleep -Milliseconds 60
  if (-not $NoRelease) { [void][Win32.Api]::PostMessage($h, 0x0101, [IntPtr]$vk, [IntPtr]([int64]0xC0000001)) }
  Start-Sleep -Milliseconds $DelayMs
}
Write-Output ("posted {0} x{1} to 0x{2:X}" -f $k, $Times, $h.ToInt64())
