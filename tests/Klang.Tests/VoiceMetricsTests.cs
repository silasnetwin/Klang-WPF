using Microsoft.Data.Sqlite;
using Klang.Core;
using Klang.Storage;
using Xunit;

namespace Klang.Tests;

public sealed class VoiceMetricsTests:IDisposable
{
    private readonly string root=Path.Combine(Path.GetTempPath(),"Klang-voice-"+Guid.NewGuid());
    private static HistoryEntry Entry(string id,DateTimeOffset stamp)=>new(0,stamp,"one two three four five six","One two three four five six.",3,"auto","chrome.exe","parakeet") {DeliveryId=id,ElapsedSeconds=4,ProcessingSeconds=1,RecognitionSeconds=.6,InsertionSeconds=.1};
    [Fact] public void NewDailyVoiceMeasurementsAreReceiptDeduplicatedAndPersistWithoutTranscripts()
    {
        var repository=new HistoryRepository(root);var stamp=new DateTimeOffset(2026,11,28,12,0,0,TimeSpan.Zero);
        foreach(var outcome in new[]{DeliveryOutcome.Cancelled,DeliveryOutcome.Failed,DeliveryOutcome.Unverified})Assert.False(repository.AddDeliveredDictation(Entry(outcome.ToString(),stamp),outcome,false));
        repository.AddDeliveredDictation(Entry("one",stamp),DeliveryOutcome.Confirmed,false);repository.AddDeliveredDictation(Entry("one",stamp),DeliveryOutcome.Confirmed,false);
        repository.AddDeliveredDictation(Entry("two",stamp) with{Duration=9,ElapsedSeconds=10,Language="en",RecognitionSeconds=null},DeliveryOutcome.Confirmed,false);
        repository.Add(Entry("meeting",stamp) with{Application="Meeting"},false);
        var reopened=new HistoryRepository(root);var summary=VoiceMetrics.Summarize(reopened.VoiceDays(),new(DateOnly.MinValue,DateOnly.MaxValue));
        Assert.Empty(reopened.Search());Assert.Equal(2,summary.Dictations);Assert.Equal(12,summary.Words);Assert.Equal(12,summary.RecordingSeconds);Assert.Equal(60,summary.WordsPerMinute);Assert.Equal(6,summary.TypicalWords);Assert.Equal(2,summary.ChangedOutputs);Assert.Equal(1,summary.RecognitionCount);Assert.Equal(.6,summary.RecognitionSeconds);Assert.Equal(2,summary.InsertionCount);Assert.Equal(.2,summary.InsertionSeconds,6);Assert.False(summary.EnoughData);
    }
    [Fact] public void AdditiveVoiceUpgradePreservesLegacyStatisticsAndDoesNotInventTimings()
    {
        var repository=new HistoryRepository(root);repository.Add(Entry("legacy",DateTimeOffset.Now) with{DeliveryId=null},false);
        using(var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=Path.Combine(root,"klang.db")}.ToString())){db.Open();using var cmd=db.CreateCommand();cmd.CommandText="DROP TABLE voice_daily";cmd.ExecuteNonQuery();}
        var upgraded=new HistoryRepository(root);Assert.Empty(upgraded.VoiceDays());Assert.Equal(6,upgraded.Insights().Lifetime.Sum(x=>x.Words));
    }
    [Theory][InlineData(double.NaN)][InlineData(-1)][InlineData(2)][InlineData(double.PositiveInfinity)]
    public void InvalidStageTimingsDoNotCountAsMeasured(double value)
    {
        var repository=new HistoryRepository(root);repository.AddDeliveredDictation(Entry("bad",DateTimeOffset.Now) with{RecognitionSeconds=value,InsertionSeconds=value},DeliveryOutcome.Confirmed,false);var row=Assert.Single(repository.VoiceDays());Assert.Equal(0,row.RecognitionCount);Assert.Equal(0,row.InsertionCount);Assert.Equal(1,row.Dictations);
    }
    [Fact] public void VoicePeriodsAndUnknownLanguageRemainExplicit()
    {
        var day=new DateOnly(2026,11,28);VoiceDay Row(DateOnly d)=>new(d,"auto",5,100,30,2,3,1.2,5,.5);
        var result=VoiceMetrics.Summarize(new[]{Row(day),Row(day.AddDays(-1))},new(day,day));Assert.Equal(5,result.Dictations);Assert.True(result.EnoughData);Assert.Equal(200,result.WordsPerMinute);Assert.Equal("Not reported by engine",VoiceMetrics.LanguageLabel("auto"));Assert.Equal("German",VoiceMetrics.LanguageLabel("de"));
    }
    [Theory][InlineData("DiscordCanary.exe","Discord Canary")][InlineData("chrome.exe","Google Chrome")][InlineData("private-project.exe","Other applications")][InlineData("C:/Users/secret.exe","Other applications")]
    public void SharedArtworkUsesOnlyPublicAllowlistedAppNames(string input,string expected)=>Assert.Equal(expected,VoiceMetrics.ShareApplication(input));
    [Fact] public void TypingCalibrationRequiresExactPassageReasonableDurationAndSpeed()
    {
        var text=new string('a',100);Assert.Equal(40,VoiceMetrics.Calibrate(text,text,TimeSpan.FromSeconds(30)));Assert.Null(VoiceMetrics.Calibrate(text,text,TimeSpan.FromSeconds(1)));Assert.Null(VoiceMetrics.Calibrate(text,text,TimeSpan.FromSeconds(400)));Assert.Null(VoiceMetrics.Calibrate(text,"changed",TimeSpan.FromSeconds(30)));
    }
    [Fact] public void AggregateDayMatchesExistingLocalCalendarWithoutStoringOffsetOrTranscript()
    {
        var stamp=new DateTimeOffset(2026,11,28,23,30,0,TimeSpan.FromHours(-5));var repository=new HistoryRepository(root);repository.AddDeliveredDictation(Entry("zone",stamp),DeliveryOutcome.Confirmed,false);
        Assert.Equal(DateOnly.FromDateTime(stamp.LocalDateTime),Assert.Single(repository.VoiceDays()).Day);Assert.Equal(Assert.Single(repository.Insights().Daily).Day,Assert.Single(repository.VoiceDays()).Day);
    }
    [Theory][InlineData(null)][InlineData(double.NaN)][InlineData(1d)]
    public void MissingOrInvalidEndToEndTimingCannotSupplyStageCoverage(double? elapsed)
    {
        var repository=new HistoryRepository(root);repository.AddDeliveredDictation(Entry("bad-parent",DateTimeOffset.Now) with{ElapsedSeconds=elapsed},DeliveryOutcome.Confirmed,false);var row=Assert.Single(repository.VoiceDays());Assert.Equal(0,row.RecognitionCount);Assert.Equal(0,row.InsertionCount);Assert.Equal(6,row.Words);
    }
    [Fact] public void ResetStatisticsIncludesNewAggregates()
    {var repository=new HistoryRepository(root);repository.AddDeliveredDictation(Entry("one",DateTimeOffset.Now),DeliveryOutcome.Confirmed,false);repository.ResetStatistics();Assert.Empty(repository.VoiceDays());}
    public void Dispose(){SqliteConnection.ClearAllPools();if(Directory.Exists(root))Directory.Delete(root,true);}
}
