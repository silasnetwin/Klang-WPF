using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using System.Windows.Interop;
using Klang.Core;

namespace Klang.WindowsIntegration;

public sealed class GlobalHotkeyService : IDisposable
{
    private readonly HwndSource source = new(new HwndSourceParameters("Klang hotkeys") { Width = 0, Height = 0, WindowStyle = 0 });
    private readonly Dictionary<int, Hotkey> bindings = [];
    private readonly Native.HookProc hookProc, mouseProc;
    private readonly List<Snippet> typedSnippets = [];
    private readonly StringBuilder typedBuffer = new();
    private nint hook, mouseHook;
    private readonly HashSet<int> held = [];
    private bool typedEnabled;
    private bool capsHeld;
    public Func<bool>? RecordingActive { get; set; }
    private nint typedForeground, typedFocus;
    private int typedSuppressKeyUp;
    private long typedSuppressUntil;
    private bool typedReplacing;
    public event Action<int, bool>? Triggered;
    public event Action<string>? Error;
    /// <summary>Expands a matched snippet without touching the clipboard unless its content asks for it.</summary>
    public Func<Snippet, string>? ExpandTypedSnippet { get; set; }
    /// <summary>Lets the host pause typed expansion without tearing down the keyboard hook.</summary>
    public Func<bool>? TypedExpansionBlocked { get; set; }
    public GlobalHotkeyService()
    {
        source.AddHook(WindowProc); hookProc = KeyboardProc; mouseProc = MouseProc;
        hook = Native.SetWindowsHookEx(13, hookProc, Native.GetModuleHandle(null), 0);
        if (hook == 0) throw new InvalidOperationException("Could not initialize keyboard release detection.");
        // A click can move the caret inside the same field. Clear the typed buffer so a
        // later delimiter cannot replace text that was typed before the click.
        mouseHook = Native.SetWindowsHookEx(14, mouseProc, Native.GetModuleHandle(null), 0);
        SystemEvents.PowerModeChanged += PowerChanged; SystemEvents.SessionSwitch += SessionChanged;
    }
    public void Register(AppSettings settings)
    {
        typedEnabled = settings.ExpandTypedSnippets;
        typedSnippets.Clear();
        if (settings.Snippets is { Count: > 0 }) typedSnippets.AddRange(settings.Snippets);
        typedBuffer.Clear(); typedForeground = 0; typedFocus = 0; typedSuppressKeyUp = 0; typedReplacing = false;
        var next = new Dictionary<int, Hotkey> { [1] = settings.PlainHotkey, [2] = settings.PushToTalkHotkey, [3] = settings.EditHotkey };
        if(next.All(pair=>bindings.TryGetValue(pair.Key,out var existing)&&existing==pair.Value))return;
        var old = bindings.ToDictionary();
        foreach (var id in bindings.Keys) Native.UnregisterHotKey(source.Handle, id);
        bindings.Clear();
        try { foreach (var (id, key) in next) Add(id, key); }
        catch
        {
            foreach (var id in bindings.Keys) Native.UnregisterHotKey(source.Handle, id); bindings.Clear();
            foreach (var (id, key) in old) { if ((key.Modifiers == 0 && key.Key == 20) || Native.RegisterHotKey(source.Handle, id, key.Modifiers | 0x4000, key.Key)) bindings[id] = key; }
            if(old.TryGetValue(1,out var plain))settings.PlainHotkey=plain;
            if(old.TryGetValue(2,out var pushToTalk))settings.PushToTalkHotkey=pushToTalk;
            if(old.TryGetValue(3,out var edit))settings.EditHotkey=edit;
            throw;
        }
    }
    private void Add(int id, Hotkey key)
    {
        if (!(key.Modifiers == 0 && key.Key == 20) && !Native.RegisterHotKey(source.Handle, id, key.Modifiers | 0x4000, key.Key)) throw new InvalidOperationException($"This shortcut is already being used: {key}.");
        bindings[id] = key;
    }
    private nint WindowProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == 0x0312) { var id=(int)wParam;if(held.Add(id))Triggered?.Invoke(id, true); handled = true; }
        return 0;
    }
    private nint KeyboardProc(int code, nint wParam, nint lParam)
    {
        if (code >= 0)
        {
            var message = (int)wParam;
            var info = Marshal.PtrToStructure<Native.KBDLLHOOKSTRUCT>(lParam);
            var injected = (info.Flags & 0x10) != 0;
            if (!injected && info.VkCode == 20 && bindings.Any(pair => pair.Value.Modifiers == 0 && pair.Value.Key == 20))
            {
                var down = message is 0x100 or 0x104;
                var id=bindings.First(pair=>pair.Value.Modifiers==0&&pair.Value.Key==20).Key;
                if (capsHeld != down)
                {
                    capsHeld = down;
                    source.Dispatcher.BeginInvoke(() => Triggered?.Invoke(id, down));
                }
                return 1;
            }
            if (!injected && info.VkCode == 27 && message == 0x100 && RecordingActive?.Invoke() == true)
            {
                source.Dispatcher.BeginInvoke(() => Triggered?.Invoke(0, true));
                return 1;
            }
            if (!injected && (message is 0x100 or 0x104) && HandleTypedKeyDown(info)) return 1;
            if (!injected && (message is 0x101 or 0x105)) HandleTypedKeyUp(info);
            if ((message == 0x101 || message == 0x105) && bindings.Any(pair => held.Contains(pair.Key) && pair.Value.Key == info.VkCode))
            {
                var released=bindings.Where(pair=>held.Contains(pair.Key)&&pair.Value.Key==info.VkCode).Select(pair=>pair.Key).ToArray();
                foreach(var id in released){held.Remove(id);source.Dispatcher.BeginInvoke(() => Triggered?.Invoke(id, false));}
            }
        }
        return Native.CallNextHookEx(hook, code, wParam, lParam);
    }
    private nint MouseProc(int code, nint wParam, nint lParam)
    {
        if (code >= 0 && (int)wParam is 0x0201 or 0x0204 or 0x0207 or 0x020B)
        {
            typedBuffer.Clear(); typedForeground = 0; typedFocus = 0; typedSuppressKeyUp = 0;
        }
        return Native.CallNextHookEx(mouseHook, code, wParam, lParam);
    }
    private bool HandleTypedKeyDown(Native.KBDLLHOOKSTRUCT info)
    {
        if (typedSuppressKeyUp != 0 && Environment.TickCount64 > typedSuppressUntil) typedSuppressKeyUp = 0;
        if (typedSuppressKeyUp != 0 && (int)info.VkCode == typedSuppressKeyUp) return true;
        if (typedReplacing) return true;
        if (!typedEnabled || typedSnippets.Count == 0 || TypedExpansionBlocked?.Invoke() == true)
        {
            typedBuffer.Clear(); return false;
        }
        var foreground = Native.GetForegroundWindow();
        var focus = foreground == 0 ? 0 : Native.FocusedWindow(foreground);
        if (foreground != typedForeground || focus != typedFocus)
        {
            typedForeground = foreground; typedFocus = focus; typedBuffer.Clear();
        }
        if (foreground == 0 || focus == 0 || IsOwnWindow(foreground))
        {
            typedBuffer.Clear(); return false;
        }
        if (HasCommandModifier())
        {
            typedBuffer.Clear(); return false;
        }
        var key = (int)info.VkCode;
        if (key == 0x08)
        {
            if (typedBuffer.Length > 0) typedBuffer.Length--;
            return false;
        }
        if (key is 0x1B or 0x25 or 0x26 or 0x27 or 0x28 or 0x24 or 0x23 or 0x21 or 0x22 or 0x2D or 0x2E or 0xE5)
        {
            typedBuffer.Clear(); return false;
        }
        var text = KeyText(info, foreground, out var deadKey);
        if (deadKey) { typedBuffer.Clear(); return false; }
        if (text.Length == 0) return false;
        if (key == 0x0D)
        {
            if (TryExpand(key, '\r', out _)) return true;
            // Enter moves the caret to a new line. A trigger cannot span that line,
            // so do not let a later space replace text typed before the line break.
            typedBuffer.Clear(); return false;
        }
        if (key == 0x09)
        {
            if (TryExpand(key, '\t', out _)) return true;
            typedBuffer.Clear(); return false;
        }
        if (text.Length == 1 && TypedSnippetMatcher.IsDelimiter(text[0]))
        {
            if (TryExpand(key, text[0], out var blocked)) return true;
            // A space or punctuation mark can be part of a longer trigger such as
            // "be right back" or "e.g.". Keep it in the buffer when it did not
            // complete a match; the target still receives the character.
            if (!blocked) { typedBuffer.Append(text); TrimBuffer(); }
            return false;
        }
        typedBuffer.Append(text);
        TrimBuffer();
        return false;
    }
    private void HandleTypedKeyUp(Native.KBDLLHOOKSTRUCT info)
    {
        if (typedSuppressKeyUp != 0 && (int)info.VkCode == typedSuppressKeyUp) typedSuppressKeyUp = 0;
    }
    private bool TryExpand(int key, char delimiter, out bool blocked)
    {
        blocked = false;
        var match = TypedSnippetMatcher.Match(typedBuffer.ToString(), typedSnippets);
        if (match is null) return false;
        var foreground = Native.GetForegroundWindow();
        var focus = foreground == 0 ? 0 : Native.FocusedWindow(foreground);
        if (foreground != typedForeground || focus != typedFocus || IsSensitive(focus))
        {
            typedBuffer.Clear(); blocked = true; return false;
        }
        if (ExpandTypedSnippet is null)
        {
            typedBuffer.Clear(); blocked = true; return false;
        }
        string content;
        try { content = ExpandTypedSnippet(match.Snippet) ?? ""; }
        catch (Exception)
        {
            typedBuffer.Clear(); blocked = true; Error?.Invoke("The snippet could not be expanded. Check the clipboard and try again."); return false;
        }
        typedBuffer.Clear();
        typedSuppressKeyUp = key; typedSuppressUntil = Environment.TickCount64 + 750; typedReplacing = true;
        try
        {
            source.Dispatcher.BeginInvoke(() =>
            {
                try
                {
                    if (!source.Dispatcher.HasShutdownStarted) ReplaceTypedSnippet(match, content, delimiter, foreground, focus);
                }
                catch (Exception)
                {
                    Error?.Invoke("Windows blocked the snippet. Apps running as administrator cannot receive input from Klang.");
                }
                finally { typedReplacing = false; typedSuppressKeyUp = 0; }
            });
        }
        catch (InvalidOperationException) { typedReplacing = false; typedSuppressKeyUp = 0; }
        return true;
    }
    private void TrimBuffer()
    {
        if (typedBuffer.Length > 256) typedBuffer.Remove(0, typedBuffer.Length - 256);
    }
    private static void ReplaceTypedSnippet(TypedSnippetMatch match, string content, char delimiter, nint foreground, nint focus)
    {
        if (Native.GetForegroundWindow() != foreground || Native.FocusedWindow(foreground) != focus) return;
        Native.Backspaces(match.Trigger.Length);
        Native.Text(content);
        AppendDelimiter(content, delimiter);
    }
    private static void AppendDelimiter(string content, char delimiter)
    {
        if (delimiter == '\r')
        {
            if (!content.EndsWith('\n') && !content.EndsWith('\r')) { Native.SendKey(0x0D); Native.SendKey(0x0D, true); }
            return;
        }
        if (delimiter == '\t') { Native.SendKey(0x09); Native.SendKey(0x09, true); return; }
        if (delimiter == ' ')
        {
            if (content.Length == 0 || !char.IsWhiteSpace(content[^1])) Native.Unicode(" ");
            return;
        }
        Native.Unicode(delimiter.ToString());
    }
    private static string KeyText(Native.KBDLLHOOKSTRUCT info, nint foreground, out bool deadKey)
    {
        deadKey = false;
        var state = new byte[256];
        if (!Native.GetKeyboardState(state)) return "";
        state[info.VkCode] = 0x80;
        if (IsDown(0x10)) state[0x10] = 0x80;
        var thread = Native.GetWindowThreadProcessId(foreground, out _);
        var layout = Native.GetKeyboardLayout(thread);
        var scan = Native.MapVirtualKey(info.VkCode, 0);
        var buffer = new StringBuilder(16);
        var count = Native.ToUnicodeEx(info.VkCode, scan, state, buffer, buffer.Capacity, 0, layout);
        if (count < 0) { deadKey = true; return ""; }
        if (count == 0) return "";
        return buffer.ToString(0, Math.Min(count, buffer.Length));
    }
    private static bool HasCommandModifier() => IsDown(0x11) || IsDown(0x12) || IsDown(0x5B) || IsDown(0x5C);
    private static bool IsDown(int key) => (Native.GetAsyncKeyState(key) & 0x8000) != 0;
    private static bool IsOwnWindow(nint window)
    {
        Native.GetWindowThreadProcessId(window, out var processId);
        return processId == (uint)Environment.ProcessId;
    }
    private static bool IsSensitive(nint focus)
    {
        if (focus == 0) return true;
        try
        {
            var style = (long)Native.GetWindowLongPtr(focus, -16);
            if ((style & 0x20) != 0) return true;
            var element = AutomationElement.FromHandle(focus);
            if (element is not null && element.Current.IsPassword) return true;
            var focused = AutomationElement.FocusedElement;
            return focused is not null && focused.Current.IsPassword;
        }
        catch (Exception) { return false; }
    }
    private void Recover() => source.Dispatcher.BeginInvoke(() =>
    {
        held.Clear(); typedBuffer.Clear(); typedForeground = 0; typedFocus = 0; typedSuppressKeyUp = 0; typedReplacing = false;
            foreach (var (id, key) in bindings) { Native.UnregisterHotKey(source.Handle, id); if (!(key.Modifiers == 0 && key.Key == 20) && !Native.RegisterHotKey(source.Handle, id, key.Modifiers | 0x4000, key.Key)) Error?.Invoke($"Shortcut conflict after Windows resumed: {key}"); }
    });
    private void PowerChanged(object sender, PowerModeChangedEventArgs e) { if (e.Mode == PowerModes.Resume) Recover(); }
    private void SessionChanged(object sender, SessionSwitchEventArgs e) { if (e.Reason == SessionSwitchReason.SessionUnlock) Recover(); }
    public void Dispose()
    {
        SystemEvents.PowerModeChanged -= PowerChanged; SystemEvents.SessionSwitch -= SessionChanged;
        foreach (var id in bindings.Keys) Native.UnregisterHotKey(source.Handle, id);
        Native.UnhookWindowsHookEx(hook);
        if (mouseHook != 0) Native.UnhookWindowsHookEx(mouseHook);
        source.Dispose();
    }
}
public static class WindowIntegration
{
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
    [DllImport("gdi32.dll")] private static extern nint CreateRoundRectRgn(int left, int top, int right, int bottom, int ellipseWidth, int ellipseHeight);
    [DllImport("user32.dll")] private static extern int SetWindowRgn(nint window, nint region, bool redraw);
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaBorderColor = 34;
    private const int DwmwaCaptionColor = 35;

