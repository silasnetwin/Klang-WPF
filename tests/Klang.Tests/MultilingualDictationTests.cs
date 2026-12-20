using Klang.App;
using Klang.Audio;
using Klang.Core;
using Klang.Enhancement;
using Klang.Models;
using Klang.Storage;
using Klang.Transcription;
using Klang.WindowsIntegration;
using Xunit;

namespace Klang.Tests;

[Collection("Desktop clipboard")]
public sealed class MultilingualDictationTests
{
    [Theory]
    [InlineData("Yeah yeah yeah ich teste it.")]
    [InlineData("Ja, ja, ja, ich teste es.")]
    [InlineData("Yeah, yeah, I tested it.")]
    [InlineData("Ich teste den Build mit GitHub und PowerShell.")]
    [InlineData("Ich möchte mit Codex eine Windows-Anwendung entwickeln.")]
    [InlineData("Bitte keep my wording und starte keinen Build.")]
    [InlineData("Das IT-Team testet Unreal Engine.")]
    [InlineData("Nein, nein, bitte nicht löschen.")]
    public void LightweightCleanupPreservesLanguagesTechnicalTermsAndDeliberateRepetitions(string input)
    {
        var settings=new AppSettings{CorrectObviousMistakes=true,AutomaticPunctuation=true,RemoveFillers=true,CustomWords=["GitHub","PowerShell","Codex","Unreal Engine"]};
        Assert.Equal(input,OutputPipeline.Prepare(input,settings));
    }
    [Fact]
    public void EveryEngineExposesItsDocumentedLanguageSet()
    {
        // Whisper keeps the broad list, Parakeet exactly the 25 European languages,
        // Qwen its 30 codes, and Swiss German is understood as German by Whisper.
        Assert.True(Languages.All.Count >= 95, $"The Whisper language list shrank to {Languages.All.Count}.");
        Assert.Equal("de", Languages.SpeechCode("gsw"));
        using var parakeet = new ParakeetEngine();
        Assert.Equal(25, parakeet.Capabilities.Languages.Count(code => code != "auto"));
        Assert.True(ParakeetEngine.SupportsLanguage("de"));
        Assert.True(ParakeetEngine.SupportsLanguage("en"));
        Assert.False(ParakeetEngine.SupportsLanguage("gsw"));
        Assert.False(ParakeetEngine.SupportsLanguage("ja"));
        var qwen = QwenLanguages.Codes.Where(code => code != "auto").ToArray();
        Assert.Equal(30, qwen.Length);
        Assert.Contains("zh", qwen);
        Assert.Contains("yue", qwen);
        Assert.All(QwenLanguages.Codes, code => Assert.False(string.IsNullOrWhiteSpace(QwenLanguages.NameFor(code) ?? (code == "auto" ? "auto" : null)), $"No display name for {code}."));
    }

    [Theory]
    [InlineData("de", true, true)]
    [InlineData("en", true, true)]
    [InlineData("gsw", true, false)]
    [InlineData("ja", true, false)]
    [InlineData("auto", true, false)]
    [InlineData("de", false, false)]
    public void ParakeetIsOnlyPreferredForCoveredEuropeanLanguages(string language, bool installed, bool preferred)
        => Assert.Equal(preferred, AppController.PrefersParakeet(language, installed));

    [Theory]
    [InlineData("de", false)]
    [InlineData("gsw", true)]
    [InlineData("ja", true)]
    [InlineData("auto", true)]
    public void UnsupportedLanguagesKeepWhispersBreadth(string language, bool broad)
        => Assert.Equal(broad, AppController.NeedsBroadWhisper(language));

    [Fact] public void OrdinaryDictationNeverStartsModelCorrectionEvenWithLegacyPreferenceEnabled()
    {
        Exception? failure=null;
        var thread=new Thread(()=>
        {
            var root=Path.Combine(Path.GetTempPath(),"Klang-language-"+Guid.NewGuid());
            try
            {
                var settings=new AppSettings{LocalGrammarEnabled=true,SpokenInstructions=false,UseCustomSpeechModel=true,AutoQuality=false,SpeechModel="parakeet-tdt-0.6b-v3",Language="de"};
                using var models=new ModelManager(Path.Combine(root,"models"));using var audio=new AudioCaptureService();using var speech=new ParakeetEngine();using var writing=new LocalEnhancementEngine();using var hotkeys=new GlobalHotkeyService();using var ducker=new AudioDucker();var clipboard=new FakeClipboardService();
                var handler=new RejectModelCalls();using var grammar=new LocalGrammarService(handler);
                using var controller=new AppController(settings,new(root),new(root),models,audio,speech,writing,clipboard,new(clipboard),hotkeys,ducker,grammar,new(root));
                var output=controller.ProcessOutputAsync("Ja, ja, ja, ich teste es.","Notepad.exe",false,default).GetAwaiter().GetResult();
                Assert.Equal("Ja, ja, ja, ich teste es.",output);Assert.Equal(0,handler.Calls);
                Assert.False(controller.SpeechSupportsLanguageSelection);Assert.Equal("de",settings.Language);
            }
            catch(Exception error){failure=error;}
            finally{Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();if(Directory.Exists(root))Directory.Delete(root,true);}
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();Assert.True(thread.Join(TimeSpan.FromSeconds(10)));Assert.Null(failure);
    }
    private sealed class RejectModelCalls:System.Net.Http.HttpMessageHandler
    {
        public int Calls;
        protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request,CancellationToken token)
        {Calls++;throw new InvalidOperationException("Ordinary dictation must not contact a model service.");}
    }
}
