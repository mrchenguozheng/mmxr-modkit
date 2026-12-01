Add-Type -Namespace Win32 -Name Focus -MemberDefinition @'
[DllImport("user32.dll", CharSet=CharSet.Unicode)]
public static extern IntPtr FindWindow(string cls, string win);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
[DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
[DllImport("user32.dll")] public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
[DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
'@

$game = [Win32.Focus]::FindWindow('UnityWndClass', 'METAL MAX Xeno Reborn')
if ($game -eq [IntPtr]::Zero) { Write-Output 'game window not found'; exit 1 }

$fg = [Win32.Focus]::GetForegroundWindow()
$fgThread = [Win32.Focus]::GetWindowThreadProcessId($fg, [ref]([uint32]0))
$myThread = [Win32.Focus]::GetCurrentThreadId()

[void][Win32.Focus]::AttachThreadInput($myThread, $fgThread, $true)
[void][Win32.Focus]::ShowWindow($game, 3)   # SW_MAXIMIZE
[void][Win32.Focus]::BringWindowToTop($game)
$ok = [Win32.Focus]::SetForegroundWindow($game)
[void][Win32.Focus]::AttachThreadInput($myThread, $fgThread, $false)

Start-Sleep -Milliseconds 500
$now = [Win32.Focus]::GetForegroundWindow()
Write-Output ("set={0} foreground==game:{1}" -f $ok, ($now -eq $game))
