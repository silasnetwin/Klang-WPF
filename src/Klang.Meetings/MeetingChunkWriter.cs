using System.Threading.Channels;
using NAudio.Wave;

namespace Klang.Meetings;

/// <summary>
/// Writes captured audio chunks on a background worker. The WASAPI callback only copies
/// bytes into a bounded queue, so a slow disk can never silently stall audio capture.
/// </summary>
internal sealed class MeetingChunkWriter
{
    private readonly Channel<(byte[] Data, TimeSpan Offset)> queue;
    private readonly ChannelWriter<AudioChunk> output;
    private readonly string directory, source;
    private readonly WaveFormat format;
    private readonly Action<string> error;
    private readonly Task worker;

    public MeetingChunkWriter(string directory, string source, WaveFormat format, ChannelWriter<AudioChunk> output, Action<string> error, int capacity = 4)
    {
        this.directory = directory;
        this.source = source;
        this.format = format;
        this.output = output;
        this.error = error;
        queue = Channel.CreateBounded<(byte[], TimeSpan)>(new BoundedChannelOptions(capacity) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });
        worker = Task.Run(WriteLoopAsync);
    }

    public bool TryEnqueue(byte[] data, TimeSpan offset) => queue.Writer.TryWrite((data, offset));
    public void Complete() => queue.Writer.TryComplete();
    public Task Completion => worker;

    private async Task WriteLoopAsync()
    {
        await foreach (var (data, offset) in queue.Reader.ReadAllAsync())
        {
            var path = Path.Combine(directory, Guid.NewGuid() + ".wav");
            try
            {
                using (var writer = new WaveFileWriter(path, format)) writer.Write(data, 0, data.Length);
                if (!output.TryWrite(new(path, offset, source)))
                {
                    try { File.Delete(path); } catch (IOException) { }
                    error("Transcription cannot keep up. Recording is stopping to avoid an unbounded audio backlog.");
                }
            }
            catch (IOException) { error("Meeting storage is unavailable. Recording must stop."); }
            catch (UnauthorizedAccessException) { error("Meeting storage is unavailable. Recording must stop."); }
        }
    }
}
