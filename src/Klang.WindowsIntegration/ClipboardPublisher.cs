using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Klang.WindowsIntegration;

internal enum ClipboardWriteResult { Published, SequenceMismatch, UnsupportedFormats }

internal static class ClipboardPublisher
{
    [ThreadStatic] private static nint owner;
    [ThreadStatic] private static int writeCount;
    internal static int TestFailAfterWriteCount { get; set; } = -1;
    internal static void ResetTestHooks() => TestFailAfterWriteCount = -1;
    // Formats we can fully publish. Any other present format makes the snapshot
    // not fully publishable: do not publish partially/silently.
    // Text (CF_TEXT) is handled. StringFormat/FileName/FileNameW are not safely supported.
    private static readonly HashSet<string> PublishableFormats = new(StringComparer.Ordinal)
    {
        DataFormats.UnicodeText, DataFormats.Text, DataFormats.Html, DataFormats.Rtf,
        DataFormats.FileDrop, DataFormats.Bitmap, "System.Drawing.Bitmap"
    };

    internal static ClipboardWriteResult TryPublish(DataObject data, uint? expectedSequence = null, DataObject? recovery = null)
    {
        var source = (IDataObject)data;
        var formats = source.GetFormats(false);
        if (expectedSequence.HasValue && Native.GetClipboardSequenceNumber() != expectedSequence.Value)
            return ClipboardWriteResult.SequenceMismatch;
        if (formats.Length == 0) return ClipboardWriteResult.UnsupportedFormats;
        var unsupported = formats.Where(f => !PublishableFormats.Contains(f)).ToArray();
        if (unsupported.Length > 0 && !expectedSequence.HasValue)
            return ClipboardWriteResult.UnsupportedFormats;
        if (unsupported.Length > 0)
            System.Diagnostics.Debug.WriteLine("Clipboard restore dropping unsupported formats: " + string.Join(",", unsupported));
        if (owner == 0) owner = CreateWindowEx(0, "STATIC", "Klang clipboard", 0, 0, 0, 0, 0, new nint(-3), 0, 0, 0);
        if (owner == 0 || !OpenClipboardWithRetry(owner)) throw new ExternalException("Clipboard is busy.");
        var emptied = false;
        writeCount = 0;
        try
        {
            if (expectedSequence.HasValue && Native.GetClipboardSequenceNumber() != expectedSequence.Value)
                return ClipboardWriteResult.SequenceMismatch;
            if (!EmptyClipboard()) throw new ExternalException("Clipboard could not be opened for writing.");
            emptied = true;
            WriteFormats(source);
            VerifyPublished(source);
            return ClipboardWriteResult.Published;
        }
        catch (Exception publishError)
        {
            if (emptied)
            {
                var savedFail = TestFailAfterWriteCount;
                TestFailAfterWriteCount = -1;
                try { TryRecoverClipboard(recovery); }
                catch (Exception recoveryError)
                {
                    throw new InvalidOperationException("Clipboard publish failed and recovery could not be completed. The clipboard may be incomplete; your text is still available to copy.", new AggregateException(publishError, recoveryError));
                }
                finally { TestFailAfterWriteCount = savedFail; }
            }
            throw;
        }
        finally { CloseClipboard(); }
    }

    private static void WriteFormats(IDataObject source)
    {
        if (source.GetData(DataFormats.UnicodeText, true) is string text)
        {
            Put(13, Encoding.Unicode.GetBytes(text + "\0"));
            if (source.GetData(DataFormats.Text, true) is string textAnsi)
                Put(1, Encoding.Default.GetBytes(textAnsi + "\0"));
            else
                Put(1, Encoding.Default.GetBytes(text + "\0"));
        }
        else if (source.GetData(DataFormats.Text, true) is string textOnly)
        {
            Put(1, Encoding.Default.GetBytes(textOnly + "\0"));
        }
        foreach (var (format, id) in new[] { (DataFormats.Html, RegisterClipboardFormat("HTML Format")), (DataFormats.Rtf, RegisterClipboardFormat("Rich Text Format")) })
        {
            var value = source.GetData(format, true);
            if (value is MemoryStream rich) Put(id, rich.ToArray());
            else if (value is string richText) Put(id, Encoding.UTF8.GetBytes(richText + "\0"));
        }
        if (source.GetData(DataFormats.FileDrop, true) is string[] files) Put(15, DropFiles(files));
        if (source.GetData(DataFormats.Bitmap, true) is System.Drawing.Bitmap bitmap)
        {
            writeCount++;
            if (TestFailAfterWriteCount >= 0 && writeCount > TestFailAfterWriteCount)
                throw new ExternalException("Simulated clipboard publish failure.");
            var handle = bitmap.GetHbitmap();
            try { if (SetClipboardData(2, handle) == 0) throw new ExternalException("Clipboard image could not be published."); }
            catch { DeleteObject(handle); throw; }
        }
        if (GetClipboardSequenceNumber() == 0) throw new ExternalException("Windows did not confirm the clipboard update.");
    }

