using Klang.Core;
using Xunit;

namespace Klang.Tests;

public sealed class SeasonalCalendarTests
{
    [Theory]
    [InlineData(2024, 3, 31)]
    [InlineData(2025, 4, 20)]
    [InlineData(2026, 4, 5)]
    [InlineData(2027, 3, 28)]
    public void EasterSundayMatchesTheGregorianCalendar(int year, int month, int day)
        => Assert.Equal(new DateTime(year, month, day), SeasonalCalendar.EasterSunday(year));

    [Fact]
    public void EasterRunsFromGoodFridayThroughEasterMonday()
    {
        var easter = SeasonalCalendar.EasterSunday(2026);
        Assert.NotEqual(SeasonalEvent.Easter, SeasonalCalendar.EventFor(easter.AddDays(-3)));
        Assert.Equal(SeasonalEvent.Easter, SeasonalCalendar.EventFor(easter.AddDays(-2)));
        Assert.Equal(SeasonalEvent.Easter, SeasonalCalendar.EventFor(easter));
        Assert.Equal(SeasonalEvent.Easter, SeasonalCalendar.EventFor(easter.AddDays(1)));
        Assert.NotEqual(SeasonalEvent.Easter, SeasonalCalendar.EventFor(easter.AddDays(2)));
    }

    [Theory]
    [InlineData(12, 1, SeasonalEvent.Christmas)]
    [InlineData(12, 26, SeasonalEvent.Christmas)]
    [InlineData(12, 27, SeasonalEvent.None)]
    [InlineData(12, 31, SeasonalEvent.NewYear)]
    [InlineData(1, 1, SeasonalEvent.NewYear)]
    [InlineData(2, 14, SeasonalEvent.Valentines)]
    [InlineData(2, 15, SeasonalEvent.None)]
    public void DateWindowsDoNotOverlap(int month, int day, SeasonalEvent expected)
        => Assert.Equal(expected, SeasonalCalendar.EventFor(new DateTime(2026, month, day)));

    [Fact]
    public void BirthdayHasTheHighestPriority()
    {
        // Same date would otherwise be Christmas, New Year and Valentine.
        Assert.Equal(SeasonalEvent.Birthday, SeasonalCalendar.EventFor(new DateTime(2026, 12, 25), 12, 25));
        Assert.Equal(SeasonalEvent.Birthday, SeasonalCalendar.EventFor(new DateTime(2027, 1, 1), 1, 1));
        Assert.Equal(SeasonalEvent.Birthday, SeasonalCalendar.EventFor(new DateTime(2026, 2, 14), 2, 14));
        Assert.Equal(SeasonalEvent.Birthday, SeasonalCalendar.EventFor(new DateTime(2026, 11, 19), 11, 19));
    }

    [Fact]
    public void PreviewOverridesTheDateUntilSetBackToAuto()
    {
        var summer = new DateTime(2026, 7, 15);
        Assert.Equal(SeasonalEvent.None, SeasonalCalendar.EventFor(summer));
        Assert.Equal(SeasonalEvent.Easter, SeasonalCalendar.EventFor(summer, preview: "easter"));
        Assert.Equal(SeasonalEvent.Birthday, SeasonalCalendar.EventFor(summer, preview: "birthday"));
        Assert.Equal(SeasonalEvent.Christmas, SeasonalCalendar.EventFor(summer, preview: "christmas"));
        Assert.Equal(SeasonalEvent.NewYear, SeasonalCalendar.EventFor(summer, preview: "newyear"));
        Assert.Equal(SeasonalEvent.Valentines, SeasonalCalendar.EventFor(summer, preview: "valentines"));
        Assert.Equal(SeasonalEvent.None, SeasonalCalendar.EventFor(summer, preview: "auto"));
    }

    [Fact]
    public void DefaultIconSizesAreLargeEnough()
    {
        foreach (var value in new[] { SeasonalEvent.Christmas, SeasonalEvent.NewYear, SeasonalEvent.Valentines, SeasonalEvent.Easter, SeasonalEvent.Birthday })
            Assert.InRange(SeasonalAppearance.Default(value).Size, 40, 48);
    }

    [Fact]
    public void TuningOverridesOnlyTheSelectedIconAndResetFallsBack()
    {
        var settings = new AppSettings();
        settings.SeasonalTuning["christmas"] = new SeasonalIconTuning { Size = 50, OffsetX = -5, OffsetY = -12 };
        var christmas = SeasonalAppearance.Effective(settings, SeasonalEvent.Christmas);
        Assert.Equal(50, christmas.Size);
        Assert.Equal(-5, christmas.OffsetX);
        Assert.Equal(-12, christmas.OffsetY);
        Assert.Equal(SeasonalAppearance.Default(SeasonalEvent.Easter), SeasonalAppearance.Effective(settings, SeasonalEvent.Easter));
        settings.SeasonalTuning.Remove("christmas");
        Assert.Equal(SeasonalAppearance.Default(SeasonalEvent.Christmas), SeasonalAppearance.Effective(settings, SeasonalEvent.Christmas));
    }
}
