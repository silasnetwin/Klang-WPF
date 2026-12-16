using System.Text;
using SherpaOnnx;

namespace Klang.Transcription;

/// <summary>
/// The model files a streaming Zipformer needs. A folder holds <c>tokens.txt</c> plus either a
/// transducer (<c>encoder*.onnx</c>, <c>decoder*.onnx</c>, <c>joiner*.onnx</c>) or one CTC model.
/// </summary>
public sealed record SherpaLiveStreamingOptions
{
    /// <summary>Catalog engine name for streaming preview models. They are never used for the final transcript.</summary>
    public const string EngineName = "Sherpa-ONNX";
    public string Tokens { get; init; } = "";
    public string? Encoder { get; init; }
    public string? Decoder { get; init; }
    public string? Joiner { get; init; }
    public string? Zipformer2Ctc { get; init; }
    /// <summary>Feature dimension the model was trained with; icefall Zipformer models use 80.</summary>
    public int FeatureDim { get; init; } = 80;
    public int NumThreads { get; init; } = 2;

    /// <summary>True when every file this configuration needs exists on disk.</summary>
    public bool FilesPresent =>
        File.Exists(Tokens) &&
        ((File.Exists(Encoder) && File.Exists(Decoder) && File.Exists(Joiner)) || File.Exists(Zipformer2Ctc));

