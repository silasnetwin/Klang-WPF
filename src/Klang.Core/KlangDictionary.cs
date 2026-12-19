namespace Klang.Core;

/// <summary>A word or phrase the recognizer often hears wrong, with the intended spelling.</summary>
public sealed record DictionaryRule(string Heard, string Intended);

/// <summary>
/// The built-in German dictionary. It is applied by the deterministic post-processing pass,
/// and the user can add, edit or delete their own rules on top. The automatic recognition
/// prompt carries only the user's own curated terms, never the built-in vocabulary.
/// </summary>
public static class KlangDictionary
{
    public static IReadOnlyList<DictionaryRule> Defaults { get; } =
    [
        new("Diggr", "Digger"),
        new("Dekker", "Digger"),
        new("W lan", "WLAN"),
        new("W Lan", "WLAN"),
        new("Wlan", "WLAN"),
        new("E mail", "E-Mail"),
        new("E Mail", "E-Mail"),
        new("I Phone", "iPhone"),
        new("i phone", "iPhone"),
        new("Whats App", "WhatsApp"),
        new("You Tube", "YouTube"),
        new("Git Hub", "GitHub"),
        new("Open Code", "OpenCode"),
        new("Dis cord", "Discord"),
        new("In sta Gram", "Instagram"),
        new("Insta Gram", "Instagram"),
        new("Tik Tok", "TikTok"),
        new("Net Flix", "Netflix"),
        new("Pay Pal", "PayPal"),
        new("Linked In", "LinkedIn"),
        new("Micro soft", "Microsoft"),
        new("Win dows", "Windows"),
        new("Sona Bar", "Klang"),
        new("SonaBar", "Klang")
    ];

    /// <summary>
    /// Terms for the Whisper initial prompt. Only user-curated vocabulary is included by
    /// default; the built-in vocabulary packs are added only when the caller asks for them.
    /// </summary>
    public static IReadOnlyList<string> PromptTerms(IEnumerable<string> customWords, IEnumerable<VocabularyCorrection> corrections, bool includeTechVocabulary = false, bool includeBusinessVocabulary = false)
    {
        var terms = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string? value)
        {
            var text = value?.Trim();
            if (string.IsNullOrWhiteSpace(text)) return;
            // A hash lookup keeps a 1,000-word vocabulary linear instead of quadratic.
            if (seen.Add(text)) terms.Add(text);
        }
        // The user's own words and names come first: they matter most inside the token budget.
        foreach (var word in customWords) Add(word);
        foreach (var correction in corrections) Add(correction.Intended);
        // Only the highest-value anchors: the full context blocks would blow the 224-token window.
        if (includeTechVocabulary) foreach (var term in TechVocabulary.PromptAnchors) Add(term);
        if (includeBusinessVocabulary) foreach (var term in BusinessVocabulary.PromptAnchors) Add(term);
        return terms;
    }

    /// <summary>True for writing surfaces where technical terms belong in the recognition prompt.</summary>
    public static bool IsTechnicalSurface(WritingSurface surface) => surface is WritingSurface.Code or WritingSurface.Terminal;

    /// <summary>
    /// A short style hint in the selected language. It contains no vocabulary of its own, so
    /// similar-sounding words are not pulled toward English jargon.
    /// </summary>
    public static string StyleAnchor(string? language)
    {
        var lang = (language ?? "de").Trim().ToLowerInvariant();
        if (lang.StartsWith("gsw", StringComparison.Ordinal))
            return "Deutsch, korrekte Rechtschreibung und Zeichensetzung. Schweizerdeutsch verstehen, aber in Hochdeutsch ausgeben.";
        if (lang.StartsWith("de", StringComparison.Ordinal))
            return "Deutsch, korrekte Rechtschreibung, Groß- und Kleinschreibung und Zeichensetzung.";
        if (lang.StartsWith("en", StringComparison.Ordinal))
            return "English, correct spelling, capitalization and punctuation.";
        // "auto" and other languages get no anchor: an English hint would bias the language.
        return "";
    }

    /// <summary>
    /// The automatic Whisper initial prompt for dictation: a short style anchor plus the
    /// user's curated words, imported contact names and corrections. Built-in tech
    /// vocabulary is only added for code or terminal surfaces, business vocabulary only for
    /// email surfaces, and each only when its pack is enabled. Deterministic post-processing
    /// still corrects those terms after transcription.
    /// </summary>
    public static string WhisperPrompt(string? language, WritingSurface surface, IEnumerable<string>? customWords, IEnumerable<string>? importedNames, IEnumerable<VocabularyCorrection>? corrections, bool techVocabulary = false, bool businessVocabulary = false)
    {
        var terms = PromptTerms(
            (customWords ?? []).Concat(importedNames ?? []),
            corrections ?? [],
            includeTechVocabulary: techVocabulary && IsTechnicalSurface(surface),
            includeBusinessVocabulary: businessVocabulary && surface == WritingSurface.Email);
        var parts = new List<string>();
        var length = 0;
        void Add(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            var text = value.Trim();
            if (text.Length > 160) return;
            if (parts.Contains(text, StringComparer.OrdinalIgnoreCase)) return;
            if (length + text.Length + 1 > VocabularyPrompt.PromptCharacterBudget) return;
            parts.Add(text);
            length += text.Length + 2;
        }
        Add(StyleAnchor(language));
        foreach (var term in terms) Add(term);
        return string.Join(" ", parts);
    }

    /// <summary>Applies the built-in rules. Custom rules are applied afterwards so they win.</summary>
    public static string ApplyDefaults(string text) => OutputPipeline.ApplyVocabulary(text, Defaults.Select(rule => new VocabularyCorrection(rule.Heard, rule.Intended)));
}
