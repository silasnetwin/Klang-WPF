using Klang.App;
using Klang.Core;
using NAudio.Wave;
using Xunit;

namespace Klang.Tests;

public sealed class DictationChunkerTests
{
    private sealed class FakeEngine : ITranscriptionEngine
    {
        private int calls;
        public int Calls => Volatile.Read(ref calls);
        public bool Fail { get; init; }
        public double? Confidence { get; init; }
        public string? ReportedLanguage { get; init; }
        public Task<TranscriptionResult> TranscribeAsync(string waveFile, string modelPath, string language, string prompt, bool keepLoaded, CancellationToken token)
        {
            var index = Interlocked.Increment(ref calls);
            if (Fail) throw new InvalidOperationException("engine failed");
            return Task.FromResult(new TranscriptionResult("teil" + index, ReportedLanguage ?? language, TimeSpan.FromSeconds(1), []) { Confidence = Confidence });
        }
        public void Dispose() { }
    }

    private sealed class Samples(float[] values) : ISampleProvider
    {
        private int position;
        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(16000, 1);
        public int Read(float[] buffer, int offset, int count)
        {
            var available = Math.Min(count, values.Length - position);
            if (available <= 0) return 0;
            Array.Copy(values, position, buffer, offset, available);
            position += available;
            return available;
        }
    }

    private static string WriteWave(string directory, int seconds, bool toneOnly)
    {
        var path = Path.Combine(directory, "mic.wav");
        var samples = new float[16000 * seconds];
        for (var index = 0; index < samples.Length; index++)
        {
            // 12 s tone, 1 s pause; the tone-only file never offers a quiet cut.
            var second = index / 16000;
            var silent = !toneOnly && second % 13 == 12;
            samples[index] = silent ? 0 : (float)(Math.Sin(2 * Math.PI * 220 * index / 16000.0) * .2);
        }
        WaveFileWriter.CreateWaveFile16(path, new Samples(samples));
        return path;
    }

    private static string NewDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "Klang-chunker-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    [Fact]
    public async Task SpeechIsTranscribedWhileTheFileKeepsGrowing()
    {
        var directory = NewDirectory();
        try
        {
            var engine = new FakeEngine { Confidence = .8 };
            using var lifetime = new CancellationTokenSource();
            var chunker = new DictationChunker(WriteWave(directory, 30, toneOnly: false), engine, "model", "de", "Testprompt", lifetime.Token);
            chunker.Start();
            var deadline = DateTime.UtcNow.AddSeconds(10);
            while (chunker.Chunks == 0 && DateTime.UtcNow < deadline) await Task.Delay(50);
            var result = await chunker.StopAsync();
            Assert.True(result.Usable);
            Assert.True(result.Chunks > 0);
            Assert.True(result.ConsumedSamples > 0);
            Assert.Contains("teil", result.Text);
            Assert.True(engine.Calls > 0);
            Assert.Equal(.8, result.MinConfidence!.Value, 3);
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact]
    public async Task LowConfidenceChunksAreDiscarded()
    {
        var directory = NewDirectory();
        try
        {
            using var lifetime = new CancellationTokenSource();
            var chunker = new DictationChunker(WriteWave(directory, 30, toneOnly: false), new FakeEngine { Confidence = .1 }, "model", "de", "Testprompt", lifetime.Token);
            chunker.Start();
            var deadline = DateTime.UtcNow.AddSeconds(10);
            while (!chunker.HasFailed && DateTime.UtcNow < deadline) await Task.Delay(50);
            Assert.False((await chunker.StopAsync()).Usable);
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact]
    public async Task ChunksInAnotherLanguageAreDiscarded()
    {
        var directory = NewDirectory();
        try
        {
            using var lifetime = new CancellationTokenSource();
            var chunker = new DictationChunker(WriteWave(directory, 30, toneOnly: false), new FakeEngine { ReportedLanguage = "en" }, "model", "de", "Testprompt", lifetime.Token);
            chunker.Start();
            var deadline = DateTime.UtcNow.AddSeconds(10);
            while (!chunker.HasFailed && DateTime.UtcNow < deadline) await Task.Delay(50);
            Assert.False((await chunker.StopAsync()).Usable);
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact]
    public async Task ContinuousSpeechKeepsTheWholeTail()
    {
        var directory = NewDirectory();
        try
        {
            using var lifetime = new CancellationTokenSource();
            var chunker = new DictationChunker(WriteWave(directory, 60, toneOnly: true), new FakeEngine(), "model", "de", "Testprompt", lifetime.Token);
            chunker.Start();
            var result = await chunker.StopAsync();
            Assert.True(result.Usable);
            Assert.Equal(0, result.Chunks);
            Assert.Equal(0, result.ConsumedSamples);
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact]
    public async Task AnEngineFailureDiscardsThePartialChunks()
    {
        var directory = NewDirectory();
        try
        {
            using var lifetime = new CancellationTokenSource();
            var chunker = new DictationChunker(WriteWave(directory, 30, toneOnly: false), new FakeEngine { Fail = true }, "model", "de", "Testprompt", lifetime.Token);
            chunker.Start();
            var deadline = DateTime.UtcNow.AddSeconds(10);
            while (!chunker.HasFailed && DateTime.UtcNow < deadline) await Task.Delay(50);
            var result = await chunker.StopAsync();
            Assert.False(result.Usable);
            Assert.Equal("", result.Text);
        }
        finally { Directory.Delete(directory, true); }
    }
}
