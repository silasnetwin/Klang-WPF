using Klang.Core;
using Xunit;

namespace Klang.Tests;

/// <summary>
/// The automatic Whisper initial prompt must not teach the speech model a pile of English
/// jargon: every extra term pulls similar-sounding words (for example German slang) toward
/// the listed spelling. Only the user's own vocabulary belongs there by default.
/// </summary>
public sealed class WhisperPromptTests
{
    private static string Prompt(WritingSurface surface = WritingSurface.Neutral, string language = "de", bool tech = true, bool business = true) =>
        KlangDictionary.WhisperPrompt(language, surface, ["Klang", "Mara"], ["Frau Buchner"], [new VocabularyCorrection("digga", "Digger")], tech, business);

    [Fact]
    public void OrdinaryDictationPromptKeepsOnlyStyleAndUserTerms()
    {
        var prompt = Prompt();
        Assert.Contains("Deutsch", prompt);
        Assert.Contains("Mara", prompt);
        Assert.Contains("Klang", prompt);
        Assert.Contains("Frau Buchner", prompt);
        Assert.Contains("Digger", prompt);
        foreach (var jargon in new[] { "Supabase", "Next.js", "MCP", "DSGVO", "GmbH", "WLAN", "Discord", "Nitro", "JBL", "Bro", "stabil", "krass" })
            Assert.DoesNotContain(jargon, prompt, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void NeutralChatAndPromptSurfacesStayFreeOfVocabularyAnchors()
    {
        foreach (var surface in new[] { WritingSurface.Neutral, WritingSurface.Chat, WritingSurface.Prompt })
        {
            var prompt = Prompt(surface);
            Assert.DoesNotContain("Supabase", prompt);
            Assert.DoesNotContain("DSGVO", prompt);
        }
    }

    [Fact]
    public void TechnicalSurfacesAddTechAnchorsOnlyWhenThePackIsEnabled()
    {
        foreach (var surface in new[] { WritingSurface.Code, WritingSurface.Terminal })
        {
            Assert.Contains("Supabase", Prompt(surface, tech: true));
            Assert.DoesNotContain("Supabase", Prompt(surface, tech: false));
        }
    }

    [Fact]
    public void BusinessAnchorsBelongToEmailAndRespectTheToggle()
    {
        Assert.Contains("DSGVO", Prompt(WritingSurface.Email, tech: false, business: true));
        Assert.DoesNotContain("DSGVO", Prompt(WritingSurface.Email, tech: false, business: false));
        Assert.DoesNotContain("DSGVO", Prompt(WritingSurface.Neutral, tech: false, business: true));
    }

    [Fact]
    public void StyleAnchorFollowsTheSelectedLanguage()
    {
        Assert.StartsWith("Deutsch", Prompt(language: "de"));
        Assert.StartsWith("Deutsch", Prompt(language: "gsw"));
        Assert.Contains("Schweizerdeutsch", Prompt(language: "gsw"));
        Assert.StartsWith("English", Prompt(language: "en"));
        // Automatic and unsupported languages get no English hint that could switch the language.
        Assert.DoesNotContain("English", Prompt(language: "fr"));
        Assert.DoesNotContain("Deutsch", Prompt(language: "auto"));
    }

    [Fact]
    public void ImportedNamesAndCustomWordsReachEverySurface()
    {
        foreach (var surface in Enum.GetValues<WritingSurface>())
        {
            var prompt = Prompt(surface);
            Assert.Contains("Mara", prompt);
            Assert.Contains("Frau Buchner", prompt);
        }
    }

    [Fact]
    public void EmptyUserVocabularyStillProducesTheStyleAnchor()
        => Assert.Equal(KlangDictionary.StyleAnchor("de"), KlangDictionary.WhisperPrompt("de", WritingSurface.Neutral, null, null, null));

    [Fact]
    public void DefaultSettingsDoNotLeakVocabularyIntoTypicalDictation()
    {
        var settings = new AppSettings();
        var prompt = KlangDictionary.WhisperPrompt(settings.Language, WritingSurface.Neutral, settings.CustomWords, settings.ImportedNames, settings.VocabularyCorrections, settings.TechVocabulary, settings.BusinessVocabulary);
        Assert.Contains("Klang", prompt);
        Assert.DoesNotContain("Supabase", prompt);
        Assert.DoesNotContain("DSGVO", prompt);
    }

    [Fact]
    public void DuplicateAndBlankTermsAreAddedOnce()
    {
        var prompt = KlangDictionary.WhisperPrompt("de", WritingSurface.Neutral, ["Mara", "mara", "  ", ""], ["MARA"], null);
        Assert.Equal(1, prompt.Split(' ', StringSplitOptions.RemoveEmptyEntries).Count(part => part.Equals("Mara", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void PromptStaysWithinTheWhisperBudget()
    {
        var words = Enumerable.Range(0, 300).Select(index => "Wort" + index + new string('x', 12)).ToArray();
        var prompt = KlangDictionary.WhisperPrompt("de", WritingSurface.Neutral, words, null, null, true, true);
        Assert.True(prompt.Length <= VocabularyPrompt.PromptCharacterBudget, $"prompt={prompt.Length}");
    }

    [Fact]
    public void BuiltInDictionaryAndSlangStayOutOfPromptTerms()
    {
        var terms = KlangDictionary.PromptTerms(["Mara"], []);
        Assert.Contains("Mara", terms);
        Assert.DoesNotContain("WLAN", terms);
        Assert.DoesNotContain("Discord", terms);
        Assert.DoesNotContain("Bro", terms);
        Assert.DoesNotContain("JBL", terms);
    }

    [Fact]
    public void DeterministicPostProcessingStillCorrectsUnambiguousTerms()
    {
        var settings = new AppSettings { TechVocabulary = true, BusinessVocabulary = true };
        var text = OutputPipeline.Prepare("ich nutze super base, next js und die dsgvo", settings);
        Assert.Contains("Supabase", text);
        Assert.Contains("Next.js", text);
        Assert.Contains("DSGVO", text);
    }
}
