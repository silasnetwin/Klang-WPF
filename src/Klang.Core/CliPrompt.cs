using System.Text;

namespace Klang.Core;

/// <summary>Arguments for one CLI run and whether the prompt is already among them.</summary>
public sealed record CliArgumentLine(IReadOnlyList<string> Values, bool PromptIncluded);

/// <summary>
/// Pure prompt/argument handling for the external CLI enhancement. It never builds a
/// shell string: the executable receives each token through ProcessStartInfo.ArgumentList,
/// so quotes in dictated text cannot become commands.
/// </summary>
public static class CliPrompt
{
    /// <summary>The prompt sent to the tool: the editing instruction followed by the source.</summary>
    public static string Compose(string instruction, string text) => (instruction ?? "").Trim() + "\n\nText:\n" + (text ?? "");

    /// <summary>Splits on whitespace, honours double quotes and backslash escapes.</summary>
    public static IReadOnlyList<string> Tokenize(string template)
    {
        var tokens = new List<string>();
        var current = new StringBuilder();
        var quoted = false;
        var source = template ?? "";
        for (var index = 0; index < source.Length; index++)
        {
            var character = source[index];
            if (character == '"') { quoted = !quoted; continue; }
            if (!quoted && char.IsWhiteSpace(character))
            {
                if (current.Length > 0) { tokens.Add(current.ToString()); current.Clear(); }
                continue;
            }
            if (character == '\\' && index + 1 < source.Length && (source[index + 1] == '"' || source[index + 1] == '\\'))
            {
                current.Append(source[++index]);
                continue;
            }
            current.Append(character);
        }
        if (current.Length > 0) tokens.Add(current.ToString());
        return tokens;
    }

    /// <summary>
    /// Replaces <c>{prompt}</c> per argument. With stdin, the placeholder is removed instead
    /// and the prompt is written to the process input.
    /// </summary>
    public static CliArgumentLine BuildArguments(string template, string prompt, bool promptViaStdin)
    {
        var values = new List<string>();
        var included = false;
        foreach (var token in Tokenize(template))
        {
            if (!token.Contains("{prompt}", StringComparison.Ordinal))
            {
                values.Add(token);
                continue;
            }
            if (promptViaStdin)
            {
                var remaining = token.Replace("{prompt}", "").Trim();
                if (remaining.Length > 0) values.Add(remaining);
                continue;
            }
            included = true;
            values.Add(token.Replace("{prompt}", prompt ?? ""));
        }
        return new(values, included);
    }
}
