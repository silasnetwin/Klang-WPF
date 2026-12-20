using System.Runtime.InteropServices;
using NAudio.Wave;
using Klang.Core;

namespace Klang.Transcription;

/// <summary>Direct binding to NVIDIA NeMo-Speech.cpp's stable ASR C ABI for Parakeet TDT.</summary>
public sealed class ParakeetEngine : ITranscriptionEngine
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private IntPtr recognizer;
    private string? loadedPath;
    private IReadOnlyList<string> hotwords = [];
    public int CpuThreads {get;set;}=4;
    public int EffectiveCpuThreads {get;private set;}=4;
    private void ApplyThreadLimit()
    {
        var requested=Math.Clamp(CpuThreads,1,Math.Min(8,Environment.ProcessorCount));
        try{EffectiveCpuThreads=ThreadControl.Set(requested);if(EffectiveCpuThreads!=requested)throw new InvalidOperationException("Parakeet rejected the CPU thread limit.");}
        catch(EntryPointNotFoundException) when(requested==4){EffectiveCpuThreads=4;}
        catch(EntryPointNotFoundException error){throw new InvalidOperationException("Update the paired Parakeet native runtime to use CPU thread limits.",error);}
    }
    private static class ThreadControl
    {
        [DllImport("nemo_speech_asr",CallingConvention=CallingConvention.Cdecl,EntryPoint="klang_parakeet_set_threads")]
        internal static extern int Set(int count);
    }
    /// <summary>Keep the decoder's own casing and punctuation. False is used only for regression diagnostics.</summary>
    public bool PreserveDecoderFormatting {get;init;} = true;
    private static readonly string[] LanguageCodes = ["auto", "en", "bg", "cs", "da", "de", "el", "es", "et", "fi", "fr", "hr", "hu", "it", "lt", "lv", "mt", "nl", "pl", "pt", "ro", "ru", "sk", "sl", "sv", "uk"];
    /// <summary>True for the 25 European languages (and automatic); Swiss German is not one of them.</summary>
    public static bool SupportsLanguage(string? code) => !string.IsNullOrWhiteSpace(code) && LanguageCodes.Contains(code, StringComparer.OrdinalIgnoreCase);
    public TranscriptionEngineCapabilities Capabilities => new(false, true, false, LanguageCodes, "NVIDIA NeMo-Speech.cpp v0.1.0");

    /// <summary>
    /// Supplies user terms as one native speech-context request. NeMo-Speech.cpp's TDT
    /// head currently logs that it ignores speech contexts without a Flashlight decoder,
    /// so callers must not claim that these words improve Parakeet accuracy.
    /// </summary>
    public void ConfigureHotwords(IEnumerable<string?>? words) => hotwords = NormalizeHotwords(words);
    internal static IReadOnlyList<string> NormalizeHotwords(IEnumerable<string?>? words) =>
        (words ?? []).Select(x => x?.Trim()).Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!).Distinct(StringComparer.OrdinalIgnoreCase).Take(64).ToArray();

    public async Task WarmAsync(string modelPath, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try { await Task.Run(() => {ApplyThreadLimit();Load(modelPath);}, cancellationToken); }
        finally { gate.Release(); }
    }

    public async Task<TranscriptionResult> TranscribeAsync(string waveFile, string modelPath, string language, string prompt, bool keepLoaded, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            return await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();ApplyThreadLimit();Load(modelPath);
                var samples = Read16kMonoWave(waveFile, cancellationToken);
                var options = Native.DefaultOptions();
                // The native default is false and actively lowercases/strips self-punctuating TDT output.
                // Keeping decoder formatting requires no additional model or editing inference.
                options.Punctuation = PreserveDecoderFormatting;
                options.LanguageCode = language == "auto" ? IntPtr.Zero : Marshal.StringToCoTaskMemUTF8(language);
                using var speechContext = Native.SpeechContextMemory.Create(hotwords);
                if (speechContext.Pointer != IntPtr.Zero)
                {
                    options.Contexts = speechContext.Pointer;
                    options.ContextCount = (UIntPtr)1;
                }
                try
                {
                    var status = Native.Recognize(recognizer, ref options, samples, (UIntPtr)(uint)samples.Length, 16_000, out var result);
                    try
                    {
                        Ensure(status); cancellationToken.ThrowIfCancellationRequested();
                        var text = Native.Utf8(Native.ResultTranscript(result, UIntPtr.Zero)) ?? "";
                        var words = new List<TranscriptSegment>();
                        var count = Native.ResultWordCount(result, UIntPtr.Zero).ToUInt64();
                        for (ulong index = 0; index < count; index++)
                        {
                            var word = Native.Utf8(Native.ResultWordText(result, UIntPtr.Zero, (UIntPtr)index));
                            if (!string.IsNullOrWhiteSpace(word)) words.Add(new(TimeSpan.FromMilliseconds(Native.ResultWordStart(result, UIntPtr.Zero, (UIntPtr)index)), TimeSpan.FromMilliseconds(Native.ResultWordEnd(result, UIntPtr.Zero, (UIntPtr)index)), word));
                        }
                        var segments = words.Count == 0 ? (string.IsNullOrWhiteSpace(text) ? [] : [new TranscriptSegment(TimeSpan.Zero, TimeSpan.FromSeconds(samples.Length / 16_000d), TextProcessing.Clean(text))]) : words;
                        // A requested language is not detection evidence. This pinned
                        // non-prompted TDT model normally supplies no language IDs.
                        var detected = DetectedLanguage(result) ?? "auto";
                        return new TranscriptionResult(TextProcessing.Clean(text), detected, TimeSpan.FromSeconds(samples.Length / 16_000d), segments);
                    }
                    finally { if (result != IntPtr.Zero) Native.DestroyResult(result); }
                }
                finally { if (options.LanguageCode != IntPtr.Zero) Marshal.FreeCoTaskMem(options.LanguageCode); }
            }, CancellationToken.None);
        }
        finally { if (!keepLoaded) Unload(); gate.Release(); }
    }

    private void Load(string modelPath)
    {
        if (recognizer != IntPtr.Zero && loadedPath == modelPath) return;
        Unload();
        var modelPathPointer = Marshal.StringToCoTaskMemUTF8(modelPath);
        try
        {
            var model = new Native.ModelConfig { Size = (UIntPtr)Marshal.SizeOf<Native.ModelConfig>(), Path = modelPathPointer };
            var backend = new Native.BackendConfig { Size = (UIntPtr)Marshal.SizeOf<Native.BackendConfig>(), Gpu = -1 };
            using var modelMemory = new Native.StructMemory<Native.ModelConfig>(model);
            using var backendMemory = new Native.StructMemory<Native.BackendConfig>(backend);
            var config = new Native.RecognizerConfig { Size = (UIntPtr)Marshal.SizeOf<Native.RecognizerConfig>(), Backend = backendMemory.Pointer, Model = modelMemory.Pointer };
            Ensure(Native.Create(ref config, out recognizer));
            loadedPath = modelPath;
        }
        finally { Marshal.FreeCoTaskMem(modelPathPointer); }
    }
    private static string? DetectedLanguage(IntPtr result)
    {
        var count = Native.ResultLanguageCount(result, UIntPtr.Zero).ToUInt64();
        for (ulong index = 0; index < count; index++)
        {
            var code = Native.Utf8(Native.ResultLanguageCode(result, UIntPtr.Zero, (UIntPtr)index));
            if (!string.IsNullOrWhiteSpace(code)) return code;
        }
        return null;
    }
    private void Unload() { if (recognizer != IntPtr.Zero) Native.Destroy(recognizer); recognizer = IntPtr.Zero; loadedPath = null; }
    public async Task UnloadAsync(CancellationToken cancellationToken) { await gate.WaitAsync(cancellationToken); try { Unload(); } finally { gate.Release(); } }
    private int disposed;
    public void Dispose()
    {
        // The router and the service container both own this engine.
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        Unload(); gate.Dispose();
    }
    private static void Ensure(int status) { if (status != 0) throw new InvalidOperationException(Native.Utf8(Native.LastError()) ?? "NeMo-Speech.cpp could not complete transcription."); }
    private static float[] Read16kMonoWave(string path, CancellationToken token)
    {
        using var reader = new AudioFileReader(path);
        if (reader.WaveFormat.SampleRate != 16_000 || reader.WaveFormat.Channels != 1) throw new InvalidDataException("Klang speech input must be a 16 kHz mono WAV file.");
        var samples=new float[checked((int)(reader.Length/sizeof(float)))];
        var offset=0;
        while(offset<samples.Length)
        {
            token.ThrowIfCancellationRequested();
            var read=reader.Read(samples,offset,Math.Min(16384,samples.Length-offset));
            if(read==0)break;
            offset+=read;
        }
        if(offset!=samples.Length)Array.Resize(ref samples,offset);
        return samples;
    }

    private static class Native
    {
        private const string Library = "nemo_speech_asr_c";
        [StructLayout(LayoutKind.Sequential)] internal struct BackendConfig { public UIntPtr Size; public int Gpu; }
        [StructLayout(LayoutKind.Sequential)] internal struct ModelConfig { public UIntPtr Size; public IntPtr Path; public IntPtr Name; }
        [StructLayout(LayoutKind.Sequential)] internal struct RecognizerConfig { public UIntPtr Size; public IntPtr Backend; public IntPtr Model; public IntPtr Streaming; public IntPtr Decoder; public IntPtr Vad; public IntPtr Endpointing; public IntPtr Postproc; public IntPtr Diar; public IntPtr Batching; }
        [StructLayout(LayoutKind.Sequential)] internal struct RecognitionOptions { public UIntPtr Size; public IntPtr RequestId; public IntPtr LanguageCode; [MarshalAs(UnmanagedType.I1)] public bool InterimResults; [MarshalAs(UnmanagedType.I1)] public bool WordTimes; [MarshalAs(UnmanagedType.I1)] public bool Punctuation; [MarshalAs(UnmanagedType.I1)] public bool Verbatim; [MarshalAs(UnmanagedType.I1)] public bool Profanity; public int StopHistory; public IntPtr Contexts; public UIntPtr ContextCount; public int Alternatives; [MarshalAs(UnmanagedType.I1)] public bool Diarization; public int MaxSpeakers; }
        [StructLayout(LayoutKind.Sequential)] internal struct SpeechContext { public UIntPtr Size; public IntPtr Phrases; public UIntPtr PhraseCount; public float Boost; }
        internal sealed class StructMemory<T> : IDisposable where T : struct { internal IntPtr Pointer { get; } = Marshal.AllocHGlobal(Marshal.SizeOf<T>()); internal StructMemory(T value) => Marshal.StructureToPtr(value, Pointer, false); public void Dispose() { Marshal.DestroyStructure<T>(Pointer); Marshal.FreeHGlobal(Pointer); } }
        /// <summary>Owns the native phrase array and every UTF-8 phrase for one request.</summary>
        internal sealed class SpeechContextMemory : IDisposable
        {
            private readonly List<IntPtr> phrases = [];
            private IntPtr phraseArray;
            private IntPtr pointer;
            internal IntPtr Pointer => pointer;
            private SpeechContextMemory(IReadOnlyList<string> words)
            {
                if (words.Count == 0) return;
                try
                {
                    phraseArray = Marshal.AllocHGlobal(IntPtr.Size * words.Count);
                    for (var index = 0; index < words.Count; index++)
                    {
                        var phrase = Marshal.StringToCoTaskMemUTF8(words[index]);
                        phrases.Add(phrase);
                        Marshal.WriteIntPtr(phraseArray, index * IntPtr.Size, phrase);
                    }
                    var context = new SpeechContext { Size = (UIntPtr)Marshal.SizeOf<SpeechContext>(), Phrases = phraseArray, PhraseCount = (UIntPtr)words.Count, Boost = 1.0f };
                    pointer = Marshal.AllocHGlobal(Marshal.SizeOf<SpeechContext>());
                    Marshal.StructureToPtr(context, pointer, false);
                }
                catch
                {
                    Dispose();
                    throw;
                }
            }
            internal static SpeechContextMemory Create(IReadOnlyList<string> words) => new(words);
            public void Dispose()
            {
                if (pointer != IntPtr.Zero) Marshal.FreeHGlobal(pointer);
                if (phraseArray != IntPtr.Zero) Marshal.FreeHGlobal(phraseArray);
                foreach (var phrase in phrases) Marshal.FreeCoTaskMem(phrase);
                pointer = IntPtr.Zero;
                phraseArray = IntPtr.Zero;
                phrases.Clear();
            }
        }
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "nemo_speech_asr_create")] internal static extern int Create(ref RecognizerConfig config, out IntPtr recognizer);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "nemo_speech_asr_destroy")] internal static extern void Destroy(IntPtr recognizer);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "nemo_speech_asr_recognition_options_default")] internal static extern RecognitionOptions DefaultOptions();
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "nemo_speech_asr_recognize_f32")] internal static extern int Recognize(IntPtr recognizer, ref RecognitionOptions options, float[] samples, UIntPtr sampleCount, int sampleRate, out IntPtr result);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "nemo_speech_asr_result_destroy")] internal static extern void DestroyResult(IntPtr result);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "nemo_speech_asr_result_transcript")] internal static extern IntPtr ResultTranscript(IntPtr result, UIntPtr alternative);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "nemo_speech_asr_result_word_count")] internal static extern UIntPtr ResultWordCount(IntPtr result, UIntPtr alternative);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "nemo_speech_asr_result_word_text")] internal static extern IntPtr ResultWordText(IntPtr result, UIntPtr alternative, UIntPtr word);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "nemo_speech_asr_result_word_start_time")] internal static extern int ResultWordStart(IntPtr result, UIntPtr alternative, UIntPtr word);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "nemo_speech_asr_result_word_end_time")] internal static extern int ResultWordEnd(IntPtr result, UIntPtr alternative, UIntPtr word);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "nemo_speech_asr_result_language_count")] internal static extern UIntPtr ResultLanguageCount(IntPtr result, UIntPtr alternative);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "nemo_speech_asr_result_language_code")] internal static extern IntPtr ResultLanguageCode(IntPtr result, UIntPtr alternative, UIntPtr language);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "nemo_speech_asr_last_error")] internal static extern IntPtr LastError();
        internal static string? Utf8(IntPtr value) => value == IntPtr.Zero ? null : Marshal.PtrToStringUTF8(value);
    }
}

