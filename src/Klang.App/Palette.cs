using System.Windows;
using System.Windows.Media;

namespace Klang.App;

/// <summary>
/// The complete colour system of the application. Every surface, text and status colour is
/// defined here once; the styles only refer to these keys. The palette follows a calm,
/// graphite studio look: layered neutral surfaces with a single blue accent, red kept
/// for recording and destructive states, and orange reserved for warnings.
/// </summary>
public sealed record Palette(
    string AppBackground,
    string WindowBackground,
    string Surface,
    string SurfaceElevated,
    string BackgroundElevated,
    string Card,
    string Sidebar,
    string SurfaceHover,
    string Hover,
    string SurfacePressed,
    string SurfaceSelected,
    string Border,
    string Line,
    string BorderStrong,
    string TextPrimary,
    string Ink,
    string TextSecondary,
    string Muted,
    string TextTertiary,
    string Accent,
    string AccentHover,
    string AccentPressed,
    string AccentInk,
    string AccentSoft,
    string Action,
    string ActionHover,
    string ActionInk,
    string Success,
    string Danger,
    string Error,
    string Warning,
    string OverlaySurface,
    string OverlayInk,
    string OverlayAccent,
    string OverlayError)
{
    // Product-facing tokens map to the detailed palette below so the brand remains coherent
    // without introducing a second color source.
    public string PrimaryColor => Accent;
    public string SecondaryColor => IsDark ? AccentHover : Accent;
    public string AccentColor => AccentHover;
    public string BackgroundColor => AppBackground;
    public string SurfaceColor => Surface;
    public string BorderColor => Border;
    public string TextColor => TextPrimary;
    public string MutedTextColor => Muted;
    public string SuccessColor => Success;
    public string ErrorColor => Error;
    public int NativeCaptionColor => ToWindowColour(WindowBackground);

    /// <summary>
    /// The dark theme: graphite studio surfaces from the deepest canvas to elevated controls,
    /// with a single blue accent.
    /// </summary>
    public static Palette Dark { get; } = new(
        AppBackground: "#0C0E12",
        WindowBackground: "#0C0E12",
        Surface: "#14171F",
        SurfaceElevated: "#1B1F2A",
        BackgroundElevated: "#1B1F2A",
        Card: "#14171F",
        Sidebar: "#0C0E12",
        SurfaceHover: "#1B1F2A",
        Hover: "#1B1F2A",
        SurfacePressed: "#232836",
        SurfaceSelected: "#1B1F2A",
        Border: "#1F2430",
        Line: "#1F2430",
        BorderStrong: "#2A3040",
        TextPrimary: "#F3F4F6",
        Ink: "#F3F4F6",
        TextSecondary: "#8E96A4",
        Muted: "#8E96A4",
        TextTertiary: "#6B7280",
        Accent: "#38BDF8",
        AccentHover: "#7DD3FC",
        AccentPressed: "#0EA5E9",
        AccentInk: "#08111A",
        AccentSoft: "#1A38BDF8",
        Action: "#38BDF8",
        ActionHover: "#7DD3FC",
        ActionInk: "#08111A",
        Success: "#4ADE80",
        Danger: "#F87171",
        Error: "#F87171",
        Warning: "#FBBF24",
        OverlaySurface: "#14171F",
        OverlayInk: "#F3F4F6",
        OverlayAccent: "#38BDF8",
        OverlayError: "#F87171");

    /// <summary>
    /// The light theme follows the same geometry with near-white surfaces and the same
    /// blue brand accent, deepened so white labels keep their contrast.
    /// </summary>
    public static Palette Light { get; } = new(
        AppBackground: "#F8F9FF",
        WindowBackground: "#F8F9FF",
        Surface: "#FFFFFF",
        SurfaceElevated: "#FFFFFF",
        BackgroundElevated: "#FFFFFF",
        Card: "#FFFFFF",
        Sidebar: "#F8F9FF",
        SurfaceHover: "#EFF4FF",
        Hover: "#EFF4FF",
        SurfacePressed: "#DCE9FF",
        SurfaceSelected: "#E5EEFF",
        Border: "#C0C7D1",
        Line: "#E5EEFF",
        BorderStrong: "#707881",
        TextPrimary: "#0B1C30",
        Ink: "#0B1C30",
        TextSecondary: "#40474F",
        Muted: "#40474F",
        TextTertiary: "#707881",
        Accent: "#00507D",
        AccentHover: "#0369A1",
        AccentPressed: "#003A5C",
        AccentInk: "#FFFFFF",
        AccentSoft: "#1400507D",
        Action: "#00507D",
        ActionHover: "#0369A1",
        ActionInk: "#FFFFFF",
        Success: "#15803D",
        Danger: "#BA1A1A",
        Error: "#BA1A1A",
        Warning: "#B45309",
        OverlaySurface: "#FFFFFF",
        OverlayInk: "#0B1C30",
        OverlayAccent: "#00507D",
        OverlayError: "#BA1A1A");

    /// <summary>Every key with its value, so the application resources can be filled in one pass.</summary>
    public IEnumerable<(string Key, string Value)> Entries => new (string, string)[]
    {
        ("AppBackground", AppBackground), ("WindowBackground", WindowBackground),
        ("Surface", Surface), ("Background", Surface), ("SurfaceElevated", SurfaceElevated), ("BackgroundElevated", BackgroundElevated),
        ("Card", Card), ("Sidebar", Sidebar),
        ("SurfaceHover", SurfaceHover), ("Hover", Hover), ("SurfacePressed", SurfacePressed), ("SurfaceSelected", SurfaceSelected),
        ("Border", Border), ("Line", Line), ("BorderStrong", BorderStrong),
        ("TextPrimary", TextPrimary), ("Ink", Ink), ("TextSecondary", TextSecondary), ("Muted", Muted), ("TextTertiary", TextTertiary),
        ("Accent", Accent), ("AccentHover", AccentHover), ("AccentPressed", AccentPressed), ("AccentInk", AccentInk), ("AccentSoft", AccentSoft),
        ("Action", Action), ("ActionHover", ActionHover), ("ActionInk", ActionInk),
        ("Success", Success), ("Danger", Danger), ("Error", Error), ("Warning", Warning),
        ("OverlaySurface", OverlaySurface), ("OverlayInk", OverlayInk), ("OverlayAccent", OverlayAccent), ("OverlayError", OverlayError),
        ("PrimaryColor", PrimaryColor), ("SecondaryColor", SecondaryColor), ("AccentColor", AccentColor),
        ("BackgroundColor", BackgroundColor), ("SurfaceColor", SurfaceColor), ("BorderColor", BorderColor),
        ("TextColor", TextColor), ("MutedTextColor", MutedTextColor), ("SuccessColor", SuccessColor), ("ErrorColor", ErrorColor)
    };

    /// <summary>True when the theme is the dark one, used for the native title bar.</summary>
    public bool IsDark => ReferenceEquals(this, Dark) || TextPrimary == Dark.TextPrimary;

    /// <summary>Converts a colour into the value the window manager expects (0x00BBGGRR).</summary>
    public static int ToWindowColour(string hex)
    {
        var colour = (Color)ColorConverter.ConvertFromString(hex);
        return colour.B | (colour.G << 8) | (colour.R << 16);
    }
}

/// <summary>Applies a <see cref="Palette"/> to the running application.</summary>
public static class PaletteService
{
    /// <summary>Resolves the palette for a theme choice and writes it into the application resources.</summary>
    public static Palette Apply(string choice)
    {
        var dark = choice switch
        {
            "Dark" => true,
            "Light" => false,
            _ => SystemParameters.HighContrast || IsWindowsDark()
        };
        var palette = dark ? Palette.Dark : Palette.Light;
        var resources = Application.Current.Resources;
        foreach (var (key, value) in palette.Entries)
            resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
        return palette;
    }

    /// <summary>Reads the personalization setting of Windows to follow the system theme.</summary>
    public static bool IsWindowsDark()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme", 1) is int value && value == 0;
        }
        catch (Exception) { return false; }
    }
}