    /// <summary>
    /// Paints the native title bar in the dark colour scheme and gives it the colour of the
    /// application, so the window frame belongs to the product instead of standing out.
    /// </summary>
    public static void ApplyTitleBar(nint handle, bool dark, int captionColor)
    {
        if (handle == nint.Zero) return;
        try
        {
            var mode = dark ? 1 : 0;
            DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref mode, sizeof(int));
            var caption = captionColor;
            DwmSetWindowAttribute(handle, DwmwaCaptionColor, ref caption, sizeof(int));
            var border = dark ? 0x00353030 : 0x00DBE3E5;
            DwmSetWindowAttribute(handle, DwmwaBorderColor, ref border, sizeof(int));
            // Windows 11 rounds window corners itself; older systems simply ignore the request.
            var corners = 2;
            DwmSetWindowAttribute(handle, DwmwaWindowCornerPreference, ref corners, sizeof(int));
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }

    /// <summary>
    /// Clips a window to a rounded shape using a window region. The corners then belong to
    /// the desktop behind the window instead of being painted, which avoids the black corners
    /// a layered window produces and keeps the window on the graphics processor.
    /// </summary>
    public static void ApplyRoundedRegion(nint handle, int width, int height, int radius)
        => ApplyRoundedRegion(handle,width,height,radius,radius);

