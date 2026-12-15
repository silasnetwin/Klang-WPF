using System.Text.RegularExpressions;

namespace Klang.Core;

/// <summary>
/// Deterministic list formatting for the selected-text popover. Runs in microseconds,
/// so bullet and task actions never wait for a language model.
/// </summary>
public static class ListFormatter
{
    private static readonly Regex SentenceBreak = new(@"(?<=[.!?])\s+", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex ExistingMarker = new(@"^\s*(?:[-*•·]|\u2610|\u2611|\u2612|\d+[.)])\s*", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex AbbreviationEnd = new(@"(?:\b(?:z|u|d|s|o)\.\s?[BbAa]|\betc|\busr|\bca|\bNr|\bDr|\bProf|\bAbs|\bArt|\bbzw|\busw|\binkl|\bzzgl|\bsog|\bevtl|\bggf)\.$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string Bullets(string text) => Format(text, tasks: false);

    public static string Tasks(string text) => Format(text, tasks: true);

    /// <summary>Normalizes any prose or existing list into "• item" or "☐ item" lines.</summary>
    public static string Format(string text, bool tasks)
    {
        if (string.IsNullOrWhiteSpace(text)) return text;
        var marker = tasks ? "\u2610 " : "\u2022 ";
        var items = new List<string>();
        foreach (var rawLine in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var line = ExistingMarker.Replace(rawLine.Trim(), "");
            if (line.Length == 0) continue;
            var pending = "";
            foreach (var piece in SentenceBreak.Split(line))
            {
                var value = (pending + (pending.Length > 0 ? " " : "") + piece).Trim();
                if (value.Length == 0) continue;
                if (AbbreviationEnd.IsMatch(value)) { pending = value; continue; }
                pending = "";
                items.Add(value);
            }
            if (pending.Length > 0) items.Add(pending);
        }
        if (items.Count == 0) return text;
        return string.Join("\n", items.Select(item =>
        {
            var value = item.TrimEnd();
            if (tasks && value.EndsWith('.')) value = value[..^1];
            return marker + value;
        }));
    }
}
