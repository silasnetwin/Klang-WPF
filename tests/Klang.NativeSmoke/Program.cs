using System.IO;
using System.Text.Json;
using Klang.Core;
using Klang.Transcription;
using Klang.Enhancement;
using Klang.Models;
using Klang.Meetings;

if(args.Length==2&&args[0]=="--owned-input-target")
{
    var directory=Path.GetFullPath(args[1]);Directory.CreateDirectory(directory);
    var thread=new Thread(()=>
    {
        var app=new System.Windows.Application();var field=new System.Windows.Controls.TextBox{Name="KlangOwnedInput",AcceptsReturn=true,MinHeight=80,Margin=new System.Windows.Thickness(16)};var enters=0;System.Windows.Automation.AutomationProperties.SetAutomationId(field,"KlangOwnedInput");System.Windows.Automation.AutomationProperties.SetName(field,"Owned replay input");
        field.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)enters++;};
        var window=new System.Windows.Window{Title="Klang · owned insertion test",Width=460,Height=180,Content=field,WindowStartupLocation=System.Windows.WindowStartupLocation.CenterScreen};
        window.Loaded+=(_,_)=>{window.Activate();field.Focus();File.WriteAllText(Path.Combine(directory,"target-ready.json"),JsonSerializer.Serialize(new{pid=Environment.ProcessId,hwnd=new System.Windows.Interop.WindowInteropHelper(window).Handle.ToInt64()}));};
        var close=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(30)};close.Tick+=(_,_)=>{close.Stop();window.Close();};close.Start();
        window.Closed+=(_,_)=>{close.Stop();File.WriteAllText(Path.Combine(directory,"target-result.json"),JsonSerializer.Serialize(new{matched=field.Text=="Klang owned replay test.",enters}));};
        app.Run(window);
    });thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();return;
}
if(args.Length>=2&&args[0]=="--speed-baseline")
{
    await Klang.NativeSmoke.SpeedBaseline.RunAsync(args);
    return;
}
if(args.Length==3&&args[0]=="--self-correction-check")
{
    var baselineContext=new System.Runtime.Loader.AssemblyLoadContext("cleanup-baseline",true);
    var baselineAssembly=baselineContext.LoadFromAssemblyPath(Path.GetFullPath(args[2]));
    var rows=new List<object>();
    var inputs=new[]{"Ich komme am Montag., nein, am Dienstag.","Ich komme am Dienstag neinen Mittwoch.","Hallo, ich möchte mich morgen um 1011 Uhr treffen.","Hallo, ich möchte mich morgen um 10 Uhr, nein, um 11 Uhr treffen.","I use Python, actually Rust.","Ja, ja, ja, ich teste es."};
    foreach(var source in inputs)
    {
        string Prepare(System.Reflection.Assembly assembly)
        {
            var settings=Activator.CreateInstance(assembly.GetType("Klang.Core.AppSettings")!)!;
            return (string)assembly.GetType("Klang.Core.OutputPipeline")!.GetMethod("Prepare")!.Invoke(null,[source,settings,true])!;
        }
        var baseline=Prepare(baselineAssembly);var firstCall=System.Diagnostics.Stopwatch.StartNew();var processed=Prepare(typeof(OutputPipeline).Assembly);firstCall.Stop();
        rows.Add(new{input=source,baseline,processed,firstCallMs=firstCall.Elapsed.TotalMilliseconds});
    }
    var performance=new List<object>();
    foreach(var assembly in new[]{baselineAssembly,typeof(OutputPipeline).Assembly})
    {
        var settings=Activator.CreateInstance(assembly.GetType("Klang.Core.AppSettings")!)!;
        var method=assembly.GetType("Klang.Core.OutputPipeline")!.GetMethod("Prepare")!;
        foreach(var sample in new[]{("ordinary-short","Ich arbeite mit Codex und GitHub an einer neuen Windows-Anwendung."),("correction-short",inputs[0]),("ordinary-long",string.Join(" ",Enumerable.Repeat("Wir treffen uns morgen und besprechen die nächsten Schritte.",100))),("correction-long",string.Join(" ",Enumerable.Repeat("Wir besprechen die nächsten Schritte.",100))+" "+inputs[0])})
        {
            object?[] arguments=[sample.Item2,settings,true];
            for(var i=0;i<100;i++)method.Invoke(null,arguments);
            var timings=new double[500];var allocation=GC.GetAllocatedBytesForCurrentThread();var cpu=System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime;
            for(var i=0;i<timings.Length;i++){var start=System.Diagnostics.Stopwatch.GetTimestamp();method.Invoke(null,arguments);timings[i]=System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;}
            var allocated=GC.GetAllocatedBytesForCurrentThread()-allocation;var cpuMs=(System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime-cpu).TotalMilliseconds;Array.Sort(timings);
            performance.Add(new{version=assembly==baselineAssembly?"9b9b79b deployed baseline":"current",sample=sample.Item1,characters=sample.Item2.Length,calls=timings.Length,medianMs=timings[250],p95Ms=timings[475],allocatedBytesPerCall=allocated/timings.Length,cpuMs});
        }
    }
    await File.WriteAllTextAsync(args[1],JsonSerializer.Serialize(new{scope="Public user-supplied strings fed to cleanup, not captured raw ASR. Baseline isolated assembly is the previously deployed build. Warm Release timings include identical reflection overhead; 500 calls per workload. No audio or model calls.",rows,performance},new JsonSerializerOptions{WriteIndented=true}));baselineContext.Unload();return;
}
if(args.Length==2&&args[0]=="--spoken-action-check")
{
    using var service=new LocalGrammarService();var rows=new List<object>();
    foreach(var source in new[]{"Morgen treffen wir uns um 10 Uhr. Ich will diesen Text auf Englisch haben.","Ich möchte dass es klappt. Korrigiere die Grammatik.","Ich brauche eine kurze Erklärung für GitHub. Mach daraus einen professionellen Prompt."})
    {
        var request=SpokenInstructions.Parse(source);var watch=System.Diagnostics.Stopwatch.StartNew();
        var result=await service.TransformAsync(request,"qwen3.5:4b",["GitHub"],TimeSpan.FromSeconds(30),true,default);watch.Stop();
        rows.Add(new{source,request,result,milliseconds=watch.Elapsed.TotalMilliseconds});
    }
    await File.WriteAllTextAsync(args[1],JsonSerializer.Serialize(new{scope="Explicit local CPU-only transformations on public test text. No microphone or insertion claim.",rows},new JsonSerializerOptions{WriteIndented=true}));return;
}
if(args.Length==3&&args[0]=="--spoken-audio-check")
{
    using var models=new ModelManager();var model=models.Catalog.Single(x=>x.Id=="parakeet-tdt-0.6b-v3");
    if(!models.IsInstalled(model))throw new InvalidOperationException("Existing installed Parakeet required.");
    using var engine=new ParakeetEngine{CpuThreads=4};await engine.WarmAsync(models.PathFor(model),default);
    var watch=System.Diagnostics.Stopwatch.StartNew();var result=await engine.TranscribeAsync(args[1],models.PathFor(model),"auto","",true,default);watch.Stop();
    await File.WriteAllTextAsync(args[2],JsonSerializer.Serialize(new{scope="Synthetic command speech; not a natural-speech or end-to-end insertion test.",raw=result.Text,request=SpokenInstructions.Parse(result.Text),recognitionMs=watch.Elapsed.TotalMilliseconds},new JsonSerializerOptions{WriteIndented=true}));return;
}
if(args.Length is 3 or 4&&args[0]=="--thread-benchmark")
{
    using var models=new ModelManager();var model=models.Catalog.Single(x=>x.Id=="parakeet-tdt-0.6b-v3");
    if(!models.IsInstalled(model))throw new InvalidOperationException("Installed Parakeet required; no download.");
    var requested=args.Length==4?new[]{int.Parse(args[3])}:new[]{4,2,1};
    using var engine=new ParakeetEngine{CpuThreads=requested[0]};await engine.WarmAsync(models.PathFor(model),default);
    await engine.TranscribeAsync(args[1],models.PathFor(model),"auto","",true,default);
    var rows=new List<object>();
    foreach(var threads in requested)
    {
        engine.CpuThreads=threads;using var sampler=new ResourceSampler();await Task.Delay(400);sampler.BeginMeasurement();var watch=System.Diagnostics.Stopwatch.StartNew();
        var result=await engine.TranscribeAsync(args[1],models.PathFor(model),"auto","",true,default);watch.Stop();
        rows.Add(new{requestedThreads=threads,effectiveThreads=engine.EffectiveCpuThreads,recognitionMs=watch.Elapsed.TotalMilliseconds,text=result.Text,resources=sampler.Finish()});
    }
    await engine.UnloadAsync(default);
    await File.WriteAllTextAsync(args[2],JsonSerializer.Serialize(new{audioSeconds=AudioDuration(args[1]),scope="One warmup then one warm recognition per thread setting. Same loaded CPU model and audio. No capture, LLM, processing or insertion claim; VRAM scope is this native profiler process only.",rows},new JsonSerializerOptions{WriteIndented=true}));return;
}
if(args.Length==4&&args[0]=="--sample-process")
{
    using var sampler=new ResourceSampler(int.Parse(args[1]));await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(int.Parse(args[2]),1,60)));await File.WriteAllTextAsync(args[3],JsonSerializer.Serialize(sampler.Finish(),new JsonSerializerOptions{WriteIndented=true}));return;
}
if(args.Length==2&&args[0]=="--statistics-audit")
{
    var data=new Klang.Storage.HistoryRepository().Insights();
    var settings=new Klang.Storage.SettingsStore().Load();var today=DateOnly.FromDateTime(DateTime.Today);
    var savings=TimeSavings.Calculate(data.Savings,SavingsRange.For("All time",today),settings.TypingWordsPerMinute);
    await File.WriteAllTextAsync(args[1],JsonSerializer.Serialize(new{scope="Aggregate metadata only; no transcript text. Existing totals not reset.",words=data.Lifetime.Sum(x=>x.Words),dictations=data.Lifetime.Sum(x=>x.Dictations),recordingSeconds=data.Lifetime.Sum(x=>x.RecordingSeconds),datedWords=data.Daily.Sum(x=>x.Words),datedDictations=data.Daily.Sum(x=>x.Dictations),invalidAggregates=data.Lifetime.Count(x=>x.Words<0||x.Dictations<0||x.RecordingSeconds<0||!double.IsFinite(x.RecordingSeconds)),typingWordsPerMinute=settings.TypingWordsPerMinute,savings,headlineReady=InsightsMetrics.HasEnoughSavingsData(savings),newVerifiedDictations=data.Verified.Sum(x=>x.Dictations),legacyCombinedImprovements=data.LegacyImprovements},new JsonSerializerOptions{WriteIndented=true}));return;
}

