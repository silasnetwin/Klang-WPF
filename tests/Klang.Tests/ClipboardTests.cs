using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Klang.WindowsIntegration;
using Xunit;

namespace Klang.Tests;

[CollectionDefinition("Desktop clipboard", DisableParallelization = true)]
public sealed class ClipboardCollection { }

[Collection("Desktop clipboard")]
public sealed class ClipboardTests : IDisposable
{
    public ClipboardTests() => FakeClipboardService.Reset();

    public void Dispose() => FakeClipboardService.Reset();

    private static DataObject RichData()
    {
        var data = new DataObject();
        data.SetData(DataFormats.UnicodeText, "Klang clipboard integration test");
        data.SetData(DataFormats.Html, "<html><body><b>Klang</b></body></html>");
        data.SetData(DataFormats.Rtf, @"{\rtf1\ansi Klang}");
        data.SetData(DataFormats.FileDrop, new[] { @"C:\Klang-clipboard-test.txt" });
        return data;
    }

    [Fact]
    public void EmptyClipboardCapturesEmptyDataObjectAndNoText()
    {
        var clipboard = new FakeClipboardService();
        var captured = (IDataObject)clipboard.Capture();
        Assert.Empty(captured.GetFormats(false));
        Assert.Equal(string.Empty, clipboard.Text());
    }

    [Fact]
    public void CaptureReturnsIndependentCopiesOfEverySupportedValueKind()
    {
        var clipboard = new FakeClipboardService();
        var data = new DataObject();
        data.SetData(DataFormats.UnicodeText, "text");
        data.SetData(DataFormats.FileDrop, new[] { @"C:\a.txt" });
        data.SetData(DataFormats.Html, new MemoryStream(new byte[] { 1, 2, 3 }));
        data.SetData(DataFormats.Rtf, @"{\rtf1}");
        clipboard.Restore(data);

        var captured = (IDataObject)clipboard.Capture();
        Assert.IsType<MemoryStream>(captured.GetData(DataFormats.Html, false)).WriteByte(9);
        Assert.IsType<string[]>(captured.GetData(DataFormats.FileDrop, false))[0] = @"C:\changed.txt";

        var again = (IDataObject)clipboard.Capture();
        Assert.Equal(new byte[] { 1, 2, 3 }, Assert.IsType<MemoryStream>(again.GetData(DataFormats.Html, false)).ToArray());
        Assert.Equal(new[] { @"C:\a.txt" }, Assert.IsType<string[]>(again.GetData(DataFormats.FileDrop, false)));
        Assert.Equal(@"{\rtf1}", Assert.IsType<string>(again.GetData(DataFormats.Rtf, false)));
        Assert.Equal("text", Assert.IsType<string>(again.GetData(DataFormats.UnicodeText, false)));
    }

    [Fact]
    public void ClipboardRoundTripsTextHtmlRtfAndFileList()
    {
        var clipboard = new FakeClipboardService();
        clipboard.Restore(RichData());
        var saved = clipboard.Capture();
        var sequence = clipboard.SetText("temporary transcription");
        Assert.True(clipboard.RestoreIfUnchanged(saved, sequence));
        var restored = (IDataObject)clipboard.Capture();
        Assert.Equal("Klang clipboard integration test", Assert.IsType<string>(restored.GetData(DataFormats.UnicodeText, false)));
        Assert.Equal("<html><body><b>Klang</b></body></html>", Assert.IsType<string>(restored.GetData(DataFormats.Html, false)));
        Assert.Equal(@"{\rtf1\ansi Klang}", Assert.IsType<string>(restored.GetData(DataFormats.Rtf, false)));
        Assert.Equal(new[] { @"C:\Klang-clipboard-test.txt" }, Assert.IsType<string[]>(restored.GetData(DataFormats.FileDrop, false)));
    }

