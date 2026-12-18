namespace Klang.App;
// WPF's implicit style lookup uses the concrete class key. Every app window opts into
// this shared Window style explicitly instead of depending on base-type lookup.
public class ThemedWindow : Window
{
    public ThemedWindow()
    {
        // Keep a real window icon in native captions and Alt+Tab; do not remove the icon slot.
        var mascotIconUri = new Uri("pack://application:,,,/Klang.App;component/Assets/klang.ico", UriKind.Absolute);
        var mascotIcon = System.Windows.Media.Imaging.BitmapDecoder.Create(
            mascotIconUri,
            System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,
            System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
        // The ICO carries dedicated frames from 16px to 256px. Pick a frame that is at
        // least twice the logical small-icon size so a high-DPI taskbar gets a crisp
        // downscale instead of a blown-up 16px image.
        var frames = mascotIcon.Frames.Cast<System.Windows.Media.Imaging.BitmapFrame>().Where(frame => frame.PixelWidth > 0).ToArray();
        var wanted = SmallIconTargetPixels();
        var taskbarIcon = frames.Where(frame => frame.PixelWidth >= wanted).OrderBy(frame => frame.PixelWidth).FirstOrDefault()
            ?? frames.OrderByDescending(frame => frame.PixelWidth).First();
        taskbarIcon.Freeze();
        Icon = taskbarIcon;
        SetResourceReference(StyleProperty,"AppWindow");
        // One wheel router for every window: inner lists never swallow a notch, and offsets
        // ease instead of jumping.
        SmoothScrolling.Enable(this);
        SourceInitialized+=(_,_)=>Theme.ApplyWindow(this);
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern uint GetDpiForSystem();
    /// <summary>The ICO frame that stays sharp at the current system DPI (32/48/64 px).</summary>
    private static int SmallIconTargetPixels()
    {
        try
        {
            var dpi = GetDpiForSystem() / 96.0;
            return Math.Max(32, (int)Math.Round(32 * dpi));
        }
        catch { return 48; }
    }

    /// <summary>
    /// Keeps the standard Windows frame with the minimise, maximise and close buttons that
    /// Windows draws itself. Only the colour of the title bar follows the theme, so the
    /// window behaves exactly like a native Windows program.
    /// </summary>
    protected void UseNativeChrome()
    {
        WindowStyle = WindowStyle.SingleBorderWindow;
        ResizeMode = ResizeMode.CanResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = true;
    }

    /// <summary>
    /// Applies the fixed compact shell used by the product window. The window draws its own
    /// title bar, keeps the native taskbar entry, and relies on Windows 11's rounded DWM frame.
    /// There is deliberately no resize border and no native caption hit area, so dragging and
    /// caption actions stay under the app's control.
    /// </summary>
    protected void UseCompactChrome()
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = true;
        var chrome = new System.Windows.Shell.WindowChrome
        {
            CaptionHeight = 0,
            ResizeBorderThickness = new Thickness(0),
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false
        };
        System.Windows.Shell.WindowChrome.SetWindowChrome(this, chrome);
    }
}
