using System.Net;
using System.Text;
using System.Text.Json;
using Klang.Core;
using Klang.Enhancement;
using Klang.Storage;
using Xunit;

namespace Klang.Tests;
public class SpokenActionReliabilityTests
{
    [Theory]
    [InlineData("Morgen treffen wir uns. Ich will diesen Text auf Englisch haben.",SpokenAction.Translate,"Morgen treffen wir uns","English")]
    [InlineData("Morgen treffen wir uns ich will diesen Text auf Englisch haben",SpokenAction.Translate,"Morgen treffen wir uns","English")]
    [InlineData("Hello there. I want this in German.",SpokenAction.Translate,"Hello there","German")]
    [InlineData("Hello there. Please translate this to German.",SpokenAction.Translate,"Hello there","German")]
    [InlineData("Hallo Anna. Korrigiere die Grammatik.",SpokenAction.Grammar,"Hallo Anna",null)]
    [InlineData("Hallo Anna. Verbessere Grammatik und Rechtschreibung.",SpokenAction.Grammar,"Hallo Anna",null)]
    [InlineData("Hello Anna. Please fix the grammar.",SpokenAction.Grammar,"Hello Anna",null)]
    [InlineData("Hello Anna. Correct the spelling.",SpokenAction.SpellingOnly,"Hello Anna",null)]
    [InlineData("Hello Anna. Remove filler words.",SpokenAction.RemoveFillers,"Hello Anna",null)]
    [InlineData("Hello Anna. Improve the formatting.",SpokenAction.Format,"Hello Anna",null)]
    [InlineData("Hallo Anna. Verbessere die Formatierung.",SpokenAction.Format,"Hallo Anna",null)]
    [InlineData("Hello Anna. Shorten this.",SpokenAction.Shorten,"Hello Anna",null)]
    [InlineData("Hallo Anna. Mach das kürzer.",SpokenAction.Shorten,"Hallo Anna",null)]
    [InlineData("Hallo Anna. Mach daraus einen professionellen Prompt.",SpokenAction.ChatGptPrompt,"Hallo Anna",null)]
    [InlineData("Hello Anna. Make this into a professional AI prompt.",SpokenAction.ChatGptPrompt,"Hello Anna",null)]
    [InlineData("Hello Anna. Turn this into bullet points.",SpokenAction.Bullets,"Hello Anna",null)]
    public void TrailingIntentIsSeparated(string source,SpokenAction action,string content,string? language)
    {var result=SpokenInstructions.Parse(source);Assert.Equal(action,result.Action);Assert.Equal(content,result.Content);Assert.Equal(language,result.Language);}

    [Theory]
    [InlineData("Ich will diesen Text auf Englisch haben.")]
    [InlineData("Please translate this to German.")]
    [InlineData("Wir sprechen heute über englische Grammatik.")]
    [InlineData("Ich möchte einen Bericht über die Rechtschreibung.")]
    [InlineData("I want this in German class tomorrow.")]
    [InlineData("Please correct the spelling in the report.")]
    [InlineData("We discussed how to shorten text.")]
    [InlineData("Das ist eine professionelle Prompt-Vorlage.")]
    [InlineData("Er sagte: Mach das kürzer.")]
    [InlineData("She said: Please fix the grammar.")]
    [InlineData("The command is: Remove filler words.")]
    [InlineData("Der Befehl lautet: Korrigiere die Grammatik.")]
    [InlineData("Ich zitiere: Ich will diesen Text auf Englisch haben.")]
    [InlineData("Example: \"Hello. Please fix the grammar.")]
    [InlineData("Beispiel: „Hallo. Mach das kürzer.")]
    [InlineData("Code: `Hello. Translate this to German.")]
    [InlineData("The phrase is: I want this in German.")]
    [InlineData("Er fragte, mach das kürzer.")]
    [InlineData("My email is anna@example.com.")]
    [InlineData("Use GitHub and English technical terms.")]
    [InlineData("Mach das kürzer, wenn du später Zeit hast.")]
    [InlineData("Translate this to German, then explain it.")]
    [InlineData("We do not want a professional AI prompt.")]
    [InlineData("Das Wort Füllwörter ist korrekt.")]
    [InlineData("Wir reden über Formatierung und Großbuchstaben.")]
    public void ContentAndQuotedRequestsAreNotRemoved(string source)
    {var result=SpokenInstructions.Parse(source);Assert.Equal(SpokenAction.None,result.Action);Assert.Equal(source,result.Content);}

