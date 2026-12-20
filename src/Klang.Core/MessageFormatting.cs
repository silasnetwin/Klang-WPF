using System.Globalization;
using System.Text.RegularExpressions;

namespace Klang.Core;

/// <summary>
/// Deterministic layout pass for dictated e-mails and chat messages: greeting on its own line,
/// blank lines around the body, and the sign-off (German or English, with or without a comma or
/// dash before the name) as its own block with the name on a separate line. In e-mails the first
/// body word after a detected greeting is lowercased when it is a common non-noun starter such as
/// "vielen" or "danke". Lexical polish (German noun casing, translation) stays with the local
/// writing model.
/// </summary>
public static class MessageFormatting
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(30);
    private static readonly Regex Whitespace = new(@"\s+", RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex GreetingStart = new(@"^(?<head>liebe[rn]?|sehr\s+geehrte[rn]?|hallo|hi|hey|servus|guten\s+(?:tag|morgen))\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex FormalGreeting = new(@"^(?:liebe[rn]?|sehr\s+geehrte[rn]?)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Timeout);
    // "Hallo Frau Weber" is a business salutation even though it starts with Hallo.
    private static readonly Regex GreetingWithTitle = new(@"\b(?:Frau|Herr|Damen|Herren)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex SignOff = new(@"(?<sign>mit\s+freundlichen\s+gr(?:ü|ue)(?:ß|ss)en|freundliche\s+gr(?:ü|ue)(?:ß|ss)e|viele\s+gr(?:ü|ue)(?:ß|ss)e|beste\s+gr(?:ü|ue)(?:ß|ss)e|herzliche\s+gr(?:ü|ue)(?:ß|ss)e|liebe\s+gr(?:ü|ue)(?:ß|ss)e|kind\s+regards|best\s+regards|warm\s+regards|regards|vg|mfg)\s*[,\-–]?\s*(?<name>(?:[\p{L}][\p{L}\.\-']*\s*){0,4})[.!]?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex SentenceStart = new(@"(^|[.!?]\s+)([\p{Ll}])", RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex DayPart = new(@"\b(heute|morgen|gestern|vorgestern|übermorgen)\s+(vormittag|mittag|nachmittag|abend|nacht)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Timeout);
    // Chat keeps a closing courtesy on its own line, with a single line break.
    private static readonly Regex ChatClosing = new(@"^(?<main>.+?[.!?])\s+(?<close>(?:danke|thanks|bis|viele\s+gr(?:ü|ue)(?:ß|ss)e|liebe\s+gr(?:ü|ue)(?:ß|ss)e|beste\s+gr(?:ü|ue)(?:ß|ss)e)\b[^.!?]*[.!?]?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Timeout);
    private static readonly HashSet<string> GreetingStop = new(StringComparer.OrdinalIgnoreCase)
    {
        "ich","wir","du","ihr","es","sie","er","vielen","danke","hiermit","das","dies","heute","anbei","hier",
        "mein","meine","kannst","können","wollte","würde","bitte","hab","habe","hoffe","bin","sende","schicke",
        "möchte","freue","bedanke","für","über","zur","zum","wegen","bezüglich","mit"
    };
    private static readonly HashSet<string> SmallWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "und","von","zu","am","im","an","der","die","das","dem","den","des","zusammen"
    };
    private static readonly HashSet<string> Pronouns = new(StringComparer.OrdinalIgnoreCase)
    {
        "ich","wir","du","ihr","er","sie","es","das","die","der","den","dem","mein","meine","dein","unser",
        "kann","kannst","möchte","wollte","habe","hab","bin","sende","schicke","danke","vielen","bitte"
    };
    // Conservative list: only these common non-noun starters are lowercased after a greeting.
    // Courtesy pronouns ("Sie", "Ihnen", "Ihr", "Ihre") and anything noun-like stay untouched.
    private static readonly HashSet<string> LowercaseAfterGreeting = new(StringComparer.OrdinalIgnoreCase)
    {
        "vielen","danke","wir","ich","hiermit","anbei","hoffentlich","gerne","gern","könnte","könnten",
        "würde","würden","bitte","mein","meine","unser","unsere","für","über","bezüglich","wegen","herzlichen"
    };

    /// <summary>
    /// A dictated e-mail: a formal salutation or a sign-off is strong evidence even outside a
    /// mail app. A casual "Hallo" alone stays chat.
    /// </summary>
    public static bool LooksLikeEmail(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        var value = text.Trim();
        return SignOff.IsMatch(value) || FormalGreeting.IsMatch(value) || (GreetingStart.IsMatch(value) && GreetingWithTitle.IsMatch(value));
    }

    public static string Format(string text, WritingSurface surface = WritingSurface.Neutral)
    {
        if (string.IsNullOrWhiteSpace(text)) return text;
        if (text.IndexOfAny(['`', '{', '}', '[', ']', ';', '=', '\\', '/', '@', '"', '„', '“']) >= 0) return text;
        try
        {
            var words = Whitespace.Replace(text, " ").Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
            if (words.Count == 0) return text;

            string? greeting = null;
            var index = 0;
            var greetingMatch = GreetingStart.Match(string.Join(' ', words));
            if (greetingMatch.Success)
            {
                var head = greetingMatch.Groups["head"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
                index = head;
                while (index < words.Count && index < head + 4 && !GreetingStop.Contains(Clean(words[index])) && !words[index].EndsWith(':')) index++;
                greeting = string.Join(' ', words.Take(index).Select(Clean));
            }
            var rest = string.Join(' ', words.Skip(index)).Trim();

            string? signOff = null;
            var signName = "";
            var signMatch = SignOff.Match(rest);
            if (signMatch.Success)
            {
                signOff = signMatch.Groups["sign"].Value;
                signName = signMatch.Groups["name"].Value.Trim().TrimEnd('.', ',', '!', '?', ';', ':');
                rest = rest[..signMatch.Index].Trim().TrimEnd(',', ';', ':');
            }
            if (greeting is null && signOff is null) return text;
            // A bare greeting is not a message body: never turn "Hallo!" into "Hallo, ".
            if (greeting is not null && signOff is null && rest.Length == 0) return text;

            // A messenger keeps single line breaks even when a sign-off was dictated.
            var email = surface == WritingSurface.Email
                || (surface != WritingSurface.Chat && ((greeting is not null && (FormalGreeting.IsMatch(greeting) || GreetingWithTitle.IsMatch(greeting))) || signOff is not null));
            var body = email ? Sentence(rest) : Chat(rest);
            if (email && greeting is not null) body = LowercaseGreetingStart(body);
            var greetingText = greeting is null ? "" : TitleCase(greeting);
            var signText = signOff is null ? "" : SignOffText(signOff);
            var nameText = string.IsNullOrWhiteSpace(signName) ? "" : TitleCase(signName);

            if (email)
            {
                var parts = new List<string>();
                if (greetingText.Length > 0) parts.Add(greetingText + ",");
                if (body.Length > 0) parts.Add(body);
                if (signText.Length > 0) parts.Add(signText + (nameText.Length > 0 ? "\n" + nameText : ""));
                return string.Join("\n\n", parts);
            }
            var chat = (greetingText.Length > 0 ? greetingText + ", " : "") + body;
            if (signText.Length > 0) chat = chat.TrimEnd() + "\n" + signText + (nameText.Length > 0 ? "\n" + nameText : "");
            return chat;
        }
        catch (RegexMatchTimeoutException) { return text; }
    }

    /// <summary>Capitalises the day part of "heute nachmittag" (German nouns).</summary>
    public static string CapitalizeDayParts(string text) => DayPart.Replace(text, match =>
        match.Groups[1].Value + " " + char.ToUpperInvariant(match.Groups[2].Value[0]) + match.Groups[2].Value[1..]);

    private static string Sentence(string value)
    {
        value = value.Trim().Trim(',', ';', ':', ' ');
        if (value.Length == 0) return "";
        value = CapitalizeSentences(UpperFirst(value));
        return Finish(value);
    }

    private static string Chat(string value)
    {
        value = value.Trim().Trim(',', ';', ':', ' ');
        if (value.Length == 0) return "";
        if (!Pronouns.Contains(value.Split(' ', 2)[0].Trim(',', '.', '!', '?'))) value = UpperFirst(value);
        // The message body continues after "Greeting, " - only new sentences are capitalised.
        value = Regex.Replace(value, @"(?<=[.!?]\s)([\p{Ll}])", match => char.ToUpperInvariant(match.Groups[1].Value[0]).ToString(),
            RegexOptions.CultureInvariant, Timeout);
        value = Finish(value);
        var closing = ChatClosing.Match(value);
        return closing.Success ? closing.Groups["main"].Value.Trim() + "\n" + closing.Groups["close"].Value.Trim() : value;
    }

    /// <summary>
    /// Lowercases the very first word after a greeting only when it is a known non-noun starter.
    /// Runs after sentence capitalisation, so later sentences keep their capitals.
    /// </summary>
    private static string LowercaseGreetingStart(string value)
    {
        var length = 0;
        while (length < value.Length && char.IsLetter(value[length])) length++;
        if (length == 0 || !LowercaseAfterGreeting.Contains(value[..length])) return value;
        return value[..length].ToLowerInvariant() + value[length..];
    }

    private static string CapitalizeSentences(string value) =>
        SentenceStart.Replace(value, match => match.Groups[1].Value + char.ToUpperInvariant(match.Groups[2].Value[0]));

    private static string Finish(string value)
    {
        if (value.Length == 0) return value;
        if (char.IsLetterOrDigit(value[^1]) || value[^1] is ',' or ';' or ':') value = value.TrimEnd(',', ';', ':') + ".";
        return value;
    }

    private static string UpperFirst(string value) =>
        value.Length == 0 ? value : char.ToUpperInvariant(value[0]) + value[1..];

    private static string TitleCase(string value)
    {
        var words = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var index = 0; index < words.Length; index++)
        {
            var lower = words[index].ToLowerInvariant();
            words[index] = index > 0 && SmallWords.Contains(lower) ? lower : UpperFirst(lower);
        }
        return string.Join(' ', words);
    }

    private static string SignOffText(string value)
    {
        var lower = value.ToLowerInvariant();
        if (lower.StartsWith("mit freundlichen") || lower.StartsWith("mfg")) return "Mit freundlichen Grüßen";
        if (lower.StartsWith("viele") || lower == "vg") return "Viele Grüße";
        if (lower.StartsWith("beste")) return "Beste Grüße";
        if (lower.StartsWith("herzliche")) return "Herzliche Grüße";
        if (lower.StartsWith("liebe")) return "Liebe Grüße";
        if (lower.StartsWith("freundliche")) return "Freundliche Grüße";
        if (lower.StartsWith("kind")) return "Kind regards";
        if (lower.StartsWith("best")) return "Best regards";
        if (lower.StartsWith("warm")) return "Warm regards";
        if (lower.StartsWith("regards")) return "Regards";
        return TitleCase(value);
    }

    private static string Clean(string value) => value.Trim(',', '.', '!', '?', ':', ';');
}
