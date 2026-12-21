using System.Globalization;

namespace Klang.App;

/// <summary>One format for the Debug Mode marker, in Home and in the inserted text.</summary>
internal static class DebugMetrics
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    internal static string FormatSeconds(double? seconds) => seconds is double value && value >= 0
        ? value < 10 ? value.ToString("0.0", German) + "s" : Math.Round(value).ToString("0", German) + "s"
        : "–";

    /// <summary>Mean token probability as a whole percentage; never a fake accuracy.</summary>
    internal static string FormatConfidence(double? value) => value is double confidence && confidence > 0
        ? (Math.Clamp(confidence, 0, 1) * 100).ToString("0", German) + "%"
        : "–";

    internal static string Suffix(double? seconds, double? confidence) =>
        " [SEC: " + FormatSeconds(seconds) + " | Confidence: " + FormatConfidence(confidence) + "]";
}