    public static void ApplyRoundedRegion(nint handle,int width,int height,int radiusX,int radiusY)
    {
        if (handle == nint.Zero || width <= 0 || height <= 0) return;
        var region = CreateRoundRectRgn(0, 0, width + 1, height + 1, radiusX * 2, radiusY * 2);
        if (region == nint.Zero) return;
        // The window takes ownership of the region, so it must not be deleted here.
        SetWindowRgn(handle, region, true);
    }

    private enum TaskbarEdge { Left = 0, Top = 1, Right = 2, Bottom = 3 }
    private readonly record struct TaskbarAnchorInfo(TaskbarEdge Edge, Native.RECT Rect, Native.RECT Screen);

    /// <summary>Finds the taskbar rectangle and edge so the overlay can sit on the taskbar.</summary>
    private static TaskbarAnchorInfo TaskbarAnchor()
    {
        var data = new Native.APPBARDATA { cbSize = (uint)Marshal.SizeOf<Native.APPBARDATA>() };
        Native.RECT rect;
        var edge = TaskbarEdge.Bottom;
        if (Native.SHAppBarMessage(5 /*ABM_GETTASKBARPOS*/, ref data) != 0)
        {
            rect = data.rc;
            edge = data.uEdge switch { 0 => TaskbarEdge.Left, 1 => TaskbarEdge.Top, 2 => TaskbarEdge.Right, _ => TaskbarEdge.Bottom };
        }
        else
        {
            var tray = Native.FindWindow("Shell_TrayWnd", null);
            if (tray != 0 && Native.GetWindowRect(tray, out rect)) { }
            else
            {
                var area = System.Windows.Forms.Screen.PrimaryScreen?.Bounds ?? new System.Drawing.Rectangle(0, 0, 1920, 1080);
                rect = new Native.RECT { Left = area.Left, Top = area.Bottom - 48, Right = area.Right, Bottom = area.Bottom };
            }
        }
        var center = new Native.POINT { X = rect.Left + Math.Max(1, (rect.Right - rect.Left) / 2), Y = rect.Top + Math.Max(1, (rect.Bottom - rect.Top) / 2) };
        var monitor = Native.MonitorFromPoint(center, 2);
        var screen = new Native.RECT { Left = rect.Left, Top = rect.Top, Right = rect.Right, Bottom = rect.Bottom };
        var info = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
        if (GetMonitorInfo(monitor, ref info)) screen = info.rcMonitor;
        else
        {
            var bounds = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(center.X, center.Y)).Bounds;
            screen = new Native.RECT { Left = bounds.Left, Top = bounds.Top, Right = bounds.Right, Bottom = bounds.Bottom };
        }
        return new TaskbarAnchorInfo(edge, rect, screen);
    }

    [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo { public int cbSize; public Native.RECT rcMonitor; public Native.RECT rcWork; public uint dwFlags; }
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

    /// <summary>Positions the overlay on the taskbar based on taskbar edge and Windows 11 alignment.</summary>
    public static void PositionOverlayOnTaskbar(nint window, double width, double height)
    {
        var taskbar = TaskbarAnchor();
        var monitor = Native.MonitorFromPoint(new Native.POINT { X = taskbar.Rect.Left + 2, Y = taskbar.Rect.Top + 2 }, 2);
        if (Native.GetDpiForMonitor(monitor, 0, out var dpi, out _) != 0) dpi = 96;
        var scale = dpi / 96.0;
        var taskW = Math.Max(1, taskbar.Rect.Right - taskbar.Rect.Left);
        var taskH = Math.Max(1, taskbar.Rect.Bottom - taskbar.Rect.Top);
        // Never shrink the pill to the taskbar strip. A hidden (auto-hide) taskbar is only
        // 1-2 px tall; clamping to it made the whole overlay invisible.
        var pixelWidth = Math.Max(1, (int)Math.Ceiling(width * scale));
        var pixelHeight = Math.Max(1, (int)Math.Ceiling(height * scale));
        var pad = (int)Math.Round(12 * scale);

        var autoHide = taskbar.Edge is TaskbarEdge.Left or TaskbarEdge.Right ? taskW < 8 : taskH < 8;
        var thickness = autoHide ? (int)Math.Round(48 * scale) : taskbar.Edge is TaskbarEdge.Left or TaskbarEdge.Right ? taskW : taskH;
        var left = taskbar.Rect.Left; var top = taskbar.Rect.Top; var right = taskbar.Rect.Right; var bottom = taskbar.Rect.Bottom;
        if (autoHide)
        {
            switch (taskbar.Edge)
            {
                case TaskbarEdge.Top: top = taskbar.Screen.Top; bottom = taskbar.Screen.Top + thickness; break;
                case TaskbarEdge.Left: left = taskbar.Screen.Left; right = taskbar.Screen.Left + thickness; break;
                case TaskbarEdge.Right: right = taskbar.Screen.Right; left = taskbar.Screen.Right - thickness; break;
                default: bottom = taskbar.Screen.Bottom; top = taskbar.Screen.Bottom - thickness; break;
            }
        }
        var barW = Math.Max(1, right - left);
        var barH = Math.Max(1, bottom - top);

        // TaskbarAl: 0 = left-aligned, 1 = centered (Windows 11 default)
        var centered = TaskbarIsCentered();
        int x;
        int y;
        if (taskbar.Edge is TaskbarEdge.Left or TaskbarEdge.Right)
        {
            // Vertical taskbar: geometric middle; the pill may be wider than the bar and stays visible.
            x = left + (barW - pixelWidth) / 2;
            y = top + Math.Max(0, (barH - pixelHeight) / 2);
        }
        else if (!centered)
        {
            // Left-aligned horizontal taskbar: exact geometric middle horizontally.
            x = left + Math.Max(0, (barW - pixelWidth) / 2);
            y = top + Math.Max(0, (barH - pixelHeight) / 2);
        }
        else
        {
            // Centered horizontal taskbar (Win11): place on free left side, away from centered icons and right tray.
            var leftOffset = (int)Math.Round(140 * scale); // clear left edge/weather widget
            x = left + leftOffset;
            y = top + Math.Max(0, (barH - pixelHeight) / 2);
        }
        // The overlay window is deliberately larger than the pill (glow safe zone). When it is
        // taller/wider than the taskbar, anchor its taskbar-facing edge instead of centering,
        // then lift it a few pixels so the pill does not stick to the taskbar edge.
        var lift = (int)Math.Round(3 * scale);
        switch (taskbar.Edge)
        {
            case TaskbarEdge.Bottom: y = Math.Min(y, bottom - pixelHeight) - lift; break;
            case TaskbarEdge.Top: y = Math.Max(y, top) + lift; break;
            case TaskbarEdge.Left: x = Math.Max(x, left) + lift; break;
            default: x = Math.Min(x, right - pixelWidth) - lift; break;
        }
        // Fullscreen game/video/presentation: move the pill above the taskbar zone so it stays visible.
        if (FullscreenActive())
        {
            var gap = (int)Math.Round(4 * scale);
            switch (taskbar.Edge)
            {
                case TaskbarEdge.Bottom: y = Math.Min(y, top - pixelHeight - gap); break;
                case TaskbarEdge.Top: y = Math.Max(y, bottom + gap); break;
                case TaskbarEdge.Left: x = Math.Max(x, right + gap); break;
                default: x = Math.Min(x, left - pixelWidth - gap); break;
            }
        }
        x = Math.Clamp(x, taskbar.Screen.Left + pad, Math.Max(taskbar.Screen.Left + pad, taskbar.Screen.Right - pixelWidth - pad));
        y = Math.Clamp(y, taskbar.Screen.Top, Math.Max(taskbar.Screen.Top, taskbar.Screen.Bottom - pixelHeight));
        Native.SetWindowPos(window, new nint(-1) /*HWND_TOPMOST*/, x, y, pixelWidth, pixelHeight, 0x0010 | 0x0040);
    }

    internal const int QUNS_BUSY = 2, QUNS_RUNNING_D3D_FULL_SCREEN = 3, QUNS_PRESENTATION_MODE = 4;

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int state);

    /// <summary>True when a fullscreen app, game, video or presentation owns the screen.</summary>
    internal static bool FullscreenActive()
    {
        try
        {
            if (SHQueryUserNotificationState(out var notificationState) == 0 &&
                notificationState is QUNS_BUSY or QUNS_RUNNING_D3D_FULL_SCREEN or QUNS_PRESENTATION_MODE) return true;
        }
        catch { }
        try
        {
            var foreground = Native.GetForegroundWindow();
            if (foreground == 0) return false;
            Native.GetWindowThreadProcessId(foreground, out var processId);
            if (processId == (uint)Environment.ProcessId) return false;
            if (!Native.GetWindowRect(foreground, out var rect)) return false;
            var center = new Native.POINT { X = rect.Left + Math.Max(1, (rect.Right - rect.Left) / 2), Y = rect.Top + Math.Max(1, (rect.Bottom - rect.Top) / 2) };
            var monitor = Native.MonitorFromPoint(center, 2);
            if (monitor == 0) return false;
            var info = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(monitor, ref info)) return false;
            var screen = info.rcMonitor;
            return rect.Left <= screen.Left && rect.Top <= screen.Top && rect.Right >= screen.Right && rect.Bottom >= screen.Bottom;
        }
        catch { return false; }
    }

    private static readonly object TaskbarAlignmentLock = new();
    private static bool taskbarCentered = true;
    private static DateTime taskbarAlignmentRead = DateTime.MinValue;

    private static bool TaskbarIsCentered()
    {
        // Registry is read at most every 30 s; the overlay repositions often.
        lock (TaskbarAlignmentLock)
        {
            if (DateTime.UtcNow - taskbarAlignmentRead < TimeSpan.FromSeconds(30)) return taskbarCentered;
            taskbarAlignmentRead = DateTime.UtcNow;
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced");
                var value = key?.GetValue("TaskbarAl");
                if (value is int i) taskbarCentered = i == 1;
                else if (value is byte b) taskbarCentered = b == 1;
                else taskbarCentered = Environment.OSVersion.Version.Build >= 22000; // Win10 is left-aligned
            }
            catch { }
            return taskbarCentered;
        }
    }

    public static void PositionOverlay(nint window,double width,double height,int? savedX,int? savedY)
    {
        var cursor=System.Windows.Forms.Cursor.Position;
        var point=savedX.HasValue&&savedY.HasValue?new System.Drawing.Point(savedX.Value,savedY.Value):cursor;
        if(!System.Windows.Forms.Screen.AllScreens.Any(screen=>screen.WorkingArea.Contains(point)))point=cursor;
        var area=System.Windows.Forms.Screen.FromPoint(point).WorkingArea;
        var monitor=Native.MonitorFromPoint(new Native.POINT{X=point.X,Y=point.Y},2);
        if(Native.GetDpiForMonitor(monitor,0,out var dpi,out _)!=0)dpi=96;
        var pixelWidth=Math.Min(area.Width,(int)Math.Ceiling(width*dpi/96));var pixelHeight=Math.Min(area.Height,(int)Math.Ceiling(height*dpi/96));
        var x=savedX.HasValue?point.X:area.Left+(area.Width-pixelWidth)/2;
        var y=savedY.HasValue?point.Y:area.Bottom-pixelHeight-(int)(32*dpi/96);
        Native.SetWindowPos(window,0,Math.Clamp(x,area.Left,area.Right-pixelWidth),Math.Clamp(y,area.Top,area.Bottom-pixelHeight),pixelWidth,pixelHeight,0x0010|0x0004);
    }
    public static void PositionMiniPanel(nint panel,nint anchor,double width,double height)
    {
        if(!Native.GetWindowRect(anchor,out var rect))return;
        var point=new System.Drawing.Point(rect.Left+(rect.Right-rect.Left)/2,rect.Top);
        var area=System.Windows.Forms.Screen.FromPoint(point).WorkingArea;
        var monitor=Native.MonitorFromPoint(new Native.POINT{X=point.X,Y=point.Y},2);
        if(Native.GetDpiForMonitor(monitor,0,out var dpi,out _)!=0)dpi=96;
        var w=Math.Min(area.Width,(int)Math.Ceiling(width*dpi/96));var h=Math.Min(area.Height,(int)Math.Ceiling(height*dpi/96));var gap=(int)(8*dpi/96);
        var y=rect.Top-h-gap;if(y<area.Top)y=rect.Bottom+gap;
        Native.SetWindowPos(panel,0,Math.Clamp(point.X-w/2,area.Left,area.Right-w),Math.Clamp(y,area.Top,area.Bottom-h),w,h,0x0010|0x0004);
    }
    public static (int Left,int Top) WindowPosition(nint window){if(!Native.GetWindowRect(window,out var rect))throw new InvalidOperationException("Could not save overlay position.");return(rect.Left,rect.Top);}
    public static (int Left,int Top,int Right,int Bottom) WindowBounds(nint window)
    {
        if(!Native.GetWindowRect(window,out var rect))throw new InvalidOperationException("Could not read the overlay bounds.");
        return (rect.Left,rect.Top,rect.Right,rect.Bottom);
    }
    /// <summary>
    /// Places the overlay at its saved desktop position, or bottom-center just above the taskbar.
    /// Off-screen saved positions (monitor removed, resolution changed) fall back to the default.
    /// </summary>
    public static void PositionFloatingOverlay(nint window,double width,double height,int? savedLeft,int? savedTop)
    {
        var primary = System.Windows.Forms.Screen.PrimaryScreen?.Bounds ?? new System.Drawing.Rectangle(0,0,1920,1080);
        var anchor = savedLeft is int savedX && savedTop is int savedY
            ? new Native.POINT { X = savedX, Y = savedY }
            : new Native.POINT { X = primary.Left + primary.Width / 2, Y = primary.Top + primary.Height / 2 };
        var monitor = Native.MonitorFromPoint(anchor, 2);
        if (Native.GetDpiForMonitor(monitor, 0, out var dpi, out _) != 0) dpi = 96;
        var scale = dpi / 96.0;
        var pixelWidth = Math.Max(1, (int)Math.Ceiling(width * scale));
        var pixelHeight = Math.Max(1, (int)Math.Ceiling(height * scale));
        int x, y;
        if (savedLeft is int left && savedTop is int top && OverlayIsVisible(left, top, pixelWidth, pixelHeight))
        {
            x = left; y = top;
        }
        else
        {
            var area = System.Windows.Forms.Screen.PrimaryScreen?.WorkingArea ?? primary;
            x = area.Left + (area.Width - pixelWidth) / 2;
            // The window carries a transparent safe zone; this puts the visible pill
            // roughly 19 px above the taskbar edge.
            y = area.Bottom - pixelHeight - (int)Math.Round(8 * scale);
        }
        Native.SetWindowPos(window, new nint(-1) /*HWND_TOPMOST*/, x, y, pixelWidth, pixelHeight, 0x0010 /*SWP_NOACTIVATE*/);
    }
    /// <summary>Moves the overlay without activating it (used while dragging).</summary>
    public static void MoveFloatingOverlay(nint window,int left,int top,int width,int height)
        => Native.SetWindowPos(window, new nint(-1) /*HWND_TOPMOST*/, left, top, Math.Max(1, width), Math.Max(1, height), 0x0010 /*SWP_NOACTIVATE*/);
    private static bool OverlayIsVisible(int left,int top,int width,int height)
    {
        var rect = new System.Drawing.Rectangle(left, top, width, height);
        foreach (var screen in System.Windows.Forms.Screen.AllScreens)
        {
            var intersection = System.Drawing.Rectangle.Intersect(screen.Bounds, rect);
            if (intersection.Width >= 32 && intersection.Height >= 32) return true;
        }
        return false;
    }
    public static void RemoveOverlayFrame(nint handle)
    {
        if(handle==0)return;
        var noBorder=unchecked((int)0xFFFFFFFE);var noCorners=1;
        DwmSetWindowAttribute(handle,34,ref noBorder,sizeof(int));
        DwmSetWindowAttribute(handle,33,ref noCorners,sizeof(int));
    }
    public static void MakeNonActivating(nint handle) => Native.SetWindowLongPtr(handle, -20, Native.GetWindowLongPtr(handle, -20) | 0x08000000 | 0x00000080);
    public static void SetStartup(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        if (enabled) key.SetValue("Klang", $"\"{Environment.ProcessPath}\" --minimized"); else key.DeleteValue("Klang", false);
    }
}