    [Fact]
    public void RichClipboardPreservationSurvivesRepeatedDictations()
    {
        for (var repetition = 0; repetition < 20; repetition++)
        {
            var clipboard = new FakeClipboardService();
            clipboard.Restore(RichData());
            var saved = clipboard.Capture();
            var sequence = clipboard.SetText("dictation " + repetition);
            Assert.True(clipboard.RestoreIfUnchanged(saved, sequence));
            var restored = (IDataObject)clipboard.Capture();
            Assert.Equal("<html><body><b>Klang</b></body></html>", Assert.IsType<string>(restored.GetData(DataFormats.Html, false)));
            Assert.Equal(@"{\rtf1\ansi Klang}", Assert.IsType<string>(restored.GetData(DataFormats.Rtf, false)));
        }
    }

    [Fact]
    public void ExternalRichClipboardBytesSurviveCaptureAndRestore()
    {
        var writer = new FakeClipboardService();
        var reader = new FakeClipboardService();
        var original = writer.Capture();
        try
        {
            var data = new DataObject();
            data.SetText("plain text", TextDataFormat.UnicodeText);
            data.SetData(DataFormats.Rtf, @"{\rtf1\ansi formatted text}");
            data.SetData(DataFormats.Html, "<b>formatted text</b>");
            writer.Restore(data);
            var snapshot = reader.Capture();
            var sequence = reader.SetText("dictation");
            Assert.True(reader.RestoreIfUnchanged(snapshot, sequence));
            Assert.Equal("plain text", writer.Text());
            var restored = (IDataObject)writer.Capture();
            Assert.Equal(@"{\rtf1\ansi formatted text}", Assert.IsType<string>(restored.GetData(DataFormats.Rtf, false)));
            Assert.Equal("<b>formatted text</b>", Assert.IsType<string>(restored.GetData(DataFormats.Html, false)));
        }
        finally
        {
            writer.Restore(original);
        }
    }

    [Fact]
    public void ClipboardRestorationDoesNotOverwriteNewUserCopy()
    {
        var clipboard = new FakeClipboardService();
        clipboard.SetText("before");
        var saved = clipboard.Capture();
        var sequence = clipboard.SetText("dictation");
        clipboard.SetText("new user copy");
        Assert.False(clipboard.RestoreIfUnchanged(saved, sequence));
        Assert.Equal("new user copy", clipboard.Text());
    }

    [Fact]
    public void RestoreIfUnchangedDoesNotRestoreWhenSequenceChangesBeforeRestore()
    {
        var clipboard = new FakeClipboardService();
        var saved = clipboard.Capture();
        var sequence = clipboard.SetText("temporary");
        clipboard.SetText("foreign clipboard");
        Assert.False(clipboard.RestoreIfUnchanged(saved, sequence));
        Assert.Equal("foreign clipboard", clipboard.Text());
    }

    [Fact]
    public void PublishFailureAfterFirstFormatAttemptsRecoveryAndDoesNotReportSuccess()
    {
        var clipboard = new FakeClipboardService();
        clipboard.SetText("previous clipboard");
        var recovery = clipboard.Capture();
        var data = new DataObject();
        data.SetText("new text", TextDataFormat.UnicodeText);
        data.SetData(DataFormats.Html, new MemoryStream(Encoding.UTF8.GetBytes("<html><body><b>Sona</b></body></html>")));
        clipboard.FailAfterWriteCount = 1;
        Assert.Throws<ExternalException>(() => clipboard.Publish(data, recovery));
        Assert.Equal("previous clipboard", clipboard.Text());
    }

    [Fact]
    public void SetTextFailureRestoresRecoverySnapshotWhenProvided()
    {
        var clipboard = new FakeClipboardService();
        clipboard.SetText("previous clipboard");
        var recovery = clipboard.Capture();
        clipboard.FailAfterWriteCount = 0;
        Assert.Throws<ExternalException>(() => clipboard.SetText("new text", recovery));
        Assert.Equal("previous clipboard", clipboard.Text());
    }

