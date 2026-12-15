using System.Text.RegularExpressions;
namespace Klang.Core;

public static class SpeechCleanup
{
    /// <summary>Restores only approved capitalization. Never guesses a similar-sounding word.</summary>
    public static string UseDictionarySpelling(string text,IEnumerable<string> words)
    {
        if(text.Contains('`'))return text;
        var vocabulary=words.Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>x.Trim())
            .Where(x=>x.Length<=128).Distinct(StringComparer.OrdinalIgnoreCase).Take(1000)
            .OrderByDescending(x=>x.Length).ToDictionary(x=>x,StringComparer.OrdinalIgnoreCase);
        if(vocabulary.Count==0)return text;
        static bool Identifier(char value)=>char.IsLetterOrDigit(value)||value is '_' or '/' or '\\' or '@' or '-' or '.';
        try
        {
            return Regex.Replace(text,string.Join('|',vocabulary.Keys.Select(Regex.Escape)),match=>
            {
                var end=match.Index+match.Length;
                if(match.Index>0&&Identifier(text[match.Index-1]))return match.Value;
                if(end<text.Length&&Identifier(text[end])&&!(text[end]=='.'&&(end+1==text.Length||char.IsWhiteSpace(text[end+1]))))return match.Value;
                return vocabulary.TryGetValue(match.Value,out var spelling)?spelling:match.Value;
            },RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(50));
        }
        catch(RegexMatchTimeoutException){return text;}
    }

    /// <summary>Explicit German punctuation commands, enabled separately from inferred formatting.</summary>
    public static string ExpandSpokenPunctuation(string text)
    {
        if(text.IndexOfAny(['"','„','“','`','/','\\','@','=','{','}'])>=0 ||
            Regex.IsMatch(text,@"\b(?:Wort|Wörter|Ausdruck|Beispiel|Satzzeichen)\b",RegexOptions.IgnoreCase))return text;
        try{return Regex.Replace(text,@"(?<before>[\p{L}\p{N}]+)\s+(?<mark>punkt|komma|fragezeichen|ausrufezeichen)(?:\s+(?<next>[\p{L}\p{N}]+)|$)",match=>
        {
            var before=match.Groups["before"].Value;
            var next=match.Groups["next"].Value;
            if(Regex.IsMatch(before,@"^(?:der|den|dem|ein|einen|einem|kein|am|im|dieser|diesem|dieses)$",RegexOptions.IgnoreCase))return match.Value;
            // Decimal/version notation is ambiguous. Keep the spoken source rather than guessing.
            if(Regex.IsMatch(before,"^"+Number+"$",RegexOptions.IgnoreCase)&&Regex.IsMatch(next,"^"+Number+"$",RegexOptions.IgnoreCase))return match.Value;
            var mark=match.Groups["mark"].Value.ToLowerInvariant() switch{"komma"=>",","fragezeichen"=>"?","ausrufezeichen"=>"!",_=>"."};
            if(mark!=","&&next.Length>0&&!next.Skip(1).Any(char.IsUpper))next=char.ToUpperInvariant(next[0])+next[1..];
            return before+mark+(next.Length>0?" "+next:"");
        },RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(50));}
        catch(RegexMatchTimeoutException){return text;}
    }

    private const string Number = @"(?:\d{1,3}(?::\d{2})?|null|eins|ein|eine|zwei|drei|vier|fünf|sechs|sieben|acht|neun|zehn|elf|zwölf|dreizehn|vierzehn|fünfzehn|sechzehn|siebzehn|achtzehn|neunzehn|zwanzig)";

    /// <summary>Fast, safe normalization for common German/tech ASR spellings. No heavy dictionary, no RAM cost.</summary>
    public static string ApplyCommonGermanFixes(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return text;
        if (text.Contains('`') || text.Contains("```")) return text;
        // whole-word / phrase replacements only; keep it tiny and deterministic (<1ms)
        (string pattern, string replacement)[] fixes =
        [
            (@"\bW\s*-\s*Lan\b", "WLAN"),
            (@"\bW\s+Lan\b", "WLAN"),
            (@"\bWlan\b", "WLAN"),
            (@"\bE\s*-\s*Mail\b", "E-Mail"),
            (@"\bE\s+Mail\b", "E-Mail"),
            (@"\bEmail\b", "E-Mail"),
            (@"\bI\s*Phone\b", "iPhone"),
            (@"\bWhats\s*App\b", "WhatsApp"),
            (@"\bYou\s*Tube\b", "YouTube"),
            (@"\bMac\s*Book\b", "MacBook"),
            (@"\bGit\s*Hub\b", "GitHub"),
            (@"\bOpen\s*Code\b", "OpenCode"),
            (@"\bSona\s*Bar\b", "Klang"),
            // Common Whisper hearing errors for youth slang / names (safe, whole-word)
            (@"\bDiggr\b", "Digger"),
            (@"\bDekker\b", "Digger"),
            (@"\bDicker\b(?=[\s,.!?:;]|$)", "Digger"),
            // Typical German Whisper mishearing. The pronoun capture keeps the spoken capitalization.
            (@"\b(ich|wir|sie)\s+hicke(n)?\b", "$1 schicke$2"),
        ];
        try
        {
            foreach (var (pattern, replacement) in fixes)
                text = Regex.Replace(text, pattern, replacement, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(10));
        }
        catch (RegexMatchTimeoutException) { }
        return text;
    }
    public static string Correct(string text)=>ExplicitSelfCorrections.Apply(text);

    private static readonly HashSet<string> EmphasisWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "sehr","wirklich","gar","erst","nur","immer","noch","viel","recht","ziemlich","gerade"
    };

    // Single words that read as stutters. Interjections such as "ja", "nein" or "yeah"
    // are deliberately repeated for emphasis and stay untouched.
    private static readonly HashSet<string> StutterWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "ich","wir","du","er","sie","es","das","der","die","den","dem","und","oder","aber","dass","wenn",
        "ist","war","habe","hatte","wollte","möchte","kann","the","and","i","we","you","it","is","was","to"
    };

    /// <summary>Smooths stutters and doubled word runs without removing deliberate emphasis.</summary>
    public static string SmoothRepetitions(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Contains('`')) return text;
        try
        {
            return Regex.Replace(text,
                @"(?<![\p{L}\p{N}_])(?<phrase>\p{L}+(?:[\s,]+\p{L}+){0,3})(?:[\s,]+\k<phrase>)+(?![\p{L}\p{N}_])",
                match =>
                {
                    var phrase = match.Groups["phrase"].Value;
                    var words = Regex.Matches(phrase, @"\p{L}+");
                    var first = words[0].Value;
                    if (EmphasisWords.Contains(first)) return match.Value;
                    // A repeated single word is only a stutter for function words; "ja ja" or
                    // "yeah yeah yeah" is emphasis and must survive.
                    if (words.Count == 1 && !StutterWords.Contains(first)) return match.Value;
                    return Regex.Replace(phrase, @"\s+", " ");
                }, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(30));
        }
        catch (RegexMatchTimeoutException) { return text; }
    }

    public static string RemoveUnambiguousFillers(string text)
    {
        if (Regex.IsMatch(text, @"\b(?:Wort|word|phrase|Ausdruck|Beispiel|filler)\b", RegexOptions.IgnoreCase)) return text;
        if (text.IndexOfAny(['"', '„', '“', '`', '=', '{', '}', '/']) >= 0) return text;
        text = Regex.Replace(text, @"^(?:ähm?|uhm?|erm|quasi|sozusagen)\s*[,;]\s*", "", RegexOptions.IgnoreCase);
        // "um" is also a German preposition. Commas or speech pauses do not make it a safe filler.
        text = Regex.Replace(text, @",\s*(?:ähm?|uhm?|erm|quasi|sozusagen)\s*,\s*", ", ", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"(?<![\p{L}\p{N}_])(?:ähm?|uhm?|erm|quasi|sozusagen)(?![\p{L}\p{N}_])", "", RegexOptions.IgnoreCase);
        // "halt" is a particle mid-sentence, but also a verb/imperative ("halt mal an").
        text = Regex.Replace(text, @"(?<=\p{L})\s+halt(?=\s)(?!\s*(?:mal|an|fest|durch|aus|ein|bitte|die|den|das))", "", RegexOptions.IgnoreCase);
        return TextProcessing.Clean(text).TrimStart(',', ';', ' ');
    }

    public static string AddSentencePunctuation(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.IndexOfAny(['\n', '\r', '`', '{', '}', '[', ']', ';', '=', '\\', '/', '@', '"', '„', '“']) >= 0) return text;
        if (Regex.Matches(text, @"[\p{L}]+").Count < 3) return text;
        // Capitalise the start of every sentence, not just the first one.
        text = Regex.Replace(text, @"(^|[.!?]\s+)([\p{Ll}])(?!\p{Lu})", match => match.Groups[1].Value + char.ToUpperInvariant(match.Groups[2].Value[0]),
            RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(20));
        text = Regex.Replace(text, @"\s+([,.!?;:])", "$1", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(20));
        if (char.IsLetterOrDigit(text[^1]) || text[^1] is ',' or ';' or ':') text = text.TrimEnd(',', ';', ':') + ".";
        return text;
    }
}
