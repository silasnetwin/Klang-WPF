using Microsoft.Data.Sqlite;
using SonaBar.Core;
using SonaBar.Storage;
using Xunit;

namespace SonaBar.Tests;

public sealed class InsightsAccuracyTests:IDisposable
{
    private readonly string root=Path.Combine(Path.GetTempPath(),"SonaBar-insights-"+Guid.NewGuid());
    [Theory][InlineData("- • ...",0)][InlineData("Hallo Welt!",2)][InlineData("GitHub build_report 10:30",3)][InlineData("Hello — world",2)]
    public void WordCountsExcludePunctuationOnlyTokens(string text,int expected)=>Assert.Equal(expected,InsightsMetrics.WordCount(text));
    [Fact] public void PercentageLabelsSumToOneHundredWithStableRemainders()
    {
        var rows=InsightsMetrics.Percentages(new[]{("C",1d),("B",1d),("A",1d)});
        Assert.Equal(new[]{34,33,33},rows.Select(x=>x.Percent));Assert.Equal("A",rows[0].Name);Assert.Equal(100,rows.Sum(x=>x.Percent));
        Assert.Empty(InsightsMetrics.Percentages(new[]{("zero",0d)}));
    }
    [Fact] public void TwoDictationsAndSixWordsAreNotEnoughForHeadlineButNegativeMeasurementIsPreserved()
    {
        var estimate=new SavingsEstimate(2,2,6,9,9.7);
        Assert.Equal(-.7,estimate.SavedSeconds,6);Assert.False(InsightsMetrics.HasEnoughSavingsData(estimate));
        Assert.True(InsightsMetrics.HasEnoughSavingsData(new(10,10,100,150,160)));
        Assert.False(InsightsMetrics.HasEnoughSavingsData(new(10,10,99,148.5,160)));
    }
    [Fact] public void StreaksHandleGapsYesterdayFutureAndDuplicateDays()
    {
        var today=new DateOnly(2026,11,27);
        var result=InsightsMetrics.Streaks(new[]{today.AddDays(-1),today.AddDays(-1),today.AddDays(-2),today.AddDays(-10),today.AddDays(1)},today);
        Assert.Equal((2,2),result);Assert.Equal((0,0),InsightsMetrics.Streaks([],today));
    }
    private static HistoryEntry Entry(string id,string text="one two three four")=>new(0,DateTimeOffset.Now,text,text,2,"de","chrome.exe","parakeet")
        {DeliveryId=id,ElapsedSeconds=3,ProcessingSeconds=1};
    [Fact] public void ControlledOutcomesDeduplicateAndPersistWithoutHistoryOrNonDictationInflation()
    {
        var repository=new HistoryRepository(root);
        foreach(var outcome in new[]{DeliveryOutcome.Cancelled,DeliveryOutcome.Failed,DeliveryOutcome.Unverified})Assert.False(repository.AddDeliveredDictation(Entry(outcome.ToString()),outcome,false));
        repository.AddDeliveredDictation(Entry("one"),DeliveryOutcome.Confirmed,false);
        repository.AddDeliveredDictation(Entry("one"),DeliveryOutcome.Confirmed,false);
        repository.AddDeliveredDictation(Entry("two") with{Enhanced="One two three four.",Application="DiscordCanary.exe",Duration=4,ElapsedSeconds=5},DeliveryOutcome.Confirmed,false);
        repository.Add(Entry("meeting") with{Application="Meeting"},false);
        repository.Add(Entry("file") with{Application="File transcription"},false);
        var reopened=new HistoryRepository(root);var data=reopened.Insights();
        Assert.Empty(reopened.Search());Assert.Equal(4,reopened.Statistics().Sum(x=>x.Dictations));
        Assert.Equal(2,data.Lifetime.Sum(x=>x.Dictations));Assert.Equal(8,data.Lifetime.Sum(x=>x.Words));Assert.Equal(6,data.Lifetime.Sum(x=>x.RecordingSeconds));
        Assert.Equal(80,data.Lifetime.Sum(x=>x.Words)*60/data.Lifetime.Sum(x=>x.RecordingSeconds));
        Assert.Equal(1,data.Verified.Sum(x=>x.Improved));Assert.Equal(2,data.Verified.Sum(x=>x.ProcessingCount));Assert.Equal(2,data.Verified.Sum(x=>x.ProcessingSeconds));
        Assert.Equal(8,data.Savings.Sum(x=>x.MeasuredWords));Assert.Equal(8,data.Savings.Sum(x=>x.ElapsedSeconds));Assert.Equal(2,reopened.DailyActivity(false).Values.Sum());
    }
    [Fact] public void DisabledTranscriptHistoryDoesNotApplyRetentionToExistingEntries()
    {
        var repository=new HistoryRepository(root);
        var oldEntry=new HistoryEntry(0,DateTimeOffset.UtcNow.AddDays(-60),"retained transcript","",4,"en","notepad.exe","test");
        repository.Add(oldEntry,true);

        repository.Add(Entry("new-aggregate-only","new activity"),false,30);

        Assert.Equal("retained transcript",Assert.Single(repository.Search()).Original);
        Assert.Equal(2,repository.Statistics().Sum(row=>row.Dictations));
    }
    [Fact] public void ExistingStatisticsSurviveAdditiveUpgradeWithoutInventedImprovementOrTimingCoverage()
    {
        var repository=new HistoryRepository(root);repository.Add(Entry("legacy") with{ElapsedSeconds=null,ProcessingSeconds=null,Enhanced="One two three four."},false);
        using(var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=Path.Combine(root,"sonabar.db")}.ToString()))
        {db.Open();using var command=db.CreateCommand();command.CommandText="DROP TABLE dictation_verified_daily; DROP TABLE hourly_activity";command.ExecuteNonQuery();}
        var upgraded=new HistoryRepository(root).Insights();Assert.Equal(4,upgraded.Lifetime.Sum(x=>x.Words));Assert.Equal(1,upgraded.LegacyImprovements);Assert.Empty(upgraded.Verified);Assert.Empty(upgraded.HourlyActivity);Assert.Equal(0,upgraded.Savings.Sum(x=>x.MeasuredDictations));
    }
    [Fact] public void CategoryMappingsPersistWithoutClassifyingUnmappedBrowsers()
    {
        var settings=new AppSettings{ApplicationCategories=new(){{"DiscordCanary.exe","Personal messages"}}};var store=new SettingsStore(root);store.Save(settings);var loaded=store.Load();
        Assert.Equal("Personal messages",loaded.ApplicationCategories["discordcanary.exe"]);Assert.Equal("Unclassified",loaded.ApplicationCategories.GetValueOrDefault("chrome.exe","Unclassified"));
    }
    [Theory][InlineData(-1)][InlineData(double.NaN)]
    public void InvalidRecordingDurationsCannotCreateSuccessfulStatistics(double duration)
    {
        var repository=new HistoryRepository(root);Assert.Throws<InvalidDataException>(()=>repository.AddDeliveredDictation(Entry("invalid") with{Duration=duration},DeliveryOutcome.Confirmed,false));Assert.Empty(repository.Insights().Lifetime);
    }
    [Fact] public void WorkflowExclusionsAreCaseInsensitiveWithoutDeletingStoredStatistics()
    {
        var repository=new HistoryRepository(root);repository.Add(Entry("meeting") with{Application="meeting"},false);repository.Add(Entry("file") with{Application="FILE TRANSCRIPTION"},false);
        Assert.Equal(2,repository.Statistics().Sum(x=>x.Dictations));Assert.Empty(repository.Insights().Lifetime);Assert.Empty(repository.Insights().Daily);Assert.Empty(repository.DailyActivity(false));
    }
    [Theory][InlineData(-1)][InlineData(4)][InlineData(double.NaN)]
    public void InvalidProcessingLatencyDoesNotCreateMeasurementCoverage(double latency)
    {
        var repository=new HistoryRepository(root);repository.AddDeliveredDictation(Entry("invalid") with{ProcessingSeconds=latency},DeliveryOutcome.Confirmed,false);
        Assert.Equal(1,repository.Insights().Lifetime.Sum(x=>x.Dictations));Assert.Equal(0,repository.Insights().Verified.Sum(x=>x.ProcessingCount));
    }
    public void Dispose(){SqliteConnection.ClearAllPools();if(Directory.Exists(root))Directory.Delete(root,true);}
}
