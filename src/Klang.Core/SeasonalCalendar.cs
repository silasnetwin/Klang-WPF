namespace Klang.Core;

/// <summary>The seasonal decoration shown on the recording pill.</summary>
public enum SeasonalEvent { None, Christmas, NewYear, Valentines, Easter, Birthday }

/// <summary>
/// Date rules for the seasonal pill decorations. Birthday wins over every other event,
/// New Year is checked before Christmas so the two windows never overlap.
/// </summary>
public static class SeasonalCalendar
{
    public const string Auto = "auto";

    /// <summary>
    /// Resolves the event for a date. <paramref name="preview"/> overrides the date when it
    /// is not "auto" (used by the settings preview).
    /// </summary>
    public static SeasonalEvent EventFor(DateTime date, int birthdayMonth = 0, int birthdayDay = 0, string? preview = null)
    {
        if (!string.IsNullOrWhiteSpace(preview) && !preview.Equals(Auto, StringComparison.OrdinalIgnoreCase))
        {
            return preview.Trim().ToLowerInvariant() switch
            {
                "christmas" or "weihnachten" => SeasonalEvent.Christmas,
                "newyear" or "new-year" or "silvester" => SeasonalEvent.NewYear,
                "valentines" or "valentinstag" => SeasonalEvent.Valentines,
                "easter" or "ostern" => SeasonalEvent.Easter,
                "birthday" or "geburtstag" => SeasonalEvent.Birthday,
                _ => SeasonalEvent.None
            };
        }

        var day = date.Date;
        var isBirthday = birthdayMonth is >= 1 and <= 12 && birthdayDay is >= 1 and <= 31
            && day.Month == birthdayMonth && day.Day == birthdayDay;
        if (isBirthday) return SeasonalEvent.Birthday;
        if (day.Month == 12 && day.Day == 31 || day.Month == 1 && day.Day == 1) return SeasonalEvent.NewYear;
        if (day.Month == 12 && day.Day <= 26) return SeasonalEvent.Christmas;
        if (day.Month == 2 && day.Day == 14) return SeasonalEvent.Valentines;
        var easter = EasterSunday(day.Year);
        if (day >= easter.AddDays(-2) && day <= easter.AddDays(1)) return SeasonalEvent.Easter;
        return SeasonalEvent.None;
    }

    /// <summary>Easter Sunday using the anonymous Gregorian (Gauss) algorithm.</summary>
    public static DateTime EasterSunday(int year)
    {
        var a = year % 19;
        var b = year / 100;
        var c = year % 100;
        var d = b / 4;
        var e = b % 4;
        var f = (b + 8) / 25;
        var g = (b - f + 1) / 3;
        var h = (19 * a + b - d - g + 15) % 30;
        var i = c / 4;
        var k = c % 4;
        var l = (32 + 2 * e + 2 * i - h - k) % 7;
        var m = (a + 11 * h + 22 * l) / 451;
        var month = (h + l - 7 * m + 114) / 31;
        var day = (h + l - 7 * m + 114) % 31 + 1;
        return new DateTime(year, month, day);
    }

    /// <summary>German label for the settings preview.</summary>
    public static string Label(SeasonalEvent value) => value switch
    {
        SeasonalEvent.Christmas => "Weihnachten",
        SeasonalEvent.NewYear => "Silvester",
        SeasonalEvent.Valentines => "Valentinstag",
        SeasonalEvent.Easter => "Ostern",
        SeasonalEvent.Birthday => "Geburtstag",
        _ => "Keine"
    };
}


/// <summary>User-tuned size and offset for one seasonal icon (stored in settings).</summary>
public sealed class SeasonalIconTuning
{
    public double Size { get; set; }
    public double OffsetX { get; set; }
    public double OffsetY { get; set; }
}

/// <summary>How one seasonal icon is drawn on the pill. Offsets are DIP, positive X = right, positive Y = down.</summary>
public sealed record SeasonalIconStyle(double Size, double OffsetX, double OffsetY, double Rotation = 0);

/// <summary>Per-icon defaults and the settings override lookup.</summary>
public static class SeasonalAppearance
{
    public static SeasonalIconStyle Default(SeasonalEvent value) => value switch
    {
        SeasonalEvent.Christmas => new(42, 8, -22, -8),
        SeasonalEvent.NewYear => new(46, 8, -26, 6),
        SeasonalEvent.Valentines => new(40, 8, -16),
        SeasonalEvent.Easter => new(44, 8, -23, 4),
        SeasonalEvent.Birthday => new(42, 8, -21),
        _ => new(0, 0, 0)
    };

    public static string Key(SeasonalEvent value) => value switch
    {
        SeasonalEvent.Christmas => "christmas",
        SeasonalEvent.NewYear => "newyear",
        SeasonalEvent.Valentines => "valentines",
        SeasonalEvent.Easter => "easter",
        SeasonalEvent.Birthday => "birthday",
        _ => "none"
    };

    public static SeasonalEvent? FromKey(string? key) => key?.Trim().ToLowerInvariant() switch
    {
        "christmas" => SeasonalEvent.Christmas,
        "newyear" => SeasonalEvent.NewYear,
        "valentines" => SeasonalEvent.Valentines,
        "easter" => SeasonalEvent.Easter,
        "birthday" => SeasonalEvent.Birthday,
        _ => null
    };

    public static SeasonalIconStyle Effective(AppSettings settings, SeasonalEvent value)
    {
        var fallback = Default(value);
        return settings.SeasonalTuning.TryGetValue(Key(value), out var tuning)
            ? fallback with { Size = tuning.Size, OffsetX = tuning.OffsetX, OffsetY = tuning.OffsetY }
            : fallback;
    }
}
