using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Klang.App;

internal static class WindowCapture
{
    internal static void Save(Window window, string path)
    {
        if(!window.IsVisible)window.Show();
        var handle=new WindowInteropHelper(window).Handle;
        if(IsIconic(handle)){window.WindowState=WindowState.Normal;ShowWindow(handle,9);window.UpdateLayout();}
        if(IsIconic(handle))throw new InvalidOperationException("Restore the test window before capturing it.");
        SaveHandle(handle,path);
    }
    internal static void SaveHandle(nint handle,string path)
    {
        if (!GetWindowRect(handle, out var bounds)) throw new InvalidOperationException("Window bounds unavailable.");
        using var bitmap = new System.Drawing.Bitmap(bounds.Right - bounds.Left, bounds.Bottom - bounds.Top);
        using var graphics = System.Drawing.Graphics.FromImage(bitmap);
        var context = graphics.GetHdc();
        try { if (!PrintWindow(handle, context, 2)) throw new InvalidOperationException("Window capture failed."); }
        finally { graphics.ReleaseHdc(context); }
        if (DwmGetWindowAttribute(handle, 9, out var visible, Marshal.SizeOf<Bounds>()) == 0)
        {
            var crop = new System.Drawing.Rectangle(visible.Left-bounds.Left,visible.Top-bounds.Top,visible.Right-visible.Left,visible.Bottom-visible.Top);
            if(crop.X>=0&&crop.Y>=0&&crop.Right<=bitmap.Width&&crop.Bottom<=bitmap.Height)
            {
                using var trimmed=bitmap.Clone(crop,bitmap.PixelFormat);
                trimmed.Save(path,System.Drawing.Imaging.ImageFormat.Png);return;
            }
        }
        bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
    }
    [StructLayout(LayoutKind.Sequential)] private struct Bounds { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool IsIconic(nint handle);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint handle,int command);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint handle,int attribute,out Bounds bounds,int bytes);
    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint handle, out Bounds bounds);
    [DllImport("user32.dll")] private static extern bool PrintWindow(nint handle, nint context, uint flags);
}
