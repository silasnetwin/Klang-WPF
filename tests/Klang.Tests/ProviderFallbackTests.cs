using Klang.Core;
using Xunit;

namespace Klang.Tests;

public sealed class ProviderFallbackTests
{
    private static readonly TranscriptionJob Job = new("wave.wav", "de", "");

    private sealed class FakeLocal(bool available, string text = "lokal") : ITranscriptionProvider
    {
        public TranscriptionProviderKind Kind => TranscriptionProviderKind.Local;
        public string DisplayName => "Lokal";
        public string ActiveModel => "small";
        public bool IsAvailable => available;
        public Task<ProviderResult> TranscribeAsync(TranscriptionJob job, CancellationToken token) =>
            Task.FromResult(new ProviderResult(new TranscriptionResult(text, "de", TimeSpan.FromSeconds(1), []), TranscriptionProviderKind.Local, "small", "de"));
    }

    private sealed class FakeCloud(bool hasKey, Exception? failure = null) : ICloudTranscriptionProvider
    {
        public TranscriptionProviderKind Kind => TranscriptionProviderKind.Groq;
        public string DisplayName => "Groq";
        public string ActiveModel => "whisper-large-v3-turbo";
        public bool IsAvailable => hasKey;
        public bool HasKey => hasKey;
        public IReadOnlyList<ProviderModel> Models => [];
        public Task ValidateKeyAsync(string key, CancellationToken token) => Task.CompletedTask;
        public Task<ProviderResult> TranscribeAsync(TranscriptionJob job, CancellationToken token) =>
            failure is null
                ? Task.FromResult(new ProviderResult(new TranscriptionResult("cloud", "de", TimeSpan.FromSeconds(1), []), TranscriptionProviderKind.Groq, "whisper-large-v3-turbo", "de"))
                : Task.FromException<ProviderResult>(failure);
    }

    [Fact]
    public async Task ACloudSuccessIsReturnedWithoutTouchingLocal()
    {
        var result = await ProviderFallback.RunAsync(new FakeLocal(true), new FakeCloud(true), Job, preferCloud: true, notice: null, CancellationToken.None);
        Assert.Equal("cloud", result.Result.Text);
        Assert.Equal(TranscriptionProviderKind.Groq, result.Provider);
    }

    [Theory]
    [InlineData(ProviderFailureKind.RateLimit)]
    [InlineData(ProviderFailureKind.Offline)]
    [InlineData(ProviderFailureKind.InvalidKey)]
    [InlineData(ProviderFailureKind.Timeout)]
    [InlineData(ProviderFailureKind.ModelUnavailable)]
    public async Task ARecoverableCloudFailureFallsBackToLocalWithANotice(ProviderFailureKind kind)
    {
        string? notice = null;
        var failure = new TranscriptionProviderException(kind, "Cloud-Fehler.");
        var result = await ProviderFallback.RunAsync(new FakeLocal(true), new FakeCloud(true, failure), Job, preferCloud: true, value => notice = value, CancellationToken.None);
        Assert.Equal("lokal", result.Result.Text);
        Assert.Equal(TranscriptionProviderKind.Local, result.Provider);
        Assert.Contains("Lokale Transkription übernimmt", notice);
    }

    [Fact]
    public async Task AMissingKeyUsesLocalDirectly()
    {
        string? notice = null;
        var result = await ProviderFallback.RunAsync(new FakeLocal(true), new FakeCloud(false), Job, preferCloud: true, value => notice = value, CancellationToken.None);
        Assert.Equal("lokal", result.Result.Text);
        Assert.Contains("Kein Groq-API-Key", notice);
    }

    [Fact]
    public async Task WithoutAPreferredCloudTheLocalEngineRunsSilently()
    {
        string? notice = null;
        var result = await ProviderFallback.RunAsync(new FakeLocal(true), new FakeCloud(true), Job, preferCloud: false, value => notice = value, CancellationToken.None);
        Assert.Equal("lokal", result.Result.Text);
        Assert.Null(notice);
    }

    [Fact]
    public async Task WithoutALocalEngineTheCloudErrorIsShownInsteadOfCrashing()
    {
        var failure = new TranscriptionProviderException(ProviderFailureKind.RateLimit, "Rate Limit erreicht.");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ProviderFallback.RunAsync(new FakeLocal(false), new FakeCloud(true, failure), Job, preferCloud: true, notice: null, CancellationToken.None));
        Assert.Contains("Rate Limit", error.Message);
    }

    [Fact]
    public async Task CancellationIsNeverTurnedIntoAFallback()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ProviderFallback.RunAsync(new FakeLocal(true), new FakeCloud(true, new OperationCanceledException()), Job, preferCloud: true, notice: null, CancellationToken.None));
    }
}
