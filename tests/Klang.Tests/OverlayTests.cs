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

    [Theory]
    [InlineData(0, 0, 0, 0, "0:00")]
    [InlineData(0, 0, 0, 4, "0:04")]
    [InlineData(0, 0, 1, 5, "1:05")]
    [InlineData(0, 1, 5, 3, "1:05:03")]
    [InlineData(0, 12, 0, 9, "12:00:09")]
    public void PillTimerStaysCompact(int days, int hours, int minutes, int seconds, string expected)
        => Assert.Equal(expected, RecordingOverlay.FormatPillElapsed(new TimeSpan(days, hours, minutes, seconds)));

    [Fact]
    public void OverlayWindowLeavesASafeZoneAroundThePill()
    {
        Assert.True(RecordingOverlay.SafeWidth >= RecordingOverlay.ActiveWidth + 16);
        Assert.True(RecordingOverlay.SafeHeight >= RecordingOverlay.ActiveHeight + 20);
        Assert.True(RecordingOverlay.IdleWidth < RecordingOverlay.ActiveWidth / 3);
        Assert.True(RecordingOverlay.ErrorWidth <= RecordingOverlay.SafeWidth);
    }

    [Fact]
    public void ActivePillHasRoomForWaveformCancelAndStop()
    {
        // 2 px bars, 3 px gaps and two 18/24 px actions must fit without squeezing the wave.
        Assert.True(RecordingOverlay.ActiveWidth >= 160);
        Assert.True(RecordingOverlay.ActiveWidth + 24 <= RecordingOverlay.SafeWidth);
        Assert.Equal(24, RecordingOverlay.StopButtonSize);
    }

    [Fact]
    public void WaveformBarsAreThinAndAiry()
    {
        Assert.Equal(2.5, Waveform.BarWidth);
        Assert.Equal(3, Waveform.BarGap);
        Assert.Equal(3, Waveform.MinBarHeight);
        Assert.Equal(.35, Waveform.IdleBarOpacity);
        Assert.Equal(9, Waveform.BarCountFor(51));
        Assert.Equal(11, Waveform.BarCountFor(58));
        Assert.Equal(0, Waveform.BarCountFor(2));
        Assert.Equal(0, Waveform.BarCountFor(1));
    }
}