/// <summary>Selects an engine using verified model metadata rather than UI state.</summary>
public sealed class TranscriptionEngineRouter(WhisperEngine whisper, ParakeetEngine parakeet, QwenEngine qwen) : ITranscriptionEngine
{
    private readonly SemaphoreSlim selectionGate=new(1,1);
    private volatile ITranscriptionEngine? active;
    public TranscriptionEngineCapabilities Capabilities => active?.Capabilities??new(false,true,false,Languages.All.Keys.ToArray(),"Klang local engine router");
    /// <summary>The backend Whisper actually loaded, or null before the first load.</summary>
    public bool? WhisperUsingGpu => whisper.UsingGpu;
    public void ConfigureBackend(ProcessingDevice device, int cpuThreads = 0, bool fastDecoding = false) => whisper.ConfigureBackend(device, cpuThreads, fastDecoding);
    /// <summary>Forwards Whisper's CPU-fallback notice without exposing the engine.</summary>
    public event Action<string>? BackendNotice { add => whisper.BackendNotice += value; remove => whisper.BackendNotice -= value; }
    /// <summary>Capabilities of the engine that owns a specific installed model path.</summary>
    public TranscriptionEngineCapabilities CapabilitiesFor(string modelPath) => Select(modelPath).Capabilities;
    /// <summary>Falls back to automatic detection when a saved language is not supported by the selected engine.</summary>
    public string LanguageFor(string modelPath, string language)
    {
        var engine = Select(modelPath);
        if (engine is QwenEngine) return QwenLanguages.IsSupported(language) ? language : "auto";
        // Preserve supported codes for native postprocessing. The UI must not
        // describe this as acoustic language conditioning for Parakeet v3.
        if (engine is ParakeetEngine && language != "auto" && !engine.Capabilities.Languages.Contains(language, StringComparer.OrdinalIgnoreCase)) return "auto";
        return language;
    }
    private ITranscriptionEngine Select(string modelPath)
    {
        var name = Path.GetFileName(modelPath);
        if (name.StartsWith("parakeet-", StringComparison.OrdinalIgnoreCase)) return parakeet;
        if (name.StartsWith("qwen3-asr-", StringComparison.OrdinalIgnoreCase)) return qwen;
        return whisper;
    }
    public void ConfigureHotwords(IEnumerable<string?>? words) => parakeet.ConfigureHotwords(words);
    public void ConfigureParakeetThreads(int threads)=>parakeet.CpuThreads=threads;
    public async Task WarmAsync(string modelPath,CancellationToken cancellationToken)=>
        await UseAsync(modelPath,async engine=>{await engine.WarmAsync(modelPath,cancellationToken);return true;},cancellationToken);
    public Task<TranscriptionResult> TranscribeAsync(string waveFile,string modelPath,string language,string prompt,bool keepLoaded,CancellationToken cancellationToken)=>
        UseAsync(modelPath,engine=>engine.TranscribeAsync(waveFile,modelPath,language,prompt,keepLoaded,cancellationToken),cancellationToken);
    private async Task<T> UseAsync<T>(string modelPath,Func<ITranscriptionEngine,Task<T>> work,CancellationToken token)
    {
        await selectionGate.WaitAsync(token);
        try
        {
            var selected=Select(modelPath);
            if(active is not null&&!ReferenceEquals(active,selected))await active.UnloadAsync(token);
            active=selected;
            return await work(selected);
        }
        finally{selectionGate.Release();}
    }
    public async Task UnloadAsync(CancellationToken token)
    {
        await selectionGate.WaitAsync(token);
        try{await Task.WhenAll(whisper.UnloadAsync(token),parakeet.UnloadAsync(token),qwen.UnloadAsync(token));active=null;}
        finally{selectionGate.Release();}
    }
    public void Dispose() { whisper.Dispose(); parakeet.Dispose(); qwen.Dispose();selectionGate.Dispose(); }
}
