using Klang.Core;
using Klang.Storage;
using Xunit;

namespace Klang.Tests;

public sealed class DictationPolishTests
{
    [Theory]
    [InlineData("Wir treffen uns, um, zehn Uhr.","Wir treffen uns, um, zehn Uhr.")]
    [InlineData("Wir sprechen, um, das Problem zu lösen.","Wir sprechen, um, das Problem zu lösen.")]
    [InlineData("Wir ähm treffen uns, um, zehn Uhr.","Wir treffen uns, um, zehn Uhr.")]
    public void FillerRemovalPreservesAmbiguousUm(string input,string expected)=>
        Assert.Equal(expected,SpeechCleanup.RemoveUnambiguousFillers(input));

    [Fact]
    public void SlangIsNotRewrittenIntoTechnicalVocabulary()
    {
        // The vocabulary and dictionary passes must never turn a normal slang word into
        // a technical term; "geil" was reported as becoming "GEL".
        var settings=new AppSettings{TechVocabulary=true,BusinessVocabulary=true,CorrectObviousMistakes=true,AutomaticPunctuation=true};
        var result=OutputPipeline.Prepare("das war richtig geil",settings);
        Assert.Contains("geil",result,StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("GEL",result);
    }

    [Fact]
    public void ProductionParakeetPreservesItsDecodedFormattingByDefault()
    {
        using var engine=new Klang.Transcription.ParakeetEngine();
        Assert.True(engine.PreserveDecoderFormatting);
    }

    [Fact]
    public async Task PreferenceRowsGiveUnlabelledControlsAccessibleNamesWithoutReplacingExplicitNames()
    {
        var completion=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread=new Thread(()=>
        {
            try
            {
                var check=new System.Windows.Controls.CheckBox();
                Klang.App.Ui.SettingRow("Pill confirmation","Brief optional confirmation",check);
                Assert.Equal("Pill confirmation",System.Windows.Automation.AutomationProperties.GetName(check));
                Assert.Equal("Brief optional confirmation",System.Windows.Automation.AutomationProperties.GetHelpText(check));
                var named=new System.Windows.Controls.CheckBox();
                System.Windows.Automation.AutomationProperties.SetName(named,"Explicit label");
                Klang.App.Ui.SettingRow("Other title",null,named);
                Assert.Equal("Explicit label",System.Windows.Automation.AutomationProperties.GetName(named));
                completion.SetResult();
            }
            catch(Exception error){completion.SetException(error);}
        }){IsBackground=true};
        thread.SetApartmentState(ApartmentState.STA);thread.Start();
        // A fresh WPF STA thread can take longer than five seconds on a loaded CI runner.
        await completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void ExistingPreferencesRemainSilentUnlessConfirmationIsExplicitlyEnabled()
    {
        var directory=Path.Combine(Path.GetTempPath(),"Klang-feedback-"+Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory,"settings.json"),"{\"ShowQuickActions\":true,\"SpeechModel\":\"parakeet-tdt-0.6b-v3\",\"CustomWords\":[\"PersonalName\"]}");
            var store=new SettingsStore(directory);var settings=store.Load();
            Assert.False(settings.ShowSuccessConfirmation);
            Assert.True(settings.SpokenPunctuation);
            Assert.Equal("PersonalName",Assert.Single(settings.CustomWords));
            settings.ShowSuccessConfirmation=true;settings.SpokenPunctuation=true;store.Save(settings);
            var restored=new SettingsStore(directory).Load();
            Assert.True(restored.ShowSuccessConfirmation);
            Assert.True(restored.SpokenPunctuation);
            Assert.Equal("parakeet-tdt-0.6b-v3",restored.SpeechModel);
            Assert.Equal("PersonalName",Assert.Single(restored.CustomWords));
        }
        finally{Directory.Delete(directory,true);}
    }

    [Theory]
    [InlineData("ich arbeite mit codex und github.","ich arbeite mit Codex und GitHub.")]
    [InlineData("mycodex codex_cli codex-cli codex.cs /codex https://github.com","mycodex codex_cli codex-cli codex.cs /codex https://github.com")]
    [InlineData("Benutze `codex` und github.","Benutze `codex` und github.")]
    [InlineData("Codex bleibt Codex.","Codex bleibt Codex.")]
    public void DictionarySpellingChangesOnlyApprovedWholeTerms(string input,string expected)=>
        Assert.Equal(expected,SpeechCleanup.UseDictionarySpelling(input,["Codex","GitHub"]));

    [Fact]
    public void LiteralTargetsPreserveWhitespaceNamesAndCorrectionWords()
    {
        const string input="  codex =  3; // um 10 nein um 11\n";
        var settings=new AppSettings{SpokenPunctuation=true,RemoveFillers=true,CustomWords=["Codex"],VocabularyCorrections=[new("codex","replacement")]};
        Assert.Equal(input,OutputPipeline.Prepare(input,settings,false));
    }

