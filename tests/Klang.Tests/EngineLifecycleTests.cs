using Klang.Transcription;
using Xunit;

namespace Klang.Tests;

public sealed class EngineLifecycleTests
{
    [Fact]
    public void EnginesTolerateTheDoubleDisposeOfTheContainerAndRouter()
    {
        // The DI container and TranscriptionEngineRouter both own these singletons.
        var whisper = new WhisperEngine();
        whisper.Dispose();
        whisper.Dispose();

        var parakeet = new ParakeetEngine();
        parakeet.Dispose();
        parakeet.Dispose();

        // Qwen must not block the UI thread while disposing either.
        var qwen = new QwenEngine();
        qwen.Dispose();
        qwen.Dispose();
    }
}
