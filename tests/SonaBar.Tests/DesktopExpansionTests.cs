using Microsoft.Data.Sqlite;
using SonaBar.Core;
using SonaBar.Storage;
using Xunit;
namespace SonaBar.Tests;
public sealed class DesktopExpansionTests:IDisposable
{
    private readonly string root=Path.Combine(Path.GetTempPath(),"SonaBar-desktop-"+Guid.NewGuid());
    [Theory]
    [InlineData(DesktopProcessingProfile.Eco)]
    [InlineData(DesktopProcessingProfile.Balanced)]
    [InlineData(DesktopProcessingProfile.Maximum)]
    public void ResourceProfilesNeverChangeTheEngineOrPersonalData(DesktopProcessingProfile profile)
    {
        var settings=new AppSettings{UseCustomSpeechModel=true,SpeechModel="parakeet-tdt-0.6b-v3",Quality=SpeechQuality.Maximum,StoreHistory=false,CustomWords=["PrivateName"],SpokenInstructions=true};
        DesktopProcessingProfiles.Apply(settings,profile);
        Assert.Equal(profile,DesktopProcessingProfiles.Current(settings));Assert.Equal("parakeet-tdt-0.6b-v3",settings.SpeechModel);Assert.True(settings.UseCustomSpeechModel);Assert.Equal(SpeechQuality.Maximum,settings.Quality);Assert.False(settings.StoreHistory);Assert.Equal("PrivateName",Assert.Single(settings.CustomWords));Assert.True(settings.SpokenInstructions);
        if(profile==DesktopProcessingProfile.Eco){Assert.True(settings.QuietMode);Assert.Equal(ProcessingDevice.Cpu,settings.ProcessingDevice);Assert.InRange(settings.QuietParakeetThreads,1,2);}
    }
    [Fact] public void RecordingOverlayPositionPersistsWithoutEnablingHistory()
    {
        var store=new SettingsStore(root);var settings=new AppSettings{StoreHistory=false,OverlayPixelLeft=-1800,OverlayPixelTop=850};store.Save(settings);var actual=store.Load();
        Assert.False(actual.StoreHistory);Assert.Equal(-1800,actual.OverlayPixelLeft);Assert.Equal(850,actual.OverlayPixelTop);
    }
    [Fact] public void EditingDeletingAndUndoingHistoryCannotReplayStatistics()
    {
        var repo=new HistoryRepository(root);var stamp=new DateTimeOffset(2026,11,27,12,0,0,TimeSpan.Zero);
        repo.AddDeliveredDictation(new(0,stamp,"one two three","",3,"en","Notepad.exe","test"){DeliveryId="delivery",ElapsedSeconds=4,ProcessingSeconds=1},DeliveryOutcome.Confirmed,true);
        var original=Assert.Single(repo.Search());var before=repo.Insights();
        Assert.True(repo.UpdateRetainedText(original.Id,"Edited text."));var edited=Assert.Single(repo.Search());Assert.Equal("one two three",edited.Original);Assert.Equal("Edited text.",edited.Enhanced);
        repo.Delete(original.Id);Assert.Empty(repo.Search());Assert.True(repo.RestoreRetainedEntry(edited));Assert.False(repo.RestoreRetainedEntry(original));Assert.Equal("Edited text.",Assert.Single(repo.Search()).Enhanced);
        var after=new HistoryRepository(root).Insights();Assert.Equal(before.Lifetime,after.Lifetime);Assert.Equal(before.Daily,after.Daily);Assert.Equal(before.HourlyActivity,after.HourlyActivity);Assert.Equal(before.Savings,after.Savings);Assert.Equal(before.Verified,after.Verified);
        Assert.False(repo.UpdateRetainedText(999,"Missing"));Assert.Throws<ArgumentException>(()=>repo.UpdateRetainedText(original.Id,""));Assert.Throws<ArgumentException>(()=>repo.UpdateRetainedText(original.Id,new('a',50001)));Assert.Throws<ArgumentException>(()=>repo.RestoreRetainedEntry(edited with{Id=0}));
    }
    [Theory]
    [InlineData("hello","chrome.exe","",true)]
    [InlineData("one\ntwo","chrome.exe","",false)]
    [InlineData("one\ntwo","chrome.exe","ChatGPT - Google Chrome",true)]
    [InlineData("one\ntwo","Notepad.exe","",true)]
    [InlineData("echo test","pwsh.exe","",false)]
    [InlineData("echo test","WindowsTerminal.exe","",false)]
    [InlineData("one\ntwo","Code.exe","",false)]
    [InlineData("hello\u001b","Notepad.exe","",false)]
    public void ExplicitReplayRefusesTerminalExecutionAndUnknownMultilineContexts(string text,string application,string title,bool allowed)=>Assert.Equal(allowed,TranscriptReplayPolicy.Allows(text,application,title));
    public void Dispose(){SqliteConnection.ClearAllPools();if(Directory.Exists(root))Directory.Delete(root,true);}
}
