using System.Threading.Channels;
using Klang.Meetings;
using NAudio.Wave;
using Xunit;

namespace Klang.Tests;

public sealed class MeetingChunkWriterTests
{
    [Fact]
    public async Task ChunksAreWrittenInOrderOnTheWorker()
    {
        var directory = Path.Combine(Path.GetTempPath(), "Klang-chunks-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var output = Channel.CreateBounded<AudioChunk>(8);
            var errors = new List<string>();
            var writer = new MeetingChunkWriter(directory, "Microphone", new WaveFormat(16000, 16, 1), output.Writer, message => errors.Add(message));
            Assert.True(writer.TryEnqueue(new byte[3200], TimeSpan.Zero));
            Assert.True(writer.TryEnqueue(new byte[3200], TimeSpan.FromSeconds(5)));
            Assert.True(writer.TryEnqueue(new byte[3200], TimeSpan.FromSeconds(10)));
            writer.Complete();
            await writer.Completion.WaitAsync(TimeSpan.FromSeconds(5));
            output.Writer.TryComplete();
            var chunks = new List<AudioChunk>();
            await foreach (var chunk in output.Reader.ReadAllAsync()) chunks.Add(chunk);
            Assert.Equal(3, chunks.Count);
            Assert.Equal(new[] { TimeSpan.Zero, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10) }, chunks.Select(chunk => chunk.Offset));
            Assert.All(chunks, chunk => Assert.True(File.Exists(chunk.Path)));
            Assert.Empty(errors);
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }
}
