using Klang.Core;
using Klang.Storage;
using Xunit;
namespace Klang.Tests;
public sealed class StorageTests : IDisposable
{
    [Fact] public void TextImprovementsCountOnlyChangedNonemptyOutputs()
    {
        var repository=new HistoryRepository(directory);
        var entry=new HistoryEntry(0,DateTimeOffset.Now,"hello","Hello.",2,"en","Notepad.exe","base");
        repository.Add(entry,false);
        repository.Add(entry with { Original="same",Enhanced="same" },false);
        Assert.Equal(1,new HistoryRepository(directory).TextImprovements());
        repository.ResetStatistics();Assert.Equal(0,repository.TextImprovements());
    }
    [Fact] public void DailyCountsPersistWithoutTranscriptHistoryAndResetWithStatistics()
    {
        var repository=new HistoryRepository(directory);
        var stamp=DateTimeOffset.Now;
        var entry=new HistoryEntry(0,stamp,"private words","private words",3,"de","Notepad.exe","parakeet");
        repository.Add(entry,false);
        repository.Add(entry,false);
        Assert.Empty(repository.Search());
        Assert.Equal(2,new HistoryRepository(directory).DailyActivity()[DateOnly.FromDateTime(stamp.LocalDateTime)]);
        Assert.Equal(2,new HistoryRepository(directory).Insights().HourlyActivity.Single().Dictations);
        repository.ResetStatistics();
        Assert.Empty(repository.DailyActivity());
        Assert.Empty(repository.Insights().HourlyActivity);
    }

    private readonly string directory=Path.Combine(Path.GetTempPath(),"Klang-tests-"+Guid.NewGuid());
    [Fact] public void DictationActivityExcludesMeetingsWithoutChangingStoredTotals()
    {
        var repository=new HistoryRepository(directory);
        var entry=Entry("two words");
        repository.Add(entry,false);
        repository.Add(entry with { Application="Meeting" },false);
        var day=DateOnly.FromDateTime(entry.Timestamp.LocalDateTime);
        var reopened=new HistoryRepository(directory);
        Assert.Equal(2,reopened.DailyActivity()[day]);
        Assert.Equal(1,reopened.DailyActivity(false)[day]);
        Assert.Equal(2,reopened.Statistics().Sum(x=>x.Dictations));
        reopened.ResetStatistics();
        Assert.Empty(reopened.Statistics());
        Assert.Empty(reopened.DailyActivity(false));
        Assert.Equal(0,reopened.TextImprovements());
    }
    [Theory][InlineData("{\"Language\":null}")][InlineData("{\"PlainHotkey\":null}")][InlineData("{\"SchemaVersion\":\"wrong\"}")][InlineData("[]")]
    public void StructurallyInvalidSettingsRecoverWithoutCrashing(string json){Directory.CreateDirectory(directory);File.WriteAllText(Path.Combine(directory,"settings.json"),json);var store=new SettingsStore(directory);Assert.Equal(SpeechQuality.Balanced,store.Load().Quality);Assert.NotNull(store.RecoveryMessage);}
    [Fact]
    public void SpeakerSegmentsRoundTripSeparatelyFromTheText()
    {
        var db=new HistoryRepository(directory);
        var segments=new[]
        {
            new TranscriptSegment(TimeSpan.Zero,TimeSpan.FromSeconds(2),"Hallo","Sprecher 1"),
            new TranscriptSegment(TimeSpan.FromSeconds(2),TimeSpan.FromSeconds(4),"Welt","Sprecher 2")
        };
        var entry=new HistoryEntry(0,DateTimeOffset.Now,"Hallo Welt","",4,"de","Notepad.exe","test"){Segments=segments,Confidence=0.91,LatencySeconds=1.2};
        db.Add(entry,true);
        var stored=Assert.Single(db.Search());
        Assert.Equal(0.91, stored.Confidence!.Value, 3);
        Assert.Equal(1.2, stored.LatencySeconds!.Value, 3);
        Assert.Equal(2,stored.Segments.Count);
        Assert.Equal("Sprecher 2",stored.Segments[1].Speaker);
        // The inserted text stays exactly as delivered.
        Assert.Equal("Hallo Welt",stored.Text);
        Assert.True(db.UpdateSegments(stored.Id,new[]{stored.Segments[0] with {Speaker="Anna"}}));
        var renamed=Assert.Single(db.Search());
        Assert.Equal("Anna",Assert.Single(renamed.Segments).Speaker);
        Assert.Equal("Hallo Welt",renamed.Text);
    }

