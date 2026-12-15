using Klang.Core;
using Xunit;

namespace Klang.Tests;

public sealed class BusinessVocabularyTests
{
    [Fact]
    public void BusinessPresetIsOnByDefault()
    {
        Assert.True(new AppSettings().BusinessVocabulary);
        Assert.True(new AppSettings().TechVocabulary);
    }

    [Theory]
    [InlineData("GmbH und Co KG", "GmbH & Co. KG")]
    [InlineData("Umsatzsteuer ID", "USt-IdNr.")]
    [InlineData("z b", "z. B.")]
    [InlineData("Mönchen Gladbach", "Mönchengladbach")]
    [InlineData("dsgvo", "DSGVO")]
    [InlineData("iban", "IBAN")]
    [InlineData("finanzamt", "Finanzamt")]
    public void BusinessTermsAreRestored(string heard, string expected)
        => Assert.Equal(expected, BusinessVocabulary.Apply(heard));

    [Theory]
    [InlineData("essen")]
    [InlineData("kg")]
    [InlineData("ag")]
    public void EverydayWordsAreNotOverCorrected(string text)
        => Assert.Equal(text, BusinessVocabulary.Apply(text));

    [Fact]
    public void CuratedListCoversTheRequestedCategories()
    {
        Assert.InRange(BusinessVocabulary.Terms.Count, 180, 260);
        Assert.Equal(BusinessVocabulary.Terms.Count, BusinessVocabulary.Terms.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        foreach (var term in new[] { "GmbH", "GmbH & Co. KG", "UG (haftungsbeschränkt)", "USt-IdNr.", "DSGVO", "GoBD", "ELSTER", "DATEV", "SEPA", "IBAN", "BIC", "z. B.", "i. d. R.", "Mönchengladbach", "Zürich", "Graz" })
            Assert.Contains(term, BusinessVocabulary.Terms);
    }

    [Fact]
    public void WhisperPromptAddsBusinessAnchorsOnlyWhenEnabled()
    {
        var withBusiness = VocabularyPrompt.Build("de", KlangDictionary.PromptTerms([], [], includeBusinessVocabulary: true));
        Assert.Contains("DSGVO", withBusiness);
        Assert.Contains("USt-IdNr.", withBusiness);
        var without = VocabularyPrompt.Build("de", KlangDictionary.PromptTerms([], []));
        Assert.DoesNotContain("DSGVO", without);
    }

    [Fact]
    public void BothPresetsStayInsideThePromptBudget()
    {
        var prompt = VocabularyPrompt.Build("de", KlangDictionary.PromptTerms([], [], includeTechVocabulary: true, includeBusinessVocabulary: true));
        Assert.True(prompt.Length <= VocabularyPrompt.PromptCharacterBudget, $"prompt={prompt.Length}");
        Assert.Contains("Supabase", prompt);
        Assert.Contains("GoBD", prompt);
    }

    [Fact]
    public void ToggleControlsThePostProcessingPass()
    {
        var settings = new AppSettings { BusinessVocabulary = true };
        Assert.Contains("GmbH & Co. KG", OutputPipeline.Prepare("Die GmbH und Co KG hat uns geschrieben.", settings));
        settings.BusinessVocabulary = false;
        Assert.DoesNotContain("GmbH & Co. KG", OutputPipeline.Prepare("Die GmbH und Co KG hat uns geschrieben.", settings));
    }
}
