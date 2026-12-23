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

    /// <summary>True when the text contains an explicit spoken correction marker.</summary>
    public static bool HasSelfCorrectionMarker(string text) => ExplicitSelfCorrections.HasMarker(text);

    /// <summary>
    /// Explicit German punctuation commands, enabled separately from inferred formatting.
    /// Covers the common marks, including the split spellings a recognizer may produce
    /// ("Ausrufe Zeichen") and a trailing sentence period after the command.
    /// </summary>
    public static string ExpandSpokenPunctuation(string text)
    {
        if(string.IsNullOrEmpty(text))return text;
        if(text.IndexOfAny(['"','„','“','`','/','\\','@','=','{','}'])>=0 ||
            Regex.IsMatch(text,@"\b(?:Wort|Wörter|Ausdruck|Beispiel|Satzzeichen)\b",RegexOptions.IgnoreCase))return text;
        const string markNames=@"punkt|komma|koma|frage\s*zeichen|ausrufe\s*zeichen|doppel\s*punkt|semi\s*kolon|semikolon|gedanken\s*strich";
        // A dictation that is only the mark word is a test or a command, not prose.
        var standalone=MarkCharacter(text.Trim());
        if(standalone is "." or "," or "!" or "?" or ":" or ";" or "–")return standalone;
        try
        {
            return Regex.Replace(text,
                // The recognizer often adds its own period/comma before the spoken command
                // ("Hallo. Punkt"); consume it so the command still applies. The same
                // applies to punctuation it puts after the command.
                @"(?<before>[\p{L}\p{N}]+)[ \t,;:.!?]*[ \t]+(?<mark>"+markNames+@")[ \t,;:.!?]*(?:[ \t]+(?<next>[\p{L}\p{N}]+)|$)",
                match =>
                {
                    var before=match.Groups["before"].Value;
                    var next=match.Groups["next"].Value;
                    // Articles, prepositions and common verbs mean the word is being talked about, not used.
                    if(Regex.IsMatch(before,@"^(?:der|die|das|den|dem|des|ein|eine|einen|einem|einer|kein|keine|keinen|am|im|über|von|dieser|diese|dieses|diesem|mag|brauche|nutze|setze|schreibe|heißt|bedeutet|ist|sind|war|nenne)$",RegexOptions.IgnoreCase))return match.Value;
                    var name=Regex.Replace(match.Groups["mark"].Value.ToLowerInvariant(),@"\s+","");
                    // Decimal/version notation is ambiguous. Keep the spoken source rather than guessing.
                    if((name is "punkt" or "komma")&&Regex.IsMatch(before,"^"+Number+"$",RegexOptions.IgnoreCase)&&Regex.IsMatch(next,"^"+Number+"$",RegexOptions.IgnoreCase))return match.Value;
                    var mark=MarkCharacter(name) ?? ".";
                    // Only a sentence end starts the next word with a capital letter.
                    if(mark is "." or "!" or "?" && next.Length>0&&!next.Skip(1).Any(char.IsUpper))
                        next=char.ToUpperInvariant(next[0])+next[1..];
                    // The dash keeps a space before it.
                    var leading=mark is "–" ? " " : "";
                    return before+leading+mark+(next.Length>0?" "+next:"");
                },
                RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(50));
        }
        catch(RegexMatchTimeoutException){return text;}
    }

    /// <summary>The symbol for a spoken mark name, tolerant of spaces, case and trailing punctuation.</summary>
    private static string? MarkCharacter(string name) => Regex.Replace((name ?? "").ToLowerInvariant(), @"[^\p{L}]", "") switch
    {
        "punkt" => ".",
        "komma" or "koma" => ",",
        "fragezeichen" => "?",
        "ausrufezeichen" => "!",
        "doppelpunkt" => ":",
        "semikolon" => ";",
        "gedankenstrich" => "–",
        _ => null
    };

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

    // Whisper sometimes emits a short made-up tail after silence (often prompt words or subtitle
    // boilerplate). Removing it must never touch dictated content: only a final dangling fragment
    // is considered, and only when it is a known hallucination or is built entirely from the
    // recognition prompt/custom vocabulary that biased the model.
    public static string RemoveTrailingHallucinations(string text, IEnumerable<string>? promptWords = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return text;
        var trimmed = text.TrimEnd();
        foreach (var pattern in TrailingHallucinations)
        {
            var match = pattern.Match(trimmed);
            if (match.Success && match.Index > 0)
            {
                var kept = trimmed[..match.Index].TrimEnd();
                if (kept.Length > 0) return kept;
            }
        }
        var leak = PromptLeakWords(promptWords);
        if (leak.Count == 0) return text;
        // Only a final fragment after sentence punctuation / a line break / a long gap is suspect.
        var tail = Regex.Match(trimmed, @"(?<=[.!?\n\r])\s+(?<tail>[^\n\r.!?]{1,80})\s*[.!?]?\s*$", RegexOptions.CultureInvariant);
        if (!tail.Success || tail.Index < 8) return text;
        var words = Regex.Matches(tail.Groups["tail"].Value, @"[\p{L}][\p{L}\p{N}'-]*").Select(m => m.Value).ToList();
        if (words.Count < 2 || words.Count > 6) return text;
        var leakHits = words.Count(word => leak.Contains(word));
        var allLeak = leakHits == words.Count;
        // Prompt-echo tails are usually the biased names/brand terms themselves; allow one stray
        // capitalized name token, but only when the tail is mostly leaked prompt words.
        var mostlyLeakNameSoup = leakHits >= 2 && leakHits >= words.Count - 1 && words.All(word => char.IsUpper(word[0]));
        if (!allLeak && !mostlyLeakNameSoup) return text;
        var keptTail = trimmed[..tail.Index].TrimEnd();
        return keptTail.Length > 0 ? keptTail : text;
    }

    private static HashSet<string> PromptLeakWords(IEnumerable<string>? promptWords)
    {
        var words = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void AddToken(string? value)
        {
            foreach (Match match in Regex.Matches(value ?? "", @"[\p{L}][\p{L}\p{N}'-]*"))
            {
                var token = match.Value;
                if (token.Length > 1) words.Add(token);
                // "SilasNet" should also count as "Silas" and "Net" so prompt-echo tails are caught.
                foreach (var part in Regex.Split(token, @"(?<=[\p{Ll}])(?=[\p{Lu}])"))
                    if (part.Length > 1) words.Add(part);
            }
        }
        foreach (var word in promptWords ?? []) AddToken(word);
        return words;
    }

    private static readonly Regex[] TrailingHallucinations =
    [
        new(@"(?:^|\s+)(?:untertitel(?:ung)?(?:\s+der\s+amara\.org-?community)?|subtitles?\s+(?:by|from)\s+.+|thanks?\s+for\s+watching(?:\s+this\s+video)?|thank\s+you\s+for\s+watching(?:\s+this\s+video)?|vielen\s+dank\s+f(?:ü|u)rs\s+zuschauen|danke\s+f(?:ü|u)rs\s+zuschauen|bitte\s+abonnieren(?:\s+sie\s+den\s+kanal)?)\s*[.!?…]*\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.RightToLeft),
    ];

    private static readonly TimeSpan Quick = TimeSpan.FromMilliseconds(20);
    // After a comma German continues the sentence: these are never nouns or names.
    private static readonly Regex CommaConjunction = new(@",\s+(?<word>Dass|Weil|Wenn|Aber|Oder|Und|Denn|Sondern|Obwohl|Während|Damit|Da|Eigentlich)\b", RegexOptions.CultureInvariant, Quick);
    private static readonly Regex CommaVerbPronoun = new(@",\s+(?<word>Wiege|Habe|Hab|Bin|Komme|Gehe|Mache|Brauche|Schicke|Treffe|Warte|Kann|Muss|Will|Werde)\s+(?<pronoun>ich|du|er|sie|es|wir|ihr)\b", RegexOptions.CultureInvariant, Quick);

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
        var words = Regex.Matches(text, @"[\p{L}]+").Count;
        // Capitalise the start of every sentence, not just the first one. Short fragments
        // are capitalised too ("hallo" -> "Hallo") but do not get an invented final mark.
        text = Regex.Replace(text, @"(^|[.!?]\s+)([\p{Ll}])(?!\p{Lu})", match => match.Groups[1].Value + char.ToUpperInvariant(match.Groups[2].Value[0]),
            RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(20));
        text = Regex.Replace(text, @"\s+([,.!?;:])", "$1", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(20));
        if (words < 3) return text;
        // Only a missing end mark is added. A deliberately dictated comma, semicolon or
        // colon at the end must survive instead of being rewritten to a period.
        if (char.IsLetterOrDigit(text[^1])) text += ".";
        return text;
    }

    /// <summary>
    /// After a comma German continues the sentence: conjunctions and a finite verb before
    /// a pronoun are lowercase. Nouns and names are never touched.
    /// </summary>
    public static string FixCommaCapitalization(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return text;
        try
        {
            text = CommaConjunction.Replace(text, match => ", " + match.Groups["word"].Value.ToLowerInvariant());
            text = CommaVerbPronoun.Replace(text, match => ", " + match.Groups["word"].Value.ToLowerInvariant() + " " + match.Groups["pronoun"].Value);
            return text;
        }
        catch (RegexMatchTimeoutException) { return text; }
    }
}
