using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using NAudio.Wave;
using Klang.Core;

namespace Klang.Transcription;

/// <summary>Direct, pinned whisper.cpp v1.9.4 adapter. No managed Whisper runtime is loaded.</summary>
public sealed class WhisperEngine : ITranscriptionEngine
{
    private static readonly JsonSerializerOptions nativeJson = new() { PropertyNameCaseInsensitive = true };
    private readonly SemaphoreSlim gate = new(1, 1);
    private IntPtr context;
    private string? loadedPath;
    private bool preferGpu;
    private int configuredThreads;
    private ProcessingDevice configuredDevice = ProcessingDevice.Automatic;
    private bool fastDecoding;
    private bool gpuUnavailableNotified;
    private bool gpuActiveNotified;
    /// <summary>The last backend that actually loaded, or null before the next load.</summary>
    public bool? UsingGpu { get; private set; }
    /// <summary>Read-only backend state for the settings summary and tests.</summary>
    internal ProcessingDevice ConfiguredDevice => configuredDevice;
    internal int ConfiguredThreads => configuredThreads;
    internal bool FastDecodingEnabled => fastDecoding;
    public event Action<string>? BackendNotice;
    public TranscriptionEngineCapabilities Capabilities => new(false, true, true, Languages.All.Keys.ToArray(), "whisper.cpp v1.9.4");
    /// <summary>Selects the processing device, the optional CPU thread count and fast decoding.</summary>
    public void ConfigureBackend(ProcessingDevice device, int cpuThreads = 0, bool fastDecoding = false)
    {
        if (configuredDevice != device) UsingGpu = null;
        configuredDevice = device;
        preferGpu = device != ProcessingDevice.Cpu; // Automatic/Gpu try GPU first, then fall back to CPU
        configuredThreads = Math.Clamp(cpuThreads, 0, Math.Max(1, Environment.ProcessorCount));
        this.fastDecoding = fastDecoding;
    }

    // The resolver has to exist before the first P/Invoke of this assembly. The type
    // constructor runs on first use of WhisperEngine, which owns every native call.
    static WhisperEngine()
    {
        try { NativeLibrary.SetDllImportResolver(typeof(WhisperEngine).Assembly, Native.Resolve); }
        catch (InvalidOperationException) { } // another part of the process registered one first
    }

    public async Task WarmAsync(string modelPath, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try { await Task.Run(() => Load(modelPath), cancellationToken); }
        finally { gate.Release(); }
    }

