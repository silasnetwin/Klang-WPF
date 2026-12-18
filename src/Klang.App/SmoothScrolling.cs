using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;

namespace Klang.App;

/// <summary>
/// Routes every mouse-wheel notch to the nearest ancestor that can actually scroll in that
/// direction and eases its offset. Nested lists, combo boxes or disabled scrollers can no
/// longer swallow the wheel without moving anything; when an inner list reaches its end the
/// next notch continues in the surrounding page.
/// </summary>
internal static class SmoothScrolling
{
    private const double PixelsPerNotch = 108;
    private static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(130);

    [ThreadStatic] private static List<ScrollTween>? active;
    [ThreadStatic] private static DispatcherTimer? timer;

    private sealed class ScrollTween
    {
        public required ScrollViewer Viewer;
        public double From;
        public double To;
        public long Started;
    }

    /// <summary>Installs the wheel router on a window or page root.</summary>
    public static void Enable(UIElement root) => root.PreviewMouseWheel += OnPreviewMouseWheel;

    private static void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled || e.Delta == 0) return;
        // Ctrl+wheel stays with the focused control (zoom in editors and text boxes).
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) return;
        if (e.OriginalSource is not DependencyObject source) return;
        var viewer = FindScrollable(source, e.Delta);
        if (viewer is null)
        {
            // Never let a wheel notch change a combo selection or a slider value by
            // accident; those controls should only react when they are the intent.
            if (HasAncestor<ComboBox>(source) || HasAncestor<Slider>(source)) e.Handled = true;
            return;
        }
        e.Handled = true;
        Scroll(viewer, e.Delta);
    }
    private static bool HasAncestor<T>(DependencyObject source) where T : DependencyObject
    {
        for (var current = source; current is not null;)
        {
            if (current is T) return true;
            current = current is Visual or Visual3D ? VisualTreeHelper.GetParent(current) : LogicalTreeHelper.GetParent(current);
        }
        return false;
    }

    private static ScrollViewer? FindScrollable(DependencyObject source, int delta)
    {
        for (var current = source; current is not null;)
        {
            if (current is ScrollViewer viewer && CanScroll(viewer, delta)) return viewer;
            current = current is Visual or Visual3D ? VisualTreeHelper.GetParent(current) : LogicalTreeHelper.GetParent(current);
        }
        return null;
    }

    private static bool CanScroll(ScrollViewer viewer, int delta)
    {
        if (!viewer.IsVisible || !viewer.IsEnabled || viewer.ScrollableHeight <= 0) return false;
        return delta > 0 ? viewer.VerticalOffset > 0.5 : viewer.VerticalOffset < viewer.ScrollableHeight - 0.5;
    }

    private static void Scroll(ScrollViewer viewer, int delta)
    {
        active ??= [];
        var pixels = delta / 120.0 * PixelsPerNotch;
        var existing = active.FirstOrDefault(tween => ReferenceEquals(tween.Viewer, viewer));
        if (existing is null)
        {
            active.Add(new ScrollTween { Viewer = viewer, From = viewer.VerticalOffset, To = Math.Clamp(viewer.VerticalOffset - pixels, 0, viewer.ScrollableHeight), Started = Environment.TickCount64 });
        }
        else
        {
            // A new notch continues from where the animation is, never from a stale target.
            existing.From = viewer.VerticalOffset;
            existing.To = Math.Clamp(existing.To - pixels, 0, viewer.ScrollableHeight);
            existing.Started = Environment.TickCount64;
        }
        EnsureTimer();
    }

    private static void EnsureTimer()
    {
        if (timer is not null) return;
        timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) };
        timer.Tick += (_, _) => Tick();
        timer.Start();
    }

    private static void Tick()
    {
        if (active is null || timer is null) return;
        for (var index = active.Count - 1; index >= 0; index--)
        {
            var tween = active[index];
            var progress = Math.Clamp((Environment.TickCount64 - tween.Started) / (double)Duration.TotalMilliseconds, 0, 1);
            var eased = 1 - Math.Pow(1 - progress, 3);
            tween.Viewer.ScrollToVerticalOffset(tween.From + (tween.To - tween.From) * eased);
            if (progress >= 1) active.RemoveAt(index);
        }
        if (active.Count > 0) return;
        timer.Stop();
        timer = null;
    }
}
