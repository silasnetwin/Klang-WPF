using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows.Threading;
using NAudio.Wave;
using Klang.Audio;
using Klang.Enhancement;
using Klang.Models;
using Klang.Storage;
using Klang.Transcription;
using Klang.WindowsIntegration;

namespace Klang.App;

/// <summary>A language code paired with the name shown in the speech picker.</summary>
public sealed record SpeechLanguage(string Code, string Name);

public sealed partial class AppController : INotifyPropertyChanged, IDisposable
{
    public AppSettings Settings { get; }
    public SettingsStore SettingsStore { get; }
    public HistoryRepository History { get; }
    public NoteRepository Notes {get;}
    internal void SetMeetingStatus(string value)=>Status=value;
    public ModelManager Models { get; }
    public AudioCaptureService Audio { get; }
    public ITranscriptionEngine Speech { get; }
    public IEnhancementEngine Enhancement { get; }
    public IClipboardService Clipboard { get; }
    private readonly TextInsertionService insertion;
    private readonly GlobalHotkeyService hotkeys;
    private readonly AudioDucker ducker;
    private readonly DiscordPresence? discordPresence;
    private readonly SemaphoreSlim settingsWriteGate = new(1,1);
    private DispatcherTimer? settingsSaveTimer;
    private readonly SemaphoreSlim modelUnloadGate = new(1,1);
    private DispatcherTimer? modelUnloadTimer;
    private DateTime lastModelUse = DateTime.UtcNow;
    private bool modelsReleased;
    private readonly FeedbackSounds feedback = new();
    public OperationMachine Machine { get; } = new();
    private HardwareProfile? hardware;
    /// <summary>Capabilities of the computer Klang runs on. Detected once, then reused.</summary>
    public HardwareProfile Hardware => hardware ??= HardwareDetector.Detect();
    /// <summary>
    /// The speech model actually used: a manual choice wins, otherwise the hardware and
    /// language planner decides and an uninstalled preference falls back honestly.
    /// </summary>
    public string EffectiveSpeechModel
    {
        get
        {
            if (Settings.UseCustomSpeechModel) return Settings.SpeechModel;
            var choice = SpeechChoice;
            var installed = InstalledSpeechModels();
            if (installed.Any(model => model.Id == choice.ModelId)) return choice.ModelId;
            // The preferred model is not installed: never show a model that cannot run.
            return installed.OrderByDescending(model => model.Engine == "NeMo-Speech.cpp").ThenBy(model => model.Bytes).FirstOrDefault()?.Id ?? choice.ModelId;
        }
    }
    /// <summary>The hardware/language choice and its plain-language reason.</summary>
    public SpeechModelChoice SpeechChoice
    {
        get
        {
            var parakeet = Models.Catalog.FirstOrDefault(model => model.Id == SpeechModelPlanner.Parakeet);
            var qwen = Models.Catalog.FirstOrDefault(model => model.Id == SpeechModelPlanner.Qwen);
            return SpeechModelPlanner.Choose(Settings.Language, Hardware,
                parakeet is not null && IsInstalledSpeech(parakeet),
                qwen is not null && IsInstalledSpeech(qwen),
                ParakeetEngine.SupportsLanguage(Settings.Language));
        }
    }
    public string SpeechChoiceReason
    {
        get
        {
            var choice = SpeechChoice;
            return InstalledSpeechModels().Any(model => model.Id == choice.ModelId)
                ? choice.Reason
                : choice.Reason + " (Modell nicht installiert – verfügbares Modell aktiv)";
        }
    }
    public ModelDefinition? EffectiveSpeechModelDefinition => Models.Catalog.FirstOrDefault(model => model.Id == EffectiveSpeechModel);
    public string SpeechModelName => IsCloudActive ? CloudModelName : EffectiveSpeechModelDefinition?.Name ?? EffectiveSpeechModel;
    public string SpeechEngineName => IsCloudActive ? "Groq" : EffectiveSpeechModelDefinition?.Engine ?? "Unknown";
    /// <summary>True only when Groq is selected and a key is stored; otherwise everything stays local.</summary>
    public bool IsCloudActive=>ProviderChoice.UsesCloud(Settings.SpeechProvider,HasGroqKey);
    public bool HasGroqKey=>!string.IsNullOrWhiteSpace(CurrentGroqKey());
    public IReadOnlyList<ProviderModel> CloudModels=>cloud.Models;
    public string CloudModelName=>GroqModels.Resolve(Settings.GroqModel).Name;
    /// <summary>Short, unobtrusive label for the home badge, the tray and the settings.</summary>
    public string ProviderSummary=>Settings.SpeechProvider==TranscriptionProviderKind.Groq
        ?(HasGroqKey?"Groq · "+CloudModelName:"Groq ohne Key · lokal")
        :"Lokal · "+(EffectiveSpeechModelDefinition?.Name??EffectiveSpeechModel);
    private string? CurrentGroqKey()
    {
        if(!groqKeyLoaded){groqKey=credentials.Load(ProviderCredential.Groq);groqKeyLoaded=true;}
        return groqKey;
    }
    public void SaveGroqKey(string key){credentials.Save(ProviderCredential.Groq,key);groqKey=key;groqKeyLoaded=true;groqKeyInvalid=false;NotifyProviderChanged();}
    public void DeleteGroqKey(){credentials.Delete(ProviderCredential.Groq);groqKey=null;groqKeyLoaded=true;groqKeyInvalid=false;NotifyProviderChanged();}
    public Task ValidateGroqKeyAsync(string key,CancellationToken token)=>cloud.ValidateKeyAsync(key,token);
    /// <summary>Checks the stored key and records whether Groq accepts it.</summary>
    public async Task ValidateStoredGroqKeyAsync(CancellationToken token)
    {
        var key=CurrentGroqKey();
        if(string.IsNullOrWhiteSpace(key))throw new TranscriptionProviderException(ProviderFailureKind.NotConfigured,"Kein Groq-API-Key gespeichert.");
        try
        {
            await cloud.ValidateKeyAsync(key,token);
            groqKeyInvalid=false;Changed(nameof(GroqConnectionStatus));
        }
        catch(TranscriptionProviderException error) when(error.Kind==ProviderFailureKind.InvalidKey)
        {
            groqKeyInvalid=true;Changed(nameof(GroqConnectionStatus));
            throw;
        }
    }
    /// <summary>Session view of the stored key: connected, absent or rejected.</summary>
    public string GroqConnectionStatus=>GroqStatusText(HasGroqKey,groqKeyInvalid);
    internal static string GroqStatusText(bool hasKey,bool invalid)=>!hasKey?"Nicht verbunden – kein Key gespeichert."
        :invalid?"Ungültig – der Key wurde abgelehnt."
        :"Verbunden – Key gespeichert.";
    public void NotifyProviderChanged()
    {
        Changed(nameof(IsCloudActive));Changed(nameof(HasGroqKey));Changed(nameof(CloudModelName));Changed(nameof(ProviderSummary));Changed(nameof(GroqConnectionStatus));
        Changed(nameof(SpeechModelName));Changed(nameof(SpeechEngineName));Changed(nameof(SpeechSupportsCpuThreads));Changed(nameof(SpeechSupportsGpu));
        Changed(nameof(SpeechSupportsLanguageSelection));Changed(nameof(SpeechLanguageSummary));Changed(nameof(ProcessingSummary));
        ModelSelectionChanged?.Invoke();
    }
    public bool SpeechSupportsCpuThreads => SpeechEngineName == "Whisper";
    public bool SpeechSupportsGpu => SpeechEngineName == "Whisper";
    public bool SpeechSupportsLanguageSelection=>SpeechEngineName!="NeMo-Speech.cpp";
    public string SpeechLanguageSummary=>IsCloudActive
        ?"Groq erkennt viele Sprachen. Wähle Deutsch (de) für stabile Ergebnisse oder Automatisch für gemischte Sprache."
        :SpeechEngineName=="Qwen3-ASR"
            ?"Qwen3-ASR erkennt 30 Sprachen und 22 chinesische Dialekte. Die Dialekte laufen über Chinesisch oder Automatisch; wähle sonst deine Sprache direkt."
        :SpeechSupportsLanguageSelection
            ?"Wähle Deutsch (de) für bessere Erkennung, oder Automatisch für mehrsprachige Sprache. Englische Fachbegriffe werden nicht übersetzt."
            :"Parakeet ist mehrsprachig. Wähle Deutsch (de) als bevorzugte Sprache oder Automatisch für gemischte Sprache. Wenn die Erkennung ins Englische driftet, nutze ein Whisper-Modell mit Deutsch.";
    /// <summary>
    /// Qwen device preference for the sidecar. The Python side decides with a VRAM guard;
    /// the packaged CPU Torch simply resolves "auto"/"cuda" back to the CPU.
    /// </summary>
    internal static string QwenDevicePreference(ProcessingDevice device) => device switch
    {
        ProcessingDevice.Cpu => "cpu",
        ProcessingDevice.Gpu => "cuda",
        _ => "auto"
    };
    /// <summary>True when the loaded Whisper backend is really on a GPU, never inferred from a label.</summary>
    public bool UsesGpu => Speech switch
    {
        TranscriptionEngineRouter router => router.WhisperUsingGpu == true,
        WhisperEngine whisper => whisper.UsingGpu == true,
        _ => false
    };
    /// <summary>An honest summary of what the selected engine can do with this PC's CPU and GPU.</summary>
    public string ProcessingSummary => SpeechEngineName switch
    {
        "Groq" => "Groq Cloud · " + CloudModelName,
        "Whisper" => WhisperProcessingSummary() + " · " + (Settings.CpuThreads > 0 ? $"{Settings.CpuThreads} threads" : "auto threads"),
        "NeMo-Speech.cpp" => $"CPU only · {(Settings.QuietMode?Settings.QuietParakeetThreads:Settings.ParakeetThreads)} Parakeet workers",
        "Qwen3-ASR" => "CPU sidecar · engine-managed threads",
        _ => ProcessingDeviceInfo.Label(Settings.ProcessingDevice)
    };
    private string WhisperProcessingSummary()
    {
        var usingGpu = Speech switch
        {
            TranscriptionEngineRouter router => router.WhisperUsingGpu,
            WhisperEngine whisper => whisper.UsingGpu,
            _ => null
        };
        return Settings.ProcessingDevice switch
        {
            ProcessingDevice.Cpu => "CPU",
            ProcessingDevice.Gpu when usingGpu == false => "GPU unavailable (CPU fallback)",
            ProcessingDevice.Gpu => "GPU / accelerated",
            _ => "Automatic (CPU)"
        };
    }
    public void RefreshHardware() => hardware = HardwareDetector.Detect();
    /// <summary>The language codes the selected speech model can actually transcribe.</summary>
    public IReadOnlyList<SpeechLanguage> SupportedLanguages(ModelDefinition? selectedModel = null)
    {
        // Groq's Whisper endpoint accepts ISO-639-1 codes for the same broad language set.
        if (IsCloudActive) return Languages.All.Select(pair => new SpeechLanguage(pair.Key, pair.Value)).ToArray();
        var model = selectedModel ?? ResolveSpeechModel() ?? Models.Catalog.FirstOrDefault(candidate => candidate.Id == EffectiveSpeechModel);
        IReadOnlyCollection<string> codes = Speech is TranscriptionEngineRouter router && model is not null
            ? router.CapabilitiesFor(Models.PathFor(model)).Languages
            : Speech.Capabilities.Languages;
        if (!codes.Contains("auto", StringComparer.OrdinalIgnoreCase)) codes = ["auto", .. codes];
        return codes.Select(code => new SpeechLanguage(code, LanguageName(model?.Engine, code))).ToArray();
    }
    private static string LanguageName(string? engine, string code)
    {
        if (engine == "Qwen3-ASR") return QwenLanguages.NameFor(code) ?? Languages.All.GetValueOrDefault(code) ?? code;
        return Languages.All.GetValueOrDefault(code) ?? code;
    }
    /// <summary>A readable summary of this computer for the settings pages.</summary>
    public string DescribeHardware()
    {
        var machine = Hardware;
        var acceleration = machine.CudaRuntime ? "NVIDIA CUDA runtime installed"
            : machine.VulkanRuntime ? "Vulkan runtime installed"
            : "no Vulkan or CUDA runtime found";
        return string.Join("\n", new[]
        {
            $"System       {machine.OperatingSystem}",
            $"Processor    {machine.LogicalProcessors} logical processors",
            $"Memory       {machine.MemoryText}",
            $"Graphics     {machine.GraphicsText}",
            $"Acceleration {acceleration}",
            $"Free space   {HardwareProfile.FormatBytes(machine.FreeDiskBytes)}",
            $"Speech model {EffectiveSpeechModel} ({SpeechProfiles.Description(Settings.AutoQuality ? HardwareRecommendations.RecommendQuality(machine) : Settings.Quality)})"
        });
    }
    /// <summary>Applies the profile the detected hardware suggests and reports it.</summary>
    public string ApplyRecommendedQuality()
    {
        var quality = HardwareRecommendations.RecommendQuality(Hardware);
        Settings.Quality = quality;
        Settings.UseCustomSpeechModel = false;
        Settings.AutoQuality = true;
        ModelPreparation = quality + " is ready offline";
        Changed(nameof(ModelPreparation));
        Changed(nameof(EffectiveSpeechModel));
        Changed(nameof(SpeechModelName));
        Changed(nameof(SpeechEngineName));
        Changed(nameof(ProcessingSummary));
        return quality.ToString();
    }
    /// <summary>Pushes the current device, thread and hotword choices into the engines.</summary>
    public void ApplyEngineSettings()
    {
        var whisperDevice=Settings.QuietMode?ProcessingDevice.Cpu:Settings.ProcessingDevice;
        var whisperThreads=Settings.QuietMode?Math.Min(2,Settings.CpuThreads==0?2:Settings.CpuThreads):Settings.CpuThreads;
        Speech.ConfigureBackend(whisperDevice,whisperThreads,Settings.FastDecoding);
        // The Qwen sidecar reads this at model load and falls back to CPU if CUDA/VRAM is missing.
        Environment.SetEnvironmentVariable("KLANG_QWEN_DEVICE", QwenDevicePreference(whisperDevice));
        LocalEnhancementEngine.ConfigureBackend(Settings.ProcessingDevice);
        var parakeetThreads=Settings.QuietMode?Settings.QuietParakeetThreads:Settings.ParakeetThreads;
        if (Speech is TranscriptionEngineRouter router){router.ConfigureHotwords(Settings.CustomWords);router.ConfigureParakeetThreads(parakeetThreads);}
        else if(Speech is ParakeetEngine parakeet)parakeet.CpuThreads=parakeetThreads;
        Changed(nameof(EffectiveSpeechModelDefinition));
        Changed(nameof(SpeechModelName));
        Changed(nameof(SpeechEngineName));
        Changed(nameof(SpeechSupportsCpuThreads));
        Changed(nameof(SpeechSupportsGpu));
        Changed(nameof(ProcessingSummary));
    }
    private CancellationTokenSource? operation;
    private InsertionTarget? target;
    private string? recording;
    private Task recordingStart=Task.CompletedTask;
    private TaskCompletionSource startupSignal = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool shuttingDown;
    private bool pushToTalkRelease;
    private long pushToTalkHeldMs;
    private Task speechWarmup=Task.CompletedTask;
    private DictationChunker? dictationChunker;
    private CancellationTokenSource? referenceEvaluation;
    private int backgroundWarm;
    private readonly ICredentialStore credentials;
    private readonly ICloudTranscriptionProvider cloud;
    private readonly GroqTextCleanup groqCleanup;
    private readonly ITranscriptionProvider local;
    private string? groqKey;
    private bool groqKeyLoaded;
    private bool groqKeyInvalid;
    private readonly LocalGrammarService localGrammar;
    private readonly HardwareCalibration calibration;
    private readonly CliEnhancementEngine cliEnhancement;
    private Task preparationTask=Task.CompletedTask;
    private RecordingOverlay? overlay;
    private string status = "Ready when you are", lastText = "";
    private Readiness readiness = new(ReadinessStage.Ready);
    /// <summary>The explicit state of the application, shown in the status bar.</summary>
    public Readiness Readiness { get => readiness; private set { readiness = value; Changed(); Changed(nameof(StageLabel)); Changed(nameof(PresenceLabel)); } }
    /// <summary>The current state without decoration; the footer draws the coloured status dot.</summary>
    public string PresenceLabel => Paused&&!Busy?"Paused":readiness.Label;
    /// <summary>A short readiness label for the status bar.</summary>
    public string StageLabel => Paused&&!Busy?"Paused":readiness.Label + (string.IsNullOrEmpty(readiness.Detail) ? "" : " · " + readiness.Detail);
    private TaskCompletionSource idleSignal = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public string Status { get => status; private set { status = value; Changed(); } }
    public string LastText { get => lastText; private set { lastText = value; Changed(); } }
    // The text and window of the last successful insertion: a following dictation in the
    // same window gets one separating space instead of gluing itself to the last sentence.
    private string lastDeliveredText = "";
    private nint lastDeliveredWindow;
    public bool Busy => starting || Machine.State is not OperationState.Idle;
    private bool paused;
    public bool Paused {get=>paused;set{if(paused==value)return;paused=value;Changed();Changed(nameof(PresenceLabel));Changed(nameof(StageLabel));}}
    public string LastSpeechModel {get;private set;}="";
    /// <summary>Stop-to-recognition seconds of the last dictation, for the Debug Mode line.</summary>
    public double? LastDictationRecognitionSeconds {get;private set;}
    /// <summary>Average token probability of the last transcription, when the engine reports it.</summary>
    public double? LastConfidence {get;private set;}
    /// <summary>Measured realtime factor for a model on this PC, or null before the first dictation.</summary>
    public double? MeasuredRealtimeFactor(string modelId)=>calibration.FactorFor(modelId);
    /// <summary>Reference-sample word accuracy (0–100) for a model, or null until it was measured.</summary>
    public double? MeasuredAccuracy(string modelId)=>calibration.AccuracyFor(modelId);
    public string LastRequestedSpeechLanguage {get;private set;}="";
    public string LastReportedSpeechLanguage {get;private set;}="";
    public string LastOriginal {get;private set;}="";
    public bool CanUndo=>insertion.LastReceipt is not null;
    public string ModelPreparation {get;private set;}="";
    private CancellationTokenSource? preparation;
    private string? processingNotice;
    private readonly Dictionary<string,TimeSpan> dictationTimings=[];
    private readonly Stopwatch dictationClock=new();
    private string? dictationDeliveryId;
    private double dictationAudioSeconds;
    private readonly object timingGate=new();
    private float pendingLevel;
    private int levelDispatchQueued;
    private bool audioReceived;
    private IReadOnlyList<TranscriptSegment> speakerSegments=[];
    /// <summary>Speaker-labelled turns of the last dictation, shown on Home. Never part of the inserted text.</summary>
    public IReadOnlyList<TranscriptSegment> LastSpeakerSegments=>speakerSegments;
    /// <summary>Renames the displayed dictation speakers; the inserted text is untouched.</summary>
    public void RenameLastSpeakers(IReadOnlyDictionary<string,string> mapping)
    {
        if(speakerSegments.Count==0)return;
        speakerSegments=SpeakerLabels.Rename(speakerSegments,mapping);
        Changed(nameof(LastSpeakerSegments));
    }
    private string livePreview="";
    public string LivePreview { get => livePreview; private set { livePreview=value; Changed(); } }
    private CancellationTokenSource? previewCts;
    private ILiveStreamingTranscriptionEngine? liveEngine;
    private CancellationTokenSource? liveFeedCts;
    private string liveFinalText="";
    private string liveSpeechModelId="";
    public event PropertyChangedEventHandler? PropertyChanged;
    public AppController(AppSettings settings, SettingsStore settingsStore, HistoryRepository history, ModelManager models, AudioCaptureService audio, ITranscriptionEngine speech, IEnhancementEngine enhancement, IClipboardService clipboard, TextInsertionService insertion, GlobalHotkeyService hotkeys, AudioDucker ducker,LocalGrammarService? grammar=null,NoteRepository? notes=null,DiscordPresence? discordPresence=null,ICredentialStore? credentials=null,ICloudTranscriptionProvider? cloud=null)
    {
        localGrammar=grammar??new LocalGrammarService();
        calibration=new HardwareCalibration(Brand.DataRoot);
        cliEnhancement=new CliEnhancementEngine(settings);
        Settings = settings; SettingsStore = settingsStore; History = history; Notes=notes??new NoteRepository();Models = models; Audio = audio; Speech = speech; Enhancement = enhancement; Clipboard = clipboard; this.insertion = insertion; this.hotkeys = hotkeys; this.ducker = ducker; this.discordPresence = discordPresence;
        this.credentials=credentials??new InMemoryCredentialStore();
        local=new LocalTranscriptionProvider(Models,Speech,Settings,AvailableSpeechModels);
        this.cloud=cloud??new GroqTranscriptionProvider(CurrentGroqKey,()=>Settings.GroqModel);
        groqCleanup=new GroqTextCleanup(new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}),CurrentGroqKey);
        hotkeys.ExpandTypedSnippet = snippet =>
        {
            try { return TextProcessing.ExpandSnippet(snippet, DateTime.Now, Clipboard.Text); }
            catch (Exception error) { SafeLog.Write("TypedSnippetClipboard", error); return TextProcessing.ExpandSnippet(snippet, DateTime.Now, () => ""); }
        };
        hotkeys.TypedExpansionBlocked = () => Paused || shuttingDown;
        idleSignal.TrySetResult();
        startupSignal.TrySetResult();
        Machine.Changed += state => { lastModelUse=DateTime.UtcNow; modelsReleased=false; if(state!=OperationState.Idle&&OverlayDemoMode){OverlayDemoMode=false;Changed(nameof(OverlayDemoMode));} if(state==OperationState.Idle)idleSignal.TrySetResult();else if(idleSignal.Task.IsCompleted)idleSignal=new(TaskCreationOptions.RunContinuationsAsynchronously); Changed(nameof(Busy)); overlay?.SetState(state); ApplyDiscordPresence(state); if(state==OperationState.Idle&&modelUnloadTimer is not null&&Settings.ModelUnload==ModelUnloadPolicy.Immediate)_=Application.Current.Dispatcher.BeginInvoke(new Action(()=>_=ReleaseModelsAsync()),DispatcherPriority.Background); };
        Audio.Level += QueueLevel;
        Audio.Faulted += message => Application.Current.Dispatcher.BeginInvoke(() => { Notify(message); if (Machine.State == OperationState.Recording) ToggleDictation(); });
        if (speech is WhisperEngine whisper)
            whisper.BackendNotice += BackendFallback;
        else if (speech is TranscriptionEngineRouter router)
            router.BackendNotice += BackendFallback;
        ApplyEngineSettings();
        ApplyDiscordPresence(Machine.State);
    }
    /// <summary>Re-applies the Discord Rich Presence after the user changes its settings.</summary>
    public void ApplyDiscordPresence() => ApplyDiscordPresence(Machine.State);
    /// <summary>Re-renders the seasonal pill decoration after a preview or birthday change.</summary>
    public void RefreshOverlayDecor() => overlay?.RefreshSeasonalDecor();
    /// <summary>True while the overlay shows the synthetic dev demo instead of a real state.</summary>
    public bool OverlayDemoMode { get; private set; }
    /// <summary>Shows the expanded recording pill with a fake waveform (dev dashboard only).</summary>
    public void SetOverlayDemoMode(bool value)
    {
        if(value&&Busy)return;
        if(OverlayDemoMode==value)return;
        OverlayDemoMode=value;
        Changed(nameof(OverlayDemoMode));
        overlay?.SetDemoMode(value);
    }
    /// <summary>Simulates one visual state of the floating pill (dev dashboard only).</summary>
    public void SimulateOverlayState(string state)
    {
        if(Busy&&state!="idle")return;
        if(state=="idle")SetOverlayDemoMode(false);
        else if(!OverlayDemoMode){OverlayDemoMode=true;Changed(nameof(OverlayDemoMode));}
        overlay?.SimulateState(state);
    }
    /// <summary>Returns the floating pill to its default bottom-center position.</summary>
    public void ResetOverlayPosition() => overlay?.ResetPosition();
    /// <summary>Connection state shown next to the Discord settings.</summary>
    public string DiscordStatus => discordPresence?.Status ?? "Rich Presence nicht verfügbar";
    private void ApplyDiscordPresence(OperationState state)
    {
        if (discordPresence is null) return;
        try { discordPresence.Apply(Settings, state, SpeechModelName, IsCloudActive); }
        catch (Exception error) { SafeLog.Write("DiscordPresence", error); }
    }
    private void BackendFallback(string message)
    {
        Application.Current.Dispatcher.BeginInvoke(() =>
        {
            Notify(message);
            Changed(nameof(ProcessingSummary));
        });
    }
    public void AttachOverlay(RecordingOverlay value) => overlay = value;
    private void QueueLevel(float level)
    {
        Volatile.Write(ref pendingLevel,level);
        if(level >= .012f && Machine.State == OperationState.Recording && !audioReceived)
        {
            lock(timingGate)
            {
                if(!audioReceived) { audioReceived=true; MarkTiming("Audio"); }
            }
        }
        if(Interlocked.Exchange(ref levelDispatchQueued,1)!=0)return;
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Render,() =>
        {
            overlay?.AddLevel(Volatile.Read(ref pendingLevel));
            Interlocked.Exchange(ref levelDispatchQueued,0);
        });
    }
    /// <summary>Short stage label for the processing pill; the engine reports no percentage.</summary>
    private void ProcessingStage(string stage,string? detail=null) => overlay?.ShowProcessingStage(stage,detail);
    /// <summary>
    /// Copies the exact WAV handed to the engine (plus text-free metadata) so a garbled
    /// transcript can be checked against what Whisper really heard.
    /// </summary>
    private void DumpDebugAudio(string wave)
    {
        try
        {
            var directory=Path.Combine(Brand.DataRoot,"Diagnostics");
            Directory.CreateDirectory(directory);
            File.Copy(wave,Path.Combine(directory,"last_debug_input.wav"),true);
            var prompt=KlangDictionary.WhisperPrompt(Settings.Language, WritingSurface.Neutral, Settings.CustomWords, Settings.ImportedNames, Settings.VocabularyCorrections, Settings.TechVocabulary, Settings.BusinessVocabulary);
            File.WriteAllText(Path.Combine(directory,"last_debug_input.json"),System.Text.Json.JsonSerializer.Serialize(new
            {
                created=DateTimeOffset.UtcNow,
                model=EffectiveSpeechModel,
                requestedLanguage=Languages.SpeechCode(Settings.Language),
                seconds=Math.Round(AudioFiles.Duration(wave).TotalSeconds,2),
                promptCharacters=prompt.Length
            }));
        }
        catch(Exception error) when(error is IOException or UnauthorizedAccessException){SafeLog.Write("DebugAudio",error);}
    }
    /// <summary>The Debug Mode marker: stop → recognition seconds and mean token confidence.</summary>
    private string DebugSuffix()
    {
        double? seconds=null;
        lock(timingGate)
            if(dictationTimings.TryGetValue("T3",out var stopped)&&dictationTimings.TryGetValue("T6",out var recognized))
                seconds=Math.Max(0,(recognized-stopped).TotalSeconds);
        return DebugMetrics.Suffix(seconds,LastConfidence);
    }
    private void MarkTiming(string point)
    {
        if(!dictationClock.IsRunning)return;
        var elapsed=dictationClock.Elapsed;
        lock(timingGate)dictationTimings[point]=elapsed;
        if(Settings.DebugLogging)SafeLog.WriteDiagnostic("Timing",("point",point),("elapsed_ms",$"{elapsed.TotalMilliseconds:F0}"));
    }
    private void CompleteTimings(bool delivered)
    {
        if(!dictationClock.IsRunning)return;
        dictationClock.Stop();
        string values; double? recognition;
        lock(timingGate)
        {
            values=string.Join(" ",dictationTimings.OrderBy(x=>x.Key).Select(x=>$"{x.Key}={x.Value.TotalMilliseconds:F0}ms"));
            recognition=dictationTimings.TryGetValue("T3",out var stopped)&&dictationTimings.TryGetValue("T6",out var recognized)?Math.Max(0,(recognized-stopped).TotalSeconds):null;
        }
        LastDictationRecognitionSeconds=recognition;
        // Cloud latency says nothing about this PC's hardware; only local runs calibrate it.
        if(recognition is double seconds&&seconds>0&&dictationAudioSeconds>0&&!LastSpeechModel.StartsWith("Groq",StringComparison.OrdinalIgnoreCase))
            calibration.Record(LastSpeechModel,dictationAudioSeconds,seconds);
        Changed(nameof(LastDictationRecognitionSeconds));
        Debug.WriteLine($"Klang dictation delivered={delivered} {values}");
        if(Settings.DebugLogging)SafeLog.WriteTiming(values+$" audio_received={audioReceived}",delivered);
    }
    public void Initialize()
    {
        try
        {
            if(Settings.MicrophoneId is { } microphoneId && Audio.Microphones().All(device=>device.Id!=microphoneId))
            {
                Settings.MicrophoneId=null;
                SettingsStore.Save(Settings);
            }
        }
        catch(Exception error){SafeLog.Write("MicrophoneSettings",error);}
        hotkeys.RecordingActive = () => Busy || starting;
        hotkeys.Triggered += (id, down) =>
        {
            if(Settings.DebugLogging)SafeLog.WriteDiagnostic("Hotkey",("id",id),("down",down),("state",Machine.State.ToString()),("paused",Paused));
            if (id == 0) { Cancel(); return; }
            if (Paused && down) return;
            if (id == 3) { if (down) EditSelection(); return; }
            if (id == 2)
            {
                if (down && !Busy) { pushToTalkRelease = false; pushToTalkHeldMs = 0; ToggleDictation(); }
                else if (!down && (Machine.State == OperationState.Recording || starting))
                {
                    // Capture the key-up time now. Waiting for a slow microphone or model
                    // start must not turn a short accidental press into a valid hold.
                    pushToTalkHeldMs = dictationClock.ElapsedMilliseconds;
                    pushToTalkRelease = true;
                    ToggleDictation();
                }
            }
            else if (id == 1 && down) ToggleDictation();
        };
        hotkeys.Error += Notify;
        try { hotkeys.Register(Settings); } catch (Exception e) { Notify(e.Message); }
        if (SettingsStore.RecoveryMessage is string message) Notify(message);
        try { if(!Brand.DataRoot.EndsWith("Klang2Development",StringComparison.OrdinalIgnoreCase))WindowIntegration.SetStartup(Settings.LaunchAtLogin); }
        catch (Exception error) { SafeLog.Write("StartupRegistration", error); }
        if(modelUnloadTimer is null)
        {
            modelUnloadTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(10)};
            modelUnloadTimer.Tick+=(_,_)=>ModelUnloadTick();
            modelUnloadTimer.Start();
        }
    }

    /// <summary>
    /// Brings the application into its ready state without ever blocking the user interface.
    /// Nothing is downloaded here: a missing model is reported as a state the user can act
    /// on instead of a silent transfer that looks like a hang.
    /// </summary>
    public async Task InitializeAsync()
    {
        Readiness = new Readiness(ReadinessStage.CheckingModels, "");
        ModelDefinition? model = null;
        try { model = await Task.Run(ResolveSpeechModel); }
        catch (Exception error) { SafeLog.Write("ModelScan", error); }
        if (model is null)
        {
            // A configured cloud provider needs no local model; it only falls back to one.
            if (IsCloudActive) { Readiness = new Readiness(ReadinessStage.Ready, ""); return; }
            Readiness = new Readiness(ReadinessStage.NeedsModel, "Download a speech model in Models to start dictating.");
            return;
        }
        Readiness = new Readiness(ReadinessStage.PreparingModel, model.Name);
        try
        {
            await Models.EnsureVerifiedAsync(model, CancellationToken.None);
            Readiness = new Readiness(ReadinessStage.Ready, "");
            if(Settings.DebugLogging)SafeLog.WriteDiagnostic("SpeechBackend",("configured",Settings.ProcessingDevice),("language",Settings.Language),("fast",Settings.FastDecoding),("logical_processors",Environment.ProcessorCount),("summary",ProcessingSummary));
            // When the user asked to keep the model loaded, warm it now in the background:
            // the first dictation must not pay the load. The tray stays RAM-friendly for
            // anyone who unchecked the option.
            WarmSpeechInBackground();
        }
        catch (Exception error)
        {
            SafeLog.Write("SpeechWarmupStartup", error);
            Readiness = new Readiness(ReadinessStage.NeedsModel, "The speech model could not be loaded. Open Models to install it again.");
        }
    }

    /// <summary>The speech model that should be used, or null when none is installed.</summary>
    public ModelDefinition? ResolveSpeechModel()
    {
        var preferred = AvailableSpeechModels();
        return preferred.Count == 0 ? null : preferred[0];
    }

    /// <summary>Reloads the model after the user changed the profile or installed a model.</summary>
    public async Task ReinitializeAsync()
    {
        Readiness = new Readiness(ReadinessStage.CheckingModels, "");
        var model = await Task.Run(ResolveSpeechModel);
        if (model is null)
        {
            if (IsCloudActive) { Readiness = new Readiness(ReadinessStage.Ready, ""); return; }
            Readiness = new Readiness(ReadinessStage.NeedsModel, "Download a speech model in Models to start dictating.");
            return;
        }
        Readiness = new Readiness(ReadinessStage.PreparingModel, model.Name);
        try
        {
            await Models.EnsureVerifiedAsync(model, CancellationToken.None);
            await Speech.WarmAsync(Models.PathFor(model), CancellationToken.None);
            Readiness = new Readiness(ReadinessStage.Ready, "");
        }
        catch (Exception error)
        {
            SafeLog.Write("SpeechWarmup", error);
            Readiness = new Readiness(ReadinessStage.Error, "The speech model could not be loaded.");
        }
    }
    public void SaveSettings()
    {
        Settings.Validate();
        // Register first: a shortcut conflict restores the previous bindings and must not
        // leave the in-memory engine settings changed when the save fails.
        hotkeys.Register(Settings);
        ApplyEngineSettings();
        ScheduleSettingsPersistence();
        Theme.Apply(Settings.Theme);
        overlay?.RefreshIdle();
        SettingsSaved?.Invoke();
    }
    /// <summary>Restores default preferences, keeping personal content and a settings backup.</summary>
    public void ResetPreferences()
    {
        if(Busy)throw new InvalidOperationException("Finish the current operation first.");
        var backup=SettingsStore.Backup();
        Settings.ResetPreferences();
        SaveSettings();
        NotifyProviderChanged();
        Inform(backup.Length>0?"Einstellungen zurückgesetzt. Sicherung: "+backup:"Einstellungen zurückgesetzt.");
    }
    /// <summary>
    /// Coalesces rapid settings edits and writes them off the UI thread after 200 ms. The JSON is
    /// serialized on the UI thread so a later edit cannot race the background write.
    /// </summary>
    private void ScheduleSettingsPersistence()
    {
        if(settingsSaveTimer is null)
        {
            settingsSaveTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
            settingsSaveTimer.Tick+=(_,_)=>FlushScheduledSettings();
        }
        settingsSaveTimer.Stop();
        settingsSaveTimer.Start();
    }
    private void FlushScheduledSettings()
    {
        settingsSaveTimer?.Stop();
        Settings.Validate();
        var json=SettingsStore.Serialize(Settings);
        var retention=Settings.StoreHistory?Settings.HistoryRetentionDays:(int?)null;
        var launchAtLogin=Settings.LaunchAtLogin;
        var skipStartup=Brand.DataRoot.EndsWith("Klang2Development",StringComparison.OrdinalIgnoreCase);
        _=Task.Run(async()=>
        {
            await settingsWriteGate.WaitAsync().ConfigureAwait(false);
            try
            {
                SettingsStore.SaveSerialized(json);
                if(retention is int days)History.Prune(days);
                if(!skipStartup)WindowIntegration.SetStartup(launchAtLogin);
            }
            catch(Exception error){SafeLog.Write("SettingsSave",error);}
            finally{settingsWriteGate.Release();}
        });
    }
    /// <summary>Writes any pending debounced settings synchronously (used on shutdown).</summary>
    private void FlushPendingSettings()
    {
        if(settingsSaveTimer?.IsEnabled!=true)return;
        settingsSaveTimer.Stop();
        try
        {
            if(settingsWriteGate.Wait(TimeSpan.FromSeconds(2)))
            {
                try
                {
                    SettingsStore.Save(Settings);
                    if(Settings.StoreHistory)History.Prune(Settings.HistoryRetentionDays);
                    if(!Brand.DataRoot.EndsWith("Klang2Development",StringComparison.OrdinalIgnoreCase))WindowIntegration.SetStartup(Settings.LaunchAtLogin);
                }
                finally{settingsWriteGate.Release();}
            }
        }
        catch(Exception error){SafeLog.Write("SettingsSave",error);}
    }
    public event Action<string>? WorkspaceRequested;
    /// <summary>Raised after settings were applied, so cached settings pages can be refreshed.</summary>
    public event Action? SettingsSaved;
    public void OpenWorkspace(string page)=>WorkspaceRequested?.Invoke(page);
    public void SaveDesktopPreferences(){ScheduleSettingsPersistence();overlay?.RefreshIdle();SettingsSaved?.Invoke();}
    /// <summary>Restarts the idle window after the unload policy changed.</summary>
    public void ApplyModelUnloadPolicy()
    {
        lastModelUse=DateTime.UtcNow;modelsReleased=false;
        if(!Busy&&Machine.State==OperationState.Idle&&Settings.ModelUnload==ModelUnloadPolicy.Immediate
            &&Application.Current?.Dispatcher is { } dispatcher)
            _=dispatcher.BeginInvoke(new Action(()=>_=ReleaseModelsAsync()),DispatcherPriority.Background);
    }
    /// <summary>Postpones the idle unload while the selection popover is being used.</summary>
    public void MarkModelUse() { lastModelUse=DateTime.UtcNow; modelsReleased=false; }
    /// <summary>
    /// Loads the speech model ahead of the first dictation when the user asked to keep it
    /// loaded. Safe to call repeatedly: one warm runs at a time and a loaded model returns
    /// immediately inside the engine.
    /// </summary>
    public void WarmSpeechInBackground()
    {
        if(!Settings.KeepSpeechLoaded||Paused)return;
        if(Interlocked.Exchange(ref backgroundWarm,1)!=0)return;
        _=WarmSpeechCoreAsync();
    }
    private async Task WarmSpeechCoreAsync()
    {
        try
        {
            if(Busy||starting)return;
            var model=await Task.Run(ResolveSpeechModel);
            if(model is null)return;
            await Models.EnsureVerifiedAsync(model,CancellationToken.None);
            await Speech.WarmAsync(Models.PathFor(model),CancellationToken.None);
            if(Settings.DebugLogging)SafeLog.WriteDiagnostic("SpeechBackend",("loaded","true"),("gpu",UsesGpu),("device",Settings.ProcessingDevice),("threads",Settings.CpuThreads));
        }
        catch(Exception error){SafeLog.Write("SpeechWarmupBackground",error);}
        finally{Interlocked.Exchange(ref backgroundWarm,0);}
    }
    /// <summary>
    /// Starts background chunking only where it cannot hurt: local, batch engines, no
    /// diarization (it labels the whole file) and no live preview competing for the CPU.
    /// </summary>
    /// <summary>
    /// Measures a model once on a small German reference (WER) and caches the accuracy
    /// beside its timing data. Runs after a successful dictation, so the model is warm.
    /// </summary>
    private void StartReferenceEvaluation()
    {
        if(shuttingDown)return;
        var model=EffectiveSpeechModelDefinition;
        if(model is null||!IsInstalledSpeech(model)||calibration.AccuracyFor(model.Id) is not null)return;
        referenceEvaluation?.Cancel();
        var source=new CancellationTokenSource();
        referenceEvaluation=source;
        var modelPath=Models.PathFor(model);
        _=EvaluateReferenceAsync(model.Id,modelPath,source.Token).ContinueWith(_ =>
        {
            if(ReferenceEquals(referenceEvaluation,source))referenceEvaluation=null;
            source.Dispose();
        },TaskScheduler.Default);
    }
    private async Task EvaluateReferenceAsync(string modelId,string modelPath,CancellationToken token)
    {
        try
        {
            var wave=ReferenceWavePath();
            if(wave is null)return;
            var result=await Speech.TranscribeAsync(wave,modelPath,"de","",true,token);
            var accuracy=ReferenceSample.WordAccuracy(ReferenceSample.GermanText,result.Text);
            calibration.RecordAccuracy(modelId,accuracy);
            if(Settings.DebugLogging)SafeLog.WriteDiagnostic("ReferenceAccuracy",("model",modelId),("accuracy",Math.Round(accuracy,1)),("seconds",Math.Round(AudioFiles.Duration(wave).TotalSeconds,1)));
        }
        catch(OperationCanceledException){}
        catch(Exception error){SafeLog.Write("ReferenceAccuracy",error);}
    }
    /// <summary>Extracts the embedded German reference once into the temp folder.</summary>
    private static string? ReferenceWavePath()
    {
        try
        {
            var path=Path.Combine(Brand.DataRoot,"Temp","reference-german.wav");
            if(File.Exists(path))return path;
            using var stream=Application.GetResourceStream(new Uri("pack://application:,,,/Klang.App;component/Assets/Reference/german-reference.wav"))?.Stream;
            if(stream is null)return null;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var output=File.Create(path);
            stream.CopyTo(output);
            return path;
        }
        catch(Exception error){SafeLog.Write("ReferenceSample",error);return null;}
    }

    private void StartDictationChunker(string capturePath, CancellationToken token)
    {
        dictationChunker?.Dispose();
        dictationChunker = null;
        if (Settings.QuietMode || Settings.DiarizeDictations || Settings.SpeechProvider == TranscriptionProviderKind.Groq || liveEngine is not null) return;
        var model = AvailableSpeechModels().FirstOrDefault();
        if (model is null || model.Engine is not ("Whisper" or "NeMo-Speech.cpp")) return;
        try
        {
            dictationChunker = new DictationChunker(capturePath + ".mic.wav", Speech, Models.PathFor(model), Languages.SpeechCode(Settings.Language), KlangDictionary.StyleAnchor(Settings.Language), token);
            dictationChunker.Start();
        }
        catch (Exception error) { SafeLog.Write("Chunking", error); dictationChunker = null; }
    }

    /// <summary>
    /// Transcribes only the tail after the chunks already handled during recording, then
    /// merges. Any failure redoes the full recording instead of losing the tail.
    /// </summary>
    private async Task<TranscriptionResult> TranscribeChunkedAsync(string recording, DictationChunker.ChunkResult chunks, CancellationToken token, Action? preprocessed, Action? recognitionStarted, WritingSurface surface)
    {
        var tail = Path.Combine(Path.GetDirectoryName(recording)!, Path.GetFileNameWithoutExtension(recording) + ".tail.wav");
        try
        {
            if (!await Task.Run(() => WriteTail(recording, tail, chunks.ConsumedSamples, token), token))
                return new TranscriptionResult(chunks.Text, Settings.Language, AudioFiles.Duration(recording), []);
            var result = await TranscribeAsync(tail, token, preprocessed, recognitionStarted, surface);
            // The merged text is only as trustworthy as its weakest chunk.
            if (chunks.MinConfidence is double chunkConfidence && (LastConfidence is not double tailConfidence || chunkConfidence < tailConfidence))
                LastConfidence = chunkConfidence;
            return result with { Text = TextProcessing.JoinContinuation(chunks.Text, result.Text), Duration = AudioFiles.Duration(recording) };
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception error)
        {
            SafeLog.Write("ChunkedTranscription", error);
            return await TranscribeAsync(recording, token, preprocessed, recognitionStarted, surface);
        }
        finally { try { if (File.Exists(tail)) File.Delete(tail); } catch (IOException) { } }
    }

    /// <summary>Copies the final WAV from the last consumed sample into a tail file.</summary>
    private static bool WriteTail(string source, string destination, long skipSamples, CancellationToken token)
    {
        using var reader = new AudioFileReader(source);
        if (reader.WaveFormat.SampleRate != 16_000 || reader.WaveFormat.Channels != 1) return false;
        var buffer = new float[8192];
        long skipped = 0;
        while (skipped < skipSamples)
        {
            token.ThrowIfCancellationRequested();
            var read = reader.Read(buffer, 0, (int)Math.Min(buffer.Length, skipSamples - skipped));
            if (read <= 0) return false;
            skipped += read;
        }
        if (reader.TotalTime - reader.CurrentTime < TimeSpan.FromMilliseconds(250)) return false;
        WaveFileWriter.CreateWaveFile16(destination, reader);
        return true;
    }

    /// <summary>Warms the model that the next dictation would actually use.</summary>
    private async Task WarmForDictationAsync()
    {
        try
        {
            var model=AvailableSpeechModels().FirstOrDefault();
            if(model is null)return;
            await Models.EnsureVerifiedAsync(model,CancellationToken.None);
            await Speech.WarmAsync(Models.PathFor(model),CancellationToken.None);
        }
        catch(Exception error){SafeLog.Write("SpeechWarmup",error);}
    }
    /// <summary>Loads the writing model in the background so the first edit does not pay the cold start.</summary>
    public void WarmEnhancement() => _=WarmEnhancementAsync();
    private async Task WarmEnhancementAsync()
    {
        if (Settings.CliEnhancementEnabled) return;
        try
        {
            var model = ResolveWritingModel();
            if (model is null) return;
            await Models.EnsureVerifiedAsync(model, CancellationToken.None);
            await Enhancement.WarmAsync(Models.PathFor(model), CancellationToken.None);
        }
        catch (Exception error) { SafeLog.Write("EnhancementWarm", error); }
    }
    /// <summary>Pure idle decision so the timer and the reload cycle are unit-testable.</summary>
    internal static bool ShouldUnloadModels(DateTime now,DateTime lastUse,TimeSpan? delay,bool active,bool released)
        => !active&&!released&&delay is {} idle&&now-lastUse>=idle;
    /// <summary>
    /// Whether an idle release also unloads the speech model. Keeping it loaded is an
    /// explicit promise; the Immediate policy stays the tightest choice.
    /// </summary>
    internal static bool ShouldReleaseSpeech(bool keepSpeechLoaded, ModelUnloadPolicy policy)
        => !keepSpeechLoaded || policy == ModelUnloadPolicy.Immediate;
    /// <summary>The writing model follows the same keep-loaded promise as the speech model.</summary>
    internal static bool ShouldReleaseEnhancement(bool keepEnhancementLoaded, ModelUnloadPolicy policy)
        => !keepEnhancementLoaded || policy == ModelUnloadPolicy.Immediate;
    private void ModelUnloadTick()
    {
        var now=DateTime.UtcNow;
        var active=Busy||starting||Machine.State!=OperationState.Idle||selectionWindow?.IsVisible==true;
        if(active){lastModelUse=now;return;}
        if(!ShouldUnloadModels(now,lastModelUse,Settings.ModelUnloadDelay,false,modelsReleased))return;
        modelsReleased=true;
        lastModelUse=now;
        _=ReleaseModelsAsync(ShouldReleaseSpeech(Settings.KeepSpeechLoaded,Settings.ModelUnload),ShouldReleaseEnhancement(Settings.KeepEnhancementLoaded,Settings.ModelUnload));
    }
    /// <summary>
    /// Unloads speech and writing models, drops the retained clipboard copy and returns the
    /// managed heap to Windows. Runs only while idle; a starting dictation makes it a no-op.
    /// </summary>
    public async Task ReleaseModelsAsync(bool releaseSpeech = true, bool releaseEnhancement = true)
    {
        if(!await modelUnloadGate.WaitAsync(0))return;
        try
        {
            if(Busy||starting||Machine.State!=OperationState.Idle)return;
            if(releaseSpeech){try{await Speech.UnloadAsync(CancellationToken.None);}catch(Exception error){SafeLog.Write("ModelUnloadSpeech",error);}}
            if(releaseEnhancement){try{await Enhancement.UnloadAsync(CancellationToken.None);}catch(Exception error){SafeLog.Write("ModelUnloadWriting",error);}}
            try{Clipboard.ClearSnapshot();}catch(Exception error){SafeLog.Write("ClipboardSnapshot",error);}
            // EmptyWorkingSet would page out a speech model that is meant to stay warm and
            // make the next dictation slower, so it only runs when speech was released too.
            if(!releaseSpeech)return;
            await Task.Run(()=>
            {
                GC.Collect(2,GCCollectionMode.Aggressive,true,true);
                GC.WaitForPendingFinalizers();
                GC.Collect(2,GCCollectionMode.Aggressive,true,true);
                // Hand the now-unused pages back to Windows; they fault in again on demand.
                using var process=Process.GetCurrentProcess();
                EmptyWorkingSet(process.Handle);
            });
        }
        finally{modelUnloadGate.Release();}
    }
    public async Task PasteLastTranscriptAsync()
    {
        if(string.IsNullOrWhiteSpace(LastText))throw new InvalidOperationException("There is no transcript in this session.");
        var text=LastText;
        await RunExclusiveAsync(async token=>
        {
            if(!insertion.TryRestoreRememberedTarget(out var expectedWindow,out var expectedProcess))throw new InvalidOperationException("The previous text window is unavailable. Focus your destination and reopen the tray menu.");
            var destination=await Task.Run(()=>insertion.CaptureTarget(WriteDeliveryDiagnostic),token).WaitAsync(TextInsertionService.CaptureTimeout+TimeSpan.FromMilliseconds(400),token);
            if(destination.Window!=expectedWindow||destination.ProcessId!=expectedProcess)throw new InvalidOperationException("The target changed. Focus your destination and reopen the tray menu.");
            if(!TranscriptReplayPolicy.Allows(text,destination.Executable,destination.WindowTitle))throw new InvalidOperationException("Replay is blocked for terminals and unclassified multiline fields. Copy the transcript into your intended editor instead.");
            if(!TextInsertionService.IsEditable(destination))throw new InvalidOperationException("Focus an editable, non-password field.");
            insertion.ForgetReceipt();
            Status=await insertion.InsertAsync(destination,text,Settings.ProfileFor(destination.Executable) with{PressEnter=false},ClipboardMode.Preserve,token,null,WriteDeliveryDiagnostic);
            // Replay is not a new dictation and must not inflate usage/timing counters.
            if(insertion.LastDeliveryAssumed)Notify("Paste sent. Check the destination before trying again.");
        });
    }
    public string TemporaryWave() => Path.Combine(Brand.DataRoot, "Temp", Guid.NewGuid() + ".wav");
    public void Notify(string text) { Status = text; overlay?.ShowNotice(text,true); }
    public void Inform(string text) { Status=text; }
    /// <summary>Plays the selected feedback mode so the choice can be heard before saving.</summary>
    public void PreviewFeedbackSound()
    {
        if (Settings.Sounds == "Off") { Inform("Choose Minimal or Standard to hear a preview."); return; }
        feedback.Play(Settings.Sounds, FeedbackSound.Finished);
    }
    public void RememberForegroundWindow() => insertion.RememberForegroundWindow();
    public async void ToggleDictation()
    {
        if(Settings.DebugLogging)SafeLog.WriteDiagnostic("Dictation",("stage","toggle_requested"),("state",Machine.State.ToString()),("starting",starting),("busy",Busy),("paused",Paused));
        if(shuttingDown)return;
        // A new dictation owns the speech engine; drop a pending reference measurement.
        referenceEvaluation?.Cancel();
        if(selectionWindow?.IsVisible==true){selectionWindow.ToggleVoice();return;}
        if(starting){finishAfterStart=true;return;}
        // From the paused state the same hotkey finishes and transcribes.
        if (Machine.State is OperationState.Recording or OperationState.Paused) { await FinishDictationAsync(); return; }
        if (Busy || Paused) return;
        if(Audio.IsCapturing){Notify("The microphone is in use by another Klang operation.");return;}
        try
        {
            // Do not clear pushToTalkRelease here: a quick key-up can arrive while the
            // target/microphone is still starting and must remain visible to FinishDictationAsync.
            starting=true;startupSignal=new(TaskCreationOptions.RunContinuationsAsynchronously);finishAfterStart=false;lock(timingGate){dictationTimings.Clear();audioReceived=false;}dictationDeliveryId=Guid.NewGuid().ToString("N");dictationClock.Restart();MarkTiming("T0");Readiness=new(ReadinessStage.Starting);overlay?.ShowPreparing(IsCloudActive?"Groq Cloud":"Auf diesem PC");MarkTiming("T1");
            // Load the model while the target is captured and the microphone starts. A short
            // dictation then finds it warm instead of waiting after the stop.
            speechWarmup=Settings.QuietMode?Task.CompletedTask:Task.Run(WarmForDictationAsync);
            // If this was started from Klang's own window, return to the last external
            // window first; otherwise the app's Start button would target its own button.
            insertion.PreferExternalTarget(restoreCaretOnInsert: true);
            // The inspection of the focused field runs on its own thread and has a hard
            // limit, so a busy target application can never freeze the program.
            target = await Task.Run(()=>insertion.CaptureTarget(WriteDeliveryDiagnostic)).WaitAsync(TextInsertionService.CaptureTimeout + TimeSpan.FromMilliseconds(400));
            if(shuttingDown)throw new OperationCanceledException();
            // An opaque game window may expose no AutomationElement. Only the explicit
            // Compatibility profile may proceed without one; every normal field still
            // fails before recording so the user does not speak into a dead end.
            if(Settings.DebugLogging)SafeLog.WriteDiagnostic("Delivery",("stage","capture_validation"),("target",TextInsertionService.DescribeTarget(target)));
            var destinationProfile=Settings.ProfileFor(target.Executable);
            if(target.Element is null&&destinationProfile.Strategy!=InsertionStrategy.Compatibility)
                throw new InvalidOperationException("Windows could not inspect this field safely. Focus an editable field and try again.");
            if(destinationProfile.Strategy!=InsertionStrategy.Compatibility&&!TextInsertionService.IsEditable(target))
                throw new InvalidOperationException("Windows could not inspect this field safely. Focus an editable field and try again.");
            if(Settings.DebugLogging)SafeLog.WriteDiagnostic("Delivery",("stage","capture_target"),("target",TextInsertionService.DescribeTarget(target)));
            if(Settings.SelectionActions&&destinationProfile.Strategy!=InsertionStrategy.Compatibility&&insertion.SelectionFor(target) is {} selected){overlay?.Dismiss();Readiness=new(ReadinessStage.Ready);ShowSelection(selected);return;}
            // The pill follows the monitor of the field the user is talking into.
            overlay?.AnchorTo(target.Window);
            if (AvailableSpeechModels().Count == 0 && !IsCloudActive) throw new InvalidOperationException("Prepare a speech model in Dictation settings before recording.");
            operation = new(); recording = TemporaryWave();
            var token=operation.Token;var path=recording;
            Machine.Move(OperationState.Recording); Status = "Listening";Readiness=new(ReadinessStage.Recording);
            backgroundSpeech?.Cancel();
            recordingStart=Task.Run(()=>Audio.Start(path,CaptureMode.Microphone,Settings.MicrophoneId));
            // A device that cannot be opened must not leave the program waiting forever.
            await recordingStart.WaitAsync(TimeSpan.FromSeconds(6));MarkTiming("T2");
            if(token.IsCancellationRequested||Machine.State!=OperationState.Recording)return;
            try { RecordingRecovery.Mark("dictation-active", new RecoveryManifest("dictation", path, null, DateTimeOffset.UtcNow, "Interrupted dictation")); } catch (Exception ex) { SafeLog.Write("RecoveryMark", ex); }
            feedback.Play(Settings.Sounds, FeedbackSound.Started);
            StartLivePreview(path, token);
            StartDictationChunker(path, token);
            if (Settings.DuckAudio) ducker.Begin();
            if(finishAfterStart)await FinishDictationAsync();
        }
        catch (OperationCanceledException) when (shuttingDown)
        {
            CompleteTimings(false);overlay?.Dismiss();Readiness=new(ReadinessStage.Ready);
        }
        catch (Exception error)
        {
            feedback.Play(Settings.Sounds, FeedbackSound.Error);
            if(Settings.DebugLogging)SafeLog.WriteDiagnostic("Dictation",("stage","start_failed"),("exception",error.GetType().Name));
            insertion.CancelCaretRestore();
            CompleteTimings(false);
            if(Machine.State==OperationState.Recording)await FailAsync(error);else Notify(error is TimeoutException?"The focused app did not respond. Try the shortcut again in an editable field.":error.Message);
            Readiness=new(ReadinessStage.Ready);
        }
        finally{starting=false;startupSignal.TrySetResult();Changed(nameof(Busy));}
    }
    private async Task FinishDictationAsync()
    {
        if (operation is null || recording is null) return;
        // A new dictation owns the speaker badge; a failed or plain run leaves it empty.
        speakerSegments=[];
        dictationAudioSeconds=0;
        LastConfidence=null;
        Changed(nameof(LastSpeakerSegments));
        var token = operation.Token;
        string? checkOriginal=null,checkFinal=null;bool checkConfirmed=false;
        try
        {
            // A short accidental push-to-talk press is discarded. The recording starts
            // immediately, but only a deliberate hold is sent to the speech model.
            if (IsTooShortPushToTalk(true, pushToTalkRelease, Settings.MinHoldMs, pushToTalkHeldMs))
            {
                pushToTalkRelease = false;
                pushToTalkHeldMs = 0;
                await recordingStart; await Audio.StopAsync(); ducker.Dispose();
                CompleteTimings(false);
                Status = $"Hold for at least {Settings.MinHoldMs / 1000d:0.0} s to dictate";
                Readiness = new(ReadinessStage.Ready);
                return;
            }
            pushToTalkRelease = false;
            pushToTalkHeldMs = 0;
            MarkTiming("T3");StopLivePreview(); Machine.Move(OperationState.Transcribing); Status = IsCloudActive ? "Transcribing with Groq" : "Transcribing on your computer";Readiness=new(ReadinessStage.Transcribing);
            await recordingStart;
            // Stop reading before Audio.StopAsync removes the microphone file. The in-flight
            // chunk finishes so its text counts; T3b–T3 is that wait.
            var chunked = dictationChunker is null ? null : await dictationChunker.StopAsync();
            MarkTiming("T3b");
            await Audio.StopAsync(); ducker.Dispose();
            dictationAudioSeconds=AudioFiles.Duration(recording).TotalSeconds;
            feedback.Play(Settings.Sounds, FeedbackSound.Finished);
            try { await speechWarmup; } catch(OperationCanceledException) when(token.IsCancellationRequested) { throw; }
            catch(Exception error) { SafeLog.Write("SpeechWarmup",error); }
            var writingSurface = target is null ? WritingSurface.Neutral : WritingContext.Detect(target.Executable,target.WindowTitle);
            var recordedDuration = AudioFiles.Duration(recording);
            TranscriptionResult result;
            if (ShouldUseLiveFinal(Settings.UseLiveTextAsFinal, liveFinalText, recordedDuration.TotalSeconds))
            {
                // The small streaming model already produced this text; skip the big pass.
                MarkTiming("T5");
                LastSpeechModel = liveSpeechModelId.Length > 0 ? liveSpeechModelId : "live";
                LastRequestedSpeechLanguage = LastReportedSpeechLanguage = Languages.SpeechCode(Settings.Language);
                result = new TranscriptionResult(liveFinalText, Languages.SpeechCode(Settings.Language), recordedDuration, []);
            }
            else if (chunked is { Usable: true, Chunks: > 0 })
            {
                if(Settings.DebugLogging)SafeLog.WriteDiagnostic("Chunking",("chunks",chunked.Chunks),("consumed_seconds",Math.Round(chunked.ConsumedSamples/16000d,1)));
                result = await TranscribeChunkedAsync(recording, chunked, token, () => MarkTiming("T4"), () => { MarkTiming("T5"); ProcessingStage("ASR"); }, writingSurface);
            }
            else
                result = await TranscribeAsync(recording, token,() => MarkTiming("T4"),() => { MarkTiming("T5"); ProcessingStage("ASR"); },writingSurface,diarize: Settings.DiarizeDictations);
            MarkTiming("T6"); ProcessingStage("Text"); token.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(result.Text))
            {
                if(Settings.DebugLogging)SafeLog.WriteDiagnostic("Dictation",("stage","transcript_empty"),("audio_received",audioReceived));
                CompleteTimings(false);
                Notify(audioReceived
                    ? "Microphone audio reached Klang, but no words were recognized. Open Audio settings, speak into the selected microphone and check which input's level meter moves."
                    : "No microphone signal reached Klang. Open Audio settings, select an input and check its level meter while speaking.");
                return;
            }
            LastOriginal=result.Text;
            checkOriginal=result.Text;
            insertion.ForgetReceipt();LastText=result.Text;
            if(Settings.DebugLogging)SafeLog.WriteDiagnostic("Dictation",("stage","transcript_ready"),("speech_model",LastSpeechModel),("audio_received",audioReceived));
            var text=await ProcessOutputAsync(result.Text,target!.Executable,false,token,target.WindowTitle,() => MarkTiming("T7"),() => MarkTiming("T8"));
            checkFinal=text;
            string improved=text==result.Text?"":text;
            insertion.ForgetReceipt();LastText = text;
            Machine.Move(OperationState.Inserting); Status = "Inserting text";Readiness=new(ReadinessStage.Inserting);
            MarkTiming("T10");ProcessingStage("Einf.");
            // Debug Mode writes the marker into the target too; history and copy keep the clean text.
            var insertText = Settings.ShowDebugMetrics ? text + DebugSuffix() : text;
            if(await InsertAsync(target, insertText, token,point => MarkTiming(point)))
            {
                MarkTiming("T11");CompleteTimings(true);StartReferenceEvaluation();
                var assumed=insertion.LastDeliveryAssumed;
                checkConfirmed=!assumed;
                overlay?.ShowNotice(assumed?"Paste sent — check the target before retrying":(processingNotice??"Done"),assumed||processingNotice is not null);
                double? measuredElapsed;double? processingSeconds;double? recognitionSeconds;double? insertionSeconds;
                lock(timingGate)
                {
                    double? Interval(string start,string end)=>dictationTimings.TryGetValue(start,out var a)&&dictationTimings.TryGetValue(end,out var b)?Math.Max(0,(b-a).TotalSeconds):null;
                    recognitionSeconds=Interval("T5","T6");insertionSeconds=Interval("T10","T11");
                    measuredElapsed=dictationTimings.TryGetValue("T11",out var verifiedAt)&&dictationTimings.TryGetValue("T0",out var startedAt)?(verifiedAt-startedAt).TotalSeconds:null;
                    processingSeconds=dictationTimings.TryGetValue("T3",out var stoppedAt)&&measuredElapsed.HasValue?(verifiedAt-stoppedAt).TotalSeconds:null;
                }
                var historyEntry=new HistoryEntry(0, DateTimeOffset.UtcNow, result.Text, improved, AudioFiles.Duration(recording).TotalSeconds, result.Language, target!.Executable, LastSpeechModel)
                    {ElapsedSeconds=measuredElapsed,ProcessingSeconds=processingSeconds,RecognitionSeconds=recognitionSeconds,InsertionSeconds=insertionSeconds,DeliveryId=dictationDeliveryId,Segments=speakerSegments,Confidence=LastConfidence,LatencySeconds=LastDictationRecognitionSeconds};
                if(!assumed)await Task.Run(()=>{try{History.AddDeliveredDictation(historyEntry,DeliveryOutcome.Confirmed,Settings.StoreHistory,Settings.HistoryRetentionDays);}catch(Exception error){SafeLog.Write("History",error);}});
            }
            else CompleteTimings(false);
            Changed(nameof(CanUndo));
        }
        catch (OperationCanceledException) { CompleteTimings(false); Status = "Cancelled"; }
        catch (Exception e) { feedback.Play(Settings.Sounds, FeedbackSound.Error); CompleteTimings(false); SafeLog.Write("Dictation", e); Notify(e.Message); }
        finally {
#if KLANG_DEVELOPMENT
            ExportDevelopmentSpeechCheck(checkOriginal,checkFinal,checkConfirmed);
#endif
            insertion.CancelCaretRestore(); try{Clipboard.ClearSnapshot();}catch(Exception clipboardError){SafeLog.Write("ClipboardSnapshot",clipboardError);} speechWarmup=Task.CompletedTask;dictationChunker?.Dispose();dictationChunker=null;ducker.Dispose(); DeleteRecording(); Reset(); Readiness=new(ReadinessStage.Ready); }
    }
    public async Task<TranscriptionResult> TranscribeAsync(string wave, CancellationToken token,Action? preprocessed=null,Action? recognitionStarted=null,WritingSurface surface=WritingSurface.Neutral,bool diarize=false)
    {
        // One analysis read and one combined trim+gain write, all off the UI thread.
        var prepared = wave;
        var preparedPath = Path.Combine(Path.GetDirectoryName(wave)!, Path.GetFileNameWithoutExtension(wave) + ".prepared.wav");
        string? preparedFile = null;
        AudioFiles.PreparedAudio? info = null;
        try
        {
            info = await Task.Run(() =>
            {
                var result = AudioFiles.Prepare(wave, preparedPath, token);
                if (result.Written) preparedFile = preparedPath;
                else { try { if (File.Exists(preparedPath)) File.Delete(preparedPath); } catch (IOException) { } }
                return result;
            }, token);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception error)
        {
            SafeLog.Write("AudioPrepare", error);
            try { if (File.Exists(preparedPath)) File.Delete(preparedPath); } catch (IOException) { }
        }
        preprocessed?.Invoke();
        // Peak catches quiet but real speech; only clearly silent/short clips short-circuit.
        if (info is { } measured && (measured.Duration.TotalMilliseconds < 250 || measured.Peak < .002f || !measured.SpeechDetected))
            return new("", Settings.Language, measured.Duration, []);
        if (preparedFile is not null) prepared = preparedFile;
        try
        {
            if (Settings.ShowDebugMetrics) DumpDebugAudio(prepared);
            recognitionStarted?.Invoke();
            var language=Languages.SpeechCode(Settings.Language);
            var prompt=KlangDictionary.WhisperPrompt(Settings.Language, surface, Settings.CustomWords, Settings.ImportedNames, Settings.VocabularyCorrections, Settings.TechVocabulary, Settings.BusinessVocabulary);
            var preferCloud=Settings.SpeechProvider==TranscriptionProviderKind.Groq;
            // A recoverable cloud problem is an information, not an error: the local engine
            // is about to run. The pill keeps its processing look and only names the switch.
            var job = new TranscriptionJob(prepared, language, prompt, surface);
            Action<string> notice = message => { Status=message; ProcessingStage(message.Contains("Groq", StringComparison.Ordinal) ? "Cloud" : "Lokal"); };
            Action<ProviderFailureKind> failed = kind => { if(kind==ProviderFailureKind.InvalidKey){groqKeyInvalid=true;Changed(nameof(GroqConnectionStatus));} };
            var outcome = preferCloud
                ? await ProviderFallback.RunAsync(local, cloud, job, true, notice, token, failed)
                : await ProviderFallback.RunWithLocalTimeoutAsync(local, cloud, job, Settings.CloudTimeoutFallback, TimeSpan.FromSeconds(60), notice, token, failed);
            LastConfidence=outcome.Result.Confidence;
            // A near-zero token confidence is noise or a hallucination, not text.
            if(IsUnusableConfidence(outcome.Result.Confidence))
            {
                SafeLog.WriteDiagnostic("Dictation",("stage","low_confidence"),("confidence_percent",Math.Round(outcome.Result.Confidence!.Value*100)));
                if(Settings.ShowDebugMetrics)ProcessingStage("Stille",$"[Stille / Ungültig – Confidence: {Math.Round(outcome.Result.Confidence!.Value*100)}%]");
                return new TranscriptionResult("",outcome.Result.Language,outcome.Result.Duration,[]){Confidence=outcome.Result.Confidence};
            }
            if(!string.IsNullOrWhiteSpace(outcome.Result.Text))
            {
                LastSpeechModel=outcome.Provider==TranscriptionProviderKind.Groq?"Groq · "+outcome.ModelId:outcome.ModelId;
                LastRequestedSpeechLanguage=outcome.RequestedLanguage;LastReportedSpeechLanguage=outcome.Result.Language;
                SafeLog.WriteDiagnostic("SpeechLanguage",("requested",outcome.RequestedLanguage),("reported",outcome.Result.Language),("model",LastSpeechModel));
                if(outcome.Provider==TranscriptionProviderKind.Local&&outcome.ModelId!=EffectiveSpeechModel)
                    Status="Using "+(Models.Catalog.FirstOrDefault(m=>m.Id==outcome.ModelId)?.Name??outcome.ModelId)+" while the preferred model is unavailable";
            }
            // Speaker turns are display metadata only: the returned text (what gets
            // inserted) stays exactly as recognized. Runs before the temp WAV is deleted.
            if(diarize&&outcome.Result.Segments.Count>0)
            {
                try
                {
                    var speakerModel=Models.Catalog.FirstOrDefault(model=>model.Id=="wespeaker");
                    if(speakerModel is not null&&Models.IsInstalled(speakerModel))
                    {
                        Status="Sprecher erkennen…";
                        using var speakers=new Klang.Meetings.SpeakerDiarization();
                        var labeled=await speakers.LabelAsync(prepared,outcome.Result.Segments,Models.PathFor(speakerModel),token);
                        speakerSegments=labeled;
                        Changed(nameof(LastSpeakerSegments));
                    }
                }
                catch(Exception error) when(error is not OperationCanceledException){SafeLog.Write("SpeakerLabels",error);}
            }
            return outcome.Result;
        }
        finally
        {
            if (preparedFile is not null) { try { File.Delete(preparedFile); } catch (IOException error) { SafeLog.Write("TempCleanup", error); } }
        }
    }
    private bool IsInstalledSpeech(ModelDefinition model) => Models.IsInstalled(model) && model.Engine switch
    {
        "Whisper" => true,
        "NeMo-Speech.cpp" => File.Exists(Path.Combine(AppContext.BaseDirectory, "nemo_speech_asr_c.dll")),
        "Qwen3-ASR" => QwenEngine.RuntimeAvailable,
        _ => false
    };
    private List<ModelDefinition> InstalledSpeechModels() => Models.Catalog.Where(IsInstalledSpeech).OrderBy(model => model.Bytes).ToList();
    private List<ModelDefinition> AvailableSpeechModels() =>
        InstalledSpeechModels()
            .OrderByDescending(m => m.Id == EffectiveSpeechModel)
            .ThenBy(m => m.Bytes)
            .ToList();
    public async Task<string> EnhanceAsync(string text, string instruction, CancellationToken token,bool preserveDetails=true,bool formatOutput=true)
    {
        var fullInstruction = instruction + " Preferred names and terms: " + string.Join(", ", Settings.CustomWords);
        string result;
        if (Settings.CliEnhancementEnabled)
        {
            // Explicitly chosen external tool: no local model or download is required.
            result = await cliEnhancement.EnhanceAsync(text, fullInstruction, "", false, token);
        }
        else
        {
            var model = ResolveWritingModel() ?? throw new InvalidOperationException("Kein Schreibmodell aktiv – bitte unter Modelle laden.");
            await Models.EnsureVerifiedAsync(model,token);
            result=await Enhancement.EnhanceAsync(text, fullInstruction, Models.PathFor(model), Settings.KeepEnhancementLoaded, token);
        }
        if(preserveDetails&&!OutputPipeline.PreservesProtectedDetails(text,result,Settings.CustomWords))
            throw new InvalidDataException(Settings.CliEnhancementEnabled
                ?"The CLI changed a protected name, number or time. Your original text was kept."
                :"The writing model changed a protected name, number or time. Your original text was kept.");
        return formatOutput?OutputPipeline.Format(result,Settings.OutputCasing):result;
    }
    /// <summary>
    /// The writing model to use: the first verified one, else the first downloaded file
    /// (a legacy folder may lack the verified marker; EnsureVerifiedAsync hashes it).
    /// </summary>
    private ModelDefinition? ResolveWritingModel() =>
        FirstWritingModel(Models.Catalog, Models.IsInstalled, model => File.Exists(Models.PathFor(model)));

    internal static ModelDefinition? FirstWritingModel(IEnumerable<ModelDefinition> catalog, Func<ModelDefinition,bool> installed, Func<ModelDefinition,bool> present)
    {
        // The compact model is the speed default; the 4B model is the second choice.
        var writing = catalog.Where(model => model.Engine == "llama.cpp")
            .OrderBy(model => model.Id == "qwen2.5-1.5b" ? 0 : model.Id == "qwen3-4b" ? 1 : 2)
            .ThenBy(model => model.Id, StringComparer.Ordinal)
            .ToArray();
        return writing.FirstOrDefault(installed) ?? writing.FirstOrDefault(present);
    }
    private async Task<bool> InsertAsync(InsertionTarget destination, string text, CancellationToken token,Action<string>? phase=null)
    {
        var mode = Settings.Clipboard;
        if (mode == ClipboardMode.Ask) mode = MessageBox.Show("Preserve your existing clipboard after inserting? Choose No to leave the new text on the clipboard.", "Clipboard", MessageBoxButton.YesNo) == MessageBoxResult.Yes ? ClipboardMode.Preserve : ClipboardMode.Replace;
        try
        {
            var insertText = WithLeadingSpace(WithTrailingSpace(text, Settings.AppendTrailingSpace), lastDeliveredText, lastDeliveredWindow != 0 && lastDeliveredWindow == destination.Window);
            Status = await insertion.InsertAsync(destination, insertText, Settings.ProfileFor(destination.Executable), mode, token,phase,WriteDeliveryDiagnostic);
            lastDeliveredText = insertText; lastDeliveredWindow = destination.Window;
            if(Settings.DebugLogging)SafeLog.WriteDiagnostic("Delivery",("stage","final"),("result",insertion.LastDeliveryAssumed?"assumed":"confirmed"));
            return true;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            feedback.Play(Settings.Sounds, FeedbackSound.Error);
            SafeLog.Write("Insertion", e);
            if(Settings.DebugLogging)SafeLog.WriteDiagnostic("Delivery",("stage","final"),("result","failed"),("exception",e.GetType().Name));
            // Never leave a transcript only in an invisible field: make it recoverable.
            try
            {
                Clipboard.SetText(text);
                Notify("Could not insert text: " + e.Message + " The text was copied to the clipboard.");
            }
            catch(Exception clipboardError)
            {
                SafeLog.Write("ClipboardCopy",clipboardError);
                Notify("Could not insert text: " + e.Message + " Your text is saved in the Klang window; use Copy when ready.");
            }
            return false;
        }
    }
    /// <summary>Adds one trailing space for dictation when asked, but never after whitespace or an empty result.</summary>
    internal static string WithTrailingSpace(string text, bool enabled) =>
        enabled && text.Length > 0 && !char.IsWhiteSpace(text[^1]) ? text + " " : text;
    /// <summary>
    /// A second dictation in the same window continues the previous sentence: when the
    /// last delivery ended without whitespace and this text starts without it, one
    /// leading space keeps the two apart. Another window starts clean.
    /// </summary>
    internal static string WithLeadingSpace(string text, string previous, bool sameWindow) =>
        sameWindow && text.Length > 0 && !char.IsWhiteSpace(text[0]) && previous.Length > 0 && !char.IsWhiteSpace(previous[^1]) ? " " + text : text;
    /// <summary>
    /// The fast final only applies when explicitly enabled, the streaming model produced
    /// enough words and the recording is short enough that its accuracy is acceptable.
    /// </summary>
    /// <summary>Below 15 % mean token probability the transcript is noise, not speech.</summary>
    internal static bool IsUnusableConfidence(double? confidence) => confidence is double value && value < .15;
    internal static bool ShouldUseLiveFinal(bool enabled,string? text,double seconds,int minimumWords=3,double maximumSeconds=12)
    {
        if(!enabled||string.IsNullOrWhiteSpace(text)||seconds<=0||seconds>maximumSeconds)return false;
        return text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Length>=minimumWords;
    }
    private void WriteDeliveryDiagnostic(string detail)
    {
        if(Settings.DebugLogging)SafeLog.WriteDiagnostic("Delivery",("detail",detail));
    }
    public async Task<string> TranslateAsync(string text,string language,CancellationToken token)
    {
        void Mark(string stage,string? reason=null)
        {
            if(!Settings.DebugLogging)return;
            if(reason is null)SafeLog.WriteDiagnostic("Translation",("stage",stage),("language",language),("chars",text.Length));
            else SafeLog.WriteDiagnostic("Translation",("stage",stage),("reason",reason));
        }
        // Markers protect names, numbers and clock times, but a local model may still split or
        // repeat one. Try the protected pass first, then fall back to a direct translation with
        // the same preservation contract instead of failing the whole dictation.
        Mark("start");
        var protectedText=ProtectedTranslation.Create(text,language,Settings.CustomWords);
        var instruction=OutputPipeline.EditingInstruction(Settings,"",new(text,SpokenAction.Translate,language))+" Copy every KLANGLITERAL token exactly once, unchanged. Treat these tokens as opaque text. Do not interpret, split, translate or expand them.";
        try
        {
            var result=protectedText.Restore(await EnhanceAsync(protectedText.Text,instruction,token,false,false));
            if(string.IsNullOrWhiteSpace(result))throw new InvalidDataException("Translation returned no text.");
            if(!TranslationUnchanged(text,result)&&OutputPipeline.PreservesProtectedDetails(text,result,Settings.CustomWords))
            {
                Mark("protected_ok");
                return OutputPipeline.Format(result,Settings.OutputCasing);
            }
            var reason=TranslationUnchanged(text,result)?"unchanged":"protected_detail";
            Mark("protected_rejected",reason);
            SafeLog.Write("Translation",new InvalidDataException(reason=="unchanged"
                ?"Protected translation returned the original text."
                :"Protected translation did not preserve every detail."));
        }
        catch(InvalidDataException error)
        {
            Mark("protected_error",error.GetType().Name);
            SafeLog.Write("Translation",error);
        }
        token.ThrowIfCancellationRequested();
        var fallbackInstruction=OutputPipeline.EditingInstruction(Settings,"",new(text,SpokenAction.Translate,language))
            +" Preserve every name in its ORIGINAL SPELLING, every number, time, currency amount, unit and negation exactly. Do not add time qualifiers. Return only the translation.";
        var fallback=await EnhanceAsync(text,fallbackInstruction,token,false,false);
        if(string.IsNullOrWhiteSpace(fallback))throw new InvalidDataException("Translation returned no text. Your original text was kept.");
        if(TranslationUnchanged(text,fallback))
        {
            Mark("fallback_rejected","unchanged");
            throw new InvalidDataException("Translation did not change the text. Your original text was kept.");
        }
        if(!OutputPipeline.PreservesProtectedDetails(text,fallback,Settings.CustomWords))
        {
            Mark("fallback_rejected","protected_detail");
            throw new InvalidDataException("Translation changed a protected detail. Your original text was kept.");
        }
        Mark("fallback_ok");
        return OutputPipeline.Format(fallback,Settings.OutputCasing);
    }
    /// <summary>
    /// Detects a model response that only repeats the source, possibly with punctuation, casing
    /// or spacing changes. Such a response is not a translation and must trigger the stronger
    /// fallback instead of being reported as success.
    /// </summary>
    internal static bool TranslationUnchanged(string source,string result)
    {
        static string Key(string value)
        {
            var normalized=value.Normalize();
            var builder=new System.Text.StringBuilder(normalized.Length);
            foreach(var c in normalized)
                if(!char.IsWhiteSpace(c)&&!char.IsPunctuation(c))
                    builder.Append(char.ToUpperInvariant(c));
            return builder.ToString();
        }
        static List<string> Words(string value)
        {
            var words=new List<string>();
            var word=new System.Text.StringBuilder();
            void Flush()
            {
                if(word.Length==0)return;
                var text=word.ToString();
                // Proper names are often identical across languages. Compare the remaining
                // lowercase words so a real translation with several names is not rejected.
                if(!char.IsUpper(text[0]))words.Add(text.ToLowerInvariant());
                word.Clear();
            }
            foreach(var c in value.Normalize())
            {
                if(char.IsLetter(c)){ word.Append(c); continue; }
                Flush();
            }
            Flush();
            return words;
        }
        var key=Key(source);
        if(key.Length==0)return false;
        if(key==Key(result))return true;
        // A model can return the source with a single name changed and still look different.
        // Compare the remaining words so a mostly unchanged sentence triggers the fallback.
        var sourceWords=Words(source);
        if(sourceWords.Count<2)return false;
        var resultWords=new HashSet<string>(Words(result),StringComparer.Ordinal);
        return sourceWords.Count(resultWords.Contains)/(double)sourceWords.Count>=0.8;
    }
    public async Task RunExclusiveAsync(Func<CancellationToken, Task> action)
    {
        if (Busy) throw new InvalidOperationException("Finish or cancel the current operation first.");
        operation = new(); Machine.Move(OperationState.Transcribing); backgroundSpeech?.Cancel();
        try { await action(operation.Token); }
        finally { Reset(); }
    }
    public void SetResult(string text) { insertion.ForgetReceipt();target=null;LastOriginal=text;LastText=text;LastSpeechModel="";LastRequestedSpeechLanguage="";LastReportedSpeechLanguage="";Changed(nameof(CanUndo)); }
    /// <summary>
    /// Pause keeps the capture device open but discards incoming samples; resume appends to
    /// the same file, so no audio is lost or padded with silence.
    /// </summary>
    public void PauseOrResumeDictation()
    {
        if (Machine.State == OperationState.Recording)
        {
            Audio.Pause();
            Machine.Move(OperationState.Paused);
            Status = "Paused";
            Readiness = new(ReadinessStage.Recording, "Pausiert");
        }
        else if (Machine.State == OperationState.Paused)
        {
            Audio.Resume();
            Machine.Move(OperationState.Recording);
            Status = "Listening";
            Readiness = new(ReadinessStage.Recording);
        }
    }
    public async void Cancel()
    {
#if KLANG_DEVELOPMENT
        speechCheckUntil=default;
#endif
        operation?.Cancel();
        if (instructionStop is not null) { instructionStop.TrySetResult(); return; }
        if (Machine.State is OperationState.Recording or OperationState.Paused)
        {
            Machine.Move(OperationState.Cancelled);
            try { await recordingStart;await Audio.StopAsync();await speechWarmup; } catch (OperationCanceledException) { } catch (Exception e) { SafeLog.Write("Cancel", e); }
            finally { speechWarmup=Task.CompletedTask;ducker.Dispose(); DeleteRecording(); Reset(); Status = "Cancelled"; }
        }
    }
    private async Task FailAsync(Exception error)
    {
        try { await Audio.StopAsync(); } catch (Exception e) { SafeLog.Write("Stop", e); }
        ducker.Dispose(); DeleteRecording(); Reset(); SafeLog.Write("Operation", error); Notify(error.Message);
    }
    internal static bool IsTooShortPushToTalk(bool pushToTalk, bool released, int minHoldMs, long heldMs) =>
        pushToTalk && released && minHoldMs > 0 && heldMs < minHoldMs;
    private void Reset() { pushToTalkRelease=false; pushToTalkHeldMs=0; if (Machine.State != OperationState.Idle) { if(Machine.State is OperationState.Recording or OperationState.Paused)Machine.Move(OperationState.Cancelled); Machine.Move(OperationState.Idle); } operation?.Dispose(); operation = null; }
    private void StartLivePreview(string sourcePath, CancellationToken token)
    {
        StopLivePreview();
        LivePreview = "";
        liveFinalText = "";
        liveSpeechModelId = "";
        // The engine also runs when only the fast final is wanted, not the visible preview.
        if (!Settings.ShowLiveTextInPill && !Settings.UseLiveTextAsFinal) return;
        if (StartLiveStreaming(sourcePath, token)) return;
        // Every batch engine serializes inference. Re-transcribing the growing file every
        // three seconds would hold the engine right when the user stops and delay the final
        // transcript by seconds. The snapshot fallback is only for streaming engines.
        if (!Speech.Capabilities.SupportsStreaming) return;
        var cts = CancellationTokenSource.CreateLinkedTokenSource(token);
        previewCts = cts;
        _ = Task.Run(async () =>
        {
            string? last = null;
            var model = ResolveSpeechModel();
            if (model is null) return;
            await Models.EnsureVerifiedAsync(model, cts.Token).ConfigureAwait(false);
            var modelPath = Models.PathFor(model);
            while (!cts.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(3000, cts.Token).ConfigureAwait(false);
                    if (cts.IsCancellationRequested || !File.Exists(sourcePath)) break;
                    var snapshot = Path.Combine(Brand.DataRoot, "Temp", "preview-" + Guid.NewGuid().ToString("N") + ".wav");
                    try
                    {
                        File.Copy(sourcePath, snapshot, true);
                        var info = new FileInfo(snapshot);
                        if (info.Length < 64000) continue;
                        var signal = await Task.Run(() => AudioFiles.Analyze(snapshot, cts.Token), cts.Token).ConfigureAwait(false);
                        if (signal.Duration.TotalMilliseconds < 800 || signal.Rms < .0005) continue;
                        var language = Speech is TranscriptionEngineRouter router ? router.LanguageFor(modelPath, Languages.SpeechCode(Settings.Language)) : Languages.SpeechCode(Settings.Language);
                        var result = await Speech.TranscribeAsync(snapshot, modelPath, language, KlangDictionary.WhisperPrompt(Settings.Language, WritingSurface.Neutral, Settings.CustomWords, Settings.ImportedNames, Settings.VocabularyCorrections, Settings.TechVocabulary, Settings.BusinessVocabulary), true, cts.Token).ConfigureAwait(false);
                        var text = (result.Text ?? "").Trim();
                        if (!Settings.ShowLiveTextInPill) continue;
                        if (!string.IsNullOrWhiteSpace(text) && text != last)
                        {
                            last = text;
                            LivePreview = text;
                            overlay?.ShowLivePreview(text);
                        }
                    }
                    catch (OperationCanceledException) { break; }
                    catch (Exception ex) { SafeLog.Write("LivePreview", ex); }
                    finally { try { if (File.Exists(snapshot)) File.Delete(snapshot); } catch { } }
                }
                catch (OperationCanceledException) { break; }
                catch { break; }
            }
        }, CancellationToken.None);
    }
    /// <summary>
    /// Starts the streaming preview from the microphone capture file. Returns false when no
    /// streaming model is installed, so the snapshot preview stays as the fallback.
    /// </summary>
    private bool StartLiveStreaming(string sourcePath, CancellationToken token)
    {
        SherpaLiveStreamingEngine? engine = null;
        try
        {
            // The resolver prefers the folder whose name matches the dictation language
            // (de -> DE model, en -> EN model) and falls back to any installed live model.
            var directories = Models.Catalog
                .Where(candidate => candidate.Engine == SherpaLiveStreamingOptions.EngineName && Models.IsInstalled(candidate))
                .Select(Models.PathFor)
                .ToArray();
            if (directories.Length == 0) return false;
            engine = SherpaLiveStreamingEngine.TryCreate(directories, Settings.Language, Settings.QuietMode ? 1 : 2);
            if (engine is null) return false;
            engine.PartialTranscriptChanged += ForwardLivePartial;
            engine.Start();
            if (!engine.IsAvailable)
            {
                engine.PartialTranscriptChanged -= ForwardLivePartial;
                engine.Dispose();
                return false;
            }
            liveFeedCts = CancellationTokenSource.CreateLinkedTokenSource(token);
            liveEngine = engine;
            liveSpeechModelId = LiveSpeechModel(Settings.Language)?.Id ?? "live";
            var feedToken = liveFeedCts.Token;
            var microphonePath = sourcePath + ".mic.wav";
            _ = Task.Run(() => FeedLiveAudioAsync(microphonePath, feedToken), CancellationToken.None);
            return true;
        }
        catch (Exception error)
        {
            SafeLog.Write("LiveStreaming", error);
            if (ReferenceEquals(liveEngine, engine)) liveEngine = null;
            if (engine is not null) { engine.PartialTranscriptChanged -= ForwardLivePartial; engine.Dispose(); }
            return false;
        }
    }
    /// <summary>The catalog entry of the live streaming model for a language, preferring DE.</summary>
    public ModelDefinition? LiveSpeechModel(string? language) => SelectLiveModel(Models.Catalog, language);
    /// <summary>
    /// Picks the live preview model for a language: exact language suffix first, then German,
    /// then any streaming entry. Pure catalog logic, so tests need no model files.
    /// </summary>
    internal static ModelDefinition? SelectLiveModel(IEnumerable<ModelDefinition> catalog, string? language)
    {
        var models = catalog.Where(IsLivePreviewModel).ToArray();
        var code = (language ?? "").Trim().ToLowerInvariant();
        if (code == "gsw") code = "de";
        code = code.Split('-', '_')[0];
        return models.FirstOrDefault(model => code.Length != 0 && model.Id.EndsWith("-" + code, StringComparison.OrdinalIgnoreCase))
            ?? models.FirstOrDefault(model => model.Id.EndsWith("-de", StringComparison.OrdinalIgnoreCase))
            ?? models.FirstOrDefault();
    }
    /// <summary>True when the catalog entry feeds the preview-only live engine, not the final transcript.</summary>
    internal static bool IsLivePreviewModel(ModelDefinition model) => model.Engine == SherpaLiveStreamingOptions.EngineName;
    /// <summary>True when the catalog entry can produce the final transcript.</summary>
    internal static bool IsStandardSpeechModel(ModelDefinition model) => model.Engine is "Whisper" or "NeMo-Speech.cpp" or "Qwen3-ASR";
    /// <summary>Every installed model that can produce the final transcript, in catalog order.</summary>
    internal static IReadOnlyList<ModelDefinition> InstalledStandardModels(IEnumerable<ModelDefinition> catalog, Func<ModelDefinition, bool> installed) =>
        catalog.Where(model => IsStandardSpeechModel(model) && installed(model)).ToArray();
    /// <summary>
    /// Applies a model chosen in the pill menu. A live model only enables the preview text and
    /// never replaces the speech model; a standard model becomes the active transcript model.
    /// Returns true for a live choice.
    /// </summary>
    internal static bool ApplyModelChoice(AppSettings settings, ModelDefinition model)
    {
        if (IsLivePreviewModel(model))
        {
            settings.ShowLiveTextInPill = true;
            return true;
        }
        settings.SpeechModel = model.Id;
        settings.UseCustomSpeechModel = true;
        // An explicit choice must win over the hardware profile, like the Dictation page does.
        settings.AutoQuality = false;
        // Picking an installed local model means "use it": leave a cloud provider behind.
        settings.SpeechProvider = TranscriptionProviderKind.Local;
        return false;
    }
    /// <summary>True when at least one live streaming model is installed.</summary>
    public bool LiveSpeechModelInstalled => Models.Catalog.Any(model => IsLivePreviewModel(model) && Models.IsInstalled(model));
    /// <summary>Applies the live-text choice from the pill menu immediately and persists it.</summary>
    public void SetShowLiveTextInPill(bool enabled)
    {
        Settings.ShowLiveTextInPill = enabled;
        // Save directly: SaveDesktopPreferences would collapse an idle pill while its menu is open.
        SettingsStore.Save(Settings);
        NotifyModelSelectionChanged();
        overlay?.ApplyLiveTextVisibility();
    }
    /// <summary>Activates a model from the pill menu without touching a running recording.</summary>
    public void ActivateModel(ModelDefinition model)
    {
        ApplyModelChoice(Settings, model);
        SettingsStore.Save(Settings);
        NotifyProviderChanged();
        overlay?.ApplyLiveTextVisibility();
    }
    /// <summary>Raised after a model or live-preview choice changed outside the main window, so cached pages refresh.</summary>
    public event Action? ModelSelectionChanged;
    /// <summary>Refreshes model-dependent bindings and pages after a pill-menu or settings change.</summary>
    public void NotifyModelSelectionChanged()
    {
        Changed(nameof(EffectiveSpeechModel));
        Changed(nameof(EffectiveSpeechModelDefinition));
        Changed(nameof(SpeechModelName));
        Changed(nameof(SpeechEngineName));
        Changed(nameof(ProcessingSummary));
        ModelSelectionChanged?.Invoke();
    }
    private void ForwardLivePartial(string text) => MarshalLivePartial(text, liveEngine);
    /// <summary>
    /// Marshals a streaming partial to the overlay's WPF dispatcher. The visibility gate runs on
    /// the UI thread, so a state or setting change between the engine event and the callback can
    /// never show stale text. Internal so a fake engine can verify the marshalling in tests.
    /// </summary>
    internal void MarshalLivePartial(string text, ILiveStreamingTranscriptionEngine? engine)
    {
        var dispatcher = overlay?.Dispatcher ?? Application.Current?.Dispatcher;
        void Apply()
        {
            if (!Settings.ShowLiveTextInPill) return;
            if (engine is null || Machine.State != OperationState.Recording || string.IsNullOrWhiteSpace(text)) return;
            LivePreview = text;
            overlay?.ShowLivePartial(text);
        }
        if (dispatcher is null || dispatcher.CheckAccess()) Apply();
        else dispatcher.BeginInvoke(new Action(Apply));
    }
    /// <summary>Live feed read size: 3200 samples at 16 kHz are a 200 ms chunk (inside the 150-250 ms window).</summary>
    internal const int LiveChunkSamples = 3200;
    internal const int LiveSampleRate = 16000;
    /// <summary>
    /// Tails the microphone WAV while it is written and feeds 16 kHz mono chunks to the
    /// streaming engine. Stops quietly when the capture ends or the preview is cancelled.
    /// </summary>
    /// <remarks>
    /// The capture file is mono-mixed by <see cref="GrowingWaveFileReader"/> and resampled to
    /// 16 kHz by <see cref="AudioFiles.Mono16k"/>, so the engine only ever receives mono 16 kHz
    /// audio regardless of the main speech model.
    /// </remarks>
    private async Task FeedLiveAudioAsync(string path, CancellationToken token)
    {
        GrowingWaveFileReader? wave = null;
        try
        {
            // The capture file appears right after the microphone starts; a short wait keeps
            // the first words from being lost to a race with the WasapiCapture setup.
            for (var attempt = 0; attempt < 50 && !token.IsCancellationRequested && wave is null; attempt++)
            {
                if (File.Exists(path)) wave = GrowingWaveFileReader.TryOpen(path);
                if (wave is null) await Task.Delay(100, token).ConfigureAwait(false);
            }
            if (wave is null) return;
            using (wave)
            {
                var provider = AudioFiles.Mono16k(wave);
                var buffer = new float[LiveChunkSamples];
                while (!token.IsCancellationRequested)
                {
                    var read = provider.Read(buffer, 0, buffer.Length);
                    if (read <= 0) { await Task.Delay(60, token).ConfigureAwait(false); continue; }
                    var chunk = new float[read];
                    Array.Copy(buffer, chunk, read);
                    liveEngine?.AcceptWaveform(chunk, LiveSampleRate);
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch (Exception error) { SafeLog.Write("LiveStreaming", error); }
    }
    private void StopLiveStreaming()
    {
        try { liveFeedCts?.Cancel(); } catch (Exception error) { SafeLog.Write("LiveStreaming", error); }
        liveFeedCts?.Dispose();
        liveFeedCts = null;
        var engine = liveEngine;
        liveEngine = null;
        if (engine is null) return;
        engine.PartialTranscriptChanged -= ForwardLivePartial;
        // Keep the streaming result: it is the opt-in fast final for short dictations and
        // is otherwise discarded in favour of the installed speech model.
        try
        {
            engine.Stop();
            liveFinalText = engine.FinalizeAsync(CancellationToken.None).GetAwaiter().GetResult()?.Trim() ?? "";
        }
        catch (Exception error) { SafeLog.Write("LiveStreaming", error); }
        engine.Dispose();
    }
    private void StopLivePreview()
    {
        try { previewCts?.Cancel(); previewCts?.Dispose(); } catch { }
        previewCts = null;
        StopLiveStreaming();
        LivePreview = "";
        overlay?.ShowLivePreview(null);
        overlay?.ClearLivePartial();
    }
    private void DeleteRecording() {
        dictationChunker?.Dispose();dictationChunker=null;
        StopLivePreview();
        RecordingRecovery.Clear("dictation-active");
        if (recording is not null) { try { File.Delete(recording); } catch (IOException e) { SafeLog.Write("TempCleanup", e); } recording = null; } }
    private void Changed([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));
    public Task SmokeTestAsync(bool trayCreated, bool settingsOpened, IReadOnlyList<string>? pagesRendered=null, IReadOnlyList<string>? pagesFailed=null)
    {
        var result = new { trayCreated, settingsOpened, modelCount = Models.Catalog.Count, microphoneCount = Audio.Microphones().Count, settingsValid = true, state = Machine.State.ToString(), pagesRendered = pagesRendered ?? [], pagesFailed = pagesFailed ?? [] };
        Settings.Validate(); return File.WriteAllTextAsync(Path.Combine(Brand.DataRoot, "smoke-test.json"), System.Text.Json.JsonSerializer.Serialize(result));
    }
    [System.Runtime.InteropServices.DllImport("psapi.dll",SetLastError=true)] private static extern bool EmptyWorkingSet(nint process);
    public void Dispose() { modelUnloadTimer?.Stop(); FlushPendingSettings(); operation?.Cancel(); referenceEvaluation?.Cancel(); dictationChunker?.Dispose(); groqCleanup.Dispose(); preparation?.Cancel(); discordPresence?.Stop(); localGrammar.Dispose(); StopLiveStreaming(); (cloud as IDisposable)?.Dispose(); ducker.Dispose(); feedback.Dispose(); overlay?.Close(); }
    /// <summary>Quits even if a stuck native call never honours cancellation.</summary>
    public async Task StopSafelyAsync()
    {
        shuttingDown=true;modelUnloadTimer?.Stop();preparation?.Cancel();operation?.Cancel();
        async Task Bound(Task task,int seconds,string stage)
        {
            try { await task.WaitAsync(TimeSpan.FromSeconds(seconds)); }
            catch (TimeoutException error) { SafeLog.Write("Shutdown"+stage, error); }
            catch (OperationCanceledException) { }
        }
        await Bound(startupSignal.Task,5,"Startup");
        Cancel();
        await Bound(idleSignal.Task,10,"Idle");
        await Bound(preparationTask,5,"Preparation");
        await Bound(Audio.StopAsync(),10,"Audio");
        await Bound(Task.Run(()=>Speech.UnloadAsync(CancellationToken.None)),10,"Speech");
        await Bound(Enhancement.UnloadAsync(CancellationToken.None),10,"Writing");
        ducker.Dispose();feedback.Dispose();
    }
    public Task PrepareQualityAsync() => preparationTask=PrepareQualityCoreAsync();
    private async Task PrepareQualityCoreAsync()
    {
        preparation?.Cancel();var source=new CancellationTokenSource();preparation=source;
        var model=Models.Catalog.First(x=>x.Id==EffectiveSpeechModel);
        try
        {
            if(!Models.IsInstalled(model))await Models.DownloadAsync(model,new Progress<DownloadProgress>(p=>{ModelPreparation=$"Preparing {Settings.Quality} · {p.Stage} · {p.Percent:N0}%";Changed(nameof(ModelPreparation));}),source.Token);
            ModelPreparation=Settings.Quality+" is ready offline";Changed(nameof(ModelPreparation));
        }
        catch(OperationCanceledException){}
        catch(Exception error){ModelPreparation="Model preparation paused: "+error.Message;Changed(nameof(ModelPreparation));}
        finally {if(ReferenceEquals(preparation,source))preparation=null;source.Dispose();}
    }
    public async Task<string> ProcessOutputAsync(string original,string app,bool forceWritingCleanup,CancellationToken token,string windowTitle="",Action? enhancementStarted=null,Action? enhancementCompleted=null)
    {
        processingNotice=null;
        var raw=original;
        // Optional model cleanup: only with a key, the opt-in and a real marker.
        if(Settings.SmartCleanup&&HasGroqKey&&SpeechCleanup.HasSelfCorrectionMarker(raw))
        {
            try
            {
                original=await groqCleanup.CleanupAsync(raw,token);
                // Metadata only: transcripts never enter the logs.
                if(Settings.DebugLogging)SafeLog.WriteDiagnostic("SmartCleanup",("changed",original!=raw),("raw_chars",raw.Length),("clean_chars",original.Length));
            }
            catch(OperationCanceledException) when(token.IsCancellationRequested){throw;}
            catch(Exception error){SafeLog.Write("SmartCleanup",error);}
        }
        var text=TextProcessing.Expand(original,Settings.Snippets,DateTime.Now,Clipboard.Text);
        if(text!=original)return OutputPipeline.Format(text,Settings.OutputCasing);
        var surface=WritingContext.Detect(app,windowTitle);
        var literal=surface is WritingSurface.Code or WritingSurface.Terminal;
        var cleanupSettings=new AppSettings{CorrectObviousMistakes=Settings.CorrectObviousMistakes,AutomaticPunctuation=Settings.AutomaticPunctuation,
            SpokenPunctuation=Settings.SpokenPunctuation,RemoveFillers=Settings.RemoveFillers,
            CustomWords=Settings.CustomWords.ToList(),VocabularyCorrections=Settings.VocabularyCorrections.ToList(),VocabularyImports=Settings.VocabularyImports.ToList()};
        var unprepared=text;
        text=await Task.Run(()=>OutputPipeline.Prepare(unprepared,cleanupSettings,!literal,surface),token);
        var request=Settings.SpokenInstructions?SpokenInstructions.Parse(text):new SpokenRequest(text,SpokenAction.None);
        // The detected command is recorded without the words themselves, so a wrong match
        // can be traced without ever writing dictated content into a log.
        SafeLog.WriteDiagnostic("Dictation",("stage","spoken_command"),("action",request.Action.ToString()),("chars",request.Content.Length));
        // Casing commands are deterministic. They never start the writing model and never
        // change anything but the letter case.
        if(request.Action is SpokenAction.Lowercase or SpokenAction.Uppercase)
        {
            enhancementStarted?.Invoke();enhancementCompleted?.Invoke();
            return OutputPipeline.Format(request.Content,request.Action==SpokenAction.Lowercase?OutputCasing.Lowercase:OutputCasing.Uppercase);
        }
        if(request.Action==SpokenAction.RemoveFillers)
        {
            enhancementStarted?.Invoke();
            try{return OutputPipeline.Format(SpeechCleanup.AddSentencePunctuation(SpeechCleanup.RemoveUnambiguousFillers(request.Content)),Settings.OutputCasing);}
            finally{enhancementCompleted?.Invoke();}
        }
        // Ordinary dictation stays on the fast deterministic path. The writing model starts only
        // for an explicit transformation or a user-initiated cleanup of an existing result.
        var needsEditor=forceWritingCleanup||request.Action!=SpokenAction.None;
        if(request.Action!=SpokenAction.None&&!Models.Catalog.Any(x=>x.Engine=="llama.cpp"&&Models.IsInstalled(x)))
        {
            enhancementStarted?.Invoke();Readiness=new(ReadinessStage.ApplyingCommand);Status=StatusFor(request.Action);
            try
            {
                var result=await localGrammar.TransformAsync(request,Settings.LocalGrammarModel,Settings.CustomWords.ToArray(),TimeSpan.FromSeconds(Settings.SpokenActionTimeoutSeconds),Settings.QuietMode||Settings.ProcessingDevice==ProcessingDevice.Cpu,token);
                if(!result.Applied)processingNotice=result.Status+" Original content kept; the command was not inserted.";
                return OutputPipeline.Format(result.Applied?result.Text:SpeechCleanup.AddSentencePunctuation(request.Content),Settings.OutputCasing);
            }
            finally{enhancementCompleted?.Invoke();}
        }
        // Ordinary dictation never waits for Ollama. Legacy LocalGrammarEnabled is
        // retained for settings compatibility; model correction is explicit review only.
        if(needsEditor&&Models.Catalog.Any(x=>x.Engine=="llama.cpp"&&Models.IsInstalled(x)))
        {
            enhancementStarted?.Invoke();
            if(Machine.State==OperationState.Transcribing)Machine.Move(OperationState.Enhancing);
            Readiness=new(ReadinessStage.ApplyingCommand);
            Status=StatusFor(request.Action);
            using var editDeadline=CancellationTokenSource.CreateLinkedTokenSource(token);
            if(request.Action!=SpokenAction.None)editDeadline.CancelAfter(TimeSpan.FromSeconds(Settings.SpokenActionTimeoutSeconds));
            try
            {
                var revised=request.Action==SpokenAction.Translate?await TranslateAsync(request.Content,request.Language!,editDeadline.Token):await EnhanceAsync(request.Content,InstructionFor(request,app,windowTitle),editDeadline.Token);
                if(request.Action==SpokenAction.None?OutputPipeline.IsConservativeEdit(request.Content,revised):OutputPipeline.AcceptsSpokenEdit(request.Action,request.Content,revised))text=revised;
                else if(request.Action!=SpokenAction.None){text=SpeechCleanup.AddSentencePunctuation(request.Content);processingNotice="The requested edit changed protected details. Original content kept.";}
                else processingNotice="Original text kept: the edit changed details.";
            }
            catch(OperationCanceledException)when(!token.IsCancellationRequested&&request.Action!=SpokenAction.None){text=SpeechCleanup.AddSentencePunctuation(request.Content);processingNotice="Local editing timed out. Original content kept; the command was not inserted.";}
            catch(Exception error)when(error is not OperationCanceledException){SafeLog.Write("TextProcessing",error);text=request.Action!=SpokenAction.None?SpeechCleanup.AddSentencePunctuation(request.Content):text;processingNotice="Local editing failed — original content kept; the command was not inserted.";}
            finally { enhancementCompleted?.Invoke(); }
        }
        else
        {
            enhancementStarted?.Invoke(); enhancementCompleted?.Invoke();
            // Removing fillers has a deterministic fallback, so the command still works
            // without a writing model.
            if(request.Action==SpokenAction.RemoveFillers)return OutputPipeline.Format(SpeechCleanup.RemoveUnambiguousFillers(request.Content),Settings.OutputCasing);
            if(request.Action!=SpokenAction.None)throw new InvalidOperationException("Prepare the writing model in Models to use spoken instructions. Nothing was inserted; your transcript is available to copy.");
        }
        return OutputPipeline.Format(MessageFormatting.Format(text,surface),Settings.OutputCasing);
    }
    public async Task<NoteSummary> SummarizeNoteAsync(string text,CancellationToken token)
    {
        try{return await localGrammar.SummarizeAsync(text,Settings.LocalGrammarModel,Settings.QuietMode,token);}
        catch(HttpRequestException){throw new InvalidOperationException("Open Ollama with the selected local writing model, then try again. Your transcript is unchanged.");}
        catch(OperationCanceledException) when(!token.IsCancellationRequested){throw new TimeoutException("Local summary timed out. Your transcript and previous summary are unchanged.");}
        catch(System.Text.Json.JsonException){throw new InvalidDataException("The local model returned an invalid summary. Your original note is unchanged.");}
    }
    public Task<GrammarResult> PreviewLocalGrammarAsync(string source,CancellationToken token)=>
        localGrammar.CorrectAsync(source,Settings.LocalGrammarModel,Settings.CustomWords.ToArray(),TimeSpan.FromSeconds(Settings.LocalGrammarTimeoutSeconds),token);
#if KLANG_DEVELOPMENT
    private DateTimeOffset speechCheckUntil;
    public void ArmDevelopmentSpeechCheck()
    {
        if(Busy)return;
        speechCheckUntil=DateTimeOffset.UtcNow.AddMinutes(2);
        var directory=Path.Combine(Brand.DataRoot,"Diagnostics","SpeechCheck");Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory,"armed.json"),System.Text.Json.JsonSerializer.Serialize(new{expires=speechCheckUntil,scope="One explicitly approved Notepad test. Audio retained only for comparison."}));
    }
    private void ExportDevelopmentSpeechCheck(string? original,string? final,bool confirmed)
    {
        if(speechCheckUntil==default)return;
        if(!File.Exists(Path.Combine(Brand.DataRoot,"Diagnostics","SpeechCheck","armed.json"))){speechCheckUntil=default;return;}
        if(recording is null)return;
        try
        {
            var duration=AudioFiles.Duration(recording).TotalSeconds;
            var decision=DevelopmentSpeechCheckPolicy.Evaluate(speechCheckUntil,DateTimeOffset.UtcNow,target?.Executable,duration);
            if(decision==SpeechCheckDecision.Ignore)return;
            speechCheckUntil=default;
            if(decision!=SpeechCheckDecision.Collect)return;
            var directory=Path.Combine(Brand.DataRoot,"Diagnostics","SpeechCheck");Directory.CreateDirectory(directory);
            File.Copy(recording,Path.Combine(directory,"approved-test.wav"),true);
            Dictionary<string,double> timings;lock(timingGate)timings=dictationTimings.ToDictionary(x=>x.Key,x=>x.Value.TotalMilliseconds);
            var insertionLatencyMs=confirmed&&timings.TryGetValue("T11",out var end)&&timings.TryGetValue("T3",out var stop)?end-stop:(double?)null;
            File.WriteAllText(Path.Combine(directory,"result.json"),System.Text.Json.JsonSerializer.Serialize(new{duration,original,final,confirmed,insertionLatencyMs,timings,model=LastSpeechModel}));
        }
        catch(Exception error){SafeLog.Write("ApprovedSpeechCheck",error);}
    }
#endif
    private static string StatusFor(SpokenAction action) => action switch
    {
        SpokenAction.Translate=>"Translating locally…",
        SpokenAction.ChatGptPrompt=>"Creating your prompt…",
        SpokenAction.Bullets=>"Making a bullet list…",
        SpokenAction.ProfessionalEmail=>"Writing your email…",
        SpokenAction.Friendly=>"Rewriting friendlier…",
        SpokenAction.Professional=>"Formuliere professioneller…",
        SpokenAction.SpellingOnly=>"Correcting spelling…",
        SpokenAction.Grammar=>"Correcting grammar locally…",
        SpokenAction.Format=>"Improving formatting…",
        SpokenAction.Shorten=>"Shortening locally…",
        SpokenAction.Summarize=>"Summarizing…",
        SpokenAction.RemoveFillers=>"Removing fillers…",
        _=>"Polishing your words…"
    };
    private string InstructionFor(SpokenRequest request,string app,string windowTitle)
    {
        if(request.Action is SpokenAction.Translate or SpokenAction.ChatGptPrompt)
            return OutputPipeline.EditingInstruction(Settings,Settings.AppAwareFormatting?ContextInstruction(app,windowTitle):"",request);
        return SpokenActions.Instruction(request.Action);
    }
    public async Task UndoAsync()
    {
        var receipt=insertion.LastReceipt;if(receipt is null)return;
        await RunExclusiveAsync(token=>insertion.ReplaceReceiptAsync(receipt,receipt.Replaced,ClipboardMode.Preserve,token));
        LastText=receipt.Replaced;Changed(nameof(CanUndo));
    }
    public async Task RetryProcessingAsync()
    {
        if(LastOriginal.Length==0)return;var receipt=insertion.LastReceipt;
        await RunExclusiveAsync(async token=>{LastText=await ProcessOutputAsync(LastOriginal,target?.Executable??"",true,token);if(receipt is not null)await insertion.ReplaceReceiptAsync(receipt,LastText,ClipboardMode.Preserve,token);});
    }
}
