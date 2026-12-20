using System.Text.RegularExpressions;

namespace Klang.Core;

/// <summary>
/// Deterministic cleanup before the e-mail layout: leading fillers, spoken filler frames,
/// clock words after "um", redundant particles and the German subordinate-clause word order
/// ("…, dass ich morgen kommen kann" → "ich kann morgen kommen").
/// </summary>
public static class EmailCleanup
{
    private static readonly TimeSpan Deadline = TimeSpan.FromMilliseconds(25);
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private const string TimeWords = @"(?:null|eins|ein|zwei|drei|vier|fünf|sechs|sieben|acht|neun|zehn|elf|zwölf|dreizehn|vierzehn|fünfzehn|sechzehn|siebzehn|achtzehn|neunzehn|zwanzig|einundzwanzig|zweiundzwanzig|dreiundzwanzig|vierundzwanzig)";
    private static readonly Dictionary<string, int> TimeNumbers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["null"] = 0, ["eins"] = 1, ["ein"] = 1, ["zwei"] = 2, ["drei"] = 3, ["vier"] = 4, ["fünf"] = 5,
        ["sechs"] = 6, ["sieben"] = 7, ["acht"] = 8, ["neun"] = 9, ["zehn"] = 10, ["elf"] = 11,
        ["zwölf"] = 12, ["dreizehn"] = 13, ["vierzehn"] = 14, ["fünfzehn"] = 15, ["sechzehn"] = 16,
        ["siebzehn"] = 17, ["achtzehn"] = 18, ["neunzehn"] = 19, ["zwanzig"] = 20,
        ["einundzwanzig"] = 21, ["zweiundzwanzig"] = 22, ["dreiundzwanzig"] = 23, ["vierundzwanzig"] = 24
    };

    private static readonly Regex LeadingFillers = new(@"^(?:(?:ähm?|äh|hm+|also|okay|ok|naja|na\s+ja)[,;:!\s]+)+", Options, Deadline);
    private static readonly Regex FillerFrames = new(@"\b(?:ich\s+(?:wollte|möchte|will|muss)\s+(?:nur\s+)?(?:kurz\s+)?sagen|ich\s+sag(?:e)?\s+(?:mal|nur))[,;\s]+(?:dass|das)\s+", Options, Deadline);
    private static readonly Regex SpokenTime = new(@"\b(?<lead>um|gegen|ab|bis|seit)\s+(?<number>" + TimeWords + @")\b(?:\s+Uhr)?", Options, Deadline);
    private static readonly Regex RedundantParticle = new(@"\b(?:doch|halt|eben)\s+(?=(?:erst|noch|schon|um|gegen|ab|mal)\b)", Options, Deadline);
    private static readonly Regex TrailingModal = new(@"\bich\s+(?<middle>[^.!?\n]{1,90}?)\s+(?<verb>kommen|gehen|fahren|machen|schaffen|wiederholen|anfangen|beginnen|sein|haben)\s+(?<modal>kann|muss|will|werde)\b", Options, Deadline);
    private static readonly Regex DoubleSpace = new(@"[ \t]{2,}", RegexOptions.CultureInvariant, Deadline);
    private static readonly Regex SpaceBeforePunctuation = new(@"[ \t]+([,.;:!?])", RegexOptions.CultureInvariant, Deadline);

    public static string Prepare(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return text;
        try
        {
            var result = LeadingFillers.Replace(text.TrimStart(), "");
            result = FillerFrames.Replace(result, "");
            result = SpokenTime.Replace(result, ConvertTime);
            result = RedundantParticle.Replace(result, "");
            result = TrailingModal.Replace(result, InvertModal);
            result = DoubleSpace.Replace(result, " ");
            result = SpaceBeforePunctuation.Replace(result, "$1");
            return result.Trim();
        }
        catch (RegexMatchTimeoutException) { return text; }
    }

    private static string ConvertTime(Match match) =>
        match.Groups["lead"].Value + " " + TimeNumbers[match.Groups["number"].Value] + " Uhr";

    private static string InvertModal(Match match)
    {
        var middle = match.Groups["middle"].Value.Trim();
        if (middle.Length == 0) return match.Value;
        // Never reorder a clause that already contains another modal verb.
        if (Regex.IsMatch(middle, @"\b(?:kann|muss|will|werde)\b", Options, Deadline)) return match.Value;
        return "ich " + match.Groups["modal"].Value.ToLowerInvariant() + " " + middle + " " + match.Groups["verb"].Value.ToLowerInvariant();
    }
}
