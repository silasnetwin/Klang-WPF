using System.IO;
using System.Windows.Forms;
using Klang.WindowsIntegration;
using Xunit;

namespace Klang.Tests;
[CollectionDefinition("Desktop clipboard",DisableParallelization=true)]
public sealed class ClipboardCollection { }
[Collection("Desktop clipboard")]
public sealed class ClipboardTests
{
    [Fact]
    public void ClipboardRoundTripsTextHtmlRtfImageAndFileList()
    {
        Exception? failure=null;
        var thread=new Thread(()=>
        {
            var clipboard=new ClipboardService();DataObject? original=null;
            try
            {
                original=clipboard.Capture();
                var data=new DataObject();data.SetData(DataFormats.UnicodeText,"Klang clipboard integration test");data.SetData(DataFormats.Html,"<html><body><b>Klang</b></body></html>");data.SetData(DataFormats.Rtf,@"{\rtf1\ansi Klang}");data.SetData(DataFormats.FileDrop,new[]{@"C:\Klang-clipboard-test.txt"});
                using var bitmap=new System.Drawing.Bitmap(2,2);bitmap.SetPixel(0,0,System.Drawing.Color.Green);data.SetImage(bitmap);
                clipboard.Restore(data);var saved=clipboard.Capture();Assert.Equal(@"{\rtf1\ansi Klang}",((System.Windows.Forms.IDataObject)saved).GetData(DataFormats.Rtf,false));var sequence=clipboard.SetText("temporary transcription");clipboard.RestoreIfUnchanged(saved,sequence);
                var restored=Clipboard.GetDataObject()!;
                Assert.Equal("Klang clipboard integration test",ClipboardPublisher.ReadUnicodeText());Assert.Equal("<html><body><b>Klang</b></body></html>",ClipboardPublisher.ReadRichText(DataFormats.Html));Assert.Equal(@"{\rtf1\ansi Klang}",ClipboardPublisher.ReadRichText(DataFormats.Rtf));Assert.Equal(new[]{@"C:\Klang-clipboard-test.txt"}, ClipboardPublisher.ReadFiles());
                using var image=ClipboardPublisher.ReadBitmap();Assert.NotNull(image);Assert.Equal(2,image.Width);Assert.Equal(System.Drawing.Color.Green.ToArgb(),image.GetPixel(0,0).ToArgb());
            }
            catch(Exception error){failure=error;}
            finally{if(original is not null)try{clipboard.Restore(original);}catch(Exception error){failure??=error;}}
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();Assert.True(thread.Join(TimeSpan.FromSeconds(20)));if(failure is not null)throw new InvalidOperationException("Clipboard integration failed",failure);
    }
    [Fact]
    public void RichClipboardPreservationSurvivesRepeatedDictations()
    {
        for(var repetition=0;repetition<20;repetition++) ClipboardRoundTripsTextHtmlRtfImageAndFileList();
    }
    [Fact]
    public void ExternalRichClipboardBytesSurviveCaptureAndRestore()
    {
        Exception? failure=null;
        var thread=new Thread(()=>
        {
            var writer=new ClipboardService();var reader=new ClipboardService();var original=writer.Capture();
            try
            {
                var data=new DataObject();data.SetText("plain text",TextDataFormat.UnicodeText);
                data.SetData(DataFormats.Rtf,@"{\rtf1\ansi formatted text}");
                data.SetData(DataFormats.Html,"<b>formatted text</b>");
                writer.Restore(data);
                var snapshot=reader.Capture();
                var sequence=reader.SetText("dictation");reader.RestoreIfUnchanged(snapshot,sequence);
                Assert.Equal("plain text",ClipboardPublisher.ReadUnicodeText());
                Assert.Equal(@"{\rtf1\ansi formatted text}",ClipboardPublisher.ReadRichText(DataFormats.Rtf));
                Assert.Equal("<b>formatted text</b>",ClipboardPublisher.ReadRichText(DataFormats.Html));
            }
            catch(Exception error){failure=error;}
            finally{try{writer.Restore(original);}catch(Exception error){failure??=error;}}
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)));if(failure is not null)throw failure;
    }
        [Fact]
    public void ClipboardRestorationDoesNotOverwriteNewUserCopy()
    {
        Exception? failure=null;var thread=new Thread(()=>
        {
            var clipboard=new ClipboardService();DataObject? original=null;
            try{original=clipboard.Capture();clipboard.SetText("before");var saved=clipboard.Capture();var sequence=clipboard.SetText("dictation");clipboard.SetText("new user copy");clipboard.RestoreIfUnchanged(saved,sequence);Assert.Equal("new user copy",clipboard.Text());}
            catch(Exception error){failure=error;}finally{if(original is not null)clipboard.Restore(original);}
        });thread.SetApartmentState(ApartmentState.STA);thread.Start();Assert.True(thread.Join(TimeSpan.FromSeconds(20)));if(failure is not null)throw failure;
    }

    [Fact]
    public void RestoreIfUnchangedDoesNotRestoreWhenSequenceChangesBeforeRestore()
    {
        Exception? failure=null;
        var thread=new Thread(()=>
        {
            var clipboard=new ClipboardService();DataObject? original=null;
            try
            {
                original=clipboard.Capture();
                var saved=clipboard.Capture();
                var sequence=clipboard.SetText("temporary");
                clipboard.SetText("foreign clipboard");
                var restored=clipboard.RestoreIfUnchanged(saved,sequence);
                Assert.False(restored);
                Assert.Equal("foreign clipboard",clipboard.Text());
            }
            catch(Exception e){failure=e;}
            finally{if(original is not null)try{clipboard.Restore(original);}catch{} }
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();
        if(failure is not null) throw new Xunit.Sdk.XunitException(failure.ToString());
    }

    [Fact]
    public void PublishFailureAfterFirstFormatAttemptsRecoveryAndDoesNotReportSuccess()
    {
        Exception? failure=null;
        var thread=new Thread(()=>
        {
            var clipboard=new ClipboardService();DataObject? original=null;
            try
            {
                original=clipboard.Capture();
                clipboard.SetText("previous clipboard");
                var recovery=clipboard.Capture();
                var data=new DataObject();
                data.SetText("new text",TextDataFormat.UnicodeText);
                var html=System.Text.Encoding.UTF8.GetBytes("Version:1.0\r\nStartHTML:00000097\r\nEndHTML:00000162\r\nStartFragment:00000131\r\nEndFragment:00000126\r\n<html><body><!--StartFragment--><b>Sona</b><!--EndFragment--></body></html>\0");
                data.SetData(DataFormats.Html,new MemoryStream(html));
                ClipboardPublisher.TestFailAfterWriteCount=1;
                var ex=Assert.ThrowsAny<Exception>(()=>ClipboardPublisher.TryPublish(data,null,recovery));
                Assert.NotNull(ex);
                Assert.Equal("previous clipboard",clipboard.Text());
            }
            catch(Exception e){failure=e;}
            finally{ClipboardPublisher.ResetTestHooks(); if(original is not null)try{clipboard.Restore(original);}catch{} }
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();
        if(failure is not null) throw new Xunit.Sdk.XunitException(failure.ToString());
    }

    [Fact]
    public void SetTextFailureRestoresRecoverySnapshotWhenProvided()
    {
        Exception? failure=null;
        var thread=new Thread(()=>
        {
            var clipboard=new ClipboardService();DataObject? original=null;
            try
            {
                original=clipboard.Capture();
                clipboard.SetText("previous clipboard");
                var recovery=clipboard.Capture();
                ClipboardPublisher.TestFailAfterWriteCount=0;
                Assert.ThrowsAny<Exception>(()=>clipboard.SetText("new text",recovery));
                Assert.Equal("previous clipboard",clipboard.Text());
            }
            catch(Exception e){failure=e;}
            finally{ClipboardPublisher.ResetTestHooks(); if(original is not null)try{clipboard.Restore(original);}catch{} }
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();
        if(failure is not null) throw new Xunit.Sdk.XunitException(failure.ToString());
    }

    [Fact]
    public void RestoreAfterExceptionReturnsPreviousClipboard()
    {
        Exception? failure=null;
        var thread=new Thread(()=>
        {
            var clipboard=new ClipboardService();DataObject? original=null;
            try
            {
                original=clipboard.Capture();
                clipboard.SetText("previous clipboard");
                var previous=clipboard.Capture();
                uint sequence=Native.GetClipboardSequenceNumber();
                try
                {
                    sequence=clipboard.SetText("temporary",previous);
                    throw new InvalidOperationException("simulated failure");
                }
                catch(InvalidOperationException)
                {
                    clipboard.RestoreIfUnchanged(previous,sequence);
                    Assert.Equal("previous clipboard",clipboard.Text());
                }
            }
            catch(Exception e){failure=e;}
            finally{if(original is not null)try{clipboard.Restore(original);}catch{} }
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();
        if(failure is not null) throw new Xunit.Sdk.XunitException(failure.ToString());
    }

    [Fact]
    public void RestoreAfterCancellationReturnsPreviousClipboard()
    {
        Exception? failure=null;
        var thread=new Thread(()=>
        {
            var clipboard=new ClipboardService();DataObject? original=null;
            try
            {
                original=clipboard.Capture();
                clipboard.SetText("previous clipboard");
                var previous=clipboard.Capture();
                uint sequence=Native.GetClipboardSequenceNumber();
                using var cts=new CancellationTokenSource();
                cts.Cancel();
                try
                {
                    sequence=clipboard.SetText("temporary",previous);
                    cts.Token.ThrowIfCancellationRequested();
                }
                catch(OperationCanceledException)
                {
                    clipboard.RestoreIfUnchanged(previous,sequence);
                    Assert.Equal("previous clipboard",clipboard.Text());
                    return;
                }
                finally
                {
                    try { clipboard.RestoreIfUnchanged(previous,sequence); } catch { }
                }
                Assert.Equal("previous clipboard",clipboard.Text());
            }
            catch(Exception e){failure=e;}
            finally{if(original is not null)try{clipboard.Restore(original);}catch{} }
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();
        if(failure is not null) throw new Xunit.Sdk.XunitException(failure.ToString());
    }

        [Fact]
    public void ParallelInsertionsSerializeClipboardTransactions()
    {
        Exception? failure=null;
        var thread=new Thread(()=>
        {
            try
            {
                var clipboard=new ClipboardService();
                var entered=new ManualResetEventSlim(false);
                var release=new ManualResetEventSlim(false);
                var first=Task.Run(async () =>
                {
                    using var tx=await clipboard.EnterTransactionAsync();
                    entered.Set();
                    release.Wait(TimeSpan.FromSeconds(2));
                });
                Assert.True(entered.Wait(TimeSpan.FromSeconds(2)));
                var secondEntered=false;
                var second=Task.Run(async () =>
                {
                    using var tx=await clipboard.EnterTransactionAsync();
                    secondEntered=true;
                });
                Thread.Sleep(150);
                Assert.False(secondEntered);
                release.Set();
                Task.WhenAll(first,second).Wait(TimeSpan.FromSeconds(2));
                Assert.True(secondEntered);
            }
            catch(Exception e){failure=e;}
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();
        if(failure is not null) throw new Xunit.Sdk.XunitException(failure.ToString());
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
        Exception? failure=null;
        var thread=new Thread(()=>
        {
            var clipboard=new ClipboardService();DataObject? original=null;
            try
            {
                original=clipboard.Capture();
                var data=new DataObject();
                data.SetData(DataFormats.FileDrop, new[] { @"C:\test.txt", @"C:\other.txt" });
                clipboard.Restore(data);
                var read=ClipboardPublisher.ReadFiles();
                Assert.Equal(new[] { @"C:\test.txt", @"C:\other.txt" }, read);
            }
            catch(Exception e){failure=e;}
            finally{if(original is not null)try{clipboard.Restore(original);}catch{} }
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();
        if(failure is not null) throw new Xunit.Sdk.XunitException(failure.ToString());
    }

    [Fact]
    public void MixedSupportedAndUnsupportedFormatsAreNotPublishedPartially()
    {
        Exception? failure=null;
        var thread=new Thread(()=>
        {
            var clipboard=new ClipboardService();DataObject? original=null;
            try
            {
                original=clipboard.Capture();
                clipboard.SetText("previous clipboard");
                var recovery=clipboard.Capture();
                var data=new DataObject();
                data.SetText("new text", TextDataFormat.UnicodeText);
                data.SetData("CustomUnsupportedFormat", "secret");
                var result = ClipboardPublisher.TryPublish(data, null, recovery);
                Assert.Equal(ClipboardWriteResult.UnsupportedFormats, result);
                Assert.Equal("previous clipboard", clipboard.Text());
            }
            catch(Exception e){failure=e;}
            finally{if(original is not null)try{clipboard.Restore(original);}catch{} }
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();
        if(failure is not null) throw new Xunit.Sdk.XunitException(failure.ToString());
    }

    [Fact]
    public void TextOnlySnapshotIsPublishedAndVerified()
    {
        Exception? failure=null;
        var thread=new Thread(()=>
        {
            var clipboard=new ClipboardService();DataObject? original=null;
            try
            {
                original=clipboard.Capture();
                var data=new DataObject();
                data.SetData(DataFormats.Text, "text only");
                var result = ClipboardPublisher.TryPublish(data, null, null);
                Assert.Equal(ClipboardWriteResult.Published, result);
            }
            catch(Exception e){failure=e;}
            finally{if(original is not null)try{clipboard.Restore(original);}catch{} }
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();
        if(failure is not null) throw new Xunit.Sdk.XunitException(failure.ToString());
    }

    [Fact]
    public async Task ParallelChildTasksCannotBypassClipboardTransaction()
    {
        var clipboard=new ClipboardService();
        var entered=new ManualResetEventSlim(false);
        var release=new ManualResetEventSlim(false);
        var childEntered=new ManualResetEventSlim(false);
        Task? child=null;
        var parent=Task.Run(async () =>
        {
            using (var tx=await clipboard.EnterTransactionAsync())
            {
                entered.Set();
                child=Task.Run(async () =>
                {
                    using var childTx=await clipboard.EnterTransactionAsync();
                    childEntered.Set();
                });
                Assert.False(childEntered.Wait(150));
                release.Wait(TimeSpan.FromSeconds(2));
            }
            if(child is not null) await child;
        });
        Assert.True(entered.Wait(TimeSpan.FromSeconds(2)));
        release.Set();
        await parent;
        Assert.True(childEntered.IsSet);
    }

    [Fact]
    public async Task DifferentClipboardServiceInstancesDoNotBypassActiveTransaction()
    {
        var firstService=new ClipboardService();
        var secondService=new ClipboardService();
        var entered=new ManualResetEventSlim(false);
        var release=new ManualResetEventSlim(false);
        var secondEntered=new ManualResetEventSlim(false);
        var first=Task.Run(async () =>
        {
            using var tx=await firstService.EnterTransactionAsync();
            entered.Set();
            release.Wait(TimeSpan.FromSeconds(2));
        });
        Assert.True(entered.Wait(TimeSpan.FromSeconds(2)));
        var second=Task.Run(async () =>
        {
            using var tx=await secondService.EnterTransactionAsync();
            secondEntered.Set();
        });
        Assert.False(secondEntered.Wait(150));
        release.Set();
        await Task.WhenAll(first,second);
        Assert.True(secondEntered.IsSet);
    }

    [Fact]
    public void RestoreFailureIsDiagnosedAndDoesNotClaimSuccess()
    {
        Exception? failure=null;
        var thread=new Thread(()=>
        {
            var clipboard=new ClipboardService();DataObject? original=null;
            try
            {
                original=clipboard.Capture();
                clipboard.SetText("previous clipboard");
                var recovery=clipboard.Capture();
                var sequence=clipboard.SetText("temporary");
                ClipboardPublisher.TestFailAfterWriteCount=0;
                var ex=Assert.ThrowsAny<Exception>(()=>clipboard.RestoreIfUnchanged(recovery,sequence));
                Assert.NotNull(ex);
            }
            catch(Exception e){failure=e;}
            finally{ClipboardPublisher.ResetTestHooks(); if(original is not null)try{clipboard.Restore(original);}catch{} }
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();
        if(failure is not null) throw new Xunit.Sdk.XunitException(failure.ToString());
    }

    [Fact]
    public void RecoveryWithUnsupportedFormatsDoesNotEmptyClipboardAndReportsFailure()
    {
        Exception? failure=null;
        var thread=new Thread(()=>
        {
            var clipboard=new ClipboardService();DataObject? original=null;
            try
            {
                original=clipboard.Capture();
                var recovery=new DataObject();
                recovery.SetText("recovery text", TextDataFormat.UnicodeText);
                recovery.SetData("CustomUnsupportedFormat", "secret");
                var data=new DataObject();
                data.SetText("new text", TextDataFormat.UnicodeText);
                var html=System.Text.Encoding.UTF8.GetBytes("Version:1.0\r\nStartHTML:00000097\r\nEndHTML:00000162\r\nStartFragment:00000131\r\nEndFragment:00000126\r\n<html><body><!--StartFragment--><b>Sona</b><!--EndFragment--></body></html>\0");
                data.SetData(DataFormats.Html,new MemoryStream(html));
                ClipboardPublisher.TestFailAfterWriteCount=1;
                var ex=Assert.ThrowsAny<Exception>(()=>ClipboardPublisher.TryPublish(data,null,recovery));
                Assert.Contains("recovery", ex.ToString(), StringComparison.OrdinalIgnoreCase);
                Assert.Contains("unsupported", ex.ToString(), StringComparison.OrdinalIgnoreCase);
            }
            catch(Exception e){failure=e;}
            finally{ClipboardPublisher.ResetTestHooks(); if(original is not null)try{clipboard.Restore(original);}catch{} }
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();
        if(failure is not null) throw new Xunit.Sdk.XunitException(failure.ToString());
    }

    [Fact]
    public void ReadFilesDecodesAnsiPathsWithWindowsAnsiCodepage()
    {
        var acp = GetACP();
        System.Text.Encoding ansi;
        try { ansi = System.Text.Encoding.GetEncoding(acp); }
        catch (NotSupportedException)
        {
            try
            {
                var providerType = Type.GetType("System.Text.CodePagesEncodingProvider, System.Text.Encoding.CodePages");
                var instance = providerType?.GetProperty("Instance")?.GetValue(null) as System.Text.EncodingProvider;
                if (instance is not null) { System.Text.Encoding.RegisterProvider(instance); ansi = System.Text.Encoding.GetEncoding(acp); }
                else ansi = System.Text.Encoding.Latin1;
            }
            catch { ansi = System.Text.Encoding.Latin1; }
        }
        var path = "C:\\T\u00E4st \u00DCmlaut \u00DF.txt";
        var body = ansi.GetBytes(path + "\0\0");
        var bytes = new byte[20 + body.Length];
        BitConverter.GetBytes(20u).CopyTo(bytes, 0); // pFiles
        BitConverter.GetBytes(0u).CopyTo(bytes, 16); // fWide = FALSE
        body.CopyTo(bytes, 20);
        Exception? failure=null;
        var thread=new Thread(()=>
        {
            var clipboard=new ClipboardService();DataObject? original=null;
            try
            {
                original=clipboard.Capture();
                if(!OpenClipboard(IntPtr.Zero)) throw new System.ComponentModel.Win32Exception();
                try
                {
                    EmptyClipboard();
                    var handle = GlobalAlloc(0x42, (nuint)bytes.Length);
                    var ptr = GlobalLock(handle);
                    try { System.Runtime.InteropServices.Marshal.Copy(bytes, 0, ptr, bytes.Length); }
                    finally { GlobalUnlock(handle); }
                    if(SetClipboardData(15, handle)==IntPtr.Zero) { GlobalFree(handle); throw new System.ComponentModel.Win32Exception(); }
                }
                finally { CloseClipboard(); }
                var read = ClipboardPublisher.ReadFiles();
                Assert.Single(read);
                Assert.Equal(path, read[0]);
            }
            catch(Exception e){failure=e;}
            finally{if(original is not null)try{clipboard.Restore(original);}catch{} }
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();
        if(failure is not null) throw new Xunit.Sdk.XunitException(failure.ToString());
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern int GetACP();
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool OpenClipboard(IntPtr hWndNewOwner);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool CloseClipboard();
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool EmptyClipboard();
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern IntPtr GlobalAlloc(uint uFlags, nuint dwBytes);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr hMem);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr hMem);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern IntPtr GlobalFree(IntPtr hMem);
}