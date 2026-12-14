using System.Windows;
using System.Windows.Media;

namespace Klang.App;

/// <summary>
/// The complete colour system of the application. Every surface, text and status colour is
/// defined here once; the styles only refer to these keys. The cyan and deep-blue brand colors
/// are sampled from the Klang mascot and remain restrained across both themes.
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
    public string SecondaryColor => IsDark ? "#168CC8" : "#087EB8";
    public string AccentColor => AccentHover;
    public string BackgroundColor => AppBackground;
    public string SurfaceColor => Surface;
    public string BorderColor => Border;
    public string TextColor => TextPrimary;
    public string MutedTextColor => Muted;
    public string SuccessColor => Success;
    public string ErrorColor => Error;
    public int NativeCaptionColor => ToWindowColour(WindowBackground);

    /// <summary>The dark theme. Apple/macOS-inspired dark surfaces with a calm cyan accent.</summary>
    public static Palette Dark { get; } = new(
        AppBackground: "#121214",
        WindowBackground: "#121214",
        Surface: "#1C1C1E",
        SurfaceElevated: "#2C2C2E",
        BackgroundElevated: "#2C2C2E",
        Card: "#1C1C1E",
        Sidebar: "#161618",
        SurfaceHover: "#2A2A2C",
        Hover: "#2A2A2C",
        SurfacePressed: "#343436",
        SurfaceSelected: "#2C2C2E",
        Border: "#2AFFFFFF",
        Line: "#22FFFFFF",
        BorderStrong: "#44FFFFFF",
        TextPrimary: "#F5F5F7",
        Ink: "#F5F5F7",
        TextSecondary: "#AEAEB2",
        Muted: "#8E8E93",
        TextTertiary: "#8E8E93",
        // Slightly deeper than Apple's #0A84FF so white button text keeps 4.5:1 contrast.
        Accent: "#0071E3",
        AccentHover: "#2E8FF5",
        AccentPressed: "#005BB8",
        AccentInk: "#FFFFFF",
        AccentSoft: "#1A2A3A",
        Action: "#0071E3",
        ActionHover: "#2E8FF5",
        ActionInk: "#FFFFFF",
        Success: "#30D158",
        Danger: "#FF453A",
        Error: "#FF453A",
        Warning: "#FFD60A",
        OverlaySurface: "#2C2C2E",
        OverlayInk: "#F5F5F7",
        OverlayAccent: "#0A84FF",
        OverlayError: "#FF453A");

    /// <summary>
    /// The light theme uses cool, near-white blue surfaces and the same mascot-derived cyan.
    /// </summary>
    public static Palette Light { get; } = new(
        AppBackground: "#F2F8FB",
        WindowBackground: "#F2F8FB",
        Surface: "#FFFFFF",
        SurfaceElevated: "#FFFFFF",
        BackgroundElevated: "#FFFFFF",
        Card: "#F7FBFD",
        Sidebar: "#F2F8FB",
        SurfaceHover: "#E7F2F7",
        Hover: "#E7F2F7",
        SurfacePressed: "#D8EAF2",
        SurfaceSelected: "#DFF4F7",
        Border: "#D8E6EC",
        Line: "#D8E6EC",
        BorderStrong: "#A9C1CD",
        TextPrimary: "#142A38",
        Ink: "#142A38",
        TextSecondary: "#526B79",
        Muted: "#526B79",
        TextTertiary: "#718895",
        Accent: "#087FAD",
        AccentHover: "#0799BA",
        AccentPressed: "#086A91",
        AccentInk: "#FFFFFF",
        AccentSoft: "#DFF4F7",
        Action: "#087FAD",
        ActionHover: "#0799BA",
        ActionInk: "#FFFFFF",
        Success: "#16845B",
        Danger: "#B42318",
        Error: "#FF3B30",
        Warning: "#FF9500",
        OverlaySurface: "#F7F7F7",
        OverlayInk: "#202020",
        OverlayAccent: "#087FAD",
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
