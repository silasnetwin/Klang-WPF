namespace Klang.WindowsIntegration;

/// <summary>
/// Fires for every mouse button press anywhere on the desktop while it is alive.
/// The floating pill uses it to close its context menu when the user clicks back
/// into another application: the pill window never activates, so a WPF menu alone
/// does not notice that the click went somewhere else.
/// </summary>
public sealed class PointerDownWatcher : IDisposable
{
    private readonly Native.HookProc proc;
    private nint hook;
    private bool disposed;

    /// <summary>Screen coordinates (physical pixels) of the pressed mouse button.</summary>
    public event Action<int, int>? Pressed;

    public PointerDownWatcher()
    {
        proc = Hook;
        hook = Native.SetWindowsHookEx(14, proc, Native.GetModuleHandle(null), 0);
    }

    private nint Hook(int code, nint wParam, nint lParam)
    {
        // WM_LBUTTONDOWN, WM_RBUTTONDOWN, WM_MBUTTONDOWN: the hook callback runs on the
        // thread that installed it, so subscribers can touch UI elements directly.
        if (code >= 0 && !disposed && (int)wParam is 0x0201 or 0x0204 or 0x020B)
        {
            var info = System.Runtime.InteropServices.Marshal.PtrToStructure<Native.MSLLHOOKSTRUCT>(lParam);
            Pressed?.Invoke(info.Pt.X, info.Pt.Y);
        }
        return Native.CallNextHookEx(hook, code, wParam, lParam);
    }

    /// <summary>True when the screen point lies on a window of this process (the menu, its submenus, the pill).</summary>
    public static bool IsOwnScreenPoint(int x, int y)
    {
        var window = Native.WindowFromPoint(new Native.POINT { X = x, Y = y });
        if (window == 0) return false;
        Native.GetWindowThreadProcessId(window, out var processId);
        return processId == (uint)Environment.ProcessId;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Pressed = null;
        if (hook != 0) Native.UnhookWindowsHookEx(hook);
        hook = 0;
    }
}