    [Theory]
    [InlineData("wir sehen uns morgen punkt ich freue mich","wir sehen uns morgen. Ich freue mich")]
    [InlineData("ich möchte komma dass es klappt","ich möchte, dass es klappt")]
    [InlineData("kommst du morgen fragezeichen","kommst du morgen?")]
    [InlineData("das ist der punkt","das ist der punkt")]
    [InlineData("drei komma fünf und Version 3 punkt 5","drei komma fünf und Version 3 punkt 5")]
    [InlineData("Das Wort Punkt bleibt stehen","Das Wort Punkt bleibt stehen")]
    [InlineData("Er sagte: \"Hallo punkt ich komme\"","Er sagte: \"Hallo punkt ich komme\"")]
    [InlineData("punkt",".")]
    [InlineData("komma",",")]
    [InlineData("ausrufezeichen","!")]
    [InlineData("doppelpunkt",":")]
    [InlineData("hallo punkt,","hallo.")]
    [InlineData("hallo punkt!","hallo.")]
    [InlineData("hallo komma,","hallo,")]
    [InlineData("hallo punktzahl","hallo punktzahl")]
    [InlineData("hallo. punkt wie geht es","hallo. Wie geht es")]
    [InlineData("hallo koma wie geht es","hallo, wie geht es")]
    [InlineData("hallo! ausrufezeichen","hallo!")]
    [InlineData("hallo ausrufezeichen","hallo!")]
    [InlineData("hallo ausrufe zeichen","hallo!")]
    [InlineData("wirklich fragezeichen","wirklich?")]
    [InlineData("hallo doppel punkt welt","hallo: welt")]
    [InlineData("merke doppelpunkt wichtig","merke: wichtig")]
    [InlineData("hallo doppelpunkt wie geht es","hallo: wie geht es")]
    [InlineData("eins semikolon zwei","eins; zwei")]
    [InlineData("ich meine gedankenstrich das ist wichtig","ich meine – das ist wichtig")]
    [InlineData("hallo ausrufezeichen wie geht es","hallo! Wie geht es")]
    [InlineData("das ist ein ausrufezeichen","das ist ein ausrufezeichen")]
    [InlineData("ich mag ausrufezeichen","ich mag ausrufezeichen")]
    public void SpokenPunctuationPreservesLiteralAndAmbiguousUses(string input,string expected)=>
        Assert.Equal(expected,SpeechCleanup.ExpandSpokenPunctuation(input));

    [Theory]
    [InlineData("hallo ausrufezeichen","Hallo!")]
    [InlineData("hallo fragezeichen","Hallo?")]
    [InlineData("hallo doppelpunkt","Hallo:")]
    [InlineData("hallo komma","Hallo,")]
    [InlineData("hallo punkt","Hallo.")]
    public void SpokenMarksSurviveTheWholePipeline(string input,string expected)
        => Assert.Equal(expected,OutputPipeline.Prepare(input,new AppSettings()));

    [Fact]
    public void TrailingPromptLeakIsRemovedButRealTextStays()
    {
        var settings = new AppSettings { CustomWords = ["Klang", "SilasNet"], CorrectObviousMistakes = true, AutomaticPunctuation = true };
        var output = OutputPipeline.Prepare("Das ist ein normaler Satz. Klang Silas Maya.", settings);
        Assert.Equal("Das ist ein normaler Satz.", output);
    }

    [Fact]
    public void KnownWhisperSubtitleHallucinationIsRemoved()
    {
        var settings = new AppSettings { CorrectObviousMistakes = true, AutomaticPunctuation = true };
        var output = OutputPipeline.Prepare("Das funktioniert gut. Untertitel der Amara.org-Community", settings);
        Assert.Equal("Das funktioniert gut.", output);
    }

    [Fact]
    public void GermanCasePreservesSlangAndDoesNotInventMissingWords()
    {
        const string input="Digga, ich möchte mit codex eine neue windows-anwendung entwickeln punkt ich möchte dass die rechtschreibung und grammatik automatisch verbessert werden ohne meine aussage zu verändern.";
        var settings=new AppSettings{SpokenPunctuation=true,RemoveFillers=true,CustomWords=["Codex","Windows-Anwendung"]};
        var output=OutputPipeline.Prepare(input,settings);
        Assert.Equal("Digga, ich möchte mit Codex eine neue Windows-Anwendung entwickeln. Ich möchte dass die rechtschreibung und grammatik automatisch verbessert werden ohne meine aussage zu verändern.",output);
        Assert.DoesNotContain("Digga",OutputPipeline.Prepare(input[7..],settings));
        Assert.Equal("Wir reden über punkt und komma.",OutputPipeline.Prepare("wir reden über punkt und komma",new AppSettings()));
    }
}