    [Fact] public void WorkerAndDeadlineSettingsAreBoundedAndPersisted()
    {
        var root=Path.Combine(Path.GetTempPath(),"Klang-workers-"+Guid.NewGuid());
        try
        {
            var settings=new AppSettings{ParakeetThreads=2,QuietParakeetThreads=1,SpokenActionTimeoutSeconds=15};
            var store=new SettingsStore(root);store.Save(settings);var loaded=store.Load();
            Assert.Equal(2,loaded.ParakeetThreads);Assert.Equal(1,loaded.QuietParakeetThreads);Assert.Equal(15,loaded.SpokenActionTimeoutSeconds);
            settings.ParakeetThreads=100;settings.QuietParakeetThreads=100;settings.SpokenActionTimeoutSeconds=100;settings.Validate();
            Assert.InRange(settings.ParakeetThreads,1,8);Assert.InRange(settings.QuietParakeetThreads,1,2);Assert.Equal(60,settings.SpokenActionTimeoutSeconds);
        }
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
    [Theory]
    [InlineData("Mara kommt um 10 Uhr.","Mara will arrive at 10.",SpokenAction.Translate,true)]
    [InlineData("Mara kommt um 10 Uhr.","Mara will arrive at 12.",SpokenAction.Translate,false)]
    [InlineData("Mara kommt um 10 Uhr.","Anna will arrive at 10.",SpokenAction.Translate,false)]
    [InlineData("Ich möchte dass es klappt","Ich möchte, dass es klappt.",SpokenAction.Grammar,true)]
    [InlineData("Ich komme nicht.","Ich komme.",SpokenAction.Shorten,false)]
    [InlineData("Hallo Welt.","Hallo Welt.",SpokenAction.Translate,false)]
    [InlineData("Ich brauche eine Erklärung für GitHub.","Please provide an explanation for GitHub.",SpokenAction.ChatGptPrompt,false)]
    public async Task ExplicitEditsPreserveDetails(string source,string candidate,SpokenAction action,bool applied)
    {
        using var handler=new Handler(candidate);using var service=new LocalGrammarService(handler);
        var result=await service.TransformAsync(new(source,action,"English"),"local:4b",["Mara"],TimeSpan.FromSeconds(2),true,default);
        Assert.Equal(applied,result.Applied);Assert.Equal(applied?candidate:source,result.Text);
        using var body=JsonDocument.Parse(handler.Body!);var options=body.RootElement.GetProperty("options");
        Assert.Equal(0,options.GetProperty("num_gpu").GetInt32());Assert.Equal(2,options.GetProperty("num_thread").GetInt32());
        Assert.Equal(0,body.RootElement.GetProperty("keep_alive").GetInt32());Assert.All(handler.Hosts,x=>Assert.Equal("127.0.0.1",x));
    }
    [Fact] public async Task UnavailableTimeoutAndCancellationNeverInsertAnInstruction()
    {
        using(var service=new LocalGrammarService(new Handler("ignored",unavailable:true)))
        {var result=await service.TransformAsync(new("Original",SpokenAction.Translate,"English"),"local:4b",[],TimeSpan.FromSeconds(1),true,default);Assert.False(result.Applied);Assert.Equal("Original",result.Text);}
        using(var service=new LocalGrammarService(new Handler("ignored",delay:true)))
        {
            var result=await service.TransformAsync(new("Original",SpokenAction.Translate,"English"),"local:4b",[],TimeSpan.FromMilliseconds(30),true,default);
            Assert.False(result.Applied);Assert.Contains("timed out",result.Status);Assert.Equal("Original",result.Text);
            using var cancel=new CancellationTokenSource();cancel.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>service.TransformAsync(new("Original",SpokenAction.Grammar),"local:4b",[],TimeSpan.FromSeconds(1),true,cancel.Token));
        }
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RealControllerRoutesOnlyExplicitCommandsAndKeepsContentOnFailure(bool unavailable)
    {
        Exception? failure=null;var root=Path.Combine(Path.GetTempPath(),"Klang-action-"+Guid.NewGuid());
        var thread=new Thread(()=>
        {
            try
            {
                var settings=new AppSettings{SpokenInstructions=true,UseCustomSpeechModel=true,AutoQuality=false,SpeechModel="parakeet-tdt-0.6b-v3",LocalGrammarModel="local:4b"};
                using var models=new Klang.Models.ModelManager(Path.Combine(root,"models"));using var audio=new Klang.Audio.AudioCaptureService();using var speech=new Klang.Transcription.ParakeetEngine();using var writing=new LocalEnhancementEngine();using var hotkeys=new Klang.WindowsIntegration.GlobalHotkeyService();using var ducker=new Klang.Audio.AudioDucker();var clipboard=new Klang.WindowsIntegration.ClipboardService();
                using var handler=new Handler("We meet tomorrow.",unavailable:unavailable);using var grammar=new LocalGrammarService(handler);
                using var controller=new Klang.App.AppController(settings,new(root),new(root),models,audio,speech,writing,clipboard,new(clipboard),hotkeys,ducker,grammar);
                var readiness=controller.PresenceLabel;var notifications=new List<string?>();controller.PropertyChanged+=(_,e)=>notifications.Add(e.PropertyName);controller.Paused=true;Assert.Equal("Paused",controller.PresenceLabel);Assert.Contains(nameof(controller.PresenceLabel),notifications);controller.Paused=false;Assert.Equal(readiness,controller.PresenceLabel);
                Assert.Equal("Ja, ja, ich teste es.",controller.ProcessOutputAsync("Ja, ja, ich teste es.","Notepad.exe",false,default).GetAwaiter().GetResult());Assert.Empty(handler.Hosts);
                Assert.Equal("Ich komme am Dienstag.",controller.ProcessOutputAsync("Ich komme am Montag., nein, am Dienstag.","Notepad.exe",false,default).GetAwaiter().GetResult());
                Assert.Equal("Ich komme am Mittwoch.",controller.ProcessOutputAsync("Ich komme am Dienstag neinen Mittwoch.","Notepad.exe",false,default).GetAwaiter().GetResult());
                Assert.Equal("Hallo, ich möchte mich morgen um 1011 Uhr treffen.",controller.ProcessOutputAsync("Hallo, ich möchte mich morgen um 1011 Uhr treffen.","Notepad.exe",false,default).GetAwaiter().GetResult());Assert.Empty(handler.Hosts);
                var output=controller.ProcessOutputAsync("Morgen treffen wir uns. Ich will diesen Text auf Englisch haben.","Notepad.exe",false,default).GetAwaiter().GetResult();
                Assert.Equal(unavailable?"Morgen treffen wir uns.":"We meet tomorrow.",output);Assert.DoesNotContain("Englisch",output);
                handler.Hosts.Clear();
                var filler=controller.ProcessOutputAsync("Ähm, ich teste es. Entferne die Füllwörter.","Notepad.exe",false,default).GetAwaiter().GetResult();
                Assert.DoesNotContain("Ähm",filler,StringComparison.OrdinalIgnoreCase);Assert.Empty(handler.Hosts);
                settings.QuietMode=true;controller.ApplyEngineSettings();Assert.Equal(2,speech.CpuThreads);
                settings.QuietParakeetThreads=1;controller.ApplyEngineSettings();Assert.Equal(1,speech.CpuThreads);
                settings.QuietMode=false;controller.ApplyEngineSettings();Assert.Equal(4,speech.CpuThreads);
            }
            catch(Exception error){failure=error;}
            finally{Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();if(Directory.Exists(root))Directory.Delete(root,true);}
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();Assert.True(thread.Join(TimeSpan.FromSeconds(15)));Assert.Null(failure);
    }
    private sealed class Handler(string candidate,bool unavailable=false,bool delay=false):HttpMessageHandler
    {
        public string? Body;public List<string> Hosts=[];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();Hosts.Add(request.RequestUri!.Host);
            if(delay)await Task.Delay(Timeout.Infinite,token);
            if(unavailable)return new(HttpStatusCode.ServiceUnavailable);
            object result=request.RequestUri.AbsolutePath switch
            {
                "/api/tags"=>new{models=new[]{new{name="local:4b",size=10_000_000}}},
                "/api/show"=>new{model_info=new Dictionary<string,string>{{"general.architecture","local"}}},
                _=>new{done=true,done_reason="stop",response=JsonSerializer.Serialize(new{text=candidate})}
            };
            if(request.RequestUri.AbsolutePath=="/api/generate")Body=await request.Content!.ReadAsStringAsync(token);
            return new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(result),Encoding.UTF8,"application/json")};
        }
    }
}

