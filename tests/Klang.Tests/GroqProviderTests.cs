using System.Net;
using System.Net.Http;
using System.Text;
using Klang.Core;
using Klang.Transcription;
using Xunit;

namespace Klang.Tests;

public sealed class GroqProviderTests
{
    private const string Secret = "gsk_test_secret_value";

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond, TimeSpan? delay = null) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }
        public string? LastBody { get; private set; }
        public string? LastAuthorization { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            LastRequest = request;
            LastAuthorization = request.Headers.Authorization?.ToString();
            if (request.Content is not null) LastBody = await request.Content.ReadAsStringAsync(token);
            if (delay is { } wait) await Task.Delay(wait, token);
            return respond(request);
        }
    }

    private static HttpResponseMessage Json(HttpRequestMessage request, string payload, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(payload, Encoding.UTF8, "application/json"), RequestMessage = request };

    private static string TempWave()
    {
        var path = Path.Combine(Path.GetTempPath(), "klang-groq-" + Guid.NewGuid().ToString("N") + ".wav");
        File.WriteAllBytes(path, new byte[3200]);
        return path;
    }

    private static GroqTranscriptionProvider Provider(StubHandler handler, string? key = Secret, TimeSpan? timeout = null) =>
        new(() => key, () => GroqModels.Fast, new HttpClient(handler), timeout);

    [Fact]
    public async Task TranscribesThroughTheOfficialEndpointAndParsesSegments()
    {
        var wave = TempWave();
        try
        {
            var handler = new StubHandler(request => Json(request, """
                {"text":"Hallo Welt.","language":"german","duration":2.5,
                 "segments":[{"start":0,"end":1.2,"text":"Hallo"},{"start":1.2,"end":2.5,"text":"Welt."}]}
                """));
            using var provider = Provider(handler);
            var result = await provider.TranscribeAsync(new TranscriptionJob(wave, "de", "Klang"), CancellationToken.None);

            Assert.Equal("Hallo Welt.", result.Result.Text);
            Assert.Equal("de", result.Result.Language);
            Assert.Equal(2, result.Result.Segments.Count);
            Assert.Equal(TranscriptionProviderKind.Groq, result.Provider);
            Assert.Equal(GroqModels.Fast, result.ModelId);
            Assert.Equal("https://api.groq.com/openai/v1/audio/transcriptions", handler.LastRequest!.RequestUri!.ToString());
            Assert.Equal("Bearer " + Secret, handler.LastAuthorization);
            Assert.Contains("whisper-large-v3-turbo", handler.LastBody);
            Assert.DoesNotContain(Secret, handler.LastBody);
        }
        finally { File.Delete(wave); }
    }

    [Fact]
    public async Task SegmentLogProbabilitiesBecomeConfidence()
    {
        var wave = TempWave();
        try
        {
            using var provider = Provider(new StubHandler(request => Json(request, """
                {"text":"Hallo Welt.","language":"german","duration":2,
                 "segments":[{"start":0,"end":1,"text":"Hallo","avg_logprob":-0.1},{"start":1,"end":2,"text":"Welt.","avg_logprob":-0.3}]}
                """)));
            var result = await provider.TranscribeAsync(new TranscriptionJob(wave, "de", ""), CancellationToken.None);
            Assert.Equal(Math.Exp(-0.2), result.Result.Confidence!.Value, 3);
        }
        finally { File.Delete(wave); }
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, ProviderFailureKind.InvalidKey)]
    [InlineData(HttpStatusCode.Forbidden, ProviderFailureKind.InvalidKey)]
    [InlineData(HttpStatusCode.TooManyRequests, ProviderFailureKind.RateLimit)]
    [InlineData(HttpStatusCode.NotFound, ProviderFailureKind.ModelUnavailable)]
    [InlineData(HttpStatusCode.RequestEntityTooLarge, ProviderFailureKind.AudioTooLarge)]
    [InlineData(HttpStatusCode.GatewayTimeout, ProviderFailureKind.Timeout)]
    [InlineData(HttpStatusCode.InternalServerError, ProviderFailureKind.Server)]
    public async Task HttpFailuresBecomeSafeUserFacingCategories(HttpStatusCode status, ProviderFailureKind expected)
    {
        var wave = TempWave();
        try
        {
            using var provider = Provider(new StubHandler(request => Json(request, "{}", status)));
            var error = await Assert.ThrowsAsync<TranscriptionProviderException>(() => provider.TranscribeAsync(new TranscriptionJob(wave, "de", ""), CancellationToken.None));
            Assert.Equal(expected, error.Kind);
            Assert.DoesNotContain(Secret, error.Message);
        }
        finally { File.Delete(wave); }
    }

    [Fact]
    public async Task NoNetworkBecomesOffline()
    {
        var wave = TempWave();
        try
        {
            using var provider = Provider(new StubHandler(_ => throw new HttpRequestException("no network")));
            var error = await Assert.ThrowsAsync<TranscriptionProviderException>(() => provider.TranscribeAsync(new TranscriptionJob(wave, "de", ""), CancellationToken.None));
            Assert.Equal(ProviderFailureKind.Offline, error.Kind);
            Assert.DoesNotContain(Secret, error.Message);
        }
        finally { File.Delete(wave); }
    }

    [Fact]
    public async Task ADeadlineBecomesTimeoutInsteadOfAHang()
    {
        var wave = TempWave();
        try
        {
            using var provider = Provider(new StubHandler(request => Json(request, "{}"), delay: TimeSpan.FromMilliseconds(600)), timeout: TimeSpan.FromMilliseconds(40));
            var error = await Assert.ThrowsAsync<TranscriptionProviderException>(() => provider.TranscribeAsync(new TranscriptionJob(wave, "de", ""), CancellationToken.None));
            Assert.Equal(ProviderFailureKind.Timeout, error.Kind);
        }
        finally { File.Delete(wave); }
    }

    [Fact]
    public async Task AHugeDurationInTheResponseIsClampedInsteadOfOverflowing()
    {
        var wave = TempWave();
        try
        {
            using var provider = Provider(new StubHandler(request => Json(request, """
                {"text":"Hallo","duration":1e308,"segments":[{"start":1e308,"end":1e308,"text":"Hallo"}]}
                """)));
            var result = await provider.TranscribeAsync(new TranscriptionJob(wave, "de", ""), CancellationToken.None);
            Assert.True(result.Result.Duration <= TimeSpan.FromDays(1));
            Assert.All(result.Result.Segments, segment => Assert.True(segment.End <= TimeSpan.FromDays(1)));
        }
        finally { File.Delete(wave); }
    }

    [Fact]
    public async Task ACanceledCallerIsNotReportedAsTimeout()
    {
        var wave = TempWave();
        try
        {
            using var provider = Provider(new StubHandler(request => Json(request, "{}"), delay: TimeSpan.FromMilliseconds(600)), timeout: TimeSpan.FromSeconds(5));
            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(40));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => provider.TranscribeAsync(new TranscriptionJob(wave, "de", ""), cts.Token));
        }
        finally { File.Delete(wave); }
    }

    [Fact]
    public async Task KeyValidationUsesTheModelsEndpointAndRejectsABadKey()
    {
        var handler = new StubHandler(request => Json(request, "{}", HttpStatusCode.Unauthorized));
        using var provider = Provider(handler);
        var error = await Assert.ThrowsAsync<TranscriptionProviderException>(() => provider.ValidateKeyAsync(Secret, CancellationToken.None));
        Assert.Equal(ProviderFailureKind.InvalidKey, error.Kind);
        Assert.Equal("https://api.groq.com/openai/v1/models", handler.LastRequest!.RequestUri!.ToString());
        Assert.DoesNotContain(Secret, error.Message);
    }

    [Fact]
    public async Task SmartCleanupUsesTheFastChatModelWithZeroTemperature()
    {
        var handler = new StubHandler(request => Json(request, """{"choices":[{"message":{"content":"um 12 Uhr"}}]}"""));
        using var cleanup = new GroqTextCleanup(new HttpClient(handler), () => Secret);
        var result = await cleanup.CleanupAsync("um 10 nein um 12 Uhr", CancellationToken.None);
        Assert.Equal("um 12 Uhr", result);
        Assert.Equal("https://api.groq.com/openai/v1/chat/completions", handler.LastRequest!.RequestUri!.ToString());
        Assert.Equal("Bearer " + Secret, handler.LastAuthorization);
        Assert.Contains("llama-3.1-8b-instant", handler.LastBody);
        Assert.Contains("\"temperature\":0", handler.LastBody);
        Assert.Contains("Selbstkorrekturen", handler.LastBody);
        // The key travels in the header only.
        Assert.DoesNotContain(Secret, handler.LastBody);
    }

    [Fact]
    public async Task SmartCleanupKeepsTheSourceOnHttpFailure()
    {
        var handler = new StubHandler(request => Json(request, "{}", HttpStatusCode.TooManyRequests));
        using var cleanup = new GroqTextCleanup(new HttpClient(handler), () => Secret);
        Assert.Equal("um 10 nein um 12 Uhr", await cleanup.CleanupAsync("um 10 nein um 12 Uhr", CancellationToken.None));
    }

    [Theory]
    [InlineData("Hallo Welt", "Hallo Welt", true)]
    [InlineData("Hallo Welt", "Hier ist der Text: Hallo Welt", false)]
    [InlineData("Hallo Welt", "\"Hallo Welt\"", false)]
    [InlineData("Hallo Welt", "```Hallo Welt```", false)]
    [InlineData("Hallo Welt", "", false)]
    public void SmartCleanupRejectsUncleanAnswers(string source, string candidate, bool accepted)
        => Assert.Equal(accepted, GroqTextCleanup.Accept(source, candidate));

    [Fact]
    public void TheRecommendedModelIsTheDefault()
    {
        var resolved = GroqModels.Resolve("");
        Assert.Equal(GroqModels.Fast, resolved.Id);
        Assert.True(resolved.Recommended);
    }
}