    /// <summary>
    /// Finds the model files in a folder (or beside a single model file). Returns null when the
    /// folder has no tokens file or no recognizable Zipformer model.
    /// </summary>
    public static SherpaLiveStreamingOptions? Discover(string modelPath)
    {
        if (string.IsNullOrWhiteSpace(modelPath)) return null;
        string? directory = null;
        try
        {
            directory = Directory.Exists(modelPath) ? modelPath : Path.GetDirectoryName(Path.GetFullPath(modelPath));
        }
        catch (Exception error) when (error is IOException or ArgumentException or NotSupportedException) { return null; }
        if (directory is null || !Directory.Exists(directory)) return null;
        var root = directory;

        string? Find(params string[] patterns)
        {
            foreach (var pattern in patterns)
            {
                var match = Directory.EnumerateFiles(root, pattern, SearchOption.TopDirectoryOnly)
                    .OrderBy(file => file, StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault();
                if (match is not null) return match;
            }
            return null;
        }

        var tokens = Find("tokens*.txt");
        if (tokens is null) return null;
        var encoder = Find("encoder*.onnx");
        var decoder = Find("decoder*.onnx");
        var joiner = Find("joiner*.onnx");
        if (encoder is not null && decoder is not null && joiner is not null)
            return new SherpaLiveStreamingOptions { Tokens = tokens, Encoder = encoder, Decoder = decoder, Joiner = joiner };
        // A CTC export may also ship encoder/decoder files for other runtimes; never mistake
        // them for the single CTC graph.
        var ctc = Find("model*.onnx", "ctc*.onnx") ??
            Directory.EnumerateFiles(root, "*.onnx", SearchOption.TopDirectoryOnly)
                .Where(file => !Path.GetFileName(file).StartsWith("encoder", StringComparison.OrdinalIgnoreCase)
                    && !Path.GetFileName(file).StartsWith("decoder", StringComparison.OrdinalIgnoreCase)
                    && !Path.GetFileName(file).StartsWith("joiner", StringComparison.OrdinalIgnoreCase))
                .OrderBy(file => file, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
        return ctc is null ? null : new SherpaLiveStreamingOptions { Tokens = tokens, Zipformer2Ctc = ctc };
    }
}

/// <summary>
/// Streaming Zipformer transducer/CTC recognition through sherpa-onnx for the recording pill.
/// The engine is best-effort: a missing runtime or model keeps <see cref="IsAvailable"/> false
/// and every call becomes a no-op instead of throwing.
/// </summary>
public sealed class SherpaLiveStreamingEngine : ILiveStreamingTranscriptionEngine
{
    private const int DecodeChunkSamples = 3200;
    private readonly SherpaLiveStreamingOptions options;
    private readonly object gate = new();
    private readonly StringBuilder settled = new();
    private OnlineRecognizer? recognizer;
    private OnlineStream? stream;
    private bool available;
    private bool started;
    private bool stopped;
    private bool disposed;
    private string lastPartial = "";

    public event Action<string>? PartialTranscriptChanged;

    public SherpaLiveStreamingEngine(SherpaLiveStreamingOptions options)
    {
        this.options = options ?? throw new ArgumentNullException(nameof(options));
        available = RuntimePresent() && options.FilesPresent;
    }

    public bool IsAvailable { get { lock (gate) return available && !disposed; } }

    /// <summary>Creates an engine for a model folder, or null when the runtime or model is missing.</summary>
    public static SherpaLiveStreamingEngine? TryCreate(string modelPath, int numThreads = 2)
    {
        if (SherpaLiveStreamingOptions.Discover(modelPath) is not { } discovered) return null;
        var engine = new SherpaLiveStreamingEngine(discovered with { NumThreads = Math.Max(1, numThreads) });
        if (engine.IsAvailable) return engine;
        engine.Dispose();
        return null;
    }

    /// <summary>Creates an engine from installed live model folders, preferring the given language.</summary>
    public static SherpaLiveStreamingEngine? TryCreate(IEnumerable<string> candidateDirectories, string language, int numThreads = 2)
        => ResolveModelDirectory(candidateDirectories, language) is { } directory ? TryCreate(directory, numThreads) : null;

    /// <summary>
    /// Chooses the installed live model folder for a language. A folder qualifies when it holds
    /// tokens.txt plus the transducer graphs; a folder whose name carries the language code
    /// (for example <c>kroko-live-de</c>) wins over the first complete folder. Pure file-system
    /// logic without the native runtime, so tests can cover it.
    /// </summary>
    internal static string? ResolveModelDirectory(IEnumerable<string> candidateDirectories, string language)
    {
        if (candidateDirectories is null) return null;
        var wanted = LiveLanguage(language);
        string? first = null;
        foreach (var candidate in candidateDirectories)
        {
            if (string.IsNullOrWhiteSpace(candidate)) continue;
            if (!HasTransducerFiles(candidate)) continue;
            first ??= candidate;
            if (wanted.Length != 0 && DirectoryTokens(candidate).Contains(wanted, StringComparer.OrdinalIgnoreCase)) return candidate;
        }
        return first;
    }

    /// <summary>A folder is a live model when tokens.txt and the three transducer graphs are present.</summary>
    private static bool HasTransducerFiles(string directory)
    {
        try { return SherpaLiveStreamingOptions.Discover(directory) is { Encoder: not null, Decoder: not null, Joiner: not null }; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return false; }
    }

    /// <summary>Maps a settings language to the base code used in model folder names.</summary>
    private static string LiveLanguage(string? language)
    {
        var code = (language ?? "").Trim().ToLowerInvariant();
        // Swiss German is recognized by the German models.
        if (code == "gsw") return "de";
        return code.Split('-', '_')[0];
    }

    private static IEnumerable<string> DirectoryTokens(string directory)
    {
        try
        {
            var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory)));
            return name.Split(['-', '_', '.', ' '], StringSplitOptions.RemoveEmptyEntries);
        }
        catch (Exception error) when (error is IOException or ArgumentException or NotSupportedException or System.Security.SecurityException) { return []; }
    }

    public void Start()
    {
        lock (gate)
        {
            if (disposed || started || !available) return;
            try
            {
                var config = new OnlineRecognizerConfig();
                config.FeatConfig.SampleRate = 16000;
                config.FeatConfig.FeatureDim = options.FeatureDim;
                config.ModelConfig.Tokens = options.Tokens;
                config.ModelConfig.NumThreads = options.NumThreads;
                config.ModelConfig.Provider = "cpu";
                config.ModelConfig.Debug = 0;
                if (options.Encoder is { } encoder && options.Decoder is { } decoder && options.Joiner is { } joiner)
                {
                    config.ModelConfig.Transducer.Encoder = encoder;
                    config.ModelConfig.Transducer.Decoder = decoder;
                    config.ModelConfig.Transducer.Joiner = joiner;
                }
                else if (options.Zipformer2Ctc is { } ctc)
                {
                    config.ModelConfig.Zipformer2Ctc.Model = ctc;
                }
                else
                {
                    available = false;
                    return;
                }
                config.DecodingMethod = "greedy_search";
                config.MaxActivePaths = 4;
                config.EnableEndpoint = 1;
                config.Rule1MinTrailingSilence = 2.4F;
                config.Rule2MinTrailingSilence = 1.2F;
                config.Rule3MinUtteranceLength = 20F;
                recognizer = new OnlineRecognizer(config);
                stream = recognizer.CreateStream();
                started = true;
            }
            catch (Exception)
            {
                // A missing or incompatible native runtime must never take the dictation down.
                available = false;
                ReleaseLocked();
            }
        }
    }

    public void AcceptWaveform(float[] samples, int sampleRate)
    {
        if (samples is not { Length: > 0 } || sampleRate <= 0) return;
        string? partial = null;
        lock (gate)
        {
            if (disposed || !started || stopped || recognizer is null || stream is null) return;
            try
            {
                for (var offset = 0; offset < samples.Length; offset += DecodeChunkSamples)
                {
                    var size = Math.Min(DecodeChunkSamples, samples.Length - offset);
                    var chunk = new float[size];
                    Array.Copy(samples, offset, chunk, 0, size);
                    stream.AcceptWaveform(sampleRate, chunk);
                    while (recognizer.IsReady(stream)) recognizer.Decode(stream);
                    if (recognizer.IsEndpoint(stream)) SettleLocked();
                }
                partial = UpdatePartialLocked();
            }
            catch (Exception)
            {
                available = false;
                ReleaseLocked();
            }
        }
        Raise(partial);
    }

    public void Stop()
    {
        string? partial = null;
        lock (gate)
        {
            if (disposed || !started || stopped) return;
            stopped = true;
            if (recognizer is null || stream is null) return;
            try
            {
                stream.InputFinished();
                while (recognizer.IsReady(stream)) recognizer.Decode(stream);
                SettleLocked();
                partial = UpdatePartialLocked();
            }
            catch (Exception)
            {
                available = false;
            }
        }
        Raise(partial);
    }

    public Task<string> FinalizeAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Stop();
        lock (gate)
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(disposed ? "" : settled.ToString().Trim());
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            ReleaseLocked();
        }
    }

    private void SettleLocked()
    {
        var text = recognizer!.GetResult(stream!).Text.Trim();
        if (text.Length > 0)
        {
            if (settled.Length > 0) settled.Append(' ');
            settled.Append(text);
        }
        recognizer.Reset(stream!);
    }

    private string? UpdatePartialLocked()
    {
        var current = recognizer!.GetResult(stream!).Text.Trim();
        var text = settled.Length == 0 ? current : current.Length == 0 ? settled.ToString().Trim() : settled.ToString().Trim() + " " + current;
        if (text.Length == 0 || text == lastPartial) return null;
        lastPartial = text;
        return text;
    }

    private void Raise(string? partial)
    {
        if (partial is not null) PartialTranscriptChanged?.Invoke(partial);
    }

    private void ReleaseLocked()
    {
        try { stream?.Dispose(); } catch (Exception) { }
        stream = null;
        try { recognizer?.Dispose(); } catch (Exception) { }
        recognizer = null;
        started = false;
    }

    /// <summary>The native libraries come from the sherpa-onnx runtime package; look where a build or publish puts them.</summary>
    private static bool RuntimePresent()
    {
        if (!OperatingSystem.IsWindows()) return false;
        var baseDirectory = AppContext.BaseDirectory;
        foreach (var directory in new[] { baseDirectory, Path.Combine(baseDirectory, "runtimes", "win-x64", "native") })
            if (File.Exists(Path.Combine(directory, "sherpa-onnx-c-api.dll")) && File.Exists(Path.Combine(directory, "onnxruntime.dll")))
                return true;
        return false;
    }
}