if(args.Length==3&&args[0]=="--diagnose-language")
{
    using var models=new ModelManager();var rows=new List<object>();
    foreach(var modelId in new[]{"parakeet-tdt-0.6b-v3","small"})
    {
        var model=models.Catalog.Single(x=>x.Id==modelId);
        if(!models.IsInstalled(model))throw new InvalidOperationException("Installed models only; no download.");
        using ITranscriptionEngine engine=modelId=="small"?new WhisperEngine():new ParakeetEngine();
        if(engine is WhisperEngine whisperEngine)whisperEngine.ConfigureBackend(ProcessingDevice.Cpu,2);
        await engine.WarmAsync(models.PathFor(model),default);
        foreach(var requestedLanguage in new[]{"auto","de"})
        {
            var watch=System.Diagnostics.Stopwatch.StartNew();
            var result=await engine.TranscribeAsync(args[1],models.PathFor(model),requestedLanguage,"",true,default);watch.Stop();
            var cleanupWatch=System.Diagnostics.Stopwatch.StartNew();
            var processed=OutputPipeline.Prepare(result.Text,new AppSettings{CorrectObviousMistakes=true,AutomaticPunctuation=true,RemoveFillers=true,CustomWords=["GitHub","PowerShell","Codex","Unreal Engine"]});cleanupWatch.Stop();
            rows.Add(new{model=modelId,requestedLanguage,reportedLanguage=result.Language,raw=result.Text,processed,recognitionMs=watch.Elapsed.TotalMilliseconds,cleanupMs=cleanupWatch.Elapsed.TotalMilliseconds});
        }
        await engine.UnloadAsync(default);
    }
    await File.WriteAllTextAsync(args[2],JsonSerializer.Serialize(new{scope="One warm CPU call per engine/language. Direct calls deliberately bypass routing to test whether a German option changes decoding. Fixed public vocabulary; no LLM. Synthetic audio is not user recording evidence.",rows},new JsonSerializerOptions{WriteIndented=true}));return;
}

