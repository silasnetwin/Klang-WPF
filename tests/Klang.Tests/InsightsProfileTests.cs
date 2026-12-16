using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using Klang.App;
using Klang.Core;
using Xunit;
using Application = System.Windows.Application;

namespace Klang.Tests;

/// <summary>
/// Covers the local voice profile builder: pace percentiles, application categories,
/// streaks and the seven day heatmap, the voice summary, the milestone countdown and
/// the six share cards.
/// </summary>
public sealed class InsightsProfileTests
{
    private static readonly DateTime Now = new(2026, 5, 20, 12, 0, 0, DateTimeKind.Local);
    private static readonly InsightsSnapshot NoUsage = new([], [], [], [], 0);

    // ------------------------------------------------------------ percentile

    [Theory]
    [InlineData(60, "Top 50 %")]
    [InlineData(70, "Top 20 %")]
    [InlineData(80, "Top 20 %")]
    [InlineData(100, "Top 5 %")]
    [InlineData(110, "Top 5 %")]
    [InlineData(130, "Top 1 %")]
    [InlineData(140, "Top 1 %")]
    [InlineData(160, "Top 0,1 %")]
    [InlineData(170, "Top 0,1 %")]
    public void SpeakingPaceMapsToThePercentileBands(int wpm, string expected)
    {
        var profile = Build(snapshot: Usage(wpm, 60));
        Assert.Equal(wpm, profile.Wpm);
        Assert.Equal(expected, profile.PercentileLabel);
    }

    [Fact]
    public void MissingRecordingTimesLeaveThePercentileEmpty()
    {
        var empty = Build();
        Assert.Equal(0, empty.Wpm);
        Assert.Equal("–", empty.PercentileLabel);
        // Words without any recording time cannot be rated either.
        Assert.Equal("–", Build(snapshot: Usage(120, 0)).PercentileLabel);
    }

    // ------------------------------------------------------------ categories

    [Theory]
    [InlineData("chrome.exe", "KI-Prompts")]
    [InlineData("discord.exe", "Persönliche Nachrichten")]
    [InlineData("outlook.exe", "E-Mails")]
    [InlineData("code.exe", "Sonstige Aufgaben")]
    [InlineData("slack.exe", "Arbeitsnachrichten")]
    [InlineData("chatgpt.exe", "KI-Prompts")]
    public void ApplicationsMapToTheDocumentedWritingCategories(string application, string expected) =>
        Assert.Equal(expected, Assert.Single(Build([Entry(application)]).Apps).Category);

    [Fact]
    public void AppsUsedCountsDistinctApplicationsAndSharesSumToOneHundred()
    {
        var profile = Build([Entry("chrome.exe"), Entry("chrome.exe"), Entry("discord.exe"), Entry("outlook.exe")]);

        Assert.Equal(3, profile.AppsUsed);
        Assert.Equal(3, profile.Apps.Count);
        Assert.Equal(100d, profile.Apps.Sum(app => app.Percent), 1);
        // Most dictations first: chrome 2 of 4, the rest one each.
        Assert.Equal("chrome.exe", profile.Apps[0].App);
        Assert.Equal(50d, profile.Apps[0].Percent);
        Assert.Equal(25d, profile.Apps[1].Percent);
        Assert.Equal(25d, profile.Apps[2].Percent);
    }

    [Fact]
    public void MeetingsAndFileTranscriptionsAreNotCountedAsApps()
    {
        var profile = Build([Entry("Meeting"), Entry("File transcription"), Entry("chrome.exe")]);

        Assert.Equal(1, profile.AppsUsed);
        Assert.Equal("chrome.exe", Assert.Single(profile.Apps).App);
    }

    // -------------------------------------------------------- streaks, heatmap

    [Fact]
    public void ConsecutiveDaysProduceCurrentAndLongestStreaks()
    {
        var snapshot = new InsightsSnapshot([], [
            Day(new DateOnly(2026, 5, 1), 10), Day(new DateOnly(2026, 5, 2), 10), Day(new DateOnly(2026, 5, 3), 10),
            Day(new DateOnly(2026, 5, 4), 10), Day(new DateOnly(2026, 5, 5), 10),
            Day(new DateOnly(2026, 5, 18), 10), Day(new DateOnly(2026, 5, 19), 10), Day(new DateOnly(2026, 5, 20), 10)
        ], [], [], 0);

        var profile = Build(snapshot: snapshot);

        Assert.Equal(3, profile.CurrentStreak);
        Assert.Equal(5, profile.LongestStreak);
    }

    [Fact]
    public void AStreakWithoutTodayStillCountsFromYesterday()
    {
        var snapshot = new InsightsSnapshot([], [Day(new DateOnly(2026, 5, 18), 10), Day(new DateOnly(2026, 5, 19), 10)], [], [], 0);

        Assert.Equal(2, Build(snapshot: snapshot).CurrentStreak);
    }

    [Fact]
    public void SevenDayWordsIsSevenZeroFilledCalendarDaysEndingToday()
    {
        var snapshot = new InsightsSnapshot([], [
            Day(new DateOnly(2026, 5, 14), 5),
            Day(new DateOnly(2026, 5, 18), 100),
            Day(new DateOnly(2026, 5, 18), 50),
            Day(new DateOnly(2026, 5, 20), 300),
            Day(new DateOnly(2026, 5, 21), 999)
        ], [], [], 0);

        var profile = Build(snapshot: snapshot);

        Assert.Equal(7, profile.SevenDayWords.Count);
        // 14 May is the oldest day of the window, same days aggregate and future days are ignored.
        Assert.Equal(new[] { 5, 0, 0, 0, 150, 0, 300 }, profile.SevenDayWords);
    }

