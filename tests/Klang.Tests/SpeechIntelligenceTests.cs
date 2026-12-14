using System.Net;
using System.Text;
using System.Text.Json;
using Klang.Core;
using Klang.Enhancement;
using Klang.Storage;
using Xunit;

namespace Klang.Tests;

public sealed class SpeechIntelligenceTests
{
    [Theory]
    [InlineData("Codex.exe",20,0)]
    [InlineData("Notepad.exe",2,0)]
    [InlineData("Notepad.exe",20,1)]
    [InlineData("Notepad.exe",35,2)]
    public void SpeechCheckWaitsForTheApprovedSampleInsteadOfBriefDictations(string app,double seconds,int decision)
    {
        var now=DateTimeOffset.UtcNow;
        Assert.Equal(decision,(int)Klang.App.DevelopmentSpeechCheckPolicy.Evaluate(now.AddMinutes(2),now,app,seconds));
        Assert.Equal(Klang.App.SpeechCheckDecision.Expire,Klang.App.DevelopmentSpeechCheckPolicy.Evaluate(now.AddMinutes(-1),now,app,seconds));
    }
    [Fact] public async Task UnloadedRouterDoesNotAdvertiseUnimplementedStreamingOrCancellation()
    {
        using var router=new Klang.Transcription.TranscriptionEngineRouter(new(),new(),new());
        Assert.False(router.Capabilities.SupportsStreaming);Assert.False(router.Capabilities.SupportsCancellation);
        await router.UnloadAsync(default);
        Assert.False(router.Capabilities.SupportsStreaming);
    }
    [Theory]
    [InlineData("Hallo, Welt!","hallo welt",0)]
    [InlineData("eins zwei drei vier","eins drei vier",1)]
    [InlineData("eins zwei","eins falsch drei",2)]
    public void WordErrorsUseARepeatableReference(string expected,string actual,int errors)=>Assert.Equal(errors,SpeechQualityMetrics.Compare(expected,actual).Errors);
    [Fact] public void RecognitionQualityCannotBeReportedWithoutGroundTruth()=>Assert.Throws<ArgumentException>(()=>SpeechQualityMetrics.Compare("","some output"));
    [Fact] public void PackHasCuratedUniqueTermsAndNoAutomaticReplacements()
    {
        var pack=VocabularyPack.BuiltIn();var terms=pack.Categories.SelectMany(x=>x.Words).ToArray();
        Assert.InRange(terms.Length,500,1000);Assert.Equal(terms.Length,terms.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(pack.Categories,x=>Assert.Contains(x.Kind,new[]{"hint","spelling"}));
        Assert.Contains("Codex",terms);Assert.Contains("Digga",terms);Assert.DoesNotContain(terms,x=>string.IsNullOrWhiteSpace(x)||x.Length>128);
    }
    [Fact] public void ImportUndoAndRemovalPreservePersonalSpellingsAndChangedEntries()
    {
        var settings=new AppSettings{CustomWords=["FamilyName","github"]};var pack=VocabularyPack.BuiltIn();
        var receipt=VocabularyPacks.Import(settings,pack,"brands")!;
        Assert.Contains("github",settings.CustomWords);Assert.DoesNotContain("GitHub",receipt.AddedWords);
        Assert.Null(VocabularyPacks.Import(settings,pack,"brands"));
        settings.CustomWords[settings.CustomWords.IndexOf("Codex")]="CODEX";
        VocabularyPacks.Undo(settings,receipt.Id);
        Assert.Equal(new[]{"FamilyName","github","CODEX"},settings.CustomWords);
        VocabularyPacks.Import(settings,pack);
        VocabularyPacks.RemoveCategory(settings,pack,"brands");
        Assert.Contains("FamilyName",settings.CustomWords);Assert.Contains("github",settings.CustomWords);Assert.Contains("CODEX",settings.CustomWords);
    }
    [Fact] public void HintImportsDoNotBecomeDeterministicSpellingReplacementsAndReceiptsPersist()
    {
        var root=Path.Combine(Path.GetTempPath(),"Klang-pack-"+Guid.NewGuid());
        try
        {
            var settings=new AppSettings();VocabularyPacks.Import(settings,VocabularyPack.BuiltIn(),"colloquial");
            Assert.Contains("Digga",settings.CustomWords);Assert.DoesNotContain("Digga",settings.PreferredSpellings);
            var store=new SettingsStore(root);store.Save(settings);var restored=store.Load();
            Assert.Single(restored.VocabularyImports);Assert.Contains("Digga",restored.CustomWords);
            VocabularyPacks.Undo(restored,restored.VocabularyImports[0].Id);Assert.DoesNotContain("Digga",restored.CustomWords);
            Assert.Equal(new[]{"Klang","SilasNet"},restored.CustomWords);
        }
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
    [Fact] public void PlainImportMergesInsteadOfOverwritingPersonalEntries()=>
        Assert.Equal(new[]{"FamilyName","github","Codex"},VocabularyPacks.Merge(["FamilyName","github"],["GitHub","Codex","Codex"]));

    [Theory]
    [InlineData("ich möchte dass es klappt","Ich möchte, dass es klappt.",true)]
    [InlineData("Die Rechtschreibug passt","Die Rechtschreibung passt.",false)]
    [InlineData("Nicht senden","Senden.",false)]
    public void AutomaticGrammarCannotChangeWords(string source,string result,bool safe)=>Assert.Equal(safe,LocalGrammarService.SameWords(source,result));

    [Theory]
    [InlineData("Ich möchte, dass es klappt.",true)]
    [InlineData("Ich möchte dass es morgen klappt.",false)]
    public async Task LocalGrammarReturnsReviewableCandidatesButLimitsAutomaticChanges(string candidate,bool safe)
    {
        using var handler=new GrammarHandler(candidate);using var service=new LocalGrammarService(handler);
        var result=await service.CorrectAsync("ich möchte dass es klappt","local:4b",[],TimeSpan.FromSeconds(2),default);
        Assert.Equal(candidate,result.Candidate);Assert.Equal(safe,result.AutomaticSafe);
        Assert.All(handler.Hosts,x=>Assert.Equal("127.0.0.1",x));
    }
    [Fact] public async Task GrammarRefusesCloudModelsAndPreservesNumbersAndNames()
    {
        using var handler=new GrammarHandler("Mara kommt um 12 Uhr.");using var service=new LocalGrammarService(handler);
        var result=await service.CorrectAsync("Mara kommt um 10 Uhr.","local:4b",["Mara"],TimeSpan.FromSeconds(2),default);
        Assert.Equal(result.Original,result.Candidate);Assert.False(result.AutomaticSafe);
        result=await service.CorrectAsync("Private text","model:cloud",[],TimeSpan.FromSeconds(2),default);
        Assert.Equal("Private text",result.Candidate);Assert.False(result.AutomaticSafe);
    }
    [Fact] public async Task GrammarRejectsRedirectAndTimeoutWhilePropagatingUserCancellation()
    {
        using(var service=new LocalGrammarService(new FailureHandler(false)))
            Assert.Equal("Original",(await service.CorrectAsync("Original","local:4b",[],TimeSpan.FromSeconds(1),default)).Candidate);
        using(var service=new LocalGrammarService(new FailureHandler(true)))
        {
            Assert.Contains("timed out",(await service.CorrectAsync("Original","local:4b",[],TimeSpan.FromMilliseconds(30),default)).Status);
            using var cancel=new CancellationTokenSource();cancel.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>service.CorrectAsync("Original","local:4b",[],TimeSpan.FromSeconds(1),cancel.Token));
        }
    }
    private sealed class GrammarHandler(string candidate):HttpMessageHandler
    {
        public List<string> Hosts {get;}=[];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();Hosts.Add(request.RequestUri!.Host);
            object value=request.RequestUri.AbsolutePath switch
            {
                "/api/tags"=>new{models=new[]{new{name="local:4b",size=10_000_000}}},
                "/api/show"=>new{model_info=new Dictionary<string,string>{{"general.architecture","local"}}},
                _=>new{done=true,done_reason="stop",response=JsonSerializer.Serialize(new{text=candidate})}
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(value),Encoding.UTF8,"application/json")});
        }
    }
    private sealed class FailureHandler(bool delay):HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            if(delay)await Task.Delay(Timeout.Infinite,token);
            return new HttpResponseMessage(HttpStatusCode.TemporaryRedirect){Headers={Location=new Uri("https://example.invalid/")}};
        }
    }
}
