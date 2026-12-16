namespace Klang.Transcription;

/// <summary>
/// Low-latency recognition that only feeds the live text in the recording pill. The final
/// transcript is always produced by the installed speech model, never by this engine.
/// </summary>
public interface ILiveStreamingTranscriptionEngine : IDisposable
{
    /// <summary>The accumulated partial text, raised whenever it changes.</summary>
    event Action<string>? PartialTranscriptChanged;
    /// <summary>False when the native runtime or the model files are missing. Calls are then no-ops.</summary>
    bool IsAvailable { get; }
    void Start();
    /// <summary>Feeds mono samples in the given sample rate. Extra channels must be mixed already.</summary>
    void AcceptWaveform(float[] samples, int sampleRate);
    /// <summary>No more audio will arrive. Decodes the tail and raises the last partial text.</summary>
    void Stop();
    /// <summary>The text heard so far. The caller discards it when the final model transcribes the recording.</summary>
    Task<string> FinalizeAsync(CancellationToken token);
}
