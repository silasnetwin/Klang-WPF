using Klang.App;
using Xunit;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;
using Size = System.Windows.Size;

namespace Klang.Tests;

public sealed class OverlayPlacementTests
{
    private static readonly Rect Screen = new(0, 0, 1920, 1040);
    private static readonly Size Card = new(456, 480);

    [Fact]
    public void ACardNearTheTopStartsBelowTheMargin()
        => Assert.Equal(new Point(12, 12), OverlayPlacement.Clamp(new Point(-30, -200), Card, Screen));

    [Fact]
    public void ACardNearTheBottomRightStaysFullyVisible()
    {
        var placed = OverlayPlacement.Clamp(new Point(1900, 1030), Card, Screen);
        Assert.Equal(1920 - 456 - 12, placed.X);
        Assert.Equal(1040 - 480 - 12, placed.Y);
    }

    [Fact]
    public void ACardThatFitsKeepsItsDesiredPosition()
        => Assert.Equal(new Point(400, 300), OverlayPlacement.Clamp(new Point(400, 300), Card, Screen));

    [Fact]
    public void AnOversizedCardStillGetsAValidTopLeft()
        => Assert.Equal(new Point(12, 12), OverlayPlacement.Clamp(new Point(500, 500), new Size(3000, 2000), Screen));

    [Fact]
    public void ANegativeMonitorOriginIsRespected()
    {
        var placed = OverlayPlacement.Clamp(new Point(-5000, -5000), Card, new Rect(-1920, -1080, 1920, 1040));
        Assert.Equal(-1908, placed.X);
        Assert.Equal(-1068, placed.Y);
    }
}
