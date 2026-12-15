namespace Klang.WindowsIntegration;

/// <summary>
/// Abstraction over the Windows clipboard. Production uses <see cref="ClipboardService"/>;
/// unit tests inject an in-memory fake so they never read or overwrite the user's clipboard.
/// </summary>
public interface IClipboardService
{
    Task<IDisposable> EnterTransactionAsync(CancellationToken token = default);
    System.Windows.Forms.DataObject Capture();
    void ClearSnapshot();
    void Restore(System.Windows.Forms.DataObject data);
    string Text();
    uint SetText(string text);
    uint SetText(string text, System.Windows.Forms.DataObject? recovery);
    bool RestoreIfUnchanged(System.Windows.Forms.DataObject data, uint sequence);
}
