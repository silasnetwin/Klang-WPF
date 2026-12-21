using Klang.Core;
using Klang.Transcription;
using Xunit;

namespace Klang.Tests;

public sealed class ReferenceSampleTests
{
    [Fact]
    public void AnExactTranscriptScoresOneHundred()
        => Assert.Equal(100, ReferenceSample.WordAccuracy(ReferenceSample.GermanText, ReferenceSample.GermanText));

    [Fact]
    public void CaseAndPunctuationDoNotMatter()
        => Assert.Equal(100, ReferenceSample.WordAccuracy("Guten Morgen, Anna!", "guten morgen anna"));

    [Theory]
    [InlineData("eins zwei drei vier", "eins zwei drei vier", 100)]
    [InlineData("eins zwei drei vier", "eins zwei drei", 75)]
    [InlineData("eins zwei drei vier", "eins zwei drei fünf", 75)]
    [InlineData("eins zwei drei vier", "eins zwei drei vier fünf", 75)]
    [InlineData("eins zwei drei vier", "", 0)]
    public void WordErrorRateCountsSubstitutionsInsertionsAndDeletions(string reference, string hypothesis, double expected)
        => Assert.Equal(expected, ReferenceSample.WordAccuracy(reference, hypothesis), 3);

    [Fact]
    public void AnEmptyReferenceHasNoAccuracy()
        => Assert.Equal(0, ReferenceSample.WordAccuracy("", "irgendwas"));

    [Fact]
    public async Task TheGermanReferenceIsRecognizedWithConfidence()
    {
        var model = Environment.GetEnvironmentVariable("KLANG_REFERENCE_MODEL");
        var wave = Environment.GetEnvironmentVariable("KLANG_REFERENCE_WAV");
        // Optional integration gate: a real model and the embedded reference WAV.
        if (string.IsNullOrWhiteSpace(model) || string.IsNullOrWhiteSpace(wave) || !File.Exists(model) || !File.Exists(wave)) return;
        using var engine = new WhisperEngine();
        engine.ConfigureBackend(ProcessingDevice.Cpu, 4);
        await engine.WarmAsync(model, CancellationToken.None);
        var result = await engine.TranscribeAsync(wave, model, "de", "", true, CancellationToken.None);
        var accuracy = ReferenceSample.WordAccuracy(ReferenceSample.GermanText, result.Text);
        Assert.True(accuracy >= 70, $"Reference accuracy was {accuracy:0.#}% for '{result.Text}'.");
        Assert.NotNull(result.Confidence);
    }
}
