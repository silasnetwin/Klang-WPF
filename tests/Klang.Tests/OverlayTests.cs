using Klang.App;
using Xunit;

namespace Klang.Tests;

public sealed class OverlayTests
{
    [Theory]
    [InlineData(0, 0, 0, 0, "00:00")]
    [InlineData(0, 0, 1, 5, "01:05")]
    [InlineData(0, 1, 5, 3, "01:05:03")]
    [InlineData(1, 5, 3, 9, "1d 05:03:09")]
    [InlineData(1, 0, 0, 5, "1d 00:00:05")]
    [InlineData(2, 23, 59, 59, "2d 23:59:59")]
    public void ElapsedTimerUsesReadableUnits(int days, int hours, int minutes, int seconds, string expected)
        => Assert.Equal(expected, RecordingOverlay.FormatElapsed(new TimeSpan(days, hours, minutes, seconds)));

    [Fact]
    public void OverlayWindowLeavesASafeZoneAroundThePill()
    {
        Assert.True(RecordingOverlay.SafeWidth >= RecordingOverlay.ActiveWidth + 16);
        Assert.True(RecordingOverlay.SafeHeight >= RecordingOverlay.ActiveHeight + 20);
        Assert.True(RecordingOverlay.IdleWidth < RecordingOverlay.ActiveWidth / 3);
        Assert.True(RecordingOverlay.ErrorWidth <= RecordingOverlay.SafeWidth);
    }
}
