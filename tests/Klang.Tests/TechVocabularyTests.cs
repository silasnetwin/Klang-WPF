using Klang.Core;
using Xunit;

namespace Klang.Tests;

public sealed class TechVocabularyTests
{
    [Theory]
    [InlineData("open code", "OpenCode")]
    [InlineData("claude code", "Claude Code")]
    [InlineData("super base", "Supabase")]
    [InlineData("next js", "Next.js")]
    [InlineData("tailwind css", "Tailwind CSS")]
    [InlineData("model context protocol", "Model Context Protocol")]
    [InlineData("type script", "TypeScript")]
    [InlineData("fast api", "FastAPI")]
    [InlineData("postgres sql", "PostgreSQL")]
    [InlineData("agents md", "AGENTS.md")]
    [InlineData("whisper cpp", "whisper.cpp")]
    [InlineData("faster whisper", "faster-whisper")]
    [InlineData("git hub", "GitHub")]
    public void MisheardTechTermsAreRestored(string heard, string expected)
        => Assert.Equal(expected, TechVocabulary.Apply(heard));

    [Theory]
    [InlineData("make it go")]
    [InlineData("the cursor moved")]
    [InlineData("push the branch")]
    [InlineData("a rust spot")]
    [InlineData("we need a pointer")]
    public void OrdinaryLanguageIsNotOverCorrected(string text)
        => Assert.Equal(text, TechVocabulary.Apply(text));

    [Fact]
    public void TermsAreUniqueAndCoverTheCuratedList()
    {
        Assert.Equal(TechVocabulary.Terms.Count, TechVocabulary.Terms.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.InRange(TechVocabulary.Terms.Count, 300, 330);
        Assert.Contains("Vibe Coding", TechVocabulary.Terms);
        Assert.Contains("AGENTS.md", TechVocabulary.Terms);
        Assert.Contains("Tailwind CSS", TechVocabulary.Terms);
        Assert.Contains("whisper.cpp", TechVocabulary.Terms);
    }

    [Fact]
    public void ContextBlockStaysCompleteWhileAnchorsStayCompact()
    {
        Assert.Contains("MCP", TechVocabulary.ContextBlock);
        Assert.Contains("Tailwind CSS", TechVocabulary.ContextBlock);
        var anchors = string.Join(", ", TechVocabulary.PromptAnchors);
        Assert.True(anchors.Length <= 210, $"anchors={anchors.Length}");
        Assert.Contains("Supabase", anchors);
        Assert.Contains("Next.js", anchors);
    }

    [Fact]
    public void WhisperPromptCombinesUserWordsAndTechAnchorsWithinBudget()
    {
        var prompt = VocabularyPrompt.Build("de", KlangDictionary.PromptTerms(["Mara"], [], includeTechVocabulary: true));
        Assert.Contains("Mara", prompt);
        Assert.Contains("Supabase", prompt);
        Assert.Contains("Next.js", prompt);
        Assert.True(prompt.Length <= VocabularyPrompt.PromptCharacterBudget, $"prompt={prompt.Length}");
        var without = VocabularyPrompt.Build("de", KlangDictionary.PromptTerms(["Mara"], []));
        Assert.DoesNotContain("Supabase", without);
    }

    [Fact]
    public void TechVocabularyIsOnByDefaultAndCanBeDisabled()
    {
        var settings = new AppSettings();
        Assert.True(settings.TechVocabulary);
        var corrected = OutputPipeline.Prepare("ich nutze super base und next js", settings);
        Assert.Contains("Supabase", corrected);
        Assert.Contains("Next.js", corrected);
        settings.TechVocabulary = false;
        var unchanged = OutputPipeline.Prepare("ich nutze super base und next js", settings);
        Assert.DoesNotContain("Supabase", unchanged);
        Assert.DoesNotContain("Next.js", unchanged);
    }

    [Fact]
    public void ApplyIsIdempotent()
    {
        const string text = "open code mit next js und tailwind css";
        var once = TechVocabulary.Apply(text);
        Assert.Equal(once, TechVocabulary.Apply(once));
    }
}