    [Fact]
    public void RestoreAfterExceptionReturnsPreviousClipboard()
    {
        var clipboard = new FakeClipboardService();
        clipboard.SetText("previous clipboard");
        var previous = clipboard.Capture();
        uint sequence = FakeClipboardService.CurrentSequence;
        try
        {
            sequence = clipboard.SetText("temporary", previous);
            throw new InvalidOperationException("simulated failure");
        }
        catch (InvalidOperationException)
        {
            Assert.True(clipboard.RestoreIfUnchanged(previous, sequence));
            Assert.Equal("previous clipboard", clipboard.Text());
        }
    }

    [Fact]
    public void RestoreAfterCancellationReturnsPreviousClipboard()
    {
        var clipboard = new FakeClipboardService();
        clipboard.SetText("previous clipboard");
        var previous = clipboard.Capture();
        uint sequence = FakeClipboardService.CurrentSequence;
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
        {
            sequence = clipboard.SetText("temporary", previous);
            cts.Token.ThrowIfCancellationRequested();
        });
        Assert.True(clipboard.RestoreIfUnchanged(previous, sequence));
        Assert.Equal("previous clipboard", clipboard.Text());
    }

    [Fact]
    public async Task ParallelInsertionsSerializeClipboardTransactions()
    {
        var clipboard = new FakeClipboardService();
        using var entered = new ManualResetEventSlim(false);
        using var release = new ManualResetEventSlim(false);
        var first = Task.Run(async () =>
        {
            using var tx = await clipboard.EnterTransactionAsync();
            entered.Set();
            release.Wait(TimeSpan.FromSeconds(2));
        });
        Assert.True(entered.Wait(TimeSpan.FromSeconds(2)));
        var secondEntered = false;
        var second = Task.Run(async () =>
        {
            using var tx = await clipboard.EnterTransactionAsync();
            secondEntered = true;
        });
        await Task.Delay(150);
        Assert.False(secondEntered);
        release.Set();
        await Task.WhenAll(first, second);
        Assert.True(secondEntered);
    }

    [Fact]
    public async Task ParallelChildTasksCannotBypassClipboardTransaction()
    {
        var clipboard = new FakeClipboardService();
        using var entered = new ManualResetEventSlim(false);
        using var release = new ManualResetEventSlim(false);
        using var childEntered = new ManualResetEventSlim(false);
        Task? child = null;
        var parent = Task.Run(async () =>
        {
            using (var tx = await clipboard.EnterTransactionAsync())
            {
                entered.Set();
                child = Task.Run(async () =>
                {
                    using var childTx = await clipboard.EnterTransactionAsync();
                    childEntered.Set();
                });
                Assert.False(childEntered.Wait(150));
                release.Wait(TimeSpan.FromSeconds(2));
            }
            if (child is not null) await child;
        });
        Assert.True(entered.Wait(TimeSpan.FromSeconds(2)));
        release.Set();
        await parent;
        Assert.True(childEntered.IsSet);
    }

    [Fact]
    public async Task DifferentClipboardServiceInstancesDoNotBypassActiveTransaction()
    {
        var firstService = new FakeClipboardService();
        var secondService = new FakeClipboardService();
        using var entered = new ManualResetEventSlim(false);
        using var release = new ManualResetEventSlim(false);
        using var secondEntered = new ManualResetEventSlim(false);
        var first = Task.Run(async () =>
        {
            using var tx = await firstService.EnterTransactionAsync();
            entered.Set();
            release.Wait(TimeSpan.FromSeconds(2));
        });
        Assert.True(entered.Wait(TimeSpan.FromSeconds(2)));
        var second = Task.Run(async () =>
        {
            using var tx = await secondService.EnterTransactionAsync();
            secondEntered.Set();
        });
        Assert.False(secondEntered.Wait(150));
        release.Set();
        await Task.WhenAll(first, second);
        Assert.True(secondEntered.IsSet);
    }

    [Fact]
    public void RestoreFailureIsDiagnosedAndDoesNotClaimSuccess()
    {
        var clipboard = new FakeClipboardService();
        clipboard.SetText("previous clipboard");
        var recovery = clipboard.Capture();
        var sequence = clipboard.SetText("temporary");
        clipboard.FailAfterWriteCount = 0;
        Assert.Throws<ExternalException>(() => clipboard.RestoreIfUnchanged(recovery, sequence));
        Assert.Equal("previous clipboard", clipboard.Text());
    }

    [Fact]
    public void MixedSupportedAndUnsupportedFormatsAreNotPublishedPartially()
    {
        var clipboard = new FakeClipboardService();
        clipboard.SetText("previous clipboard");
        var recovery = clipboard.Capture();
        var data = new DataObject();
        data.SetText("new text", TextDataFormat.UnicodeText);
        data.SetData("CustomUnsupportedFormat", "secret");
        clipboard.FailUnsupportedFormats = true;
        Assert.Throws<InvalidOperationException>(() => clipboard.Publish(data, recovery));
        Assert.Equal(FakeClipboardService.WriteOutcome.UnsupportedFormats, clipboard.LastOutcome);
        Assert.Equal("previous clipboard", clipboard.Text());
    }

    [Fact]
    public void RecoveryWithUnsupportedFormatsDoesNotEmptyClipboardAndReportsFailure()
    {
        var clipboard = new FakeClipboardService();
        clipboard.SetText("previous clipboard");
        var recovery = new DataObject();
        recovery.SetText("recovery text", TextDataFormat.UnicodeText);
        recovery.SetData("CustomUnsupportedFormat", "secret");
        var data = new DataObject();
        data.SetText("new text", TextDataFormat.UnicodeText);
        data.SetData(DataFormats.Html, new MemoryStream(Encoding.UTF8.GetBytes("<html><body><b>Sona</b></body></html>")));
        clipboard.FailAfterWriteCount = 1;
        var error = Assert.Throws<InvalidOperationException>(() => clipboard.Publish(data, recovery));
        Assert.Contains("recovery", error.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("unsupported", error.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.NotEmpty(((IDataObject)clipboard.Capture()).GetFormats(false));
    }

    [Fact]
    public void TextOnlySnapshotIsPublishedAndVerified()
    {
        var clipboard = new FakeClipboardService();
        var data = new DataObject();
        data.SetData(DataFormats.Text, "text only");
        clipboard.Restore(data);
        Assert.Equal(string.Empty, clipboard.Text());
        Assert.Equal("text only", Assert.IsType<string>(((IDataObject)clipboard.Capture()).GetData(DataFormats.Text, false)));
    }

    [Fact]
    public void RestoreAlwaysWritesAndIncrementsSequence()
    {
        var clipboard = new FakeClipboardService();
        clipboard.SetText("same");
        var before = FakeClipboardService.CurrentSequence;
        clipboard.Restore(clipboard.Capture());
        Assert.True(FakeClipboardService.CurrentSequence > before);
        Assert.Equal("same", clipboard.Text());
    }

    [Fact]
    public void DropFilesStructureUsesFixedOffsetsAndRoundTrips()
    {
        var bytes = ClipboardPublisher.BuildDropFiles(new[] { @"C:\test.txt", @"C:\other.txt" });
        Assert.True(bytes.Length >= 20);
        Assert.Equal(20u, BitConverter.ToUInt32(bytes, 0)); // pFiles
        Assert.Equal(0u, BitConverter.ToUInt32(bytes, 4));  // pt.x
        Assert.Equal(0u, BitConverter.ToUInt32(bytes, 8));  // pt.y
        Assert.Equal(0u, BitConverter.ToUInt32(bytes, 12)); // fNC
        Assert.Equal(1u, BitConverter.ToUInt32(bytes, 16)); // fWide
        var clipboard = new FakeClipboardService();
        var data = new DataObject();
        data.SetData(DataFormats.FileDrop, new[] { @"C:\test.txt", @"C:\other.txt" });
        clipboard.Restore(data);
        Assert.Equal(new[] { @"C:\test.txt", @"C:\other.txt" }, Assert.IsType<string[]>(((IDataObject)clipboard.Capture()).GetData(DataFormats.FileDrop, false)));
    }
}
