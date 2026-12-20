using Klang.Core;
using Klang.Meetings;
using NAudio.Wave;
using Xunit;

namespace Klang.Tests;

public sealed class SpeakerDiarizationTests
{
    [Fact]
    public async Task RealWeSpeakerModelLabelsSegments()
    {
        var model = Environment.GetEnvironmentVariable("KLANG_WESPEAKER_MODEL");
        var wave = Environment.GetEnvironmentVariable("KLANG_WESPEAKER_WAV");
        // Optional local integration gate: needs the official ~25 MB model and a 16 kHz WAV.
        if (string.IsNullOrWhiteSpace(model) || string.IsNullOrWhiteSpace(wave) || !File.Exists(model) || !File.Exists(wave)) return;
        using var diarization = new SpeakerDiarization();
        var segments = new[]
        {
            new TranscriptSegment(TimeSpan.Zero, TimeSpan.FromSeconds(3), "Langer Abschnitt."),
            new TranscriptSegment(TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(4.5), "Kurz.")
        };
        var labeled = await diarization.LabelAsync(wave, segments, model, CancellationToken.None);
        Assert.Equal(2, labeled.Count);
        Assert.StartsWith("Speaker", labeled[0].Speaker);
        // Segments shorter than a second stay explicitly unknown instead of guessing.
        Assert.Equal("Unknown speaker", labeled[1].Speaker);
    }

    [Fact]
    public async Task StereoAudioIsRejectedBeforeTheModelLoads()
    {
        var path = Path.Combine(Path.GetTempPath(), "Klang-stereo-" + Guid.NewGuid().ToString("N") + ".wav");
        try
        {
            using (var writer = new WaveFileWriter(path, WaveFormat.CreateIeeeFloatWaveFormat(16000, 2)))
                writer.Write(new byte[16000 * 2 * 4], 0, 16000 * 2 * 4);
            using var diarization = new SpeakerDiarization();
            var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
                diarization.LabelAsync(path, [new TranscriptSegment(TimeSpan.Zero, TimeSpan.FromSeconds(1), "x")], "missing.onnx", CancellationToken.None));
            Assert.Contains("mono", error.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }
}
