using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace Klang.App;

/// <summary>
/// Pure geometry for the magnetic snap zones of the floating recording pill.
/// All values are in device-independent pixels, matching <see cref="Rect"/> and <see cref="Size"/>.
/// </summary>
public static class OverlaySnapGeometry
{
    /// <summary>Distance kept between the pill and the working-area edges.</summary>
    public const double EdgeMargin = 18;
    /// <summary>Extra top distance while a seasonal icon sits above the pill.</summary>
    public const double SeasonalTopBuffer = 28;

    /// <summary>Top-left corner the pill should occupy for one snap zone, clamped into the working area.</summary>
    public static Point TargetOrigin(OverlaySnapPosition position, Rect workingArea, Size windowSize, bool seasonalIcon)
    {
        var left = position switch
        {
            OverlaySnapPosition.LeftCenter => workingArea.Left + EdgeMargin,
            OverlaySnapPosition.RightCenter => workingArea.Right - windowSize.Width - EdgeMargin,
            _ => workingArea.Left + (workingArea.Width - windowSize.Width) / 2
        };
        var top = position switch
        {
            OverlaySnapPosition.TopCenter => workingArea.Top + EdgeMargin + (seasonalIcon ? SeasonalTopBuffer : 0),
            OverlaySnapPosition.LeftCenter or OverlaySnapPosition.RightCenter => workingArea.Top + (workingArea.Height - windowSize.Height) / 2,
            _ => workingArea.Bottom - windowSize.Height - EdgeMargin
        };
        // A pill larger than the working area still starts at the top-left corner instead of off-screen.
        return new Point(Clamp(left, workingArea.Left, workingArea.Right - windowSize.Width),
                         Clamp(top, workingArea.Top, workingArea.Bottom - windowSize.Height));
    }

    /// <summary>The snap zone whose target origin is closest to the given pill top-left corner.</summary>
    public static OverlaySnapPosition Nearest(Point windowTopLeft, Rect workingArea, Size windowSize, bool seasonalIcon)
    {
        var nearest = OverlaySnapPosition.BottomCenter;
        var nearestDistance = double.MaxValue;
        foreach (var position in Enum.GetValues<OverlaySnapPosition>())
        {
            var origin = TargetOrigin(position, workingArea, windowSize, seasonalIcon);
            var dx = origin.X - windowTopLeft.X;
            var dy = origin.Y - windowTopLeft.Y;
            var distance = Math.Sqrt(dx * dx + dy * dy);
            if (distance >= nearestDistance) continue;
            nearestDistance = distance;
            nearest = position;
        }
        return nearest;
    }

    private static double Clamp(double value, double minimum, double maximum) => Math.Clamp(value, minimum, Math.Max(minimum, maximum));
}
