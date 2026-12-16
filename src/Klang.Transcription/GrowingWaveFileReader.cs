using NAudio.Wave;

namespace Klang.Transcription;

/// <summary>
/// Streams mono float samples from the PCM WAV file the microphone capture is still writing.
/// The header is parsed once, then every <see cref="Read"/> converts the bytes that arrived
/// since the last call. Reads return 0 while the writer has produced nothing new.
/// </summary>
public sealed class GrowingWaveFileReader : ISampleProvider, IDisposable
{
    private readonly FileStream stream;
    private readonly object gate = new();
    private readonly byte[] readBuffer = new byte[64 * 1024];
    private readonly List<byte> pending = [];
    private readonly int channels;
    private readonly int bitsPerSample;
    private readonly int bytesPerSample;
    private readonly int blockAlign;
    private readonly bool floatSamples;
    private bool disposed;

    public WaveFormat WaveFormat { get; }

    private GrowingWaveFileReader(FileStream stream, int sampleRate, int channels, int bitsPerSample, int blockAlign, bool floatSamples)
    {
        this.stream = stream;
        this.channels = channels;
        this.bitsPerSample = bitsPerSample;
        this.blockAlign = blockAlign;
        this.floatSamples = floatSamples;
        bytesPerSample = bitsPerSample / 8;
        // The reader always mixes all channels down to mono; a resampler can follow it.
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, 1);
    }

    /// <summary>Opens a capture file for shared reading, or returns null for a non-PCM header or locked file.</summary>
    public static GrowingWaveFileReader? TryOpen(string path)
    {
        FileStream? stream = null;
        try
        {
            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096);
            if (!TryReadHeader(stream, out var header))
            {
                stream.Dispose();
                return null;
            }
            return new GrowingWaveFileReader(stream, header.SampleRate, header.Channels, header.BitsPerSample, header.BlockAlign, header.FloatSamples);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            stream?.Dispose();
            return null;
        }
    }

    public int Read(float[] buffer, int offset, int count)
    {
        lock (gate)
        {
            if (disposed || count <= 0) return 0;
            var produced = 0;
            while (produced < count)
            {
                var wanted = Math.Max(blockAlign, (count - produced) * blockAlign - pending.Count);
                var read = stream.Read(readBuffer, 0, Math.Min(readBuffer.Length, wanted));
                if (read <= 0) break;
                for (var index = 0; index < read; index++) pending.Add(readBuffer[index]);
                var frames = Math.Min(pending.Count / blockAlign, count - produced);
                if (frames == 0) continue;
                var bytes = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(pending);
                for (var frame = 0; frame < frames; frame++)
                    buffer[offset + produced + frame] = MixFrame(bytes.Slice(frame * blockAlign, blockAlign));
                produced += frames;
                pending.RemoveRange(0, frames * blockAlign);
            }
            return produced;
        }
    }

    private float MixFrame(ReadOnlySpan<byte> frame)
    {
        double sum = 0;
        for (var channel = 0; channel < channels; channel++)
        {
            var sample = frame.Slice(channel * bytesPerSample, bytesPerSample);
            var value = bitsPerSample switch
            {
                8 => (sample[0] - 128) / 128f,
                16 => BitConverter.ToInt16(sample) / 32768f,
                24 => ToInt24(sample) / 8388608f,
                32 => floatSamples ? BitConverter.ToSingle(sample) : BitConverter.ToInt32(sample) / 2147483648f,
                _ => 0f
            };
            if (float.IsFinite(value)) sum += value;
        }
        return (float)(sum / channels);
    }

    private static int ToInt24(ReadOnlySpan<byte> sample)
    {
        var value = sample[0] | sample[1] << 8 | sample[2] << 16;
        return (value & 0x800000) == 0 ? value : value | unchecked((int)0xFF000000);
    }

    private static bool TryReadHeader(FileStream stream, out (int SampleRate, int Channels, int BitsPerSample, int BlockAlign, bool FloatSamples) header)
    {
        header = default;
        var data = new byte[4096];
        var length = stream.Read(data, 0, data.Length);
        if (length < 12 || Ascii(data, 0) != "RIFF" || Ascii(data, 8) != "WAVE") return false;
        ushort format = 0, channels = 0, blockAlign = 0, bits = 0;
        uint sampleRate = 0;
        var position = 12;
        while (position + 8 <= length)
        {
            var id = Ascii(data, position);
            var size = BitConverter.ToUInt32(data, position + 4);
            var body = position + 8;
            if (id == "fmt ")
            {
                if (body + 16 > length) return false;
                format = BitConverter.ToUInt16(data, body);
                channels = BitConverter.ToUInt16(data, body + 2);
                sampleRate = BitConverter.ToUInt32(data, body + 4);
                blockAlign = BitConverter.ToUInt16(data, body + 12);
                bits = BitConverter.ToUInt16(data, body + 14);
                // WAVE_FORMAT_EXTENSIBLE keeps the real format tag in the subformat GUID.
                if (format == 0xFFFE && body + 26 <= length) format = BitConverter.ToUInt16(data, body + 24);
            }
            else if (id == "data")
            {
                if (channels == 0 || sampleRate < 8000 || bits is not (8 or 16 or 24 or 32)) return false;
                if (blockAlign < channels * (bits / 8)) return false;
                header = ((int)sampleRate, channels, bits, blockAlign, format == 3);
                stream.Position = body;
                return true;
            }
            if (size > int.MaxValue) return false;
            position = body + (int)size + (int)(size % 2);
        }
        return false;
    }

    private static string Ascii(byte[] data, int offset) => System.Text.Encoding.ASCII.GetString(data, offset, 4);

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            try { stream.Dispose(); } catch (Exception) { }
        }
    }
}
