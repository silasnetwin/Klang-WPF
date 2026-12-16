using System.Text;

namespace Klang.Core;

/// <summary>
/// Keeps the newest live transcript for the recording pill. UI-agnostic and cheap:
/// the overlay owns the blinking cursor, this only returns clean text.
/// </summary>
public sealed class LiveTranscriptAggregator
{
    /// <summary>The most text kept for display. Older words are dropped first.</summary>
    public const int MaxCharacters = 240;

    /// <summary>The newest cleaned transcript, never longer than <see cref="MaxCharacters"/>.</summary>
    public string Text { get; private set; } = "";

    /// <summary>True when the last update was longer and its beginning was dropped.</summary>
    public bool IsTruncated { get; private set; }

    public bool IsEmpty => Text.Length == 0;

    /// <summary>What the overlay shows. The blinking "|" cursor belongs to the UI.</summary>
    public string DisplayText => Text;

    /// <summary>Replaces the text with the newest partial transcript. Null or blank input is ignored.</summary>
    public void Update(string? partial)
    {
        var cleaned = CollapseWhitespace(partial);
        if (cleaned.Length == 0) return;
        IsTruncated = cleaned.Length > MaxCharacters;
        Text = IsTruncated ? NewestWords(cleaned) : cleaned;
    }

    public void Clear()
    {
        Text = "";
        IsTruncated = false;
    }

    /// <summary>Collapses every whitespace run (including newlines) to one space and trims.</summary>
    private static string CollapseWhitespace(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var builder = new StringBuilder(value.Length);
        var pendingSpace = false;
        foreach (var character in value)
        {
            if (char.IsWhiteSpace(character)) { pendingSpace = builder.Length > 0; continue; }
            if (pendingSpace) { builder.Append(' '); pendingSpace = false; }
            builder.Append(character);
        }
        return builder.ToString();
    }

    /// <summary>Takes the tail of the text and starts at the first whole word inside it.</summary>
    private static string NewestWords(string text)
    {
        var start = text.Length - MaxCharacters;
        // Never split a surrogate pair at the cut.
        if (start > 0 && char.IsLowSurrogate(text[start])) start++;
        var tail = text[start..];
        var boundary = tail.IndexOf(' ');
        if (boundary < 0) return tail;
        var rest = tail[(boundary + 1)..];
        return rest.Length > 0 ? rest : tail.Trim();
    }
}
