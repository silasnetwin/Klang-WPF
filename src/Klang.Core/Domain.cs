using System.Text.RegularExpressions;

namespace Klang.Core;

public static class Brand
{
    public const string Name = "Klang", Publisher = "SilasNet", Version = "0.1.16";
    public const string Website = "https://klang.silasnet.win";
    public const string SourceCode = "https://github.com/silasnetwin/Klang-WPF";
    public static string DataRoot => Environment.GetEnvironmentVariable("KLANG_DATA_ROOT") is string root&&!string.IsNullOrWhiteSpace(root)?Path.GetFullPath(root):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Publisher, Name);
    public static void EnsureDataRoot() => Directory.CreateDirectory(DataRoot);
    /// <summary>The previous SonaBar data folder. Kept only to migrate settings/models without a new download.</summary>
    public static string LegacyDataRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Publisher, "SonaBar");
    public static string ModelsRoot => Path.Combine(DataRoot, "Models");
    /// <summary>The old model folder when it exists and differs from the current one. Never written to.</summary>
    public static string? LegacyModelsRoot
    {
        get
        {
            var legacy = Path.Combine(LegacyDataRoot, "Models");
            return Directory.Exists(legacy) && !string.Equals(Path.GetFullPath(legacy), Path.GetFullPath(ModelsRoot), StringComparison.OrdinalIgnoreCase) ? legacy : null;
        }
    }
    /// <summary>Copies settings, history and the model-independent database from the SonaBar folder once. Never moves or deletes user data.</summary>
    public static void MigrateLegacyData()
    {
        try
        {
            EnsureDataRoot();
            var marker = Path.Combine(DataRoot, ".migrated-from-sonabar");
            if (File.Exists(marker)) return;
            // The Tauri prototype already used this folder for its own settings/history JSON.
            // Keep those files as a backup and remove them so the WPF settings schema starts clean.
            foreach (var name in new[] { "settings.json", "history.json" })
            {
                var current = Path.Combine(DataRoot, name);
                if (!File.Exists(current)) continue;
                var json = File.ReadAllText(current);
                if (json.Contains("\"SchemaVersion\"", StringComparison.OrdinalIgnoreCase)) continue;
                var backup = Path.Combine(DataRoot, Path.GetFileNameWithoutExtension(name) + ".tauri-backup.json");
                if (!File.Exists(backup)) File.Copy(current, backup);
                File.Delete(current);
            }
            var legacy = LegacyDataRoot;
            var oldSettings = Path.Combine(legacy, "settings.json");
            var newSettings = Path.Combine(DataRoot, "settings.json");
            if (File.Exists(oldSettings) && !File.Exists(newSettings)) File.Copy(oldSettings, newSettings);
            foreach (var suffix in new[] { "", "-wal", "-shm" })
            {
                var oldDb = Path.Combine(legacy, "sonabar.db" + suffix);
                var newDb = Path.Combine(DataRoot, "klang.db" + suffix);
                if (!File.Exists(oldDb)) continue;
                // Keep an existing (e.g. empty Tauri-era) database instead of deleting it.
                if (File.Exists(newDb))
                {
                    var backup = newDb + ".before-migration";
                    if (!File.Exists(backup)) File.Move(newDb, backup);
                    else File.Delete(newDb);
                }
                File.Copy(oldDb, newDb);
            }
            File.WriteAllText(marker, "Migrated settings and history from the SonaBar data folder. Models are used read-only from there.");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
public enum OperationState { Idle, Recording, Paused, Transcribing, Enhancing, Inserting, Cancelled, Failed }
/// <summary>Where speech recognition and the local writing model may run.</summary>
public enum ProcessingDevice { Automatic, Cpu, Gpu }
public static class ProcessingDeviceInfo
{
    public static string Label(ProcessingDevice device) => device switch
    {
        ProcessingDevice.Cpu => "CPU",
        ProcessingDevice.Gpu => "GPU / accelerated",
        _ => "Automatic"
    };
    public static ProcessingDevice Parse(string? value) => value switch
    {
        "CPU" or "Cpu" => ProcessingDevice.Cpu,
        "GPU / accelerated" or "Gpu" or "GPU" => ProcessingDevice.Gpu,
        _ => ProcessingDevice.Automatic
    };
}
public sealed class OperationMachine
{
    public OperationState State { get; private set; }
    public event Action<OperationState>? Changed;
    public void Move(OperationState next)
    {
        var valid = next is OperationState.Cancelled or OperationState.Failed || (State, next) switch
        {
            (OperationState.Idle, OperationState.Recording or OperationState.Transcribing or OperationState.Enhancing) => true,
            (OperationState.Recording, OperationState.Paused or OperationState.Transcribing) => true,
            // Resume, finish, or give up from the paused state.
            (OperationState.Paused, OperationState.Recording or OperationState.Transcribing) => true,
            (OperationState.Transcribing, OperationState.Enhancing or OperationState.Inserting or OperationState.Idle) => true,
            (OperationState.Enhancing, OperationState.Inserting or OperationState.Idle) => true,
            (OperationState.Inserting or OperationState.Cancelled or OperationState.Failed, OperationState.Idle) => true,
            _ => false
        };
        if (!valid) throw new InvalidOperationException($"Cannot move from {State} to {next}.");
        State = next; Changed?.Invoke(next);
    }
}
public enum ClipboardMode { Preserve, Replace, Ask }
public enum CaptureMode { Microphone, System, Both }
public enum InsertionStrategy { Automatic, Clipboard, Unicode, Compatibility }
public enum SpeechQuality { Fast, Balanced, Maximum }
public enum OutputCasing { Normal, Lowercase, Uppercase }
public enum ModelUnloadPolicy { Immediate, AfterTwoMinutes, AfterFiveMinutes, Never, AfterOneMinute, AfterFifteenMinutes }
/// <summary>Snap zone of the floating recording pill inside a screen's working area.</summary>
public enum OverlaySnapPosition { BottomCenter, TopCenter, LeftCenter, RightCenter }
public sealed record Hotkey(uint Modifiers, uint Key)
{
    public override string ToString() => $"{((Modifiers & 2) != 0 ? "Ctrl + " : "")}{((Modifiers & 4) != 0 ? "Shift + " : "")}{((Modifiers & 1) != 0 ? "Alt + " : "")}{((Modifiers & 8) != 0 ? "Win + " : "")}{KeyName(Key)}";
    private static string KeyName(uint key) => key switch
    {
        8 => "Backspace", 9 => "Tab", 13 => "Enter", 20 => "Caps Lock", 27 => "Escape", 32 => "Space",
        33 => "Page Up", 34 => "Page Down", 35 => "End", 36 => "Home",
        37 => "Left", 38 => "Up", 39 => "Right", 40 => "Down",
        45 => "Insert", 46 => "Delete",
        >= 0x70 and <= 0x87 => "F" + (key - 0x6F),
        >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A => ((char)key).ToString(),
        _ => "Key " + key
    };
}
public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 8;
    public bool Onboarded { get; set; }
    public string Language { get; set; } = "de";
    public string SpeechModel { get; set; } = "small";
    /// <summary>Local by default; Groq is only used after an explicit choice and a stored key.</summary>
    public TranscriptionProviderKind SpeechProvider { get; set; } = TranscriptionProviderKind.Local;
    /// <summary>Opt-in: a local recognition exceeding the deadline finishes on Groq (needs a key).</summary>
    public bool CloudTimeoutFallback { get; set; }
    /// <summary>Resolve spoken self-corrections with Groq's fast chat model when a key exists.</summary>
    public bool SmartCleanup { get; set; } = true;
    /// <summary>Groq model id. The recommended fast/cheap model is the default.</summary>
    public string GroqModel { get; set; } = "whisper-large-v3-turbo";
    public SpeechQuality Quality {get;set;} = SpeechQuality.Balanced;
    /// <summary>When set, the speech profile follows the detected hardware instead of a manual choice.</summary>
    public bool AutoQuality { get; set; } = true;
    public bool UseCustomSpeechModel {get;set;}
    public OutputCasing OutputCasing {get;set;}
    public bool AutomaticPunctuation {get;set;} = true;
    /// <summary>Explicit German punctuation words. Literal text and code bypass this.</summary>
    public bool SpokenPunctuation {get;set;} = true;
    public bool CorrectObviousMistakes {get;set;} = true;
    public bool SpokenInstructions {get;set;} = true;
    /// <summary>Opt-in brief confirmation inside the compact recording pill. Errors stay visible.</summary>
    public bool ShowSuccessConfirmation {get;set;}
    private bool showLiveTextInPill = true;
    /// <summary>
    /// Legacy alias of <see cref="ShowLiveTextInPill"/>: both names share one value so old
    /// settings files and existing code keep working. Declared first so a file that contains
    /// both properties resolves the canonical <see cref="ShowLiveTextInPill"/> last.
    /// </summary>
    public bool LivePreview { get => showLiveTextInPill; set => showLiveTextInPill = value; }
    /// <summary>
    /// Canonical setting: shows the live recognized text in the recording pill while speaking.
    /// On by default. The preview only changes what the pill displays, never the final transcript.
    /// </summary>
    public bool ShowLiveTextInPill { get => showLiveTextInPill; set => showLiveTextInPill = value; }
    /// <summary>Use the streaming model's final text for short dictations instead of the big model.</summary>
    public bool UseLiveTextAsFinal { get; set; }
    public bool SelectionActions { get; set; } = true;
    /// <summary>Show speaker turns for the last dictation on Home; the inserted text stays unchanged.</summary>
    public bool DiarizeDictations { get; set; }
    /// <summary>Prefix speaker turns in TXT/SRT/VTT exports of transcribed files.</summary>
    public bool DiarizeFileExports { get; set; }
    public bool RemoveFillers { get; set; }
    /// <summary>Optional birthday (month/day) for a small overlay easter egg. Not shown elsewhere.</summary>
    public int BirthdayMonth { get; set; }
    public int BirthdayDay { get; set; }
    /// <summary>Seasonal pill decoration: "auto" follows the date, otherwise a preview key.</summary>
    public string SeasonalPreview { get; set; } = "auto";
    /// <summary>Per-icon size/offset overrides from the dev dashboard.</summary>
    public Dictionary<string, SeasonalIconTuning> SeasonalTuning { get; set; } = new();
    /// <summary>Play small seasonal animations (fireworks, birthday sparkle).</summary>
    public bool SeasonalEffects { get; set; } = true;
    /// <summary>Show the quick settings hover panel above the idle pill.</summary>
    public bool ShowHoverQuickSettings { get; set; } = true;
    /// <summary>Legacy preference retained for file compatibility. Model grammar is review-only.</summary>
    public bool LocalGrammarEnabled {get;set;}
    public string LocalGrammarModel {get;set;}="qwen3.5:4b";
    public int LocalGrammarTimeoutSeconds {get;set;}=10;
    /// <summary>Optional external CLI for text enhancement. Off by default: text leaves the app.</summary>
    public bool CliEnhancementEnabled {get;set;}
    public string CliCommand {get;set;}="claude";
    /// <summary>Argument template; {prompt} is replaced by the composed prompt unless stdin is used.</summary>
    public string CliArguments {get;set;}="-p {prompt}";
    public bool CliPromptViaStdin {get;set;}
    public int CliTimeoutSeconds {get;set;}=60;
    public bool QuietMode {get;set;}
    public int TypingWordsPerMinute {get;set;}=40;
    public Dictionary<string,string> ApplicationCategories {get;set;}=new(StringComparer.OrdinalIgnoreCase);
    public bool AppAwareFormatting { get; set; } = true;
    public int HistoryRetentionDays { get; set; } = 30;
    public List<VocabularyCorrection> VocabularyCorrections {get;set;} = [];
    public string EffectiveSpeechModel => UseCustomSpeechModel ? SpeechModel : SpeechProfiles.ModelFor(Quality);
    public string Theme { get; set; } = "Dark";
    public ProcessingDevice ProcessingDevice { get; set; } = ProcessingDevice.Automatic;
    /// <summary>Whisper recognition threads. Zero selects a safe automatic value.</summary>
    public int CpuThreads { get; set; }
    /// <summary>Fewer decoder candidates and temperature retries: faster, slightly less forgiving on hard audio.</summary>
    public bool FastDecoding { get; set; } = true;
    public int ParakeetThreads {get;set;}=4;
    public int QuietParakeetThreads {get;set;}=2;
    public int SpokenActionTimeoutSeconds {get;set;}=30;
    /// <summary>Push-to-talk recordings shorter than this are discarded. Zero disables the guard.</summary>
    public int MinHoldMs { get; set; }
    public string? MicrophoneId { get; set; }
    public Hotkey PlainHotkey { get; set; } = new(6, 32);
    public Hotkey PushToTalkHotkey { get; set; } = new(3, 32);
    public Hotkey EditHotkey { get; set; } = new(6, 69);
    public ClipboardMode Clipboard { get; set; } = ClipboardMode.Preserve;
    public bool StoreHistory { get; set; }
    public bool DuckAudio { get; set; }
    public string Sounds { get; set; } = "Off";
    /// <summary>Opt-in: expand snippet triggers while typing in other applications.</summary>
    public bool ExpandTypedSnippets { get; set; }
    public bool KeepSpeechLoaded { get; set; } = true;
    public bool KeepEnhancementLoaded { get; set; } = true;
    /// <summary>When idle AI models are unloaded. Two minutes is the default.</summary>
    public ModelUnloadPolicy ModelUnload { get; set; } = ModelUnloadPolicy.AfterTwoMinutes;
    public TimeSpan? ModelUnloadDelay => ModelUnload switch
    {
        ModelUnloadPolicy.Immediate => TimeSpan.Zero,
        ModelUnloadPolicy.AfterOneMinute => TimeSpan.FromMinutes(1),
        ModelUnloadPolicy.AfterTwoMinutes => TimeSpan.FromMinutes(2),
        ModelUnloadPolicy.AfterFiveMinutes => TimeSpan.FromMinutes(5),
        ModelUnloadPolicy.AfterFifteenMinutes => TimeSpan.FromMinutes(15),
        _ => null
    };
    // Klang is designed to wait quietly in the tray so its global shortcut is
    // always available. People can turn this off in General settings.
    public bool LaunchAtLogin { get; set; } = true;
    public bool AutomaticUpdates { get; set; } = true;
    /// <summary>Check GitHub Releases whenever the app starts (on by default since the updater).</summary>
    public bool GithubUpdateChecks {get;set;}=true;
    /// <summary>Show the install prompt when a newer release is found.</summary>
    public bool NotifyUpdates {get;set;}=true;
    /// <summary>The version the user postponed; it is not prompted again.</summary>
    public string SkippedUpdateVersion {get;set;}="";
    /// <summary>Appends one space after dictated text so the next sentence starts cleanly. Off by default (Handy's default).</summary>
    public bool AppendTrailingSpace { get; set; }
    /// <summary>Shares only the dictation state and model name with Discord. On by default.</summary>
    public bool DiscordRichPresence { get; set; } = true;
    public string ReleaseChannel {get;set;}="stable";
    /// <summary>Optional output folder for batch transcripts; empty writes beside each source.</summary>
    public string FileOutputFolder { get; set; } = "";
    public bool DebugLogging { get; set; }
    /// <summary>Shows per-dictation timing and metric markers in the Home feed.</summary>
    public bool ShowDebugMetrics { get; set; }
    /// <summary>Reveals the hidden developer dashboard in About.</summary>
    public bool DevMode { get; set; }
    public double OverlayLeft { get; set; } = -1;
    public double OverlayTop { get; set; } = -1;
    public int? OverlayPixelLeft {get;set;}
    public int? OverlayPixelTop {get;set;}
    /// <summary>True only after the pill was dragged in the new floating mode; older pixel values are ignored.</summary>
    public bool OverlayPositionCustom {get;set;}
    /// <summary>Preferred snap zone of the floating pill when no custom drag position is set.</summary>
    public OverlaySnapPosition OverlaySnapPosition { get; set; } = OverlaySnapPosition.BottomCenter;
    public List<string> CustomWords { get; set; } = ["Klang", "SilasNet"];
    /// <summary>Names imported by the user from txt/csv/vcf. Kept entirely local.</summary>
    public List<string> ImportedNames { get; set; } = [];
    [System.Text.Json.Serialization.JsonIgnore]
    public IEnumerable<string> PromptVocabulary => CustomWords.Concat(ImportedNames);
    /// <summary>Built-in Vibe Coding and tech vocabulary for post-processing and the Whisper prompt.</summary>
    public bool TechVocabulary { get; set; } = true;
    /// <summary>Curated German business and public-authority vocabulary (prompt and post-processing).</summary>
    public bool BusinessVocabulary { get; set; } = true;
    public List<VocabularyImport> VocabularyImports {get;set;}=[];
    [System.Text.Json.Serialization.JsonIgnore]
    public IEnumerable<string> PreferredSpellings=>CustomWords.Concat(ImportedNames).Except(VocabularyImports.SelectMany(x=>x.HintWords),StringComparer.OrdinalIgnoreCase);
    public List<Snippet> Snippets { get; set; } = [];
    /// <summary>Spoken triggers expanded after transcription. Disabled templates ship by default.</summary>
    public List<VoiceSnippet> VoiceSnippets { get; set; } = VoiceSnippet.Defaults();
    public List<ApplicationProfile> Profiles { get; set; } = [];
    public ApplicationProfile ProfileFor(string executable)
    {
        var saved = Profiles.FirstOrDefault(p => p.Executable.Equals(executable, StringComparison.OrdinalIgnoreCase));
        if (saved is not null) return saved;
        // Roblox and similar game overlays expose no Windows text provider. They can only
        // receive a paste, so use the explicit compatibility path instead of reporting a
        // false insertion failure after the clipboard shortcut was delivered. Terminals are
        // the same case: Windows Terminal exposes its buffer as a read-only Text control,
        // never as an editable field, but it accepts a paste (Shift+Insert).
        var strategy = executable.ToLowerInvariant() switch
        {
            "robloxplayerbeta.exe" or "windowsterminal.exe" or "wt.exe" or "conhost.exe" or "openconsole.exe" or "cmd.exe" or "powershell.exe" or "pwsh.exe" => InsertionStrategy.Compatibility,
            _ => InsertionStrategy.Automatic
        };
        return new(executable, strategy, false, executable.ToLowerInvariant() switch
        {
            "outlook.exe" => "Format as a clear email, retaining the original language. Do not invent a subject or signature.",
            "discord.exe" => "Keep a natural, casual conversational message. Avoid formal sign-offs.",
            "teams.exe" or "ms-teams.exe" => "Use professional but conversational workplace language.",
            "code.exe" or "idea64.exe" or "rider64.exe" => "Preserve programming identifiers, technical terminology and code exactly.",
            "windowsterminal.exe" or "cmd.exe" or "powershell.exe" or "pwsh.exe" => "Return the original input unchanged. Do not generate or modify commands.",
            "robloxplayerbeta.exe" => "Keep chat messages short and natural. Do not add formal sign-offs.",
            _ => "Preserve the user's intent and language."
        });
    }
    /// <summary>
    /// Restores only the fields that make <see cref="Validate"/> throw, keeping personal
    /// lists and onboarding. Used when a settings file is readable but contains bad values.
    /// </summary>
    public void Repair()
    {
        static bool Valid(Hotkey? hotkey) => hotkey is not null && !((hotkey.Modifiers == 0 && hotkey.Key != 20) || hotkey.Key < 8 || hotkey.Key > 254);
        static Hotkey Pick(Hotkey? current, Hotkey preferred, HashSet<Hotkey> used)
        {
            if (Valid(current) && used.Add(current!)) return current!;
            foreach (var candidate in new[] { preferred, new Hotkey(6, 32), new Hotkey(3, 32), new Hotkey(6, 69), new Hotkey(7, 32), new Hotkey(1, 32), new Hotkey(4, 32) })
                if (Valid(candidate) && used.Add(candidate)) return candidate;
            return preferred;
        }
        if (Language is null || !Languages.All.ContainsKey(Language)) Language = "de";
        if (Theme is not ("System" or "Light" or "Dark")) Theme = "Dark";
        if (!Enum.IsDefined(Clipboard)) Clipboard = ClipboardMode.Preserve;
        if (!Enum.IsDefined(ProcessingDevice)) ProcessingDevice = ProcessingDevice.Automatic;
        if (!Enum.IsDefined(Quality)) Quality = SpeechQuality.Balanced;
        if (!Enum.IsDefined(OutputCasing)) OutputCasing = OutputCasing.Normal;
        HistoryRetentionDays = Math.Clamp(HistoryRetentionDays, 0, 3650);
        if (!double.IsFinite(OverlayLeft)) OverlayLeft = -1;
        if (!double.IsFinite(OverlayTop)) OverlayTop = -1;
        CustomWords ??= new List<string> { "Klang", "SilasNet" };
        VocabularyCorrections ??= [];
        Snippets ??= [];
        Profiles ??= [];
        var used = new HashSet<Hotkey>();
        PlainHotkey = Pick(PlainHotkey, new Hotkey(6, 32), used);
        PushToTalkHotkey = Pick(PushToTalkHotkey, new Hotkey(3, 32), used);
        EditHotkey = Pick(EditHotkey, new Hotkey(6, 69), used);
    }

    public void Validate()
    {
        SeasonalTuning ??= new();
        foreach (var key in SeasonalTuning.Keys.ToArray())
        {
            var value = SeasonalTuning[key];
            if (SeasonalAppearance.FromKey(key) is null || value is null) { SeasonalTuning.Remove(key); continue; }
            value.Size = Math.Clamp(value.Size, 8, 96);
            value.OffsetX = Math.Clamp(value.OffsetX, -64, 64);
            value.OffsetY = Math.Clamp(value.OffsetY, -64, 64);
        }

        if (Language is null||!Languages.All.ContainsKey(Language)) throw new InvalidDataException("Choose a supported language.");
        VocabularyImports??=[];
        VocabularyImports=VocabularyImports.Where(x=>x is not null&&x.AddedWords is not null&&x.HintWords is not null&&!string.IsNullOrWhiteSpace(x.Id)&&!string.IsNullOrWhiteSpace(x.PackId)).ToList();
        if(PlainHotkey is null||PushToTalkHotkey is null||EditHotkey is null||CustomWords is null||VocabularyCorrections is null||Snippets is null||Profiles is null)throw new InvalidDataException("Settings contain missing values.");
        ImportedNames ??= [];
        ImportedNames = ImportedNames.Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        VoiceSnippets ??= [];
        foreach (var snippet in VoiceSnippets)
        {
            if (snippet is null) continue;
            snippet.TriggerPhrase = (snippet.TriggerPhrase ?? "").Trim();
            snippet.ReplacementText ??= "";
            if (string.IsNullOrWhiteSpace(snippet.Id)) snippet.Id = Guid.NewGuid().ToString("N");
        }
        VoiceSnippets.RemoveAll(snippet => snippet is null || string.IsNullOrWhiteSpace(snippet.TriggerPhrase));
        if(!Enum.IsDefined(Clipboard)||!Enum.IsDefined(ProcessingDevice)||Theme is not ("System" or "Light" or "Dark"))throw new InvalidDataException("Invalid app preferences.");
        if(!Enum.IsDefined(SpeechProvider))SpeechProvider=TranscriptionProviderKind.Local;
        if(string.IsNullOrWhiteSpace(GroqModel)||GroqModel.Length>80)GroqModel="whisper-large-v3-turbo";
        if(!Enum.IsDefined(ModelUnload))ModelUnload=ModelUnloadPolicy.AfterTwoMinutes;
        // Keep hand-edited files safe instead of rejecting them for a value the UI can clamp.
        CpuThreads = Math.Clamp(CpuThreads, 0, Math.Max(1, Environment.ProcessorCount));
        ParakeetThreads=Math.Clamp(ParakeetThreads,1,Math.Min(8,Environment.ProcessorCount));
        QuietParakeetThreads=Math.Clamp(QuietParakeetThreads,1,Math.Min(2,ParakeetThreads));
        SpokenActionTimeoutSeconds=Math.Clamp(SpokenActionTimeoutSeconds,5,60);
        MinHoldMs = Math.Clamp(MinHoldMs, 0, 2000);
        LocalGrammarTimeoutSeconds=Math.Clamp(LocalGrammarTimeoutSeconds,1,30);
        CliCommand=(CliCommand??"").Trim();
        if(CliCommand.Length==0||CliCommand.Length>260)CliCommand="claude";
        CliArguments=CliArguments??"";
        if(CliArguments.Length>2000)CliArguments=CliArguments[..2000];
        CliTimeoutSeconds=Math.Clamp(CliTimeoutSeconds,5,300);
        TypingWordsPerMinute=Math.Clamp(TypingWordsPerMinute,10,300);
        ApplicationCategories=(ApplicationCategories??[]).Where(x=>x.Key.Length is >0 and <=128&&InsightsMetrics.Categories.Contains(x.Value)).Take(512).GroupBy(x=>x.Key,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.Last().Value,StringComparer.OrdinalIgnoreCase);
        if(string.IsNullOrWhiteSpace(LocalGrammarModel)||LocalGrammarModel.Length>120)LocalGrammarModel="qwen3.5:4b";
        SkippedUpdateVersion=(SkippedUpdateVersion??"").Trim();
        if(SkippedUpdateVersion.Length>64)SkippedUpdateVersion="";
        if(Sounds is not ("Off" or "Minimal" or "Standard"))Sounds="Off";
        if(!double.IsFinite(OverlayLeft)||!double.IsFinite(OverlayTop))throw new InvalidDataException("Invalid overlay position.");
        if(!Enum.IsDefined(OverlaySnapPosition))OverlaySnapPosition=OverlaySnapPosition.BottomCenter;
        if(!Enum.IsDefined(Quality)||!Enum.IsDefined(OutputCasing))throw new InvalidDataException("Invalid transcription preferences.");
        if(HistoryRetentionDays is <0 or >3650)throw new InvalidDataException("Choose a history retention period between 0 and 3650 days.");
        if (new[] { PlainHotkey, PushToTalkHotkey, EditHotkey }.Distinct().Count() != 3) throw new InvalidDataException("Each action needs a different shortcut.");
        if (new[] { PlainHotkey, PushToTalkHotkey, EditHotkey }.Any(h => (h.Modifiers == 0 && h.Key != 20) || h.Key < 8 || h.Key > 254)) throw new InvalidDataException("Shortcuts need a modifier and a valid key.");
    }

    /// <summary>
    /// Restores every preference to its default while keeping personal content (dictionary,
    /// names, snippets, voice snippets, app profiles, categories and seasonal tuning).
    /// Credentials live outside this object and are not touched.
    /// </summary>
    public void ResetPreferences()
    {
        var onboarded = Onboarded;
        var schema = SchemaVersion;
        var words = CustomWords; var names = ImportedNames; var corrections = VocabularyCorrections; var imports = VocabularyImports;
        var snippets = Snippets; var voice = VoiceSnippets; var profiles = Profiles; var categories = ApplicationCategories; var tuning = SeasonalTuning;
        var defaults = new AppSettings();
        Language = defaults.Language; SpeechModel = defaults.SpeechModel; SpeechProvider = defaults.SpeechProvider; GroqModel = defaults.GroqModel;
        Quality = defaults.Quality; AutoQuality = defaults.AutoQuality; UseCustomSpeechModel = defaults.UseCustomSpeechModel;
        OutputCasing = defaults.OutputCasing; AutomaticPunctuation = defaults.AutomaticPunctuation; SpokenPunctuation = defaults.SpokenPunctuation;
        CorrectObviousMistakes = defaults.CorrectObviousMistakes; SpokenInstructions = defaults.SpokenInstructions; ShowSuccessConfirmation = defaults.ShowSuccessConfirmation;
        ShowLiveTextInPill = defaults.ShowLiveTextInPill; UseLiveTextAsFinal = defaults.UseLiveTextAsFinal; SelectionActions = defaults.SelectionActions; DiarizeDictations = defaults.DiarizeDictations; DiarizeFileExports = defaults.DiarizeFileExports; RemoveFillers = defaults.RemoveFillers;
        BirthdayMonth = defaults.BirthdayMonth; BirthdayDay = defaults.BirthdayDay; SeasonalPreview = defaults.SeasonalPreview; SeasonalEffects = defaults.SeasonalEffects; ShowHoverQuickSettings = defaults.ShowHoverQuickSettings;
        QuietMode = defaults.QuietMode; TypingWordsPerMinute = defaults.TypingWordsPerMinute; AppAwareFormatting = defaults.AppAwareFormatting; HistoryRetentionDays = defaults.HistoryRetentionDays;
        Theme = defaults.Theme; ProcessingDevice = defaults.ProcessingDevice; CpuThreads = defaults.CpuThreads; FastDecoding = defaults.FastDecoding; ParakeetThreads = defaults.ParakeetThreads;
        QuietParakeetThreads = defaults.QuietParakeetThreads; SpokenActionTimeoutSeconds = defaults.SpokenActionTimeoutSeconds; MinHoldMs = defaults.MinHoldMs;
        MicrophoneId = defaults.MicrophoneId; PlainHotkey = defaults.PlainHotkey; PushToTalkHotkey = defaults.PushToTalkHotkey; EditHotkey = defaults.EditHotkey;
        Clipboard = defaults.Clipboard; StoreHistory = defaults.StoreHistory; DuckAudio = defaults.DuckAudio; Sounds = defaults.Sounds; ExpandTypedSnippets = defaults.ExpandTypedSnippets;
        KeepSpeechLoaded = defaults.KeepSpeechLoaded; KeepEnhancementLoaded = defaults.KeepEnhancementLoaded; ModelUnload = defaults.ModelUnload;
        LaunchAtLogin = defaults.LaunchAtLogin; GithubUpdateChecks = defaults.GithubUpdateChecks; NotifyUpdates = defaults.NotifyUpdates; SkippedUpdateVersion = defaults.SkippedUpdateVersion; AppendTrailingSpace = defaults.AppendTrailingSpace; DiscordRichPresence = defaults.DiscordRichPresence;
        ReleaseChannel = defaults.ReleaseChannel; FileOutputFolder = defaults.FileOutputFolder; DebugLogging = defaults.DebugLogging; ShowDebugMetrics = defaults.ShowDebugMetrics; DevMode = defaults.DevMode;
        OverlayLeft = defaults.OverlayLeft; OverlayTop = defaults.OverlayTop; OverlayPixelLeft = defaults.OverlayPixelLeft; OverlayPixelTop = defaults.OverlayPixelTop;
        OverlayPositionCustom = defaults.OverlayPositionCustom; OverlaySnapPosition = defaults.OverlaySnapPosition;
        LocalGrammarModel = defaults.LocalGrammarModel; LocalGrammarTimeoutSeconds = defaults.LocalGrammarTimeoutSeconds;
        CloudTimeoutFallback = defaults.CloudTimeoutFallback; SmartCleanup = defaults.SmartCleanup;
        CliEnhancementEnabled = defaults.CliEnhancementEnabled; CliCommand = defaults.CliCommand; CliArguments = defaults.CliArguments;
        CliPromptViaStdin = defaults.CliPromptViaStdin; CliTimeoutSeconds = defaults.CliTimeoutSeconds;
        TechVocabulary = defaults.TechVocabulary; BusinessVocabulary = defaults.BusinessVocabulary;
        CustomWords = words; ImportedNames = names; VocabularyCorrections = corrections; VocabularyImports = imports;
        Snippets = snippets; VoiceSnippets = voice; Profiles = profiles; ApplicationCategories = categories; SeasonalTuning = tuning;
        Onboarded = onboarded; SchemaVersion = schema;
        Validate();
    }
}
public sealed record ApplicationProfile(string Executable, InsertionStrategy Strategy, bool PressEnter, string Instruction);
public sealed record Snippet(string Name, string Trigger, string Content);

/// <summary>A spoken trigger phrase and the exact text block it expands to.</summary>
public sealed class VoiceSnippet
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string TriggerPhrase { get; set; } = "";
    public string ReplacementText { get; set; } = "";
    public bool IsEnabled { get; set; }
    public bool CaseSensitive { get; set; }
    /// <summary>Disabled templates so the feature is discoverable on first start.</summary>
    public static List<VoiceSnippet> Defaults() =>
    [
        new() { Id = "example-address", TriggerPhrase = "meine Adresse", ReplacementText = "Max Mustermann\nMusterstraße 1\n12345 Musterstadt" },
        new() { Id = "example-appointment", TriggerPhrase = "Terminlink", ReplacementText = "https://example.com/termin" },
        new() { Id = "example-signature", TriggerPhrase = "meine Signatur", ReplacementText = "Viele Grüße\nMax Mustermann" }
    ];
}
public sealed record VocabularyCorrection(string Heard,string Intended);
public sealed record TranscriptSegment(TimeSpan Start, TimeSpan End, string Text, string Speaker = "");
public sealed record TranscriptionResult(string Text, string Language, TimeSpan Duration, IReadOnlyList<TranscriptSegment> Segments)
{
    /// <summary>Average token probability reported by engines that expose it (Whisper).</summary>
    public double? Confidence { get; init; }
}
public sealed record TranscriptionEngineCapabilities(bool SupportsStreaming, bool SupportsBatch, bool SupportsCancellation, IReadOnlyCollection<string> Languages, string Runtime);
public sealed record HistoryEntry(long Id, DateTimeOffset Timestamp, string Original, string Enhanced, double Duration, string Language, string Application, string Model)
{
    /// <summary>Confirmed dictation only. Entire start-to-verified-insertion interval, including overlapping processing once.</summary>
    public double? ElapsedSeconds {get;init;}
    public double? ProcessingSeconds {get;init;}
    public double? RecognitionSeconds {get;init;}
    public double? InsertionSeconds {get;init;}
    public string? DeliveryId {get;init;}
    /// <summary>Speaker-labelled turns kept separately from the inserted text.</summary>
    public IReadOnlyList<TranscriptSegment> Segments {get;init;}=[];
    /// <summary>Mean token confidence of the engine, when it reported one.</summary>
    public double? Confidence {get;init;}
    /// <summary>Stop-hotkey to finished text, in seconds, for the Debug Mode line.</summary>
    public double? LatencySeconds {get;init;}
    public string Text => string.IsNullOrWhiteSpace(Enhanced) ? Original : Enhanced;
    public int WordCount => InsightsMetrics.WordCount(Text);
    public override string ToString() => $"{Timestamp.LocalDateTime:g}  ·  {Application}\n{Text}";
}
public sealed record ModelFile(string Path, string Url, string Sha256, long Bytes);
public sealed record ModelDefinition(string Id, string Name, string Engine, string Url, string Sha256, long Bytes, string Hardware, string License)
{
    /// <summary>A model made of several files is stored in a directory named after its Id.</summary>
    public IReadOnlyList<ModelFile> Files { get; init; } = [];
    public bool IsBundle => Files.Count != 0;
    public long TotalBytes => IsBundle ? Files.Sum(file => file.Bytes) : Bytes;
    /// <summary>Measured speed class for the catalog badge: Fast, Balanced or Accurate.</summary>
    public string Speed { get; init; } = "Balanced";
    /// <summary>Never leak the record structure into a UI control.</summary>
    public override string ToString() => Name;
}
public sealed record DownloadProgress(long Received, long Total, string Stage)
{
    public double Percent => Total > 0 ? Received * 100d / Total : 0;
}
public interface ITranscriptionEngine : IDisposable
{
    Task<TranscriptionResult> TranscribeAsync(string waveFile, string modelPath, string language, string prompt, bool keepLoaded, CancellationToken cancellationToken);
    Task WarmAsync(string modelPath, CancellationToken cancellationToken) => Task.CompletedTask;
    /// <summary>Optional backend selection for engines that support it.</summary>
    void ConfigureBackend(ProcessingDevice device, int cpuThreads = 0, bool fastDecoding = false) { }
    Task UnloadAsync(CancellationToken cancellationToken) { Dispose(); return Task.CompletedTask; }
    TranscriptionEngineCapabilities Capabilities => new(false, true, true, Languages.All.Keys.ToArray(), "Unknown");
}
public interface IEnhancementEngine : IDisposable
{
    Task<string> EnhanceAsync(string text, string instruction, string modelPath, bool keepLoaded, CancellationToken cancellationToken);
    /// <summary>Loads the writing model ahead of the first request.</summary>
    Task WarmAsync(string modelPath, CancellationToken cancellationToken) => Task.CompletedTask;
    /// <summary>Releases a loaded writing model without disposing the engine.</summary>
    Task UnloadAsync(CancellationToken cancellationToken);
}
public interface IAudioCaptureService : IDisposable
{
    event Action<float>? Level;
    event Action<string>? Faulted;
    void Start(string path, CaptureMode mode, string? microphoneId);
    Task StopAsync();
}
public interface IModelManager
{
    IReadOnlyList<ModelDefinition> Catalog { get; }
    string PathFor(ModelDefinition model);
    bool IsInstalled(ModelDefinition model);
    Task DownloadAsync(ModelDefinition model, IProgress<DownloadProgress>? progress, CancellationToken token);
}
public static class Languages
{
    public static readonly IReadOnlyDictionary<string, string> All = new Dictionary<string, string>
    {
        ["auto"]="Automatic", ["en"]="English", ["de"]="German", ["gsw"]="Schweizerdeutsch (Dialekt)", ["fr"]="French", ["es"]="Spanish", ["it"]="Italian", ["pt"]="Portuguese", ["nl"]="Dutch", ["pl"]="Polish", ["ja"]="Japanese", ["zh"]="Chinese", ["ko"]="Korean", ["uk"]="Ukrainian", ["ru"]="Russian", ["ar"]="Arabic", ["hi"]="Hindi", ["tr"]="Turkish", ["sv"]="Swedish", ["da"]="Danish", ["no"]="Norwegian", ["fi"]="Finnish", ["cs"]="Czech", ["el"]="Greek", ["he"]="Hebrew", ["hu"]="Hungarian", ["ro"]="Romanian", ["vi"]="Vietnamese", ["id"]="Indonesian", ["th"]="Thai", ["ca"]="Catalan", ["sk"]="Slovak", ["bg"]="Bulgarian", ["hr"]="Croatian", ["sr"]="Serbian", ["sl"]="Slovenian", ["et"]="Estonian", ["lv"]="Latvian", ["lt"]="Lithuanian", ["fa"]="Persian", ["ur"]="Urdu", ["bn"]="Bengali", ["ta"]="Tamil", ["te"]="Telugu", ["ml"]="Malayalam", ["mr"]="Marathi", ["gu"]="Gujarati", ["kn"]="Kannada", ["pa"]="Punjabi", ["sw"]="Swahili", ["af"]="Afrikaans", ["is"]="Icelandic", ["cy"]="Welsh", ["ga"]="Irish", ["mt"]="Maltese", ["eu"]="Basque", ["gl"]="Galician", ["sq"]="Albanian", ["mk"]="Macedonian", ["bs"]="Bosnian", ["hy"]="Armenian", ["ka"]="Georgian", ["az"]="Azerbaijani", ["kk"]="Kazakh", ["uz"]="Uzbek", ["ne"]="Nepali", ["si"]="Sinhala", ["km"]="Khmer", ["lo"]="Lao", ["my"]="Myanmar", ["ms"]="Malay", ["tl"]="Tagalog", ["mn"]="Mongolian", ["bo"]="Tibetan", ["la"]="Latin", ["yi"]="Yiddish", ["sa"]="Sanskrit", ["ps"]="Pashto", ["tg"]="Tajik", ["tk"]="Turkmen", ["tt"]="Tatar", ["ba"]="Bashkir", ["be"]="Belarusian", ["br"]="Breton", ["fo"]="Faroese", ["lb"]="Luxembourgish", ["nn"]="Nynorsk", ["oc"]="Occitan", ["sd"]="Sindhi", ["am"]="Amharic", ["as"]="Assamese", ["ha"]="Hausa", ["jw"]="Javanese", ["su"]="Sundanese", ["mg"]="Malagasy", ["mi"]="Maori", ["sn"]="Shona", ["so"]="Somali", ["yo"]="Yoruba", ["ht"]="Haitian Creole", ["ln"]="Lingala", ["haw"]="Hawaiian", ["yue"]="Cantonese"
    };
    public static bool IsSwissGerman(string? code)=>string.Equals(code,"gsw",StringComparison.OrdinalIgnoreCase);
    /// <summary>Whisper has no gsw code: understand the dialect as German and answer in Standard German.</summary>
    public static string SpeechCode(string? code)=>IsSwissGerman(code)?"de":string.IsNullOrWhiteSpace(code)?"auto":code;
}
public static class TextProcessing
{
    public static string Clean(string text)
    {
        text = text.Replace("\r\n", "\n").Trim();
        text = Regex.Replace(text, @"\[(?:BLANK_AUDIO|SILENCE|Music)\]", "", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"[ \t]+", " ");
        text = Regex.Replace(text, @" +([,.;!?])", "$1");
        text = Regex.Replace(text, @" +\n", "\n");
        return Regex.Replace(text, @"\n{3,}", "\n\n").Trim();
    }
    /// <summary>
    /// Joins two ASR fragments. A capital after a comma is a chunk artifact, so it is
    /// lowered; after a sentence end the capital stays.
    /// </summary>
    public static string JoinContinuation(string? left,string? right)
    {
        var first=(left??"").Trim(); var second=(right??"").Trim();
        if(first.Length==0)return second;
        if(second.Length==0)return first;
        if(first[^1] is ',' or ';' or ':' or '–' or '-') second=char.ToLowerInvariant(second[0])+second[1..];
        return first+" "+second;
    }
    public static string Expand(string text, IEnumerable<Snippet> snippets, DateTime now, Func<string> clipboard)
    {
        var snippet = snippets.FirstOrDefault(s => s.Trigger.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Any(t => t.Equals(text.Trim().TrimEnd('.', '!', '?'), StringComparison.OrdinalIgnoreCase)));
        return snippet is null ? text : ExpandSnippet(snippet, now, clipboard);
    }
    /// <summary>Expands one matched snippet without re-matching its trigger.</summary>
    public static string ExpandSnippet(Snippet snippet, DateTime now, Func<string> clipboard)
    {
        var content = snippet.Content ?? "";
        return content.Replace("{date}", now.ToShortDateString()).Replace("{time}", now.ToShortTimeString()).Replace("{clipboard}", content.Contains("{clipboard}") ? clipboard() : "");
    }
    public static string Subtitle(IEnumerable<TranscriptSegment> segments, bool vtt)
    {
        var lines = segments.Select((s, i) => $"{i + 1}\n{Stamp(s.Start, vtt)} --> {Stamp(s.End, vtt)}\n{s.Text.Trim()}\n");
        return (vtt ? "WEBVTT\n\n" : "") + string.Join("\n", lines);
    }
    private static string Stamp(TimeSpan t, bool vtt) => $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}{(vtt ? '.' : ',')}{t.Milliseconds:000}";
}

