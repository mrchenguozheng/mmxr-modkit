// 极简全屏截图：自身 DPI 感知，坐标即物理像素，避免 PowerShell(unaware) 抓不全
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Grab
{
    [DllImport("user32.dll")]
    static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);

    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length < 1) { Console.Error.WriteLine("usage: grab.exe <out.png>"); return 2; }
        try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { }
        try { SetProcessDPIAware(); } catch { }
        var b = Screen.PrimaryScreen.Bounds;
        using (var bmp = new Bitmap(b.Width, b.Height))
        using (var g = Graphics.FromImage(bmp))
        {
            g.CopyFromScreen(b.X, b.Y, 0, 0, b.Size);
            bmp.Save(args[0], ImageFormat.Png);
        }
        Console.WriteLine(b.Width + "x" + b.Height + " -> " + args[0]);
        return 0;
    }
}
