param(
    [Parameter(Mandatory = $true)][string]$Key = 'O',
    [int]$HoldMs = 4000,
    [int]$Times = 1,
    [int]$DelayMs = 500
)

Add-Type -AssemblyName System.Windows.Forms

$vk = [int][System.Windows.Forms.Keys]::$Key

$sig = @'
using System;
using System.Runtime.InteropServices;

public static class SIn {
    [StructLayout(LayoutKind.Sequential)]
    public struct KEYBDINPUT {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT {
        public uint type;
        public KEYBDINPUT ki;
        public uint pad1;
        public uint pad2;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    public static void Down(ushort vk) {
        INPUT[] a = new INPUT[1];
        a[0].type = 1;
        a[0].ki.wVk = vk;
        SendInput(1, a, Marshal.SizeOf(typeof(INPUT)));
    }

    public static void Up(ushort vk) {
        INPUT[] a = new INPUT[1];
        a[0].type = 1;
        a[0].ki.wVk = vk;
        a[0].ki.dwFlags = 2;
        SendInput(1, a, Marshal.SizeOf(typeof(INPUT)));
    }
}
'@

if (-not ('SIn' -as [type])) { Add-Type -TypeDefinition $sig }

for ($i = 0; $i -lt $Times; $i++) {
    [SIn]::Down($vk)
    Start-Sleep -Milliseconds $HoldMs
    [SIn]::Up($vk)
    if ($i -lt ($Times - 1)) { Start-Sleep -Milliseconds $DelayMs }
}

"sendinput $Key (vk=$vk) x$Times hold=${HoldMs}ms"
