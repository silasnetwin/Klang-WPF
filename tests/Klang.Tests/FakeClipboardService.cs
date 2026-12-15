using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Klang.WindowsIntegration;

namespace Klang.Tests;

/// <summary>
/// In-memory <see cref="IClipboardService"/>. Every instance shares one static "system
/// clipboard" and one transaction gate, just like every <see cref="ClipboardService"/>
/// instance shares the single Windows clipboard and its serialization gate. No test using
/// this fake ever reads or writes the real clipboard.
/// </summary>
public sealed class FakeClipboardService : IClipboardService
{
    /// <summary>Outcome of the most recent publish attempt, mirroring ClipboardWriteResult.</summary>
    public enum WriteOutcome { Published, SequenceMismatch, UnsupportedFormats }

    private static readonly object Sync = new();
    private static readonly Dictionary<string, object> SystemClipboard = new(StringComparer.Ordinal);
    private static readonly SemaphoreSlim TransactionGate = new(1, 1);
    private static uint systemSequence;

    private static readonly HashSet<string> SupportedFormats = new(StringComparer.Ordinal)
    {
        DataFormats.UnicodeText, DataFormats.Text, DataFormats.Html, DataFormats.Rtf, DataFormats.FileDrop
    };

    /// <summary>
    /// Number of format writes a publish may perform before it throws. -1 disables the
    /// hook. The value is consumed by the next publish, exactly like one simulated
    /// failure, and recovery writes are never affected by it.
    /// </summary>
    public int FailAfterWriteCount { get; set; } = -1;

    /// <summary>Forces the next publish to report unsupported formats. Consumed by that publish.</summary>
    public bool FailUnsupportedFormats { get; set; }

    /// <summary>Outcome of the most recent publish attempt on this instance.</summary>
    public WriteOutcome LastOutcome { get; private set; } = WriteOutcome.Published;

    /// <summary>The shared sequence number, as Windows would report it.</summary>
    public static uint CurrentSequence { get { lock (Sync) return systemSequence; } }

    /// <summary>Clears the shared clipboard and sequence between tests.</summary>
    public static void Reset()
    {
        lock (Sync)
        {
            SystemClipboard.Clear();
            systemSequence = 0;
        }
    }

    public async Task<IDisposable> EnterTransactionAsync(CancellationToken token = default)
    {
        await TransactionGate.WaitAsync(token).ConfigureAwait(false);
        return new TransactionLease(TransactionGate);
    }

    private sealed class TransactionLease(SemaphoreSlim gate) : IDisposable
    {
        private int disposed;
        public void Dispose() { if (Interlocked.Exchange(ref disposed, 1) == 0) gate.Release(); }
    }

    public DataObject Capture()
    {
        lock (Sync)
        {
            var copy = new DataObject();
            foreach (var (format, value) in SystemClipboard)
                copy.SetData(format, false, Clone(value));
            return copy;
        }
    }

    /// <summary>The fake keeps no retained snapshot between calls, so there is nothing to drop.</summary>
    public void ClearSnapshot() { }

    public void Restore(DataObject data) { PublishCore(data, null, null); }

    public string Text()
    {
        lock (Sync)
            return SystemClipboard.TryGetValue(DataFormats.UnicodeText, out var value) && value is string text
                ? text
                : string.Empty;
    }

    public uint SetText(string text) => SetText(text, null);

    public uint SetText(string text, DataObject? recovery)
    {
        var snapshot = new DataObject(DataFormats.UnicodeText, text);
        return PublishCore(snapshot, null, recovery);
    }

    public bool RestoreIfUnchanged(DataObject data, uint sequence)
    {
        PublishCore(data, sequence, data);
        return LastOutcome == WriteOutcome.Published;
    }

    /// <summary>
    /// Publishes an arbitrary snapshot through the same failure and recovery path as
    /// the production service, so tests can exercise multi-format writes with a
    /// recovery snapshot.
    /// </summary>
    public uint Publish(DataObject data, DataObject? recovery = null) => PublishCore(data, null, recovery);

    private uint PublishCore(DataObject data, uint? expectedSequence, DataObject? recovery)
    {
        lock (Sync)
        {
            if (expectedSequence.HasValue && systemSequence != expectedSequence.Value)
            {
                LastOutcome = WriteOutcome.SequenceMismatch;
                return systemSequence;
            }
            var snapshot = Snapshot(data);
            var forcedUnsupported = FailUnsupportedFormats;
            FailUnsupportedFormats = false;
            if (forcedUnsupported || snapshot.Keys.Any(format => !SupportedFormats.Contains(format)))
            {
                LastOutcome = WriteOutcome.UnsupportedFormats;
                throw new InvalidOperationException("The clipboard snapshot contains formats that cannot be published atomically.");
            }
            var failAfter = FailAfterWriteCount;
            FailAfterWriteCount = -1;
            try
            {
                Replace(snapshot, failAfter);
                systemSequence++;
                LastOutcome = WriteOutcome.Published;
                return systemSequence;
            }
            catch (ExternalException publishError)
            {
                if (recovery is not null)
                {
                    var recoverySnapshot = Snapshot(recovery);
                    if (recoverySnapshot.Keys.Any(format => !SupportedFormats.Contains(format)))
                        throw new InvalidOperationException("Clipboard recovery snapshot contains unsupported formats and cannot be restored safely.", publishError);
                    Replace(recoverySnapshot, -1);
                    systemSequence++;
                }
                throw;
            }
        }
    }

    private static void Replace(Dictionary<string, object> snapshot, int failAfterWriteCount)
    {
        SystemClipboard.Clear();
        var writeCount = 0;
        foreach (var (format, value) in snapshot)
        {
            writeCount++;
            if (failAfterWriteCount >= 0 && writeCount > failAfterWriteCount)
                throw new ExternalException("Simulated clipboard publish failure.");
            SystemClipboard[format] = value;
        }
    }

    private static Dictionary<string, object> Snapshot(DataObject data)
    {
        var source = (IDataObject)data;
        var snapshot = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var format in source.GetFormats(false))
        {
            var value = source.GetData(format, false);
            if (value is not null) snapshot[format] = Clone(value);
        }
        return snapshot;
    }

    private static object Clone(object value) => value switch
    {
        string text => text,
        string[] files => files.ToArray(),
        byte[] bytes => bytes.ToArray(),
        MemoryStream stream => new MemoryStream(stream.ToArray()),
        _ when value.GetType().IsValueType => value,
        _ => throw new InvalidOperationException($"FakeClipboardService cannot copy a clipboard value of type {value.GetType().Name}.")
    };
}
