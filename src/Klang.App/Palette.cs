using System.Windows;
using System.Windows.Media;

namespace Klang.App;

/// <summary>
/// The complete colour system of the application. Every surface, text and status colour is
/// defined here once; the styles only refer to these keys. The palette follows a calm,
/// Apple-inspired studio look: neutral graphite surfaces with a single blue accent, red kept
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
    public string SecondaryColor => IsDark ? "#64D2FF" : "#0068D9";
    public string AccentColor => AccentHover;
    public string BackgroundColor => AppBackground;
    public string SurfaceColor => Surface;
    public string BorderColor => Border;
    public string TextColor => TextPrimary;
    public string MutedTextColor => Muted;
    public string SuccessColor => Success;
    public string ErrorColor => Error;
    public int NativeCaptionColor => ToWindowColour(WindowBackground);

    /// <summary>The dark theme. Apple-style graphite studio surfaces with a single blue accent.</summary>
    public static Palette Dark { get; } = new(
        AppBackground: "#15161C",
        WindowBackground: "#15161C",
        Surface: "#1E2029",
        SurfaceElevated: "#282B37",
        BackgroundElevated: "#282B37",
        Card: "#1E2029",
        Sidebar: "#15161C",
        SurfaceHover: "#1AFFFFFF",
        Hover: "#1AFFFFFF",
        SurfacePressed: "#26FFFFFF",
        SurfaceSelected: "#2A0A84FF",
        Border: "#303036",
        Line: "#22FFFFFF",
        BorderStrong: "#48484A",
        TextPrimary: "#F4F6FB",
        Ink: "#F4F6FB",
        TextSecondary: "#B5BBD0",
        Muted: "#9BA2B6",
        TextTertiary: "#9BA2B6",
        // The accent stays at Apple's #0A84FF; ink on it is dark because white would only
        // reach 3.65:1. Filled buttons use the deeper Action blue so their white labels
        // keep at least 4.5:1.
        Accent: "#35E0E6",
        AccentHover: "#52E8EC",
        AccentPressed: "#2F7CF6",
        AccentInk: "#10151B",
        AccentSoft: "#2635E0E6",
        Action: "#2F7CF6",
        ActionHover: "#235FD0",
        ActionInk: "#FFFFFF",
        Success: "#30D158",
        // Danger is the text-safe red on cards; Error keeps Apple's vivid system red for
        // status dots and the recording overlay.
        Danger: "#FF6259",
        Error: "#FF453A",
        Warning: "#FF9F0A",
        OverlaySurface: "#2C2C2E",
        OverlayInk: "#F5F5F7",
        OverlayAccent: "#35E0E6",
        OverlayError: "#FF453A");

    /// <summary>
    /// The light theme follows the Apple light equivalents: a near-white window, pure white
    /// cards and the same restrained blue accent.
    /// </summary>
    public static Palette Light { get; } = new(
        AppBackground: "#F5F5F7",
        WindowBackground: "#F5F5F7",
        Surface: "#FFFFFF",
        SurfaceElevated: "#FFFFFF",
        BackgroundElevated: "#FFFFFF",
        Card: "#FFFFFF",
        Sidebar: "#F5F5F7",
        SurfaceHover: "#0F000000",
        Hover: "#0F000000",
        SurfacePressed: "#1A000000",
        SurfaceSelected: "#1F007AFF",
        Border: "#D2D2D7",
        Line: "#E5E5EA",
        BorderStrong: "#C7C7CC",
        TextPrimary: "#1D1D1F",
        Ink: "#1D1D1F",
        TextSecondary: "#68686D",
        Muted: "#68686D",
        TextTertiary: "#707075",
        // Same rule as the dark theme: the accent is Apple's #007AFF, while ink placed on
        // it is dark (white would be 4.02:1) and filled buttons use the deeper Action blue.
        Accent: "#087E91",
        AccentHover: "#086B9A",
        AccentPressed: "#2F7CF6",
        AccentInk: "#FFFFFF",
        AccentSoft: "#1A35E0E6",
        Action: "#2F7CF6",
        ActionHover: "#235FD0",
        ActionInk: "#FFFFFF",
        Success: "#248A3D",
        Danger: "#D70015",
        Error: "#FF3B30",
        Warning: "#FF9500",
        OverlaySurface: "#FFFFFF",
        OverlayInk: "#1D1D1F",
        OverlayAccent: "#087E91",
        OverlayError: "#FF3B30");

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
