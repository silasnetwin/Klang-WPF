using Klang.Core;
using Xunit;

namespace Klang.Tests;

public sealed class SpeakerLabelsTests
{
    private static TranscriptSegment Segment(double start, double end, string text, string speaker = "") =>
        new(TimeSpan.FromSeconds(start), TimeSpan.FromSeconds(end), text, speaker);

    [Fact]
    public void ConsecutiveSegmentsOfTheSameSpeakerBecomeOneParagraph()
    {
        var text = SpeakerLabels.Text(
        [
            Segment(0, 1, "Hallo", "Speaker 1"),
            Segment(1, 2, "zusammen.", "Speaker 1"),
            Segment(2, 3, "Guten Tag.", "Speaker 2"),
            Segment(3, 4, "Wie geht es?", "Speaker 1")
        ]);
        Assert.Equal("Sprecher 1: Hallo zusammen.\n\nSprecher 2: Guten Tag.\n\nSprecher 1: Wie geht es?", text);
    }

    [Fact]
    public void SubtitlesGetTheSpeakerPrefix()
    {
        var prefixed = SpeakerLabels.Prefix([Segment(0, 1, "Hallo", "Speaker 3"), Segment(1, 2, "Ohne Sprecher")]);
        Assert.Equal("Sprecher 3: Hallo", prefixed[0].Text);
        Assert.Equal("Ohne Sprecher", prefixed[1].Text);
        Assert.Equal("", prefixed[1].Speaker);
    }

    [Fact]
    public void SummaryCountsDistinctSpeakers()
    {
        Assert.Equal("", SpeakerLabels.Summary([]));
        Assert.Equal("1 Sprecher", SpeakerLabels.Summary([Segment(0, 1, "a", "Speaker 1"), Segment(1, 2, "b", "Speaker 1")]));
        Assert.Equal("2 Sprecher", SpeakerLabels.Summary([Segment(0, 1, "a", "Speaker 1"), Segment(1, 2, "b", "Speaker 2")]));
    }

    [Fact]
    public void TurnsMergeTheSameSpeakerAndKeepTheTimeRange()
    {
        var turns = SpeakerLabels.Turns(
        [
            Segment(0, 1.5, "Hallo", "Speaker 1"),
            Segment(1.5, 3, "zusammen.", "Speaker 1"),
            Segment(3, 4.2, "Guten Tag.", "Speaker 2")
        ]);
        Assert.Equal(2, turns.Count);
        Assert.Equal("Sprecher 1", turns[0].Speaker);
        Assert.Equal(TimeSpan.Zero, turns[0].Start);
        Assert.Equal(TimeSpan.FromSeconds(3), turns[0].End);
        Assert.Equal("Hallo zusammen.", turns[0].Text);
        Assert.Equal("Sprecher 2", turns[1].Speaker);
    }

    [Fact]
    public void RenameUsesDisplayNamesAndKeepsOthers()
    {
        var segments = new[] { Segment(0, 1, "a", "Speaker 1"), Segment(1, 2, "b", "Speaker 2") };
        Assert.Equal(["Sprecher 1", "Sprecher 2"], SpeakerLabels.Speakers(segments));
        var renamed = SpeakerLabels.Rename(segments, new Dictionary<string, string> { ["Sprecher 1"] = "Anna", ["Sprecher 2"] = " " });
        Assert.Equal("Anna", renamed[0].Speaker);
        Assert.Equal("Speaker 2", renamed[1].Speaker);
        Assert.Equal(["Anna", "Sprecher 2"], SpeakerLabels.Speakers(renamed));
    }

    [Fact]
    public void UnknownSpeakerStaysReadable()
    {
        Assert.Equal("Unbekannt", SpeakerLabels.Display("Unknown speaker"));
        Assert.Equal("Unbekannt: text", SpeakerLabels.Text([Segment(0, 1, "text", "Unknown speaker")]));
    }
}
