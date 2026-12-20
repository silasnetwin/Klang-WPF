using Klang.Core;
using Xunit;

namespace Klang.Tests;

public sealed class SelectionPresetsTests
{
    [Fact]
    public void ThePopoverOffersTheEverydayPresetsInOrder()
        => Assert.Equal(["improve", "grammar", "shorten", "expand", "professional", "casual", "bullets", "tasks"], SelectionPresets.All.Select(preset => preset.ActionId));

    [Theory]
    [InlineData(true, "Deutsch")]
    [InlineData(false, "Englisch")]
    public void TranslationTargetsTheOtherLanguage(bool sourceIsEnglish, string expected)
        => Assert.Equal(expected, SelectionPresets.TranslateTarget(sourceIsEnglish));
}
