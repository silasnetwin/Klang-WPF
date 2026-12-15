using System.Text.RegularExpressions;

namespace Klang.Core;

/// <summary>
/// Expands spoken snippet triggers after transcription and before insertion. Triggers match
/// whole words only, so "Terminlink" never fires inside "Terminlinkliste".
/// </summary>
public static class VoiceSnippetExpander
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(50);

    public static string Expand(string text, IEnumerable<VoiceSnippet>? snippets)
    {
        if (string.IsNullOrEmpty(text) || snippets is null) return text;
        foreach (var snippet in snippets
            .Where(snippet => snippet is not null && snippet.IsEnabled
                && !string.IsNullOrWhiteSpace(snippet.TriggerPhrase) && snippet.ReplacementText is not null)
            .OrderByDescending(snippet => snippet.TriggerPhrase.Trim().Length))
        {
            var trigger = snippet.TriggerPhrase.Trim();
            if (trigger.Length == 0) continue;
            var pattern = @"(?<![\p{L}\p{N}_])" + Regex.Escape(trigger) + @"(?![\p{L}\p{N}_])(?<punct>[.,;:!?]*)";
            var options = RegexOptions.CultureInvariant | (snippet.CaseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase);
            try
            {
                text = Regex.Replace(text, pattern, match => Replace(text, match, snippet.ReplacementText), options, Timeout);
            }
            catch (RegexMatchTimeoutException) { }
        }
        return text;
    }

    private static string Replace(string source, Match match, string replacement)
    {
        replacement = replacement.Replace("\r\n", "\n");
        var before = source[..match.Index];
        var after = source[(match.Index + match.Length)..];
        // A trigger that is the whole utterance expands to exactly the stored block.
        if (before.Trim().Length == 0 && after.Trim().Length == 0) return replacement.TrimEnd();
        var punctuation = match.Groups["punct"].Value;
        var trimmed = replacement.TrimEnd();
        var hasOwnPunctuation = trimmed.Length > 0 && trimmed[^1] is '.' or '!' or '?' or ':' or ';' or ',';
        var suffix = hasOwnPunctuation ? "" : punctuation;
        // Keep exactly one separating space; multiline blocks (addresses, signatures) get a line of their own.
        var multiline = replacement.Contains('\n');
        var prefix = before.Length > 0 && !char.IsWhiteSpace(before[^1]) ? multiline ? "\n" : " " : "";
        var postfix = after.Length > 0 && !char.IsWhiteSpace(after[0]) ? multiline ? "\n" : " " : "";
        return prefix + replacement + suffix + postfix;
    }
}
