using System.Text.RegularExpressions;

namespace Klang.Core;

/// <summary>
/// The small German reference used to measure a model's real word accuracy on this PC.
/// The audio ships as an embedded resource; only the text and the WER math live here.
/// </summary>
public static class ReferenceSample
{
    public const string GermanText = "Guten Morgen Anna, ich möchte die Besprechung auf Donnerstag verschieben. Bitte schick mir bis dahin die Unterlagen und den aktuellen Bericht.";
    private static readonly Regex Words = new(@"[\p{L}\p{N}]+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>100 − WER, clamped to 0…100. Missing words count as errors.</summary>
    public static double WordAccuracy(string reference, string hypothesis)
    {
        var expected = Tokens(reference);
        if (expected.Length == 0) return 0;
        var actual = Tokens(hypothesis);
        var errors = Distance(expected, actual);
        return Math.Clamp(100 * (1 - errors / (double)expected.Length), 0, 100);
    }

    /// <summary>Case and punctuation never count; words and numbers do.</summary>
    internal static string[] Tokens(string? text) =>
        Words.Matches((text ?? "").ToLowerInvariant()).Select(match => match.Value).ToArray();

    private static int Distance(string[] left, string[] right)
    {
        var previous = new int[right.Length + 1];
        var current = new int[right.Length + 1];
        for (var column = 0; column <= right.Length; column++) previous[column] = column;
        for (var row = 1; row <= left.Length; row++)
        {
            current[0] = row;
            for (var column = 1; column <= right.Length; column++)
            {
                var cost = left[row - 1] == right[column - 1] ? 0 : 1;
                current[column] = Math.Min(Math.Min(current[column - 1] + 1, previous[column] + 1), previous[column - 1] + cost);
            }
            (previous, current) = (current, previous);
        }
        return previous[right.Length];
    }
}