if(args.Length==4&&args[0]=="--score-profile")
{
    var reference=await File.ReadAllTextAsync(args[1]);
    using var profile=JsonDocument.Parse(await File.ReadAllTextAsync(args[2]));
    var scores=profile.RootElement.GetProperty("rows").EnumerateArray().Select(row=>new
    {
        quiet=row.GetProperty("quiet").GetBoolean(),
        score=SpeechQualityMetrics.Compare(reference,row.GetProperty("text").GetString()??"")
    }).ToArray();
    await File.WriteAllTextAsync(args[3],JsonSerializer.Serialize(new{scope="Literal word error rate: case/punctuation ignored; number words and digits remain distinct. Fixture result only.",scores},new JsonSerializerOptions{WriteIndented=true}));return;
}

if(args.Length==2&&args[0]=="--grammar-check")
{
    using var service=new LocalGrammarService();var rows=new List<object>();
    foreach(var source in new[]{
        "Digga ich möchte mit Codex eine neue Windows-Anwendung entwickeln. Ich möchte dass die rechtschreibung und grammatik automatisch verbessert werden ohne meine aussage zu verändern.",
        "Die Rechtschreibug in der app ist falsch.","I has a small problem with the applicaton.","Mara darf die 16 Dateien in Raum 11 nicht löschen."})
    {
        var watch=System.Diagnostics.Stopwatch.StartNew();
        var result=await service.CorrectAsync(source,"qwen3.5:4b",["Mara","Codex","Windows-Anwendung"],TimeSpan.FromSeconds(20),default);
        rows.Add(new{source,result.Candidate,result.AutomaticSafe,result.Status,milliseconds=watch.Elapsed.TotalMilliseconds});
    }
    await File.WriteAllTextAsync(args[1],JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));return;
}
if(args.Length==4&&args[0]=="--speech-profile")
{
    using var models=new ModelManager();var model=models.Catalog.Single(x=>x.Id==args[2]);
    if(!models.IsInstalled(model))throw new InvalidOperationException("Existing installed model required. No download is performed.");
    var rows=new List<object>();
    foreach(var quiet in new[]{false,true})
    {
        using ITranscriptionEngine engine=model.Engine=="Whisper"?new WhisperEngine():new ParakeetEngine();
        if(engine is WhisperEngine whisperEngine)whisperEngine.ConfigureBackend(ProcessingDevice.Cpu,quiet?2:4);
        using var process=System.Diagnostics.Process.GetCurrentProcess();process.Refresh();
        var before=process.WorkingSet64;var watch=System.Diagnostics.Stopwatch.StartNew();
        if(!quiet)await engine.WarmAsync(models.PathFor(model),default);
        var prewarmMs=watch.Elapsed.TotalMilliseconds;watch.Restart();var cpu=process.TotalProcessorTime;
        using var priority=new Klang.WindowsIntegration.InferencePriorityScope(quiet);
        var result=await engine.TranscribeAsync(args[1],models.PathFor(model),"auto","",!quiet,default);
        watch.Stop();process.Refresh();var after=process.WorkingSet64;
        var cpuMs=(process.TotalProcessorTime-cpu).TotalMilliseconds;
        await engine.UnloadAsync(default);await Task.Delay(300);process.Refresh();
        rows.Add(new{quiet,model=model.Id,text=result.Text,audioSeconds=AudioDuration(args[1]),decodedDurationSeconds=result.Duration.TotalSeconds,prewarmMs,
            recognitionMs=watch.Elapsed.TotalMilliseconds,cpuMs,averageCpuPercent=cpuMs/watch.Elapsed.TotalMilliseconds/Environment.ProcessorCount*100,
            workingSetBefore=before,workingSetAfterCall=after,workingSetAfterUnload=process.WorkingSet64});
    }
    await File.WriteAllTextAsync(args[3],JsonSerializer.Serialize(new{scope="Sequential normal and Quiet fresh engine calls in one process. Normal prewarms; Quiet includes loading and unloading. Working set is not peak or VRAM. No insertion claim.",rows},new JsonSerializerOptions{WriteIndented=true}));return;
}