    private static void VerifyPublished(IDataObject source)
    {
        if (source.GetData(DataFormats.UnicodeText, true) is string verifyUnicode)
        {
            var actual = ReadClipboardText(13, Encoding.Unicode);
            if (actual is null || actual != verifyUnicode)
                throw new ExternalException("The clipboard contents could not be verified.");
            return;
        }
        if (source.GetData(DataFormats.Text, true) is string verifyText)
        {
            var actual = ReadClipboardText(1, Encoding.Default);
            if (actual is null || actual != verifyText)
                throw new ExternalException("The clipboard contents could not be verified.");
        }
    }

    private static string? ReadClipboardText(uint format, Encoding encoding)
    {
        var handle = GetClipboardData(format);
        if (handle == 0) return null;
        var size = GlobalSize(handle);
        var pointer = GlobalLock(handle);
        if (pointer == 0) throw new ExternalException("Clipboard data could not be locked for verification.");
        try
        {
            if (size == 0) return string.Empty;
            var data = new byte[size];
            Marshal.Copy(pointer, data, 0, (int)Math.Min(size, int.MaxValue));
            return encoding.GetString(data).TrimEnd('\0');
        }
        finally { GlobalUnlock(handle); }
    }

    private static void TryRecoverClipboard(DataObject? recovery)
    {
        if (recovery is null)
            throw new InvalidOperationException("Clipboard recovery snapshot is unavailable; the clipboard may be incomplete after a failed publish.");
        var source = (IDataObject)recovery;
        var formats = source.GetFormats(false);
        var unsupported = formats.Where(f => !PublishableFormats.Contains(f)).ToArray();
        if (unsupported.Length > 0)
            throw new InvalidOperationException("Clipboard recovery snapshot contains unsupported formats and cannot be restored safely: " + string.Join(",", unsupported));
        if (!EmptyClipboard()) throw new ExternalException("Clipboard could not be cleared for recovery.");
        WriteFormats(source);
        VerifyPublished(source);
    }

