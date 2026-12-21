using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Klang.Core;

namespace Klang.Transcription;

/// <summary>The Groq speech catalog: one curated, bounded list instead of an unbounded API dump.</summary>
public static class GroqModels
{
    /// <summary>Fastest and cheapest multilingual model; the automatic default.</summary>
    public const string Fast = "whisper-large-v3-turbo";
    public const string Accurate = "whisper-large-v3";
    public static IReadOnlyList<ProviderModel> All { get; } =
    [
        new(Fast, "Whisper Large v3 Turbo", true, "Schnell und günstig · mehrsprachig · empfohlen"),
        new(Accurate, "Whisper Large v3", false, "Genauer · langsamer und teurer")
    ];
    /// <summary>Falls back to the recommended model for an empty or retired id.</summary>
    public static ProviderModel Resolve(string? id) => All.FirstOrDefault(model => string.Equals(model.Id, id, StringComparison.OrdinalIgnoreCase)) ?? All[0];
}

/// <summary>
/// OpenAI-compatible Groq speech-to-text over HTTPS. Only a prepared 16 kHz mono WAV is
/// uploaded, the response is bounded, and no failure message ever contains the API key.
/// </summary>
public sealed class GroqTranscriptionProvider : ICloudTranscriptionProvider, IDisposable
{
    public const string BaseUrl = "https://api.groq.com/openai/v1/";
    /// <summary>Free tier upload limit is 25 MB; keep a margin for multipart overhead.</summary>
    public const long MaxAudioBytes = 24L * 1024 * 1024;
    private const int MaxResponseBytes = 4 * 1024 * 1024;
    private readonly HttpClient http;
    private readonly Func<string?> apiKey;
    private readonly Func<string> modelId;
    private readonly TimeSpan timeout;
    private readonly SemaphoreSlim gate = new(1, 1);

    public GroqTranscriptionProvider(Func<string?> apiKey, Func<string> modelId, HttpClient? http = null, TimeSpan? timeout = null)
    {
        this.apiKey = apiKey;
        this.modelId = modelId;
        this.timeout = timeout ?? TimeSpan.FromSeconds(60);
        // Redirects are refused by default: the bearer key must never travel to another host.
        this.http = http ?? new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
        this.http.BaseAddress = new Uri(BaseUrl);
        this.http.Timeout = Timeout.InfiniteTimeSpan;
    }

    public TranscriptionProviderKind Kind => TranscriptionProviderKind.Groq;
    public string DisplayName => "Groq (Cloud)";
    public string ActiveModel => GroqModels.Resolve(modelId()).Id;
    public bool IsAvailable => HasKey;
    public bool HasKey => !string.IsNullOrWhiteSpace(apiKey());
    public IReadOnlyList<ProviderModel> Models => GroqModels.All;

