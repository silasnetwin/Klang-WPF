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
        AppBackground: "#202020",
        WindowBackground: "#202020",
        Surface: "#2B2B2B",
        SurfaceElevated: "#323232",
        BackgroundElevated: "#323232",
        Card: "#272727",
        Sidebar: "#202020",
        SurfaceHover: "#0FFFFFFF",
        Hover: "#0FFFFFFF",
        SurfacePressed: "#1AFFFFFF",
        SurfaceSelected: "#24FFFFFF",
        Border: "#3A3A3A",
        Line: "#353535",
        BorderStrong: "#4A4A4A",
        TextPrimary: "#FFFFFF",
        Ink: "#FFFFFF",
        TextSecondary: "#C4C4C4",
        // Muted stays readable on cards (>= 4.5:1); TextTertiary carries the dimmest tone.
        Muted: "#C4C4C4",
        TextTertiary: "#8B8B8B",
        // Fluent dark accent: a light blue with dark ink on filled actions.
        Accent: "#60CDFF",
        AccentHover: "#77D6FF",
        AccentPressed: "#4BB8E8",
        AccentInk: "#000000",
        AccentSoft: "#2460CDFF",
        Action: "#60CDFF",
        ActionHover: "#77D6FF",
        ActionInk: "#000000",
        Success: "#6CCB5F",
        Danger: "#FF99A4",
        Error: "#FF99A4",
        Warning: "#FCE100",
        OverlaySurface: "#2B2B2B",
        OverlayInk: "#FFFFFF",
        OverlayAccent: "#60CDFF",
        OverlayError: "#FF99A4");

    /// <summary>
    /// The light theme follows the same geometry with near-white surfaces and the same
    /// blue brand accent, deepened so white labels keep their contrast.
    /// </summary>
    public static Palette Light { get; } = new(
        AppBackground: "#F3F3F3",
        WindowBackground: "#F3F3F3",
        Surface: "#FFFFFF",
        SurfaceElevated: "#FFFFFF",
        BackgroundElevated: "#FFFFFF",
        Card: "#FFFFFF",
        Sidebar: "#F3F3F3",
        SurfaceHover: "#0A000000",
        Hover: "#0A000000",
        SurfacePressed: "#14000000",
        SurfaceSelected: "#140067C0",
        Border: "#E5E5E5",
        Line: "#EBEBEB",
        BorderStrong: "#D6D6D6",
        TextPrimary: "#1B1B1B",
        Ink: "#1B1B1B",
        TextSecondary: "#5D5D5D",
        Muted: "#5D5D5D",
        TextTertiary: "#8A8A8A",
        Accent: "#0067C0",
        AccentHover: "#1975C5",
        AccentPressed: "#005A9E",
        AccentInk: "#FFFFFF",
        AccentSoft: "#140067C0",
        Action: "#0067C0",
        ActionHover: "#1975C5",
        ActionInk: "#FFFFFF",
        Success: "#0F7B0F",
        Danger: "#C42B1C",
        Error: "#C42B1C",
        Warning: "#9D5D00",
        OverlaySurface: "#FFFFFF",
        OverlayInk: "#1B1B1B",
        OverlayAccent: "#0067C0",
        OverlayError: "#C42B1C");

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
