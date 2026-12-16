using Klang.Core;
using Xunit;

namespace Klang.Tests;

public sealed class LiveTranscriptTests
{
    [Fact]
    public void LivePreviewIsEnabledByDefault() => Assert.True(new AppSettings().LivePreview);

    [Fact]
    public void EmptyAggregatorHasNoDisplayText()
    {
        var aggregator = new LiveTranscriptAggregator();
        Assert.True(aggregator.IsEmpty);
        Assert.False(aggregator.IsTruncated);
        Assert.Equal("", aggregator.Text);
        Assert.Equal("", aggregator.DisplayText);
    }

    [Fact]
    public void PartialUpdatesReplaceInsteadOfAppend()
    {
        var aggregator = new LiveTranscriptAggregator();
        aggregator.Update("Hallo");
        aggregator.Update("Hallo Welt");
        Assert.Equal("Hallo Welt", aggregator.Text);
        aggregator.Update("Ein ganz neuer Satz");
        Assert.Equal("Ein ganz neuer Satz", aggregator.Text);
    }

    [Fact]
    public void LongTextKeepsTheNewestWordsWithinTheLimit()
    {
        var words = Enumerable.Range(1, 100).Select(index => "Wort" + index).ToArray();
        var aggregator = new LiveTranscriptAggregator();
        aggregator.Update(string.Join(' ', words));
        Assert.True(aggregator.IsTruncated);
        Assert.True(aggregator.Text.Length <= LiveTranscriptAggregator.MaxCharacters);
        Assert.EndsWith(words[^1], aggregator.Text);
        Assert.Contains(words[^2], aggregator.Text.Split(' '));
        // Every visible token is a whole source word, never a cut fragment.
        var source = words.ToHashSet();
        Assert.All(aggregator.Text.Split(' '), token => Assert.Contains(token, source));
    }

    [Fact]
    public void ExactlyMaxCharactersIsNotTruncated()
    {
        var text = new string('a', LiveTranscriptAggregator.MaxCharacters);
        var aggregator = new LiveTranscriptAggregator();
        aggregator.Update(text);
        Assert.False(aggregator.IsTruncated);
        Assert.Equal(text, aggregator.Text);
    }

    [Fact]
    public void ClearResetsTextAndTruncation()
    {
        var aggregator = new LiveTranscriptAggregator();
        aggregator.Update(string.Join(' ', Enumerable.Range(1, 100).Select(index => "Wort" + index)));
        Assert.False(aggregator.IsEmpty);
        aggregator.Clear();
        Assert.True(aggregator.IsEmpty);
        Assert.False(aggregator.IsTruncated);
        Assert.Equal("", aggregator.Text);
        Assert.Equal("", aggregator.DisplayText);
    }

    [Theory]
    [InlineData("  Hallo \r\n\t Welt  ", "Hallo Welt")]
    [InlineData("Zeile eins\r\nZeile zwei\r\n\r\nZeile drei", "Zeile eins Zeile zwei Zeile drei")]
    [InlineData("   ", "")]
    public void WhitespaceAndNewlinesCollapse(string input, string expected)
    {
        var aggregator = new LiveTranscriptAggregator();
        aggregator.Update(input);
        Assert.Equal(expected, aggregator.Text);
        Assert.Equal(expected, aggregator.DisplayText);
    }

    [Fact]
    public void NullOrBlankPartialIsIgnored()
    {
        var aggregator = new LiveTranscriptAggregator();
        aggregator.Update("Bleibt stehen");
        aggregator.Update(null);
        aggregator.Update("");
        aggregator.Update("   \r\n\t ");
        Assert.Equal("Bleibt stehen", aggregator.Text);
        Assert.False(aggregator.IsTruncated);
    }

    [Fact]
    public void CasingIsPreserved()
    {
        const string text = "Hallo WELT, GitHub und iPhone bleiben exakt so.";
        var aggregator = new LiveTranscriptAggregator();
        aggregator.Update(text);
        Assert.Equal(text, aggregator.Text);
    }
}
