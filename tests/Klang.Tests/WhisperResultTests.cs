using Klang.Core;
using Klang.Transcription;
using Xunit;

namespace Klang.Tests;

public sealed class WhisperResultTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(4, 3)]
    [InlineData(16, 15)]
    [InlineData(24, 16)]
    public void RecognitionThreadCountUsesAvailableCpuWithoutOversubscribing(int logicalProcessorCount, int expected)
    {
        Assert.Equal(expected, WhisperEngine.RecognitionThreadCount(logicalProcessorCount));
    }

    [Theory]
    [InlineData(8, 4, 4)]
    [InlineData(4, 12, 4)]
    [InlineData(8, 1, 1)]
    public void ExplicitCpuThreadCountIsClampedToAvailableCpu(int logicalProcessorCount, int configured, int expected)
    {
        Assert.Equal(expected, WhisperEngine.RecognitionThreadCount(logicalProcessorCount, configured));
    }

    [Fact]
    public void BackendConfigurationIsPerEngineInstance()
    {
        using var first = new WhisperEngine();
        using var second = new WhisperEngine();
        first.ConfigureBackend(ProcessingDevice.Gpu, 4, fastDecoding: true);
        second.ConfigureBackend(ProcessingDevice.Cpu, 2, fastDecoding: false);
        Assert.Equal(ProcessingDevice.Gpu, first.ConfiguredDevice);
        Assert.Equal(4, first.ConfiguredThreads);
        Assert.True(first.FastDecodingEnabled);
        Assert.Equal(ProcessingDevice.Cpu, second.ConfiguredDevice);
        Assert.Equal(2, second.ConfiguredThreads);
        Assert.False(second.FastDecodingEnabled);
    }

    [Fact]
    public void NativeLowercaseJsonProducesTranscript()
    {
        var result = WhisperEngine.ParseNativeResult("""{"language":"en","segments":[{"startMs":0,"endMs":820,"text":" Hello world."}]}""", "auto");
        Assert.Equal("Hello world.", result.Text);
        Assert.Equal("en", result.Language);
        Assert.Single(result.Segments);
        Assert.Null(result.Confidence);
    }

    [Fact]
    public void NativeConfidenceIsClampedAndForwarded()
    {
        var result = WhisperEngine.ParseNativeResult("""{"language":"en","confidence":0.94,"segments":[{"startMs":0,"endMs":820,"text":" Hello."}]}""", "auto");
        Assert.Equal(0.94, result.Confidence!.Value, 3);
        var clamped = WhisperEngine.ParseNativeResult("""{"language":"en","confidence":7,"segments":[]}""", "auto");
        Assert.Equal(1, clamped.Confidence!.Value, 3);
    }

    [Fact]
    public void NativeResultWithoutSegmentsReportsExactProblem()
    {
        var error = Assert.Throws<InvalidDataException>(() => WhisperEngine.ParseNativeResult("""{"language":"en"}""", "auto"));
        Assert.Contains("segment list", error.Message);
    }
}
