namespace Klang.Core;

/// <summary>A word or phrase the recognizer often hears wrong, with the intended spelling.</summary>
public sealed record DictionaryRule(string Heard, string Intended);

/// <summary>
/// The built-in German dictionary. It is applied to the Whisper prompt and to the
/// post-processing pass, and the user can add, edit or delete their own rules on top.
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

    /// <summary>Terms that go into the Whisper initial prompt: brands, tech words and the user's own names.</summary>
    public static IReadOnlyList<string> PromptTerms(IEnumerable<string> customWords, IEnumerable<VocabularyCorrection> corrections, bool includeTechVocabulary = false, bool includeBusinessVocabulary = false)
    {
        var terms = new List<string>();
        void Add(string? value)
        {
            var text = value?.Trim();
            if (string.IsNullOrWhiteSpace(text)) return;
            if (!terms.Contains(text, StringComparer.OrdinalIgnoreCase)) terms.Add(text);
        }
        foreach (var rule in Defaults) Add(rule.Intended);
        foreach (var correction in corrections) Add(correction.Intended);
        foreach (var word in customWords) Add(word);
        // Only the highest-value anchors: the full context blocks would blow the 224-token window.
        if (includeTechVocabulary) foreach (var term in TechVocabulary.PromptAnchors) Add(term);
        if (includeBusinessVocabulary) foreach (var term in BusinessVocabulary.PromptAnchors) Add(term);
        Add("Bro"); Add("stabil"); Add("krass"); Add("Digger"); Add("Nitro"); Add("JBL");
        return terms;
    }

    /// <summary>Applies the built-in rules. Custom rules are applied afterwards so they win.</summary>
    public static string ApplyDefaults(string text) => OutputPipeline.ApplyVocabulary(text, Defaults.Select(rule => new VocabularyCorrection(rule.Heard, rule.Intended)));
}
