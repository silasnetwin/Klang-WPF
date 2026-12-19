using Klang.Core;
using Klang.Meetings;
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
        var segments = new[] { new TranscriptSegment(TimeSpan.Zero, TimeSpan.FromSeconds(30), "Hallo zusammen.") };
        var labeled = await diarization.LabelAsync(wave, segments, model, CancellationToken.None);
        var result = Assert.Single(labeled);
        Assert.StartsWith("Speaker", result.Speaker);
    }
}
