using System.Text;
using Klang.Audio;
using Klang.Core;
using Klang.Storage;
using Klang.Transcription;
using NAudio.Wave;

namespace Klang.App;

/// <summary>
/// Transcribes silence-bounded chunks of the growing microphone file while the user is
/// still speaking. At stop the caller only has to transcribe the tail from
/// <see cref="ChunkResult.ConsumedSamples"/> onward. Cuts happen in silence, never in a
/// word, and a recording without a usable pause simply keeps growing for the final pass.
/// </summary>
internal sealed class DictationChunker : IDisposable
{
    internal sealed record ChunkResult(string Text, long ConsumedSamples, int Chunks, bool Usable, double? MinConfidence);

    private const int SampleRate = 16_000;
    private const int FrameSamples = 320;      // 20 ms
    private const int QuietFrames = 20;        // 400 ms of silence
    private const int MinChunkSamples = SampleRate * 10;
    private const int MaxPendingSamples = SampleRate * 45;
    private const double QuietThreshold = .008;

    private readonly string capturePath;
    private readonly ITranscriptionEngine speech;
    private readonly string modelPath;
    private readonly string language;
    private readonly string prompt;
    private readonly CancellationToken lifetime;
    private readonly CancellationTokenSource stopReading = new();
    private readonly List<float> pending = [];
    private readonly StringBuilder text = new();
    private readonly object gate = new();
    private Task loop = Task.CompletedTask;
    private long consumed;
    private int chunks;
    private double? minConfidence;
    private bool failed;
    private bool started;

    internal DictationChunker(string capturePath, ITranscriptionEngine speech, string modelPath, string language, string prompt, CancellationToken lifetime)
    {
        this.capturePath = capturePath;
        this.speech = speech;
        this.modelPath = modelPath;
        this.language = language;
        this.prompt = prompt;
        this.lifetime = lifetime;
    }

    internal int Chunks { get { lock (gate) return chunks; } }

    internal void Start()
    {
        if (started) throw new InvalidOperationException("The chunker was already started.");
        started = true;
        loop = Task.Run(ReadLoopAsync);
    }

    /// <summary>Stops reading, lets an in-flight chunk finish and returns the merged text.</summary>
    internal async Task<ChunkResult> StopAsync()
    {
        stopReading.Cancel();
        try { await loop.ConfigureAwait(false); }
        catch (OperationCanceledException) { }
        lock (gate)
            return failed ? new("", 0, chunks, false, null) : new(text.ToString().Trim(), consumed, chunks, true, minConfidence);
    }

    private async Task ReadLoopAsync()
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(lifetime, stopReading.Token);
        var token = linked.Token;
        GrowingWaveFileReader? wave = null;
        try
        {
            for (var attempt = 0; attempt < 50 && wave is null && !token.IsCancellationRequested; attempt++)
            {
                if (File.Exists(capturePath)) wave = GrowingWaveFileReader.TryOpen(capturePath);
                if (wave is null) await Task.Delay(100, token).ConfigureAwait(false);
            }
            if (wave is null) return;
            using (wave)
            {
                var provider = AudioFiles.Mono16k(wave);
                var buffer = new float[8192];
                while (!token.IsCancellationRequested)
                {
                    var read = provider.Read(buffer, 0, buffer.Length);
                    if (read <= 0) { await Task.Delay(80, token).ConfigureAwait(false); continue; }
                    for (var index = 0; index < read; index++) pending.Add(buffer[index]);
                    if (pending.Count < MinChunkSamples) continue;
                    // No pause in 45 s: give the rest to the final pass instead of cutting a word.
                    if (pending.Count > MaxPendingSamples) break;
                    if (QuietStart() is int cut)
                    {
                        await TranscribeAsync(cut).ConfigureAwait(false);
                        if (HasFailed) break;
                    }
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception error)
        {
            lock (gate) failed = true;
            SafeLog.Write("Chunking", error);
        }
    }

    internal bool HasFailed { get { lock (gate) return failed; } }

    /// <summary>Start of the trailing silence run, or null when the newest audio is not quiet.</summary>
    private int? QuietStart()
    {
        var end = pending.Count;
        var quietSamples = QuietFrames * FrameSamples;
        if (end < quietSamples || Rms(end - quietSamples, quietSamples) >= QuietThreshold) return null;
        var start = end - quietSamples;
        while (start - FrameSamples >= MinChunkSamples && Rms(start - FrameSamples, FrameSamples) < QuietThreshold) start -= FrameSamples;
        return Math.Max(MinChunkSamples, start);
    }

    private double Rms(int start, int count)
    {
        double sum = 0;
        for (var index = start; index < start + count; index++)
        {
            var value = pending[index];
            if (float.IsFinite(value)) sum += (double)value * value;
        }
        return Math.Sqrt(sum / Math.Max(1, count));
    }

    private async Task TranscribeAsync(int cut)
    {
        var data = pending.GetRange(0, cut).ToArray();
        pending.RemoveRange(0, cut);
        var path = Path.Combine(Path.GetTempPath(), "klang-chunk-" + Guid.NewGuid().ToString("N") + ".wav");
        try
        {
            WaveFileWriter.CreateWaveFile16(path, new FloatProvider(data, SampleRate));
            // The window lifetime, not the read token: a chunk already running when the
            // user stops must finish so its text counts.
            // The same language anchor as the final pass keeps chunks from drifting.
            var result = await speech.TranscribeAsync(path, modelPath, language, prompt, true, lifetime).ConfigureAwait(false);
            // A chunk in another language or with very low confidence is a hallucination:
            // discard all chunk work and let the caller redo the full recording.
            var reported = result.Language ?? "";
            if (language != "auto" && reported.Length > 0 && reported != "auto" && !reported.Equals(language, StringComparison.OrdinalIgnoreCase))
            {
                lock (gate) failed = true;
                return;
            }
            if (result.Confidence is double confidence && confidence < .40)
            {
                lock (gate) failed = true;
                return;
            }
            lock (gate)
            {
                consumed += cut;
                chunks++;
                if (result.Confidence is double measured)
                    minConfidence = minConfidence is double old ? Math.Min(old, measured) : measured;
                if (!string.IsNullOrWhiteSpace(result.Text)) text.Append(result.Text.Trim()).Append(' ');
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { throw; }
        catch (Exception error)
        {
            lock (gate) failed = true;
            SafeLog.Write("Chunking", error);
        }
        finally { try { if (File.Exists(path)) File.Delete(path); } catch (IOException) { } }
    }

    public void Dispose() => stopReading.Cancel();

    private sealed class FloatProvider(float[] samples, int rate) : ISampleProvider
    {
        private int position;
        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(rate, 1);
        public int Read(float[] buffer, int offset, int count)
        {
            var available = Math.Min(count, samples.Length - position);
            if (available <= 0) return 0;
            Array.Copy(samples, position, buffer, offset, available);
            position += available;
            return available;
        }
    }
}