    private static bool OpenClipboardWithRetry(nint hwnd)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            if (OpenClipboard(hwnd)) return true;
            Thread.Sleep(15 * (attempt + 1));
        }
        return false;
    }

    internal static string ReadUnicodeText()
    {
        var bytes = Read(13);
        return bytes is null ? string.Empty : Encoding.Unicode.GetString(bytes).TrimEnd('\0');
    }
    internal static string[] ReadFiles()
    {
        const int dropFilesSize = 20; // sizeof(DROPFILES): pFiles(4)+pt(8)+fNC(4)+fWide(4)
        var bytes = Read(15);
        if (bytes is null || bytes.Length < dropFilesSize) return [];
        var pFiles = BitConverter.ToUInt32(bytes, 0);
        var wide = BitConverter.ToUInt32(bytes, 16) != 0;
        if (pFiles < dropFilesSize || pFiles > bytes.Length) return [];
        if (!wide)
        {
            var ansi = GetAnsiEncoding();
            return ansi.GetString(bytes, (int)pFiles, bytes.Length - (int)pFiles).Split('\0', StringSplitOptions.RemoveEmptyEntries);
        }
        var names = new List<string>();
        var index = (int)pFiles;
        while (index + 1 < bytes.Length)
        {
            var end = index;
            while (end + 1 < bytes.Length && (bytes[end] != 0 || bytes[end + 1] != 0)) end += 2;
            if (end == index) { index += 2; break; }
            names.Add(Encoding.Unicode.GetString(bytes, index, end - index));
            index = end + 2;
        }
        return [..names];
    }
    internal static System.Drawing.Bitmap? ReadBitmap()
    {
        if (!OpenClipboardWithRetry(0)) throw new ExternalException("Clipboard could not be opened for reading.");
        try
        {
            var handle = GetClipboardData(2);
            if (handle == 0) return null;
            return System.Drawing.Image.FromHbitmap(handle) as System.Drawing.Bitmap;
        }
        finally { CloseClipboard(); }
    }
    private static byte[]? Read(uint format)
    {
        if (!OpenClipboardWithRetry(0)) throw new ExternalException("Clipboard could not be opened for reading.");
        try
        {
            var handle = GetClipboardData(format);
            if (handle == 0) return null;
            var size = GlobalSize(handle);
            if (size == 0) return [];
            var pointer = GlobalLock(handle);
            if (pointer == 0) throw new ExternalException("Clipboard data could not be locked for reading.");
            try
            {
                var data = new byte[size];
                Marshal.Copy(pointer, data, 0, (int)Math.Min(size, int.MaxValue));
                return data;
            }
            finally { GlobalUnlock(handle); }
        }
        finally { CloseClipboard(); }
    }
    private static void Put(uint format, byte[] bytes)
    {
        writeCount++;
        if (TestFailAfterWriteCount >= 0 && writeCount > TestFailAfterWriteCount)
            throw new ExternalException("Simulated clipboard publish failure.");
        var handle = GlobalAlloc(0x42, (nuint)bytes.Length);
        if (handle == 0) throw new OutOfMemoryException("Clipboard memory could not be allocated.");
        var pointer = GlobalLock(handle);
        if (pointer == 0)
        {
            GlobalFree(handle);
            throw new ExternalException("Clipboard memory could not be locked for writing.");
        }
        try { Marshal.Copy(bytes, 0, pointer, bytes.Length); }
        finally { GlobalUnlock(handle); }
        if (SetClipboardData(format, handle) == 0)
        {
            GlobalFree(handle);
            throw new ExternalException("Clipboard format could not be published.");
        }
    }
    internal static byte[] BuildDropFiles(string[] files)
    {
        const int dropFilesSize = 20; // sizeof(DROPFILES), fixed across x86/x64
        var body = string.Join("\0", files) + "\0\0";
        var names = Encoding.Unicode.GetBytes(body);
        var buffer = new byte[dropFilesSize + names.Length];
        BitConverter.GetBytes((uint)dropFilesSize).CopyTo(buffer, 0); // pFiles
        // pt.x, pt.y, fNC are zero by default
        BitConverter.GetBytes(1u).CopyTo(buffer, 16); // fWide = TRUE
        names.CopyTo(buffer, dropFilesSize);
        return buffer;
    }

    private static byte[] DropFiles(string[] files) => BuildDropFiles(files);
    internal static string ReadRichText(string format)
    {
        var bytes = ReadRichBytes(format);
        return Encoding.UTF8.GetString(bytes).TrimEnd('\0');
    }
    internal static byte[] ReadRichBytes(string format)
    {
        var formatId = RegisterClipboardFormat(format == "Rich Text Format" || format == DataFormats.Rtf ? "Rich Text Format" : "HTML Format");
        return Read(formatId) ?? [];
    }
    private static Encoding GetAnsiEncoding()
    {
        var acp = GetACP();
        try { return Encoding.GetEncoding(acp); }
        catch (NotSupportedException)
        {
            try
            {
                var providerType = Type.GetType("System.Text.CodePagesEncodingProvider, System.Text.Encoding.CodePages");
                var instance = providerType?.GetProperty("Instance")?.GetValue(null) as EncodingProvider;
                if (instance is not null) { Encoding.RegisterProvider(instance); return Encoding.GetEncoding(acp); }
            }
            catch { }
            return Encoding.Latin1;
        }
    }

    [DllImport("kernel32.dll")] private static extern int GetACP();
    [DllImport("kernel32.dll")] private static extern nint GlobalAlloc(uint flags, nuint bytes);
    [DllImport("kernel32.dll")] private static extern nuint GlobalSize(nint handle);
    [DllImport("kernel32.dll")] private static extern nint GlobalLock(nint handle);
    [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(nint handle);
    [DllImport("kernel32.dll")] private static extern nint GlobalFree(nint handle);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint handle);
    [DllImport("user32.dll")] private static extern bool OpenClipboard(nint owner);
    [DllImport("user32.dll")] private static extern bool CloseClipboard();
    [DllImport("user32.dll")] private static extern bool EmptyClipboard();
    [DllImport("user32.dll")] private static extern nint SetClipboardData(uint format, nint data);
    [DllImport("user32.dll")] private static extern nint GetClipboardData(uint format);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterClipboardFormat(string format);
    [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint CreateWindowEx(int exStyle, string className, string windowName, int style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint param);
}
