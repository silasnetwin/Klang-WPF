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
        AppBackground: "#111113",
        WindowBackground: "#18181B",
        Surface: "#202024",
        SurfaceElevated: "#28282E",
        BackgroundElevated: "#28282E",
        Card: "#202024",
        Sidebar: "#111113",
        SurfaceHover: "#28282E",
        Hover: "#28282E",
        SurfacePressed: "#32323A",
        SurfaceSelected: "#1A0A84FF",
        Border: "#2C2C32",
        Line: "#26262B",
        BorderStrong: "#36363E",
        TextPrimary: "#F4F4F6",
        Ink: "#F4F4F6",
        TextSecondary: "#A1A1AA",
        // Muted stays readable on cards (>= 4.5:1); TextTertiary carries the dimmest tone.
        Muted: "#A1A1AA",
        TextTertiary: "#71717A",
        // One brand blue. Ink placed on it is dark: white would only reach 3.4:1.
        Accent: "#0A84FF",
        AccentHover: "#2196FF",
        AccentPressed: "#0066CC",
        AccentInk: "#0B1220",
        AccentSoft: "#1A0A84FF",
        Action: "#0A84FF",
        ActionHover: "#2196FF",
        ActionInk: "#0B1220",
        Success: "#30D158",
        Danger: "#FF453A",
        Error: "#FF453A",
        Warning: "#FF9F0A",
        OverlaySurface: "#202024",
        OverlayInk: "#F4F4F6",
        OverlayAccent: "#0A84FF",
        OverlayError: "#FF453A");

    /// <summary>
    /// The light theme follows the same geometry with near-white surfaces and the same
    /// blue brand accent, deepened so white labels keep their contrast.
    /// </summary>
    public static Palette Light { get; } = new(
        AppBackground: "#F5F5F7",
        WindowBackground: "#F5F5F7",
        Surface: "#FFFFFF",
        SurfaceElevated: "#FFFFFF",
        BackgroundElevated: "#FFFFFF",
        Card: "#FFFFFF",
        Sidebar: "#F2F2F4",
        SurfaceHover: "#0F000000",
        Hover: "#0F000000",
        SurfacePressed: "#1A000000",
        SurfaceSelected: "#1F0A84FF",
        Border: "#E4E4E7",
        Line: "#ECECEF",
        BorderStrong: "#D4D4D8",
        TextPrimary: "#18181B",
        Ink: "#18181B",
        TextSecondary: "#52525B",
        Muted: "#52525B",
        TextTertiary: "#71717A",
        Accent: "#0066CC",
        AccentHover: "#0A84FF",
        AccentPressed: "#004C99",
        AccentInk: "#FFFFFF",
        AccentSoft: "#140A84FF",
        Action: "#0066CC",
        ActionHover: "#0A84FF",
        ActionInk: "#FFFFFF",
        Success: "#248A3D",
        Danger: "#D70015",
        Error: "#FF3B30",
        Warning: "#FF9500",
        OverlaySurface: "#FFFFFF",
        OverlayInk: "#18181B",
        OverlayAccent: "#0066CC",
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
