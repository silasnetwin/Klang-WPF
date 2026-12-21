using NAudio.Wave;
using Klang.Audio;
using Xunit;
namespace Klang.Tests;

public class AudioQualityTests
{
    [Fact]
    public void ResamplingPreservesSpeechBandAndDuration()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".wav");
        try
        {
            var tone = new NAudio.Wave.SampleProviders.SignalGenerator(48000, 2) { Frequency = 5000, Gain = .25, Type = NAudio.Wave.SampleProviders.SignalGeneratorType.Sin };
            var source = new NAudio.Wave.SampleProviders.OffsetSampleProvider(tone) { Take = TimeSpan.FromSeconds(1) };
            WaveFileWriter.CreateWaveFile16(path, AudioFiles.Mono16k(source));
            using var reader = new WaveFileReader(path); Assert.Equal(16000, reader.WaveFormat.SampleRate); Assert.Equal(1, reader.WaveFormat.Channels);
            var signal = AudioFiles.Analyze(path, default); Assert.InRange(signal.Duration.TotalSeconds, .99, 1.01); Assert.InRange(signal.Rms, .14, .20);
        }
        finally { File.Delete(path); }
    }
    private sealed class Stereo(float left, float right, int rate) : NAudio.Wave.ISampleProvider
    {
        private readonly long total = rate;
        private long written;
        public NAudio.Wave.WaveFormat WaveFormat { get; } = NAudio.Wave.WaveFormat.CreateIeeeFloatWaveFormat(rate, 2);
        public int Read(float[] buffer, int offset, int count)
        {
            var frames = (int)Math.Min(count / 2, total - written);
            for (var index = 0; index < frames; index++)
            {
                var phase = 2 * Math.PI * 1000 * (written + index) / rate;
                buffer[offset + index * 2] = left * (float)Math.Sin(phase);
                buffer[offset + index * 2 + 1] = right * (float)Math.Sin(phase);
            }
            written += frames;
            return frames * 2;
        }
    }

    [Fact]
    public void StereoChannelsAreAveragedBeforeResampling()
    {
        var both = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".wav");
        var leftOnly = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".wav");
        try
        {
            WaveFileWriter.CreateWaveFile16(both, AudioFiles.Mono16k(new Stereo(.4f, .4f, 48000)));
            WaveFileWriter.CreateWaveFile16(leftOnly, AudioFiles.Mono16k(new Stereo(.4f, 0f, 48000)));
            using (var reader = new WaveFileReader(both)) { Assert.Equal(16000, reader.WaveFormat.SampleRate); Assert.Equal(1, reader.WaveFormat.Channels); }
            var full = AudioFiles.Analyze(both, default);
            var half = AudioFiles.Analyze(leftOnly, default);
            Assert.InRange(full.Duration.TotalSeconds, .99, 1.01);
            Assert.InRange(half.Rms / full.Rms, .45, .55);
        }
        finally { File.Delete(both); File.Delete(leftOnly); }
    }

    [Fact]
    public void SilentShortRecordingIsRecognizableWithoutLoadingAModel()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".wav");
        try { using (var writer = new WaveFileWriter(path, new WaveFormat(16000, 16, 1))) writer.Write(new byte[6400], 0, 6400); var signal = AudioFiles.Analyze(path, default); Assert.Equal(0, signal.Rms); Assert.Equal(.2, signal.Duration.TotalSeconds, 3); }
        finally { File.Delete(path); }
    }
}