    [Fact]
    public async Task ConcurrentSettingsWritesNeverCorruptTheFile()
    {
        var first = new SettingsStore(directory);
        var second = new SettingsStore(directory);
        await Task.WhenAll(Enumerable.Range(0, 40).Select(index => Task.Run(() =>
            (index % 2 == 0 ? first : second).Save(new AppSettings { Language = index % 2 == 0 ? "de" : "en" }))));
        var loaded = new SettingsStore(directory).Load();
        Assert.Contains(loaded.Language, new[] { "de", "en" });
        Assert.Empty(Directory.GetFiles(directory, "*.tmp"));
        Assert.Empty(Directory.GetFiles(directory, "*.new"));
    }

    [Fact]
    public void InvalidValuesAreRepairedInsteadOfLosingPersonalLists()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "settings.json"),
            "{\"Language\":\"nope\",\"PlainHotkey\":{\"Modifiers\":0,\"Key\":5},\"PushToTalkHotkey\":{\"Modifiers\":0,\"Key\":5},\"EditHotkey\":{\"Modifiers\":0,\"Key\":5},\"CustomWords\":[\"Eigenname\"],\"Snippets\":[{\"Name\":\"n\",\"Trigger\":\"t\",\"Content\":\"c\"}],\"Onboarded\":true}");
        var store = new SettingsStore(directory);
        var settings = store.Load();
        Assert.NotNull(store.RecoveryMessage);
        // Nothing was quarantined: the readable file was repaired in place.
        Assert.Empty(Directory.GetFiles(directory, "settings.json.recovered-*"));
        Assert.Contains("Eigenname", settings.CustomWords);
        Assert.Single(settings.Snippets);
        Assert.True(settings.Onboarded);
        Assert.Equal("de", settings.Language);
        Assert.Equal(3, new[] { settings.PlainHotkey, settings.PushToTalkHotkey, settings.EditHotkey }.Distinct().Count());
        settings.Validate();
    }

    [Fact] public void ALockedSettingsFileFallsBackForTheSessionInsteadOfCrashing()
    {
        Directory.CreateDirectory(directory);
        var path=Path.Combine(directory,"settings.json");
        File.WriteAllText(path,"{}");
        using var locked=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None);
        var store=new SettingsStore(directory);
        var settings=store.Load();
        Assert.NotNull(store.RecoveryMessage);
        Assert.Equal(SpeechQuality.Balanced,settings.Quality);
    }
    [Fact] public void SettingsRoundTrip(){var store=new SettingsStore(directory);var settings=new AppSettings{Language="de",StoreHistory=false,ExpandTypedSnippets=true,ProcessingDevice=ProcessingDevice.Gpu,CpuThreads=4,MinHoldMs=2000,SpeechProvider=TranscriptionProviderKind.Groq,GroqModel="whisper-large-v3"};store.Save(settings);var actual=store.Load();Assert.Equal("de",actual.Language);Assert.False(actual.StoreHistory);Assert.True(actual.ExpandTypedSnippets);Assert.Equal(ProcessingDevice.Gpu,actual.ProcessingDevice);Assert.Equal(4,actual.CpuThreads);Assert.Equal(2000,actual.MinHoldMs);Assert.Equal(TranscriptionProviderKind.Groq,actual.SpeechProvider);Assert.Equal("whisper-large-v3",actual.GroqModel);}
    [Fact] public void InvalidProviderSettingsFallBackToLocalDefaults(){var settings=new AppSettings{SpeechProvider=(TranscriptionProviderKind)99,GroqModel=" "};settings.Validate();Assert.Equal(TranscriptionProviderKind.Local,settings.SpeechProvider);Assert.Equal("whisper-large-v3-turbo",settings.GroqModel);}
    [Fact] public void ResetPreferencesRestoresDefaultsButKeepsPersonalContent()
    {
        var settings=new AppSettings
        {
            Theme="Dark",SpeechProvider=TranscriptionProviderKind.Groq,GroqModel="whisper-large-v3",
            Language="en",Quality=SpeechQuality.Maximum,AutoQuality=false,LaunchAtLogin=false,KeepSpeechLoaded=false,FastDecoding=false,
            CustomWords=["Eigenname"],ImportedNames=["Kontakt"],Snippets=[new Snippet("n","t","c")],
            Profiles=[new ApplicationProfile("app.exe",InsertionStrategy.Clipboard,false,"x")],
            VocabularyCorrections=[new VocabularyCorrection("a","b")],Onboarded=true
        };
        settings.ResetPreferences();
        Assert.Equal("Dark",settings.Theme);
        Assert.Equal(TranscriptionProviderKind.Local,settings.SpeechProvider);
        Assert.Equal("whisper-large-v3-turbo",settings.GroqModel);
        Assert.Equal("de",settings.Language);
        Assert.Equal(SpeechQuality.Balanced,settings.Quality);
        Assert.True(settings.AutoQuality);
        Assert.True(settings.LaunchAtLogin);
        Assert.True(settings.KeepSpeechLoaded);
        Assert.True(settings.FastDecoding);
        Assert.Equal(new[]{"Eigenname"},settings.CustomWords);
        Assert.Equal(new[]{"Kontakt"},settings.ImportedNames);
        Assert.Single(settings.Snippets);
        Assert.Single(settings.Profiles);
        Assert.Single(settings.VocabularyCorrections);
        Assert.True(settings.Onboarded);
    }
    [Fact] public void VersionFourBackendMigratesToProcessingDevice()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory,"settings.json"),"{\"SchemaVersion\":4,\"Backend\":\"GPU / accelerated\"}");
        var settings=new SettingsStore(directory).Load();
        Assert.Equal(ProcessingDevice.Gpu,settings.ProcessingDevice);
        Assert.Equal(8,settings.SchemaVersion);
    }
    [Fact] public void ReadableProcessingDeviceNamesLoadWithoutRecovery()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory,"settings.json"),"{\"SchemaVersion\":5,\"ProcessingDevice\":\"CPU\"}");
        var store=new SettingsStore(directory);var settings=store.Load();
        Assert.Null(store.RecoveryMessage);
        Assert.Equal(ProcessingDevice.Cpu,settings.ProcessingDevice);
    }
    [Fact] public void HandEditedThreadAndHoldValuesAreClamped()
    {
        var settings=new AppSettings{CpuThreads=9999,MinHoldMs=9000};
        settings.Validate();
        Assert.Equal(Environment.ProcessorCount,settings.CpuThreads);
        Assert.Equal(2000,settings.MinHoldMs);
        settings.CpuThreads=-2;settings.MinHoldMs=-50;settings.Validate();
        Assert.Equal(0,settings.CpuThreads);
        Assert.Equal(0,settings.MinHoldMs);
    }
    [Fact] public void OldSettingsMigrateWithoutLosingUserData(){Directory.CreateDirectory(directory);File.WriteAllText(Path.Combine(directory,"settings.json"),"{\"Language\":\"de\",\"SpeechModel\":\"base\",\"CustomWords\":[\"Mara\"],\"StoreHistory\":false}");var settings=new SettingsStore(directory).Load();Assert.Equal("small",settings.EffectiveSpeechModel);Assert.Equal("de",settings.Language);Assert.Equal("Mara",Assert.Single(settings.CustomWords));Assert.False(settings.StoreHistory);Assert.Equal("Off",settings.Sounds);Assert.False(settings.ExpandTypedSnippets);}
    [Fact] public void V2MigrationRemovesLegacySecondShortcutWithoutChangingTheUsersDictationShortcut(){Directory.CreateDirectory(directory);File.WriteAllText(Path.Combine(directory,"settings.json"),"{\"SchemaVersion\":2,\"PlainHotkey\":{\"Modifiers\":2,\"Key\":65},\"EnhancedHotkey\":{\"Modifiers\":6,\"Key\":32}}");var settings=new SettingsStore(directory).Load();Assert.Equal(new Hotkey(2,65),settings.PlainHotkey);Assert.Equal(new Hotkey(3,32),settings.PushToTalkHotkey);Assert.Equal(8,settings.SchemaVersion);}
    [Fact] public void SchemaEightEnablesUpdateChecksSpokenPunctuationAndTheStableDefault()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory,"settings.json"),"{\"SchemaVersion\":6,\"GithubUpdateChecks\":false,\"ReleaseChannel\":\"development\"}");
        var settings=new SettingsStore(directory).Load();
        Assert.True(settings.GithubUpdateChecks);
        Assert.True(settings.NotifyUpdates);
        Assert.Equal("stable",settings.ReleaseChannel);
        Assert.True(settings.SpokenPunctuation);
        Assert.Equal(8,settings.SchemaVersion);
    }
    [Fact] public void PushToTalkShortcutMigrationAvoidsExistingUserShortcuts(){Directory.CreateDirectory(directory);File.WriteAllText(Path.Combine(directory,"settings.json"),"{\"SchemaVersion\":5,\"PlainHotkey\":{\"Modifiers\":3,\"Key\":32},\"EditHotkey\":{\"Modifiers\":6,\"Key\":69}}");var settings=new SettingsStore(directory).Load();Assert.NotEqual(settings.PlainHotkey,settings.PushToTalkHotkey);Assert.NotEqual(settings.EditHotkey,settings.PushToTalkHotkey);}
    [Fact] public void ExistingInstallationsKeepTheirChosenProfileInsteadOfAGuess()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory,"settings.json"),"{\"SchemaVersion\":3,\"Quality\":\"Maximum\",\"AutoQuality\":false}");
        var settings=new SettingsStore(directory).Load();
        Assert.False(settings.AutoQuality);
        Assert.Equal(SpeechQuality.Maximum,settings.Quality);
    }
    [Fact] public void NewInstallationsStartWithTheAutomaticProfile()
    {
        Directory.CreateDirectory(directory);
        var settings=new SettingsStore(directory).Load();
        Assert.True(settings.AutoQuality);
    }
    [Fact] public void AnOlderSettingsFileWithoutTheAutomaticFlagKeepsTheExplicitProfile()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory,"settings.json"),"{\"SchemaVersion\":3,\"Quality\":\"Fast\"}");
        var settings=new SettingsStore(directory).Load();
        Assert.False(settings.AutoQuality);
        Assert.Equal(SpeechQuality.Fast,settings.Quality);
    }
    [Fact] public void AHandEditedSettingsFileKeepsEveryValueInsteadOfBeingReset()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory,"settings.json"),"{\"SchemaVersion\":4,\"Language\":\"de\",\"Quality\":\"Maximum\",\"OutputCasing\":\"Uppercase\",\"Clipboard\":\"Replace\"}");
        var store=new SettingsStore(directory);var settings=store.Load();
        Assert.Null(store.RecoveryMessage);
        Assert.Equal("de",settings.Language);
        Assert.Equal(SpeechQuality.Maximum,settings.Quality);
        Assert.Equal(OutputCasing.Uppercase,settings.OutputCasing);
        Assert.Equal(ClipboardMode.Replace,settings.Clipboard);
    }
    [Fact] public void EnumValuesWrittenAsNumbersAreStillUnderstood()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory,"settings.json"),"{\"SchemaVersion\":3,\"Quality\":0,\"OutputCasing\":2}");
        var store=new SettingsStore(directory);var settings=store.Load();
        Assert.Null(store.RecoveryMessage);
        Assert.Equal(SpeechQuality.Fast,settings.Quality);
        Assert.Equal(OutputCasing.Uppercase,settings.OutputCasing);
    }
    [Fact] public void CorruptSettingsArePreserved(){Directory.CreateDirectory(directory);File.WriteAllText(Path.Combine(directory,"settings.json"),"broken");var store=new SettingsStore(directory);Assert.Equal("de",store.Load().Language);Assert.NotNull(store.RecoveryMessage);Assert.Single(Directory.GetFiles(directory,"*.recovered-*"));}
    [Fact] public void PrivacyModeStoresOnlyStatistics(){var db=new HistoryRepository(directory);db.Add(Entry("sensitive transcript"),false);Assert.Empty(db.Search());Assert.Equal(1,db.Statistics().Single().Dictations);}
    [Fact] public void HistoryDeletionPreservesLifetimeStatistics(){var db=new HistoryRepository(directory);db.Add(Entry("hello there"),true);Assert.Single(db.Search("hello"));db.ClearHistory();Assert.Empty(db.Search());Assert.Equal(2,db.Statistics().Single().Words);db.ResetStatistics();Assert.Empty(db.Statistics());}
    [Fact] public void SearchEscapesSqlWildcards(){var db=new HistoryRepository(directory);db.Add(Entry("100% complete"),true);db.Add(Entry("1000 complete"),true);Assert.Single(db.Search("100%"));}
    [Fact]
    public void RetentionPrunesOnlyExpiredTranscriptText()
    {
        var db = new HistoryRepository(directory);
        db.Add(Entry("old") with { Timestamp = DateTimeOffset.UtcNow.AddDays(-31) }, true);
        db.Add(Entry("new"), true);
        Assert.Equal(1, db.Prune(30));
        Assert.Single(db.Search());
        Assert.Equal(2, db.Statistics().Single().Dictations);
    }
    private static HistoryEntry Entry(string text)=>new(0,DateTimeOffset.UtcNow,text,"",3,"en","Notepad.exe","base");
    public void Dispose(){Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();if(Directory.Exists(directory))Directory.Delete(directory,true);}
}