if(args.Length==3&&args[0]=="--compare-parakeet-formatting")
{
    using var models=new ModelManager();
    var model=models.Catalog.First(x=>x.Id=="parakeet-tdt-0.6b-v3");
    if(!models.IsInstalled(model))throw new InvalidOperationException("Install the existing Parakeet model before running this check. No download is performed.");
    var rows=new List<object>();
    string? plain=null;bool restored=false;
    foreach(var preserve in new[]{false,true})
    {
        using var engine=new ParakeetEngine{PreserveDecoderFormatting=preserve};
        using var process=System.Diagnostics.Process.GetCurrentProcess();
        var cpu=process.TotalProcessorTime;var timer=System.Diagnostics.Stopwatch.StartNew();
        var result=await engine.TranscribeAsync(args[1],models.PathFor(model),"auto","",true,default);
        timer.Stop();process.Refresh();
        if(!preserve)plain=result.Text;
        else
        {
            static string Words(string value)=>TextProcessing.Clean(System.Text.RegularExpressions.Regex.Replace(value.ToLowerInvariant(),@"[\p{P}\p{S}]",""));
            var wordsUnchanged=Words(plain!)==Words(result.Text);
            restored=wordsUnchanged&&result.Text!=plain&&System.Text.RegularExpressions.Regex.IsMatch(result.Text,@"[A-Z]")&&System.Text.RegularExpressions.Regex.IsMatch(result.Text,@"[.,!?]");
            if(!restored)throw new InvalidDataException("Formatting regression check requires a reference with decoder-native capitals and punctuation, preserved without changing its recognized words.");
        }
        rows.Add(new{preserveDecoderFormatting=preserve,result.Text,audioSeconds=result.Duration.TotalSeconds,
            coldRecognitionMs=timer.Elapsed.TotalMilliseconds,cpuMilliseconds=(process.TotalProcessorTime-cpu).TotalMilliseconds,
            workingSetAfterBytes=process.WorkingSet64});
    }
    using var input=File.OpenRead(args[1]);
    await File.WriteAllTextAsync(args[2],JsonSerializer.Serialize(new{inputSha256=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(input)),
        model=model.Id,restored,scope="Two fresh recognizers on identical existing audio, in the same process. Process CPU time and post-call working set. No insertion or natural-speech accuracy claim.",rows},new JsonSerializerOptions{WriteIndented=true}));
    return;
}

