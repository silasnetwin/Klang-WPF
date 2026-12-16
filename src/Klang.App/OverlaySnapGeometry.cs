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
    /// <summary>Gap between the vertical capsule and its side live-text panel.</summary>
    public const double PanelGap = 8;
    /// <summary>Width reserved for the side live-text panel beside the vertical capsule.</summary>
    public const double LivePanelWidth = 320;
    /// <summary>Window around the horizontal pill.</summary>
    public const double HorizontalWindowWidth = 208;
    public const double HorizontalWindowHeight = 84;
    /// <summary>Window around the horizontal pill while the two-line live card is shown.</summary>
    public const double HorizontalLiveWindowWidth = 440;
    /// <summary>Compact vertical capsule used on the left and right snap zones.</summary>
    public const double VerticalPillWidth = 56;
    public const double VerticalPillHeight = 150;
    /// <summary>Window around the vertical capsule; shadow and seasonal hat stay inside.</summary>
    public const double VerticalWindowWidth = 96;
    public const double VerticalWindowHeight = 208;
    /// <summary>Window around the vertical capsule plus its side live-text panel.</summary>
    public const double VerticalLiveWindowWidth = VerticalWindowWidth + PanelGap + LivePanelWidth;

    /// <summary>The side zones stack the pill vertically; top and bottom stay horizontal.</summary>
    public static bool IsVertical(OverlaySnapPosition position) => position is OverlaySnapPosition.LeftCenter or OverlaySnapPosition.RightCenter;

    /// <summary>The transparent overlay window that carries the pill (and its live panel) for one zone.</summary>
    public static Size WindowSizeFor(OverlaySnapPosition position, bool livePanelVisible) => IsVertical(position)
        ? new Size(livePanelVisible ? VerticalLiveWindowWidth : VerticalWindowWidth, VerticalWindowHeight)
        : new Size(livePanelVisible ? HorizontalLiveWindowWidth : HorizontalWindowWidth, HorizontalWindowHeight);

    /// <summary>
    /// Where the side live-text panel goes for the vertical capsule. <paramref name="pillWindowBounds"/>
    /// is the capsule's bounds; the panel prefers the inner side (right of a left pill, left of a right
    /// pill), flips when that side has no room, and finally clamps into the working area.
    /// </summary>
    public static Rect PanelBounds(OverlaySnapPosition position, Rect workingArea, Rect pillWindowBounds, Size panelSize)
    {
        var width = Math.Clamp(panelSize.Width, 0, workingArea.Width);
        var height = Math.Clamp(panelSize.Height, 0, workingArea.Height);
        var right = pillWindowBounds.Right + PanelGap;
        var leftSide = pillWindowBounds.Left - PanelGap - width;
        var fitsRight = right + width <= workingArea.Right;
        var fitsLeft = leftSide >= workingArea.Left;
        var roomRight = workingArea.Right - pillWindowBounds.Right - PanelGap;
        var roomLeft = pillWindowBounds.Left - PanelGap - workingArea.Left;
        var preferRight = position != OverlaySnapPosition.RightCenter;
        // Prefer the inner side, flip when it does not fit, and keep the side with more room
        // when neither fits before the final clamp pins the panel inside the working area.
        var useRight = preferRight
            ? fitsRight || (!fitsLeft && roomRight >= roomLeft)
            : !fitsLeft && (fitsRight || roomRight >= roomLeft);
        var left = Clamp(useRight ? right : leftSide, workingArea.Left, workingArea.Right - width);
        var top = Clamp(pillWindowBounds.Top + (pillWindowBounds.Height - height) / 2, workingArea.Top, workingArea.Bottom - height);
        return new Rect(left, top, width, height);
    }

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