    /// <summary>Checks a key that the user just typed, before it is stored.</summary>
    public async Task ValidateKeyAsync(string key, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(key)) throw new TranscriptionProviderException(ProviderFailureKind.InvalidKey, "Bitte einen Groq-API-Key eingeben.");
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(http.BaseAddress!, "models"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key.Trim());
        using var deadline = Deadline(token, TimeSpan.FromSeconds(15));
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false);
            EnsureOfficial(response);
            if (response.IsSuccessStatusCode) return;
            throw FailureFor(response.StatusCode);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TranscriptionProviderException(ProviderFailureKind.Timeout, "Groq hat die Key-Prüfung nicht rechtzeitig beantwortet.");
        }
        catch (HttpRequestException error)
        {
            throw new TranscriptionProviderException(ProviderFailureKind.Offline, "Keine Verbindung zu Groq. Prüfe Internet und Firewall.", error);
        }
    }

    public async Task<ProviderResult> TranscribeAsync(TranscriptionJob job, CancellationToken token)
    {
        var key = apiKey();
        if (string.IsNullOrWhiteSpace(key)) throw new TranscriptionProviderException(ProviderFailureKind.NotConfigured, "Kein Groq-API-Key gespeichert.");
        long length;
        try { length = new FileInfo(job.WaveFile).Length; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new TranscriptionProviderException(ProviderFailureKind.Server, "Die Aufnahme konnte nicht gelesen werden.", error);
        }
        if (length > MaxAudioBytes)
            throw new TranscriptionProviderException(ProviderFailureKind.AudioTooLarge, $"Die Aufnahme ist größer als {MaxAudioBytes / 1048576} MB. Groq begrenzt Uploads; die lokale Transkription übernimmt.");

        var model = GroqModels.Resolve(modelId()).Id;
        await gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            using var form = new MultipartFormDataContent();
            form.Add(new StreamContent(File.OpenRead(job.WaveFile)), "file", Path.GetFileName(job.WaveFile));
            form.Add(new StringContent(model), "model");
            form.Add(new StringContent("verbose_json"), "response_format");
            form.Add(new StringContent("0"), "temperature");
            if (!string.IsNullOrWhiteSpace(job.Language) && !string.Equals(job.Language, "auto", StringComparison.OrdinalIgnoreCase))
                form.Add(new StringContent(job.Language), "language");
            if (!string.IsNullOrWhiteSpace(job.Prompt)) form.Add(new StringContent(job.Prompt), "prompt");

            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(http.BaseAddress!, "audio/transcriptions")) { Content = form };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key.Trim());
            using var deadline = Deadline(token, timeout);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false);
            EnsureOfficial(response);
            if (!response.IsSuccessStatusCode) throw FailureFor(response.StatusCode);
            var payload = await ReadBoundedAsync(response.Content, MaxResponseBytes, deadline.Token).ConfigureAwait(false);
            return Parse(model, job.Language, payload);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TranscriptionProviderException(ProviderFailureKind.Timeout, "Groq hat nicht rechtzeitig geantwortet. Lokale Transkription übernimmt.");
        }
        catch (HttpRequestException error)
        {
            throw new TranscriptionProviderException(ProviderFailureKind.Offline, "Keine Verbindung zu Groq. Prüfe Internet und Firewall.", error);
        }
        // A local read failure is not a network problem and must not claim to be one.
        catch (FileNotFoundException error)
        {
            throw new TranscriptionProviderException(ProviderFailureKind.Server, "Die Aufnahme konnte nicht gelesen werden.", error);
        }
        catch (UnauthorizedAccessException error)
        {
            throw new TranscriptionProviderException(ProviderFailureKind.Server, "Die Aufnahme konnte nicht gelesen werden.", error);
        }
        catch (IOException error)
        {
            throw new TranscriptionProviderException(ProviderFailureKind.Offline, "Die Verbindung zu Groq wurde unterbrochen.", error);
        }
        finally { gate.Release(); }
    }

    /// <summary>Rejects a redirect that would have carried the request to another host.</summary>
    private static void EnsureOfficial(HttpResponseMessage response)
    {
        var uri = response.RequestMessage?.RequestUri;
        if (uri is null || uri.Scheme != Uri.UriSchemeHttps || !uri.Host.Equals("api.groq.com", StringComparison.OrdinalIgnoreCase))
            throw new TranscriptionProviderException(ProviderFailureKind.Server, "Groq hat über eine unerwartete Adresse geantwortet.");
    }

    private static TranscriptionProviderException FailureFor(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
            new(ProviderFailureKind.InvalidKey, "Der Groq-API-Key wurde abgelehnt. Prüfe den Key oder erstelle einen neuen."),
        HttpStatusCode.TooManyRequests =>
            new(ProviderFailureKind.RateLimit, "Groq begrenzt gerade die Anfragen (Rate Limit). Warte kurz oder nutze das lokale Modell."),
        HttpStatusCode.NotFound =>
            new(ProviderFailureKind.ModelUnavailable, "Das gewählte Groq-Modell ist nicht verfügbar. Wähle ein anderes Modell."),
        HttpStatusCode.RequestEntityTooLarge =>
            new(ProviderFailureKind.AudioTooLarge, "Die Aufnahme ist für Groq zu groß. Lokale Transkription übernimmt."),
        HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout =>
            new(ProviderFailureKind.Timeout, "Groq hat nicht rechtzeitig geantwortet. Lokale Transkription übernimmt."),
        HttpStatusCode.BadRequest =>
            new(ProviderFailureKind.ModelUnavailable, "Groq hat die Anfrage abgelehnt. Prüfe Modell und Sprache oder nutze das lokale Modell."),
        >= HttpStatusCode.InternalServerError =>
            new(ProviderFailureKind.Server, "Groq meldet einen Serverfehler. Lokale Transkription übernimmt."),
        _ => new(ProviderFailureKind.Server, $"Groq hat die Anfrage abgelehnt ({(int)status}). Lokale Transkription übernimmt.")
    };

    private static ProviderResult Parse(string model, string requested, byte[] payload)
    {
        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) throw new JsonException();

            var text = String(root, "text") is { } rawText ? TextProcessing.Clean(rawText) : "";
            var language = NormalizeLanguage(String(root, "language"), requested);
            var duration = Seconds(Number(root, "duration"));
            var segments = new List<TranscriptSegment>();
            double logSum = 0;
            var confidenceCount = 0;
            if (root.TryGetProperty("segments", out var segmentArray) && segmentArray.ValueKind == JsonValueKind.Array)
            {
                foreach (var segment in segmentArray.EnumerateArray())
                {
                    var start = Seconds(Number(segment, "start"));
                    var end = Math.Max(start, Seconds(Number(segment, "end")));
                    var segmentText = String(segment, "text") is { } value ? TextProcessing.Clean(value) : "";
                    if (segmentText.Length == 0) continue;
                    // verbose_json carries the decoder's average log probability.
                    if (segment.TryGetProperty("avg_logprob", out var logprob) && logprob.ValueKind == JsonValueKind.Number)
                    {
                        logSum += logprob.GetDouble();
                        confidenceCount++;
                    }
                    segments.Add(new(TimeSpan.FromSeconds(Math.Max(0, start)), TimeSpan.FromSeconds(end), segmentText));
                }
            }
            if (text.Length == 0 && segments.Count > 0) text = string.Join(" ", segments.Select(segment => segment.Text));
            if (segments.Count == 0 && text.Length > 0) segments.Add(new(TimeSpan.Zero, TimeSpan.FromSeconds(Math.Max(0, duration)), text));
            var total = duration > 0 ? duration : segments.Count > 0 ? segments[^1].End.TotalSeconds : 0;
            var confidence = confidenceCount > 0 ? Math.Clamp(Math.Exp(logSum / confidenceCount), 0, 1) : (double?)null;
            return new(new TranscriptionResult(text, language, TimeSpan.FromSeconds(total), segments) { Confidence = confidence }, TranscriptionProviderKind.Groq, model, requested);
        }
        catch (JsonException)
        {
            throw new TranscriptionProviderException(ProviderFailureKind.Server, "Groq hat eine unerwartete Antwort geliefert.");
        }
    }

    /// <summary>Groq reports a code or a language name; both become a Klang code.</summary>
    private static string NormalizeLanguage(string? value, string fallback)
    {
        if (string.IsNullOrWhiteSpace(value)) return fallback;
        var trimmed = value.Trim();
        var code = trimmed.ToLowerInvariant();
        if (Languages.All.ContainsKey(code)) return code == "gsw" ? "de" : code;
        var named = Languages.All.FirstOrDefault(pair => string.Equals(pair.Value, trimmed, StringComparison.OrdinalIgnoreCase));
        return named.Key is { Length: > 0 } found ? (found == "gsw" ? "de" : found) : fallback;
    }

    private static string? String(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static double Number(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : 0;

    /// <summary>A hostile or broken response must not overflow TimeSpan.</summary>
    private static double Seconds(double value) => double.IsFinite(value) ? Math.Clamp(value, 0, 86_400) : 0;

    private static CancellationTokenSource Deadline(CancellationToken token, TimeSpan timeout)
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(token);
        source.CancelAfter(timeout);
        return source;
    }

    private static async Task<byte[]> ReadBoundedAsync(HttpContent content, int limit, CancellationToken token)
    {
        await using var stream = await content.ReadAsStreamAsync(token).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(chunk, token).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > limit) throw new TranscriptionProviderException(ProviderFailureKind.Server, "Groq hat eine zu große Antwort geliefert.");
            buffer.Write(chunk, 0, read);
        }
        return buffer.ToArray();
    }

    public void Dispose()
    {
        gate.Dispose();
        http.Dispose();
    }
}