if (args.Length > 0 && args[0] == "--benchmark")
{
    await SpeechBenchmark.RunAsync(args[1..]);
    return;
}

if(args.Length<2)throw new ArgumentException("Arguments: input.wav report.json");
var elapsed=System.Diagnostics.Stopwatch.StartNew();
if(args.Contains("--cpu"))LocalEnhancementEngine.ConfigureBackend(ProcessingDevice.Cpu);
using var manager=new ModelManager();
var requestedModel=args.FirstOrDefault(x=>x.StartsWith("--model=",StringComparison.Ordinal))?[8..]??"small";
var speechModel=manager.Catalog.First(x=>x.Id==requestedModel);
if(!manager.IsInstalled(speechModel))await manager.DownloadAsync(speechModel,null,default);
var parakeet=speechModel.Engine=="NeMo-Speech.cpp";
var qwen=speechModel.Engine=="Qwen3-ASR";
using ITranscriptionEngine speech=qwen?new QwenEngine():parakeet?new ParakeetEngine():new WhisperEngine();
if(speech is WhisperEngine whisperSpeech)whisperSpeech.ConfigureBackend(args.Contains("--gpu")?ProcessingDevice.Gpu:ProcessingDevice.Cpu);
var hotword=args.FirstOrDefault(x=>x.StartsWith("--hotword=",StringComparison.Ordinal))?[10..];
if(speech is ParakeetEngine parakeetEngine&&!string.IsNullOrWhiteSpace(hotword))
{
    parakeetEngine.ConfigureHotwords([hotword]);
    Console.WriteLine("NOTE: NeMo-Speech.cpp's TDT head currently ignores speech contexts without a Flashlight decoder; this run exercises the ABI path but claims no boosting effect.");
}
if(args.Contains("--latency-only"))
{
    if(args.Contains("--greedy"))Console.WriteLine("whisper.cpp production bridge uses its pinned beam-search profile; --greedy is retained for compatibility only.");
    var timer=System.Diagnostics.Stopwatch.StartNew();
    await speech.WarmAsync(manager.PathFor(speechModel),default);
    var loadMs=timer.Elapsed.TotalMilliseconds;timer.Restart();
    var warmResult=await speech.TranscribeAsync(args[0],manager.PathFor(speechModel),"en","",true,default);
    var warmMs=timer.Elapsed.TotalMilliseconds;
    if(string.IsNullOrWhiteSpace(warmResult.Text))throw new InvalidDataException("Latency benchmark produced no transcript.");
    await File.WriteAllTextAsync(args[1],JsonSerializer.Serialize(new{model=speechModel.Id,backend=args.Contains("--gpu")?"Automatic":"CPU",audioSeconds=AudioDuration(args[0]),coldLoadMs=loadMs,warmRecognitionMs=warmMs,text=warmResult.Text},new JsonSerializerOptions{WriteIndented=true}));
    Console.WriteLine($"Cold load: {loadMs:F0} ms; warm recognition: {warmMs:F0} ms");
    return;
}
var transcript=await speech.TranscribeAsync(args[0],manager.PathFor(speechModel),"en","",false,default);
Console.WriteLine($"Transcript [{speechModel.Id}]: {transcript.Text}");
if(!transcript.Text.Contains("country",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Speech inference failed reference-audio check.");
string? automaticLanguage=null;
if(parakeet||qwen)
{
    var autoResult=await speech.TranscribeAsync(args[0],manager.PathFor(speechModel),"auto","",false,default);
    automaticLanguage=autoResult.Language;
    Console.WriteLine($"Automatic language [{autoResult.Language}]: {autoResult.Text}");
    if(!autoResult.Text.Contains("country",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException($"{speechModel.Engine} automatic-language inference failed reference-audio check.");
}
if(args.Contains("--speech-only"))
{
    await File.WriteAllTextAsync(args[1],JsonSerializer.Serialize(new{testedAt=DateTimeOffset.UtcNow,seconds=elapsed.Elapsed.TotalSeconds,engine=speechModel.Engine,speechModel=speechModel.Id,speech=true,automaticLanguage,transcript=transcript.Text},new JsonSerializerOptions{WriteIndented=true}));
    Console.WriteLine($"PASS: {speechModel.Engine} speech inference.");
    return;
}
// The automatic language setting must recognise the language and still deliver the words.
// whisper.cpp returns right after its detection when it is asked to detect only, so this
// check protects against a bridge that only detects and never transcribes.
var automatic=await speech.TranscribeAsync(args[0],manager.PathFor(speechModel),"auto","",true,default);
if(string.IsNullOrWhiteSpace(automatic.Text))throw new InvalidDataException("Automatic language detection produced no transcript.");
if(!automatic.Text.Contains("country",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Automatic language detection lost the transcript.");
if(automatic.Language!=transcript.Language)throw new InvalidDataException($"Automatic language detection reported {automatic.Language} instead of {transcript.Language}.");
var writingModel=manager.Catalog.First(x=>x.Engine=="llama.cpp");
if(!manager.IsInstalled(writingModel))await manager.DownloadAsync(writingModel,null,default);
using var writing=new LocalEnhancementEngine();
var rewritten=await writing.EnhanceAsync("hello anna can you send the slides by friday thank you","Correct grammar and punctuation.",manager.PathFor(writingModel),false,default);
if(!rewritten.Contains("slides",StringComparison.OrdinalIgnoreCase)||!rewritten.Contains("Friday",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Writing inference lost the requested content.");
var spoken=SpokenInstructions.Parse("Hallo, ich bin Mara, ich wohne seit 16 Jahren hier und arbeite in Raum 11. Ich möchte diesen Text in Englisch haben.");
var translated=await writing.EnhanceAsync(spoken.Content,OutputPipeline.EditingInstruction(new(),"",spoken),manager.PathFor(writingModel),true,default);
if(!translated.Contains("Mara",StringComparison.OrdinalIgnoreCase)||!translated.Contains("16")||!translated.Contains("11")||translated.Contains("möchte",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Spoken translation failed fact preservation.");
var french=await Translate("Morgen treffen wir uns um 11 Uhr.","French");
if(!OutputPipeline.PreservesProtectedDetails("Morgen treffen wir uns um 11 Uhr.",french))throw new InvalidDataException("French translation changed the time: "+french);
var chinese=await Translate("Hallo Mara, wir treffen uns um 11 Uhr.","Chinese");
if(!chinese.Any(ch=>ch>='\u4e00'&&ch<='\u9fff')||!OutputPipeline.PreservesProtectedDetails("Hallo Mara, wir treffen uns um 11 Uhr.",chinese))throw new InvalidDataException("Chinese translation changed protected details: "+chinese);
var prompt=await writing.EnhanceAsync("Ich brauche Hilfe beim Lernen für eine Matheprüfung über quadratische Funktionen.",OutputPipeline.EditingInstruction(new(),"",new("",SpokenAction.ChatGptPrompt)),manager.PathFor(writingModel),true,default);
if(!prompt.Contains("quadratische Funktionen")||!prompt.Contains("Matheprüfung")||prompt.Length>180||!prompt.StartsWith("Hilf mir"))throw new InvalidDataException("Prompt transformation failed.");
if(new[]{translated,french,chinese,prompt,rewritten}.Any(text=>text.Contains("<document>")))throw new InvalidDataException("Internal source delimiters leaked into output.");
var speakerModel=manager.Catalog.First(x=>x.Engine=="ONNX");if(!manager.IsInstalled(speakerModel))await manager.DownloadAsync(speakerModel,null,default);
using var speakers=new SpeakerDiarization();var labeled=await speakers.LabelAsync(args[0],transcript.Segments,manager.PathFor(speakerModel),default);
if(!labeled.Any(x=>x.Speaker.StartsWith("Speaker ")))throw new InvalidDataException("Speaker inference did not produce an embedding label.");
var meeting=new MeetingDocument{Title="Klang native inference verification",Duration=transcript.Duration};meeting.Segments.AddRange(labeled);meeting.Summary=rewritten;
MeetingExport.Pdf(meeting,Path.ChangeExtension(args[1],"pdf"));
await File.WriteAllTextAsync(args[1],JsonSerializer.Serialize(new{testedAt=DateTimeOffset.UtcNow,seconds=elapsed.Elapsed.TotalSeconds,speechModel=speechModel.Id,writingModel=writingModel.Id,writingBackend=args.Contains("--cpu")?"CPU":"Automatic / Vulkan",speech=true,automaticLanguage=true,detectedLanguage=automatic.Language,writing=true,speakerEmbeddings=true,pdf=true,spokenTranslation=true,translated,french,chinese,prompt,transcript=transcript.Text,rewritten,segments=transcript.Segments.Count},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine("PASS: speech, automatic language detection, enhancement, speaker embeddings and PDF export.");

async Task<string> Translate(string source,string language)
{
    var protectedText=ProtectedTranslation.Create(source,language,new[]{"Mara"});
    var instruction=OutputPipeline.EditingInstruction(new(),"",new(source,SpokenAction.Translate,language))+" Copy every KLANGLITERAL token exactly once, unchanged. Treat these tokens as opaque text. Do not interpret or expand them.";
    return protectedText.Restore(await writing.EnhanceAsync(protectedText.Text,instruction,manager.PathFor(writingModel),true,default));
}
static double AudioDuration(string path)
{
    using var reader=new NAudio.Wave.WaveFileReader(path);
    return reader.TotalTime.TotalSeconds;
}
