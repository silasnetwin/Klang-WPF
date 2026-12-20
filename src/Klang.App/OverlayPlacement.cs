using Point = System.Windows.Point;
using Size = System.Windows.Size;
using Rect = System.Windows.Rect;

namespace Klang.App;

/// <summary>Keeps a floating card fully inside a monitor's working area.</summary>
internal static class OverlayPlacement
{
    /// <summary>
    /// Clamps the desired top-left corner so every edge keeps the margin. An oversized
    /// card starts at the top-left margin instead of throwing an invalid clamp range.
    /// </summary>
    internal static Point Clamp(Point desired, Size size, Rect area, double margin = 12)
    {
        var left = area.Left + margin;
        var top = area.Top + margin;
        var right = Math.Max(left, area.Right - size.Width - margin);
        var bottom = Math.Max(top, area.Bottom - size.Height - margin);
        return new Point(Math.Clamp(desired.X, left, right), Math.Clamp(desired.Y, top, bottom));
    }
}
