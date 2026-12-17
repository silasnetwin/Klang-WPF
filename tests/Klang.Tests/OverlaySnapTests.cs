using Klang.App;
using Klang.Core;
using Xunit;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;
using Size = System.Windows.Size;

namespace Klang.Tests;

public sealed class OverlaySnapTests
{
    private static readonly Rect Screen = new(0, 0, 1920, 1040);
    private static readonly Size Pill = new(440, 84);

    [Fact]
    public void SnapMarginsMatchTheDocumentedContract()
    {
        Assert.Equal(16.0, OverlaySnapGeometry.EdgeMargin);
        Assert.Equal(28.0, OverlaySnapGeometry.SeasonalTopBuffer);
    }

    [Theory]
    [InlineData(OverlaySnapPosition.BottomCenter, 740.0, 940.0)]
    [InlineData(OverlaySnapPosition.TopCenter, 740.0, 16.0)]
    [InlineData(OverlaySnapPosition.LeftCenter, 16.0, 478.0)]
    [InlineData(OverlaySnapPosition.RightCenter, 1464.0, 478.0)]
    public void TargetOriginPlacesEachZoneAgainstItsEdge(OverlaySnapPosition position, double x, double y)
        => Assert.Equal(new Point(x, y), OverlaySnapGeometry.TargetOrigin(position, Screen, Pill, seasonalIcon: false));

    [Fact]
    public void SeasonalTopBufferLiftsOnlyTheTopCenter()
    {
        var plainTop = OverlaySnapGeometry.TargetOrigin(OverlaySnapPosition.TopCenter, Screen, Pill, seasonalIcon: false);
        var seasonalTop = OverlaySnapGeometry.TargetOrigin(OverlaySnapPosition.TopCenter, Screen, Pill, seasonalIcon: true);

        Assert.Equal(new Point(740, 16), plainTop);
        Assert.Equal(new Point(740, 44), seasonalTop);
        Assert.Equal(28.0, seasonalTop.Y - plainTop.Y);
        Assert.Equal(plainTop.X, seasonalTop.X);

        foreach (var position in new[] { OverlaySnapPosition.BottomCenter, OverlaySnapPosition.LeftCenter, OverlaySnapPosition.RightCenter })
            Assert.Equal(
                OverlaySnapGeometry.TargetOrigin(position, Screen, Pill, seasonalIcon: false),
                OverlaySnapGeometry.TargetOrigin(position, Screen, Pill, seasonalIcon: true));
    }

    [Theory]
    [InlineData(OverlaySnapPosition.BottomCenter, false)]
    [InlineData(OverlaySnapPosition.TopCenter, false)]
    [InlineData(OverlaySnapPosition.TopCenter, true)]
    [InlineData(OverlaySnapPosition.LeftCenter, false)]
    [InlineData(OverlaySnapPosition.RightCenter, false)]
    public void NearestReturnsTheZoneForItsOwnOrigin(OverlaySnapPosition position, bool seasonalIcon)
    {
        var origin = OverlaySnapGeometry.TargetOrigin(position, Screen, Pill, seasonalIcon);
        Assert.Equal(position, OverlaySnapGeometry.Nearest(origin, Screen, Pill, seasonalIcon));
    }

    [Theory]
    [InlineData(OverlaySnapPosition.BottomCenter, 24.0, -16.0)]
    [InlineData(OverlaySnapPosition.TopCenter, -24.0, 16.0)]
    [InlineData(OverlaySnapPosition.LeftCenter, 16.0, 24.0)]
    [InlineData(OverlaySnapPosition.RightCenter, -16.0, -24.0)]
    public void NearestKeepsSmallOffsetsInTheSameZone(OverlaySnapPosition position, double dx, double dy)
    {
        var origin = OverlaySnapGeometry.TargetOrigin(position, Screen, Pill, seasonalIcon: false);
        var nudged = new Point(origin.X + dx, origin.Y + dy);
        Assert.Equal(position, OverlaySnapGeometry.Nearest(nudged, Screen, Pill, seasonalIcon: false));
    }

    [Fact]
    public void NearestResolvesAnExactTieDeterministically()
    {
        // Exactly halfway between the top and bottom origins; left and right are farther away.
        var midpoint = new Point(740, 478);
        var nearest = OverlaySnapGeometry.Nearest(midpoint, Screen, Pill, seasonalIcon: false);

        Assert.Contains(nearest, new[] { OverlaySnapPosition.TopCenter, OverlaySnapPosition.BottomCenter });
        Assert.Equal(nearest, OverlaySnapGeometry.Nearest(midpoint, Screen, Pill, seasonalIcon: false));
    }

    [Fact]
    public void TinyWorkingAreaClampsEveryZoneInside()
    {
        var tiny = new Rect(0, 0, 300, 200);

        foreach (var position in Enum.GetValues<OverlaySnapPosition>())
        {
            var origin = OverlaySnapGeometry.TargetOrigin(position, tiny, Pill, seasonalIcon: false);

            Assert.InRange(origin.X, tiny.Left, tiny.Right);
            Assert.InRange(origin.Y, tiny.Top, tiny.Bottom);
        }
    }

    [Theory]
    [InlineData(OverlaySnapPosition.BottomCenter, 2660.0, 940.0)]
    [InlineData(OverlaySnapPosition.TopCenter, 2660.0, 16.0)]
    [InlineData(OverlaySnapPosition.LeftCenter, 1936.0, 478.0)]
    [InlineData(OverlaySnapPosition.RightCenter, 3384.0, 478.0)]
    public void SecondMonitorKeepsCoordinatesInsideThatMonitor(OverlaySnapPosition position, double x, double y)
    {
        var secondMonitor = new Rect(1920, 0, 1920, 1040);
        var origin = OverlaySnapGeometry.TargetOrigin(position, secondMonitor, Pill, seasonalIcon: false);

        Assert.Equal(new Point(x, y), origin);
        Assert.InRange(origin.X, secondMonitor.Left, secondMonitor.Right - Pill.Width);
        Assert.InRange(origin.Y, secondMonitor.Top, secondMonitor.Bottom - Pill.Height);
    }

    [Fact]
    public void WorkingAreaConvertsToDipWithTheMonitorScale()
    {
        var area = new System.Drawing.Rectangle(100, 50, 1920, 1040);
        Assert.Equal(new Rect(100, 50, 1920, 1040), SnapTargetsOverlay.ToDip(area, 1));
        Assert.Equal(new Rect(50, 25, 960, 520), SnapTargetsOverlay.ToDip(area, 2));
        // A missing scale never divides by zero.
        Assert.Equal(new Rect(100, 50, 1920, 1040), SnapTargetsOverlay.ToDip(area, 0));
    }
}
