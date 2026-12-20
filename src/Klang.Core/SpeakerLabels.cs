using System.Text;

namespace Klang.Core;

/// <summary>
/// Presentation of speaker-labelled segments. The diarization service reports English
/// "Speaker N" names; the app is German, so the label is translated here. The inserted
/// dictation text is never changed by these helpers.
/// </summary>
public static class SpeakerLabels
{
    public static string Display(string? speaker)
    {
        var value = (speaker ?? "").Trim();
        if (value.Length == 0) return "";
        if (value.Equals("Unknown speaker", StringComparison.OrdinalIgnoreCase)) return "Unbekannt";
        return value.StartsWith("Speaker ", StringComparison.OrdinalIgnoreCase) ? "Sprecher " + value[8..] : value;
    }

    /// <summary>A displayable speaker turn with its time range.</summary>
    public sealed record SpeakerTurn(string Speaker, TimeSpan Start, TimeSpan End, string Text);

    /// <summary>Merges consecutive segments of the same speaker into turns for a detail view.</summary>
    public static IReadOnlyList<SpeakerTurn> Turns(IReadOnlyList<TranscriptSegment> segments)
    {
        var turns = new List<SpeakerTurn>();
        foreach (var segment in segments)
        {
            var text = (segment.Text ?? "").Trim();
            if (text.Length == 0) continue;
            var speaker = Display(segment.Speaker);
            if (turns.Count > 0 && string.Equals(turns[^1].Speaker, speaker, StringComparison.Ordinal))
                turns[^1] = turns[^1] with { End = segment.End, Text = turns[^1].Text + " " + text };
            else
                turns.Add(new(speaker, segment.Start, segment.End, text));
        }
        return turns;
    }

    /// <summary>One paragraph per speaker turn, merging consecutive segments of the same speaker.</summary>
    public static string Text(IReadOnlyList<TranscriptSegment> segments)
    {
        var blocks = new List<(string Speaker, StringBuilder Text)>();
        foreach (var segment in segments)
        {
            var text = (segment.Text ?? "").Trim();
            if (text.Length == 0) continue;
            var speaker = Display(segment.Speaker);
            if (blocks.Count > 0 && string.Equals(blocks[^1].Speaker, speaker, StringComparison.Ordinal))
                blocks[^1].Text.Append(' ').Append(text);
            else
                blocks.Add((speaker, new StringBuilder(text)));
        }
        return string.Join("\n\n", blocks.Select(block => (block.Speaker.Length > 0 ? block.Speaker + ": " : "") + block.Text.ToString().Trim()));
    }

    /// <summary>The same segments with the speaker as a prefix, for SRT/VTT lines.</summary>
    public static IReadOnlyList<TranscriptSegment> Prefix(IReadOnlyList<TranscriptSegment> segments) =>
        segments.Select(segment => string.IsNullOrWhiteSpace(segment.Speaker)
            ? segment
            : segment with { Text = Display(segment.Speaker) + ": " + segment.Text }).ToArray();

    /// <summary>The distinct, display-ready speaker names (unknown speakers excluded).</summary>
    public static IReadOnlyList<string> Speakers(IReadOnlyList<TranscriptSegment> segments) =>
        segments.Select(segment => Display(segment.Speaker))
            .Where(name => name.Length > 0 && name != "Unbekannt")
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    /// <summary>Renames speakers by their display name; empty targets keep the old name.</summary>
    public static IReadOnlyList<TranscriptSegment> Rename(IReadOnlyList<TranscriptSegment> segments, IReadOnlyDictionary<string, string> mapping) =>
        segments.Select(segment =>
        {
            var display = Display(segment.Speaker);
            return mapping.TryGetValue(display, out var name) && !string.IsNullOrWhiteSpace(name)
                ? segment with { Speaker = name.Trim() }
                : segment;
        }).ToArray();

    /// <summary>A short count for the Home row, or empty when nothing was labelled.</summary>
    public static string Summary(IReadOnlyList<TranscriptSegment> segments)
    {
        // An unrecognized speaker is not counted as an identified one.
        var speakers = segments.Select(segment => Display(segment.Speaker)).Where(name => name.Length > 0 && name != "Unbekannt").Distinct(StringComparer.Ordinal).ToArray();
        return speakers.Length switch { 0 => "", 1 => "1 Sprecher", _ => speakers.Length + " Sprecher" };
    }
}