    public async Task<TranscriptionResult> TranscribeAsync(string waveFile, string modelPath, string language, string prompt, bool keepLoaded, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            return await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested(); Load(modelPath);
                var samples = Read16kMonoWave(waveFile, cancellationToken);
                using var registration = cancellationToken.Register(() => Native.Cancel(context));
                // Leave one logical processor for the shell and capture path unless the user
                // selected an explicit thread count. This keeps a dictation responsive while
                // still allowing enough parallelism for short recordings.
                Native.SetFastDecoding(fastDecoding);
                var response = Native.Transcribe(context, samples, language, prompt, RecognitionThreadCount(Environment.ProcessorCount, configuredThreads));
                cancellationToken.ThrowIfCancellationRequested();
                return ParseNativeResult(response, language);
            }, CancellationToken.None);
        }
        finally { if (!keepLoaded) Unload(); gate.Release(); }
    }

    public async Task UnloadAsync(CancellationToken cancellationToken) { await gate.WaitAsync(cancellationToken); try { Unload(); } finally { gate.Release(); } }
    private void Load(string modelPath)
    {
        // A changed device resets UsingGpu to null in ConfigureBackend, so the next load
        // replaces an already loaded model. A CPU fallback stays in place until then.
        if (loadedPath == modelPath && context != IntPtr.Zero && (UsingGpu == false || UsingGpu == preferGpu)) return;
        Unload();
        // The runtime choice is process-wide and permanent, so the GPU device count is
        // read even when this load is CPU-only: a later switch to Automatic can then
        // still use the GPU without restarting the app.
        var gpuDevices = Native.GpuDeviceCount;
        if (preferGpu && gpuDevices > 0)
        {
            try
            {
                context = Native.Load(modelPath, true);
                UsingGpu = true;
                if (!gpuActiveNotified)
                {
                    gpuActiveNotified = true;
                    var device = Native.GpuDeviceDescription;
                    BackendNotice?.Invoke(string.IsNullOrEmpty(device) ? "GPU acceleration active." : $"GPU acceleration active ({device}).");
                }
                ReportBackend("gpu");
            }
            catch (Exception)
            {
                // The GPU runtime stays loaded, so the retry is a real CPU fallback on the
                // same whisper.cpp build rather than a second runtime.
                context = Native.Load(modelPath, false);
                UsingGpu = false;
                ReportBackend("cpu", "gpu_load_failed");
                BackendNotice?.Invoke("GPU acceleration failed. Switched to CPU.");
            }
        }
        else
        {
            context = Native.Load(modelPath, false);
            UsingGpu = false;
            ReportBackend("cpu", preferGpu ? Native.FallbackReason ?? "no_gpu_device" : "cpu_selected");
            if (preferGpu && !gpuUnavailableNotified)
            {
                gpuUnavailableNotified = true;
                BackendNotice?.Invoke("No usable GPU was found. Using the CPU.");
            }
        }
        loadedPath = modelPath;
    }
    private static void ReportBackend(string kind, string? reason = null)
    {
        var backend = kind == "gpu" ? Native.Backend : "cpu";
        SpeechDiagnostics.Backend(backend, Native.GpuDeviceCount, kind == "gpu" ? Native.GpuDeviceDescription : null, reason);
    }
    private void Unload() { if (context != IntPtr.Zero) Native.Unload(context); context = IntPtr.Zero; loadedPath = null; }
    private static float[] Read16kMonoWave(string path, CancellationToken token)
    {
        using var reader = new AudioFileReader(path);
        if (reader.WaveFormat.SampleRate != 16_000 || reader.WaveFormat.Channels != 1) throw new InvalidDataException("Klang speech input must be a 16 kHz mono WAV file.");
        var expected = (int)Math.Min(reader.Length / Math.Max(1, reader.WaveFormat.BlockAlign), int.MaxValue / 2);
        // Read into one array instead of a growing list: no per-sample Add and no final
        // copy. The estimate is only a hint (a source format may describe it differently),
        // so a full buffer grows instead of silently truncating the recording.
        var samples = new float[Math.Max(16_384, expected)];
        var offset = 0;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            if (offset == samples.Length) Array.Resize(ref samples, checked(samples.Length * 2));
            var read = reader.Read(samples, offset, Math.Min(16_384, samples.Length - offset));
            if (read == 0) break;
            offset += read;
        }
        if (offset != samples.Length) Array.Resize(ref samples, offset);
        return samples;
    }
    private int disposed;
    public void Dispose()
    {
        // The router and the service container both own this engine.
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        Unload(); gate.Dispose();
    }
    internal static int RecognitionThreadCount(int logicalProcessorCount, int configuredThreadCount = 0)
    {
        var available = Math.Max(1, logicalProcessorCount);
        return configuredThreadCount > 0
            ? Math.Clamp(configuredThreadCount, 1, available)
            // Leave one logical processor for the shell/audio path and cap at 16. A 24-thread
            // RTX 4060 sweep measured 822/788/723/713 ms at 4/8/16/24 threads for small and
            // 732/717/717/725 ms for large-v3-turbo: 16 helps the small model and is flat for
            // turbo, while 24 slightly regresses it.
            : Math.Clamp(available - 1, 1, 16);
    }
    internal static TranscriptionResult ParseNativeResult(string response, string requestedLanguage)
    {
        var native = JsonSerializer.Deserialize<NativeResult>(response, nativeJson) ?? throw new InvalidDataException("whisper.cpp returned an invalid transcription result.");
        if (native.Segments is null) throw new InvalidDataException("whisper.cpp returned no segment list.");
        var segments = native.Segments.Select(x => new TranscriptSegment(TimeSpan.FromMilliseconds(x.StartMs), TimeSpan.FromMilliseconds(x.EndMs), TextProcessing.Clean(x.Text))).Where(x => x.Text.Length > 0).ToList();
        var result = new TranscriptionResult(TextProcessing.Clean(string.Join(" ", segments.Select(x => x.Text))), string.IsNullOrWhiteSpace(native.Language) ? requestedLanguage : native.Language, segments.LastOrDefault()?.End ?? TimeSpan.Zero, segments);
        return native.Confidence > 0 ? result with { Confidence = Math.Clamp(native.Confidence, 0, 1) } : result;
    }
    private sealed record NativeResult(string Language, double Confidence, List<NativeSegment> Segments);
    private sealed record NativeSegment(long StartMs, long EndMs, string Text);
    private static class Native
    {
        private const string Library = "KlangWhisperNative";
        private static readonly object deviceLock = new();
        private static readonly Lazy<RuntimeSelection> runtime = new(SelectRuntime, LazyThreadSafetyMode.ExecutionAndPublication);
        private static int gpuDeviceCount = -1;
        /// <summary>One loaded whisper runtime: its backend label, module handle and, for a GPU payload, its directory.</summary>
        private sealed record RuntimeSelection(string Backend, IntPtr Handle, string? Directory, string? Failure);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "sf_whisper_load")] private static extern IntPtr LoadNative([MarshalAs(UnmanagedType.LPUTF8Str)] string path, [MarshalAs(UnmanagedType.I1)] bool gpu, out IntPtr error);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "sf_whisper_unload")] internal static extern void Unload(IntPtr context);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "sf_whisper_cancel")] internal static extern void Cancel(IntPtr context);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "sf_whisper_transcribe")] private static extern int TranscribeNative(IntPtr context, float[] samples, int count, [MarshalAs(UnmanagedType.LPUTF8Str)] string language, [MarshalAs(UnmanagedType.LPUTF8Str)] string prompt, int threads, out IntPtr result, out IntPtr error);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "sf_whisper_free_string")] private static extern void FreeString(IntPtr value);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "sf_whisper_set_fast")] private static extern void SetFastNative(int fast);
        internal static void SetFastDecoding(bool fast) { try { SetFastNative(fast ? 1 : 0); } catch (EntryPointNotFoundException) { } }
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "sf_whisper_load_backends")] private static extern void LoadBackendsNative([MarshalAs(UnmanagedType.LPUTF8Str)] string directory);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "sf_whisper_gpu_device_count")] private static extern int GpuDeviceCountNative();
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "sf_whisper_gpu_device_description")] private static extern IntPtr GpuDeviceDescriptionNative();
        /// <summary>The backend of the loaded runtime: cuda, vulkan, gpu or cpu.</summary>
        internal static string Backend => runtime.Value.Backend;
        /// <summary>Why the GPU runtime could not be loaded, when one was present but broken.</summary>
        internal static string? FallbackReason => runtime.Value.Failure;
        /// <summary>GPU devices registered by the loaded backends; 0 means CPU only.</summary>
        internal static int GpuDeviceCount
        {
            get
            {
                var selection = runtime.Value;
                lock (deviceLock)
                {
                    if (gpuDeviceCount < 0)
                    {
                        try
                        {
                            // The prebuilt GPU runtime registers its backends dynamically.
                            if (selection.Directory is { } directory) LoadBackendsNative(directory);
                            gpuDeviceCount = GpuDeviceCountNative();
                        }
                        // Probing must never break speech: an unloadable or mismatched GPU
                        // payload simply counts as no GPU and the CPU runtime keeps working.
                        catch (Exception) { gpuDeviceCount = 0; }
                    }
                    return gpuDeviceCount;
                }
            }
        }
        internal static string GpuDeviceDescription
        {
            get
            {
                if (GpuDeviceCount == 0) return "";
                var value = GpuDeviceDescriptionNative();
                return value == IntPtr.Zero ? "" : Marshal.PtrToStringUTF8(value) ?? "";
            }
        }
        internal static IntPtr Resolve(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
            => string.Equals(Path.GetFileNameWithoutExtension(libraryName), Library, StringComparison.OrdinalIgnoreCase) ? runtime.Value.Handle : IntPtr.Zero;
        private static RuntimeSelection SelectRuntime()
        {
            string? failure = null;
            foreach (var (directory, backend) in RuntimeDirectories())
            {
                RefreshWrapper(directory);
                if (!RuntimeComplete(directory)) continue;
                try { return new(backend, NativeLibrary.Load(Path.Combine(directory, Library + ".dll")), directory, null); }
                // A broken payload must never take the CPU runtime down with it.
                catch (Exception) { failure = "gpu_runtime_load_failed"; }
            }
            return new("cpu", NativeLibrary.Load(Library), null, failure);
        }
        /// <summary>
        /// The wrapper is hardware-agnostic and ships in the app root; an older GPU payload
        /// keeps only its backend DLLs. Refresh it so a CUDA install also gets new native
        /// exports such as token confidence.
        /// </summary>
        private static void RefreshWrapper(string directory)
        {
            try
            {
                var target = Path.Combine(directory, Library + ".dll");
                var source = Path.Combine(AppContext.BaseDirectory, Library + ".dll");
                if (!Directory.Exists(directory) || !File.Exists(source)) return;
                if (File.Exists(target) && new FileInfo(target).Length == new FileInfo(source).Length) return;
                File.Copy(source, target, true);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
        private static IEnumerable<(string Directory, string Backend)> RuntimeDirectories()
        {
            if (Environment.GetEnvironmentVariable("KLANG_NATIVE_RUNTIME_DIR") is { Length: > 0 } configured)
                yield return (configured, DetectBackend(configured));
            yield return (Path.Combine(AppContext.BaseDirectory, "native-cuda"), "cuda");
            yield return (Path.Combine(AppContext.BaseDirectory, "native-vulkan"), "vulkan");
        }
        private static string DetectBackend(string directory)
        {
            if (File.Exists(Path.Combine(directory, "ggml-cuda.dll"))) return "cuda";
            if (File.Exists(Path.Combine(directory, "ggml-vulkan.dll"))) return "vulkan";
            return "gpu";
        }
        private static bool RuntimeComplete(string directory) =>
            File.Exists(Path.Combine(directory, Library + ".dll"))
            && File.Exists(Path.Combine(directory, "whisper.dll"))
            && File.Exists(Path.Combine(directory, "ggml.dll"))
            && File.Exists(Path.Combine(directory, "ggml-base.dll"));
        internal static IntPtr Load(string path, bool gpu) { var result = LoadNative(path, gpu, out var error); try { if (result == IntPtr.Zero) throw new InvalidOperationException(Read(error) ?? "whisper.cpp could not load the selected model."); return result; } finally { if (error != IntPtr.Zero) FreeString(error); } }
        internal static string Transcribe(IntPtr context, float[] samples, string language, string prompt, int threads) { var status = TranscribeNative(context, samples, samples.Length, language, prompt, threads, out var result, out var error); try { if (status == 1) throw new OperationCanceledException(); if (status != 0) throw new InvalidOperationException(Read(error) ?? "whisper.cpp could not transcribe this audio."); return Read(result) ?? throw new InvalidDataException("whisper.cpp returned no transcription."); } finally { if (result != IntPtr.Zero) FreeString(result); if (error != IntPtr.Zero) FreeString(error); } }
        private static string? Read(IntPtr value) => value == IntPtr.Zero ? null : Marshal.PtrToStringUTF8(value);
    }
}
