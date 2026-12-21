namespace Klang.Core;

/// <summary>Where a transcription runs: the installed local engine or an explicit cloud provider.</summary>
public enum TranscriptionProviderKind { Local, Groq }

/// <summary>One prepared 16 kHz mono WAV plus everything the recognizer needs.</summary>
public sealed record TranscriptionJob(string WaveFile, string Language, string Prompt, WritingSurface Surface = WritingSurface.Neutral);

/// <summary>A selectable model of a cloud provider, with the reason for its recommendation.</summary>
public sealed record ProviderModel(string Id, string Name, bool Recommended, string Note)
{
    public string DisplayName => Name + (Recommended ? " · empfohlen" : "");
    public override string ToString() => DisplayName;
}

/// <summary>The transcript plus which provider/model actually produced it.</summary>
public sealed record ProviderResult(TranscriptionResult Result, TranscriptionProviderKind Provider, string ModelId, string RequestedLanguage);

/// <summary>Categories with a distinct, user-readable recovery path.</summary>
public enum ProviderFailureKind { NotConfigured, InvalidKey, RateLimit, Offline, ModelUnavailable, Timeout, AudioTooLarge, Server }

/// <summary>A cloud failure that is safe to show: the message never contains a key or audio content.</summary>
public sealed class TranscriptionProviderException(ProviderFailureKind kind, string message, Exception? inner = null) : Exception(message, inner)
{
    public ProviderFailureKind Kind { get; } = kind;
}

/// <summary>One way to turn a prepared recording into text.</summary>
public interface ITranscriptionProvider
{
    TranscriptionProviderKind Kind { get; }
    string DisplayName { get; }
    string ActiveModel { get; }
    bool IsAvailable { get; }
    Task<ProviderResult> TranscribeAsync(TranscriptionJob job, CancellationToken token);
}

/// <summary>A provider that needs an API key and can validate it before it is stored.</summary>
public interface ICloudTranscriptionProvider : ITranscriptionProvider
{
    bool HasKey { get; }
    IReadOnlyList<ProviderModel> Models { get; }
    Task ValidateKeyAsync(string key, CancellationToken token);
}

/// <summary>
/// Runs the preferred provider and falls back to the local engine for any recoverable
/// cloud failure. Pure orchestration: both providers are injected and unit-testable.
/// </summary>
public static class ProviderFallback
{
    public static async Task<ProviderResult> RunAsync(ITranscriptionProvider local, ICloudTranscriptionProvider cloud, TranscriptionJob job, bool preferCloud, Action<string>? notice, CancellationToken token, Action<ProviderFailureKind>? failed = null)
    {
        if (preferCloud && cloud.HasKey)
        {
            try { return await cloud.TranscribeAsync(job, token); }
            catch (OperationCanceledException) { throw; }
            catch (TranscriptionProviderException error)
            {
                failed?.Invoke(error.Kind);
                // A cloud problem must never end the dictation while a local model can take over.
                if (!local.IsAvailable) throw new InvalidOperationException(error.Message, error);
                notice?.Invoke(error.Message + " Lokale Transkription übernimmt.");
            }
        }
        else if (preferCloud)
        {
            notice?.Invoke("Kein Groq-API-Key gespeichert. Lokale Transkription übernimmt.");
        }
        return await local.TranscribeAsync(job, token);
    }

    /// <summary>
    /// Runs the local engine first and, only when explicitly allowed and a key exists,
    /// finishes a timed-out local call on the cloud engine. The abandoned local task is
    /// observed; caller cancellation never uploads audio.
    /// </summary>
    public static async Task<ProviderResult> RunWithLocalTimeoutAsync(
        ITranscriptionProvider local, ICloudTranscriptionProvider cloud, TranscriptionJob job,
        bool allowCloudOnTimeout, TimeSpan localTimeout, Action<string>? notice,
        CancellationToken token, Action<ProviderFailureKind>? failed = null)
    {
        if (!allowCloudOnTimeout || !cloud.HasKey) return await local.TranscribeAsync(job, token);
        var localTask = local.TranscribeAsync(job, token);
        try
        {
            return await localTask.WaitAsync(localTimeout, token);
        }
        catch (TimeoutException)
        {
            notice?.Invoke("Die lokale Erkennung hat zu lange gedauert. Groq übernimmt.");
            _ = localTask.ContinueWith(task => _ = task.Exception, CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            try { return await cloud.TranscribeAsync(job, token); }
            catch (OperationCanceledException) { throw; }
            catch (TranscriptionProviderException error)
            {
                failed?.Invoke(error.Kind);
                throw new InvalidOperationException(error.Message, error);
            }
        }
    }
}

/// <summary>The one rule for choosing a cloud provider: chosen and keyed, otherwise local.</summary>
public static class ProviderChoice
{
    public static bool UsesCloud(TranscriptionProviderKind provider, bool hasKey) => provider == TranscriptionProviderKind.Groq && hasKey;
}

/// <summary>A named secret store. Implementations must never write the value in plain text.</summary>
public interface ICredentialStore
{
    bool Has(string name);
    string? Load(string name);
    void Save(string name, string value);
    void Delete(string name);
}

/// <summary>Session-only store used by tests and as the safe default when no OS store is supplied.</summary>
public sealed class InMemoryCredentialStore : ICredentialStore
{
    private readonly Dictionary<string, string> values = new(StringComparer.Ordinal);
    public bool Has(string name) => values.ContainsKey(name);
    public string? Load(string name) => values.GetValueOrDefault(name);
    public void Save(string name, string value) => values[name] = value;
    public void Delete(string name) => values.Remove(name);
}

/// <summary>Stable names of the secrets the app may keep.</summary>
public static class ProviderCredential
{
    public const string Groq = "groq-api-key";
}
