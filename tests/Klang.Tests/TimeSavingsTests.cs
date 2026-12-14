using Microsoft.Data.Sqlite;
using Klang.Core;
using Klang.Storage;
using Xunit;

namespace Klang.Tests;

public sealed class TimeSavingsTests:IDisposable
{
    private readonly string directory=Path.Combine(Path.GetTempPath(),"Klang-savings-"+Guid.NewGuid());
    private static readonly DateOnly Today=new(2026,11,27);
    [Theory]
    [InlineData("Today",2026,11,27)]
    [InlineData("This week",2026,11,23)]
    [InlineData("This month",2026,11,1)]
    [InlineData("This year",2026,1,1)]
    [InlineData("All time",1,1,1)]
    public void PeriodsUseInclusiveCalendarDates(string period,int year,int month,int day)
    {
        Assert.Equal(new SavingsRange(new(year,month,day),Today),SavingsRange.For(period,Today));
    }
    [Fact] public void MondayAndSundayStayInTheCorrectWeek()
    {
        Assert.Equal(new DateOnly(2026,11,23),SavingsRange.For("This week",new(2026,11,23)).Start);
        Assert.Equal(new DateOnly(2026,11,23),SavingsRange.For("This week",new(2026,11,29)).Start);
    }
    [Fact] public void SavingsUseOneWallClockIntervalAndPreserveNegativeResults()
    {
        var result=TimeSavings.Calculate([new(Today,2,1,40,75)],new(Today,Today),40);
        Assert.Equal(-15,result.SavedSeconds);Assert.Equal(1,result.MissingDictations);
        Assert.Equal(60,result.TypingSeconds);Assert.Equal(75,result.ElapsedSeconds);
    }
    [Fact] public void CustomDatesExcludeOtherDaysAndIncludeBothBoundaries()
    {
        var days=new[]{new SavingsDay(Today.AddDays(-1),1,1,10,1),new(Today,1,1,20,2),new(Today.AddDays(1),1,1,30,3)};
        var result=TimeSavings.Calculate(days,new(Today,Today.AddDays(1)),40);
        Assert.Equal(50,result.MeasuredWords);Assert.Equal(5,result.ElapsedSeconds);
    }
    [Fact] public void InvalidRangeOrTypingBaselineCannotProduceAClaim()
    {
        Assert.Throws<ArgumentException>(()=>TimeSavings.Calculate([],new(Today,Today.AddDays(-1)),40));
        Assert.Throws<ArgumentOutOfRangeException>(()=>TimeSavings.Calculate([],new(Today,Today),0));
    }
    private HistoryEntry Entry=>new(0,new DateTimeOffset(2026,11,27,12,0,0,TimeSpan.Zero),"private words","private words",3,"de","Notepad.exe","parakeet")
        {ElapsedSeconds=5,DeliveryId="approved-delivery"};
    [Fact] public void ConfirmedDeliveryIsIdempotentAndMetadataSurvivesWithoutText()
    {
        var db=new HistoryRepository(directory);db.Add(Entry,false);db.Add(Entry,false);
        var reopened=new HistoryRepository(directory);Assert.Empty(reopened.Search());
        Assert.Equal(1,reopened.Statistics().Single().Dictations);
        var day=Assert.Single(reopened.TimeSavingsDays());Assert.Equal(1,day.MeasuredDictations);Assert.Equal(2,day.MeasuredWords);Assert.Equal(5,day.ElapsedSeconds);
        Assert.Equal(DateOnly.FromDateTime(Entry.Timestamp.LocalDateTime),day.Day);
        db.ResetStatistics();Assert.Empty(db.TimeSavingsDays());
        db.Add(Entry,false);Assert.Equal(1,Assert.Single(db.TimeSavingsDays()).MeasuredDictations);
    }
    [Fact] public void UntimedAndInvalidMeasurementsDoNotFabricateSavingsAndMeetingsAreExcluded()
    {
        var db=new HistoryRepository(directory);
        db.Add(Entry with{ElapsedSeconds=null,DeliveryId=null},false);
        db.Add(Entry with{ElapsedSeconds=1,DeliveryId=null},false);
        db.Add(Entry with{ElapsedSeconds=double.NaN,DeliveryId=null},false);
        db.Add(Entry with{Application="Meeting"},false);
        var day=Assert.Single(db.TimeSavingsDays());Assert.Equal(3,day.TotalDictations);Assert.Equal(0,day.MeasuredDictations);
        Assert.Equal(0,day.MeasuredWords);Assert.Equal(0,day.ElapsedSeconds);
    }
    [Fact] public void ExistingDatabaseIsExtendedWithoutBackfillingInventedTimings()
    {
        var db=new HistoryRepository(directory);db.Add(Entry with{ElapsedSeconds=null,DeliveryId=null},true);
        using(var connection=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=Path.Combine(directory,"klang.db")}.ToString()))
        {
            connection.Open();using var command=connection.CreateCommand();command.CommandText="DROP TABLE savings_daily; DROP TABLE delivery_receipts";command.ExecuteNonQuery();
        }
        var migrated=new HistoryRepository(directory);Assert.Single(migrated.Search());
        var day=Assert.Single(migrated.TimeSavingsDays());Assert.Equal(1,day.TotalDictations);Assert.Equal(0,day.MeasuredDictations);
    }
    [Fact] public void BaselinePersistsAndDefaultsDoNotAlterThePersonalDictionary()
    {
        var settings=new AppSettings{TypingWordsPerMinute=57,CustomWords=["PersonalName"]};
        var store=new SettingsStore(directory);store.Save(settings);var loaded=store.Load();
        Assert.Equal(57,loaded.TypingWordsPerMinute);Assert.Equal("PersonalName",Assert.Single(loaded.CustomWords));
        Assert.Equal(40,new AppSettings().TypingWordsPerMinute);
    }
    public void Dispose(){SqliteConnection.ClearAllPools();if(Directory.Exists(directory))Directory.Delete(directory,true);}
}