    // --------------------------------------------------------- voice profile

    [Theory]
    [InlineData("chatgpt.exe", "Prompt-Architekt")]
    [InlineData("discord.exe", "Kommunikations-Profi")]
    [InlineData("slack.exe", "Kommunikations-Profi")]
    [InlineData("outlook.exe", "Schreib-Stratege")]
    [InlineData("code.exe", "Allround-Creator")]
    public void DominantCategoryPicksTheVoiceTitle(string application, string expected)
    {
        var profile = Build([Entry(application)]);

        Assert.Equal(expected, profile.VoiceTitle);
        Assert.False(string.IsNullOrWhiteSpace(profile.VoiceSummary));
        Assert.Contains("Deine Diktate drehen sich vor allem um", profile.VoiceSummary);
        Assert.Contains("Diktate", profile.VoiceSummary);
    }

    [Fact]
    public void EmptyHistoryGivesTheNoDataVoiceProfile()
    {
        var profile = Build();

        Assert.Equal("–", profile.VoiceTitle);
        Assert.Equal(
            "Noch nicht genug Diktate für ein Stimmprofil. Mit deiner ersten Aufnahme entstehen hier echte Auswertungen.",
            profile.VoiceSummary);
    }

    // ------------------------------------------------------------ milestone

    [Theory]
    [InlineData(0, 10000)]
    [InlineData(1234, 8766)]
    [InlineData(10000, 10000)]
    [InlineData(10001, 9999)]
    public void WordsToNextMilestoneCountsDownWithinTheCurrentTenThousand(int words, int expected)
    {
        var profile = Build(snapshot: Usage(words, 60));

        Assert.Equal(words, profile.TotalWords);
        Assert.Equal(expected, profile.WordsToNextMilestone);
    }

    // ----------------------------------------------------- carousel rendering

    [Fact]
    public void CarouselBuildsSixCardsAndRendersEachAtExportSize()
    {
        RunOnStaThread(() =>
        {
            var window = new ShareCarouselWindow(Profile());
            try
            {
                Assert.Equal(6, window.CardCount);
                for (var card = 0; card < window.CardCount; card++)
                {
                    var bitmap = window.RenderCardForTest(card);
                    Assert.NotNull(bitmap);
                    // 480 x 300 layout pixels at the 2x export scale.
                    Assert.Equal(960, bitmap.PixelWidth);
                    Assert.Equal(600, bitmap.PixelHeight);
                }
            }
            finally
            {
                window.Close();
            }
        });
    }

    // --------------------------------------------------------------- fixtures

    private static InsightsSnapshot Usage(int words, int seconds, params DailyUsage[] daily) =>
        new([new ApplicationUsage("chrome.exe", words, 1, seconds)], daily, [], [], 0);

    private static DailyUsage Day(DateOnly day, long words, long dictations = 1) =>
        new(day, "chrome.exe", words, dictations, 30);

    private static HistoryEntry Entry(string application, string text = "eins zwei drei") =>
        new(0, new DateTimeOffset(2026, 5, 20, 9, 0, 0, TimeSpan.Zero), text, text, 2, "de", application, "parakeet");

    private static InsightsProfileData Build(
        IReadOnlyList<HistoryEntry>? history = null,
        InsightsSnapshot? snapshot = null,
        AppSettings? settings = null) =>
        InsightsProfileBuilder.Build(snapshot ?? NoUsage, settings ?? new AppSettings(), history ?? [], Now);

    private static InsightsProfileData Profile() => new(
        Wpm: 96,
        PercentileLabel: "Top 5 %",
        TotalWords: 12340,
        MonthlyPercent: 12.5,
        Corrections: 9,
        CleanupCorrections: 6,
        DictionaryCorrections: 3,
        AppsUsed: 3,
        Apps:
        [
            new InsightsAppUsage("chrome.exe", "Dokumente", 8000, 5, 50),
            new InsightsAppUsage("chatgpt.exe", "KI-Prompts", 3000, 3, 30),
            new InsightsAppUsage("discord.exe", "Persönliche Nachrichten", 1340, 2, 20)
        ],
        CurrentStreak: 4,
        LongestStreak: 11,
        TopPhrase: "vielen dank",
        TopWord: "Klang",
        MostCorrectedWord: "ihre",
        VoiceTitle: "Schreib-Stratege",
        VoiceSummary: "Deine Diktate drehen sich vor allem um Dokumente (50 %).",
        CreatedAt: new DateTime(2026, 5, 1, 8, 0, 0),
        WordsToNextMilestone: 7660,
        ActiveTimeLabel: "Montags um 09:00 Uhr",
        ActiveApp: "chrome.exe",
        ActiveTimeDescription: "Deine aktivste Zeit ist montags um 09:00 Uhr mit 5 Diktaten, meistens in chrome.exe.",
        SevenDayWords: [0, 120, 0, 340, 90, 0, 210]);

    // ---------------------------------------------------------------- WPF host

    private static void RunOnStaThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception error) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "The carousel test thread did not finish.");
        if (failure is not null) throw new InvalidOperationException("Carousel verification failed", failure);
    }
}
