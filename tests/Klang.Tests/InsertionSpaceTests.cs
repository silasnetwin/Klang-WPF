using Klang.App;
using Xunit;

namespace Klang.Tests;

/// <summary>
/// The trailing-space option is ported from Handy's append_trailing_space setting: one space
/// after dictated text, never after existing whitespace and never after an empty result.
/// </summary>
public sealed class InsertionSpaceTests
{
    [Theory]
    [InlineData("Hallo", true, "Hallo ")]
    [InlineData("Hallo", false, "Hallo")]
    [InlineData("Hallo ", true, "Hallo ")]
    [InlineData("Hallo\n", true, "Hallo\n")]
    [InlineData("", true, "")]
    public void TrailingSpaceIsAppendedAtMostOnce(string text, bool enabled, string expected) =>
        Assert.Equal(expected, AppController.WithTrailingSpace(text, enabled));

    [Theory]
    // A second dictation in the same window continues the sentence: one separator space.
    [InlineData("Nächster Satz.", "Erster Satz.", true, " Nächster Satz.")]
    // Already separated by the trailing-space option or by punctuation of the new text.
    [InlineData("Nächster Satz.", "Erster Satz. ", true, "Nächster Satz.")]
    [InlineData(" Nächster Satz.", "Erster Satz.", true, " Nächster Satz.")]
    // A different window (or no earlier delivery) starts clean.
    [InlineData("Nächster Satz.", "Erster Satz.", false, "Nächster Satz.")]
    [InlineData("Nächster Satz.", "", true, "Nächster Satz.")]
    public void LeadingSpaceSeparatesBackToBackDictations(string text, string previous, bool sameWindow, string expected) =>
        Assert.Equal(expected, AppController.WithLeadingSpace(text, previous, sameWindow));
}
