using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Tests;

public class VacationCalculatorTests
{
    private static readonly TimeSpan FullDay = TimeSpan.FromHours(8);

    /// <summary>n consecutive working days (Mon-Fri) starting at the given Monday, each with the given vacation duration.</summary>
    private static Dictionary<DateTime, TimeSpan> Weekdays(DateTime monday, int count, TimeSpan duration, Dictionary<DateTime, TimeSpan>? into = null)
    {
        var map = into ?? new Dictionary<DateTime, TimeSpan>();
        DateTime date = monday;
        while (count > 0)
        {
            if (date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            {
                map[date] = duration;
                count--;
            }
            date = date.AddDays(1);
        }
        return map;
    }

    private static TargetHoursConfig Config(double days = 30, int startYear = 2024, double carryOver = 0) =>
        new() { VacationDaysPerYear = days, VacationStartYear = startYear, VacationCarryOverDays = carryOver };

    [Theory]
    [InlineData(8, 8, 1.0)]
    [InlineData(4, 8, 0.5)]
    [InlineData(10, 8, 1.0)]    // clamped to a whole day
    [InlineData(3, 8, 0.5)]     // 0.375 -> nearest half day
    [InlineData(2, 8, 0.5)]     // 0.25 rounds away from zero
    [InlineData(1, 8, 0.0)]     // 0.125 -> 0
    [InlineData(6, 8, 1.0)]     // 0.75 -> 1
    [InlineData(8, 0, 0.0)]     // a day without target is no vacation day
    [InlineData(0, 8, 0.0)]
    [InlineData(4, 4, 1.0)]     // a 4 h day fully taken is a whole day
    public void DayShare(double vacationHours, double targetHours, double expected) =>
        Assert.Equal(expected, VacationCalculator.DayShare(TimeSpan.FromHours(vacationHours), targetHours));

    [Fact]
    public void NotConfigured_HasNoBalance()
    {
        var balance = VacationCalculator.Calculate(new TargetHoursConfig(), new Dictionary<DateTime, TimeSpan>(), 2026, new DateTime(2026, 6, 10));

        Assert.False(balance.IsConfigured);
        Assert.False(balance.IsTracked);
    }

    [Fact]
    public void HalfDays_AreCounted()
    {
        var vacation = new Dictionary<DateTime, TimeSpan>
        {
            [new DateTime(2026, 3, 2)] = FullDay,
            [new DateTime(2026, 3, 3)] = TimeSpan.FromHours(4),   // half a day
            [new DateTime(2026, 3, 4)] = TimeSpan.FromHours(4),
        };

        var balance = VacationCalculator.Calculate(Config(startYear: 2026), vacation, 2026, new DateTime(2026, 12, 31));

        Assert.Equal(2.0, balance.Taken);
        Assert.Equal(0.0, balance.Planned);
        Assert.Equal(28.0, balance.Remaining);
    }

    [Fact]
    public void WeekendsAndHolidays_DoNotCount()
    {
        var config = Config(startYear: 2026);
        config.HolidayRegion = "DE-NW";
        var vacation = new Dictionary<DateTime, TimeSpan>
        {
            [new DateTime(2026, 4, 30)] = FullDay,   // Thursday: counts
            [new DateTime(2026, 5, 1)] = FullDay,    // Tag der Arbeit: holiday, target 0
            [new DateTime(2026, 5, 2)] = FullDay,    // Saturday: target 0
            [new DateTime(2026, 5, 3)] = FullDay,    // Sunday: target 0
            [new DateTime(2026, 5, 4)] = FullDay,    // Monday: counts
        };

        var balance = VacationCalculator.Calculate(config, vacation, 2026, new DateTime(2026, 12, 31));

        Assert.Equal(2.0, balance.Taken);
    }

    [Fact]
    public void WeekendIsAVacationDay_WhenItHasTargetHours()
    {
        var config = Config(startYear: 2026);
        config.Saturday = 8.0;

        var balance = VacationCalculator.Calculate(config, new Dictionary<DateTime, TimeSpan> { [new DateTime(2026, 5, 2)] = FullDay }, 2026, new DateTime(2026, 12, 31));

        Assert.Equal(1.0, balance.Taken);
    }

    [Fact]
    public void ShareIsRelativeToTheTargetOfThatWeekday()
    {
        var config = Config(startYear: 2026);
        config.Friday = 4.0;

        // 4 h of vacation on a 4 h Friday is a whole day; on a Thursday (8 h) it is half a day.
        var vacation = new Dictionary<DateTime, TimeSpan>
        {
            [new DateTime(2026, 3, 5)] = TimeSpan.FromHours(4),   // Thursday
            [new DateTime(2026, 3, 6)] = TimeSpan.FromHours(4),   // Friday
        };

        Assert.Equal(1.5, VacationCalculator.Calculate(config, vacation, 2026, new DateTime(2026, 12, 31)).Taken);
    }

    [Fact]
    public void TakenAndPlanned_AreSplitByToday()
    {
        var vacation = new Dictionary<DateTime, TimeSpan>
        {
            [new DateTime(2026, 6, 9)] = FullDay,
            [new DateTime(2026, 6, 10)] = FullDay,   // today counts as taken
            [new DateTime(2026, 6, 11)] = FullDay,
            [new DateTime(2026, 6, 12)] = FullDay,
        };

        var balance = VacationCalculator.Calculate(Config(startYear: 2026), vacation, 2026, new DateTime(2026, 6, 10, 15, 30, 0));

        Assert.Equal(2.0, balance.Taken);
        Assert.Equal(2.0, balance.Planned);
        Assert.Equal(26.0, balance.Remaining);
    }

    [Fact]
    public void CarryOver_ChainsAcrossYears_AndOverridesApply()
    {
        var config = Config(days: 30, startYear: 2024, carryOver: 5);
        config.VacationDaysByYear[2026] = 25;   // part-time year
        var vacation = new Dictionary<DateTime, TimeSpan>();
        Weekdays(new DateTime(2024, 3, 4), 10, FullDay, vacation);     // 2024: 10 days
        Weekdays(new DateTime(2025, 3, 3), 20, FullDay, vacation);     // 2025: 20 days
        Weekdays(new DateTime(2026, 3, 2), 3, FullDay, vacation);      // 2026: 3 taken ...
        Weekdays(new DateTime(2026, 9, 7), 2, FullDay, vacation);      // ... and 2 planned
        var today = new DateTime(2026, 6, 15);

        var y2024 = VacationCalculator.Calculate(config, vacation, 2024, today);
        Assert.Equal((30.0, 5.0, 10.0, 0.0, 25.0), (y2024.Entitlement, y2024.CarryOver, y2024.Taken, y2024.Planned, y2024.Remaining));

        var y2025 = VacationCalculator.Calculate(config, vacation, 2025, today);
        Assert.Equal((30.0, 25.0, 20.0, 0.0, 35.0), (y2025.Entitlement, y2025.CarryOver, y2025.Taken, y2025.Planned, y2025.Remaining));

        var y2026 = VacationCalculator.Calculate(config, vacation, 2026, today);
        Assert.Equal((25.0, 35.0, 3.0, 2.0, 55.0), (y2026.Entitlement, y2026.CarryOver, y2026.Taken, y2026.Planned, y2026.Remaining));

        // A year without an override uses the default again
        Assert.Equal(30.0, VacationCalculator.Calculate(config, vacation, 2027, today).Entitlement);
        Assert.Equal(55.0, VacationCalculator.Calculate(config, vacation, 2027, today).CarryOver);
    }

    [Fact]
    public void RemainingMayGoNegative()
    {
        var vacation = Weekdays(new DateTime(2026, 3, 2), 12, FullDay);

        var balance = VacationCalculator.Calculate(Config(days: 10, startYear: 2026), vacation, 2026, new DateTime(2026, 12, 31));

        Assert.Equal(-2.0, balance.Remaining);
    }

    [Fact]
    public void YearBeforeTheStartYear_IsNotTracked()
    {
        var balance = VacationCalculator.Calculate(Config(startYear: 2026), new Dictionary<DateTime, TimeSpan>(), 2025, new DateTime(2026, 6, 10));

        Assert.True(balance.IsConfigured);
        Assert.False(balance.IsTracked);
    }

    [Fact]
    public void WithoutAStartYear_OnlyTheRequestedYearIsTracked()
    {
        var config = Config(days: 30, startYear: 0, carryOver: 4);
        var vacation = Weekdays(new DateTime(2025, 3, 3), 5, FullDay);   // an earlier year is ignored

        var balance = VacationCalculator.Calculate(config, vacation, 2026, new DateTime(2026, 6, 10));

        Assert.Equal(4.0, balance.CarryOver);
        Assert.Equal(34.0, balance.Remaining);
    }

    [Fact]
    public void Clone_CopiesTheOverridesInsteadOfSharingThem()
    {
        var original = Config();
        original.VacationDaysByYear[2026] = 20;

        var clone = original.Clone();
        clone.VacationDaysByYear[2026] = 99;
        clone.VacationDaysByYear[2027] = 10;

        Assert.Equal(20.0, original.VacationDaysByYear[2026]);
        Assert.False(original.VacationDaysByYear.ContainsKey(2027));
        Assert.Equal(20.0, original.GetVacationEntitlement(2026));
        Assert.Equal(30.0, original.GetVacationEntitlement(2027));
    }
}

public class VacationDatabaseTests
{
    private static readonly DateTime Today = new(2026, 6, 10);

    [Fact]
    public void Config_RoundTrips_AndRemovedOverridesDisappear()
    {
        using var db = new TestDatabase();
        var config = new TargetHoursConfig { VacationDaysPerYear = 28.5, VacationStartYear = 2025, VacationCarryOverDays = 3.5 };
        config.VacationDaysByYear[2026] = 20;
        config.VacationDaysByYear[2027] = 15.5;
        db.SetTargetHours(config);

        var read = DatabaseService.GetTargetHoursConfig(db.DbPath);
        Assert.Equal(28.5, read.VacationDaysPerYear);
        Assert.Equal(2025, read.VacationStartYear);
        Assert.Equal(3.5, read.VacationCarryOverDays);
        Assert.Equal(new Dictionary<int, double> { [2026] = 20, [2027] = 15.5 }, read.VacationDaysByYear);

        config.VacationDaysByYear.Remove(2027);
        db.SetTargetHours(config);

        Assert.Equal(new Dictionary<int, double> { [2026] = 20 }, DatabaseService.GetTargetHoursConfig(db.DbPath).VacationDaysByYear);
        Assert.Equal(0L, db.Scalar("SELECT COUNT(*) FROM AppSettings WHERE Key = 'Vacation_Year_2027'"));
    }

    [Fact]
    public void Config_DefaultsMeanNotSetUp()
    {
        using var db = new TestDatabase();

        var config = DatabaseService.GetTargetHoursConfig(db.DbPath);

        Assert.False(config.VacationConfigured);
        Assert.Equal(0, config.VacationStartYear);
        Assert.Empty(config.VacationDaysByYear);
    }

    [Fact]
    public void CachedConfig_IsNotSharedWithItsCallers()
    {
        using var db = new TestDatabase();
        var config = new TargetHoursConfig { VacationDaysPerYear = 30 };
        config.VacationDaysByYear[2026] = 20;
        db.SetTargetHours(config);

        var first = DatabaseService.GetTargetHoursConfig(db.DbPath);
        first.VacationDaysByYear[2026] = 1;
        first.VacationDaysByYear[2030] = 2;

        var second = DatabaseService.GetTargetHoursConfig(db.DbPath);
        Assert.Equal(new Dictionary<int, double> { [2026] = 20 }, second.VacationDaysByYear);
    }

    [Fact]
    public void Durations_SumPerDay_CaseInsensitive_WithoutTheCapRow()
    {
        using var db = new TestDatabase();
        db.SaveDay(new DateTime(2026, 3, 2), ("08:00", "Urlaub"), ("12:00", "ProjA"), ("16:00", "Feierabend"));
        db.SaveDay(new DateTime(2026, 3, 3), ("08:00", "urlaub"), ("10:00", "Pause"), ("10:30", "URLAUB"), ("12:30", "Feierabend"));
        DatabaseService.SaveAbsenceRange(db.DbPath, new DateTime(2026, 3, 4), new DateTime(2026, 3, 4), "Krankheit", true, true, 0);

        var durations = DatabaseService.GetVacationDurations(db.DbPath, new DateTime(2026, 3, 1), new DateTime(2026, 3, 31));

        Assert.Equal(2, durations.Count);
        Assert.Equal(TimeSpan.FromHours(4), durations[new DateTime(2026, 3, 2)]);
        Assert.Equal(TimeSpan.FromHours(4), durations[new DateTime(2026, 3, 3)]);
    }

    [Fact]
    public void Balance_FromBookedAbsences()
    {
        using var db = new TestDatabase();
        db.SetTargetHours(new TargetHoursConfig { VacationDaysPerYear = 30, VacationStartYear = 2026, VacationCarryOverDays = 2 });

        // Mon-Fri 8 h (taken), then Mon-Wed (planned), a half day, and a Freizeitausgleich week that must not count
        DatabaseService.SaveAbsenceRange(db.DbPath, new DateTime(2026, 6, 1), new DateTime(2026, 6, 5), "Urlaub", true, true, 0);
        DatabaseService.SaveAbsenceRange(db.DbPath, new DateTime(2026, 8, 3), new DateTime(2026, 8, 5), "Urlaub", true, true, 0);
        DatabaseService.SaveAbsenceRange(db.DbPath, new DateTime(2026, 9, 7), new DateTime(2026, 9, 7), "Urlaub", true, false, 4);
        DatabaseService.SaveAbsenceRange(db.DbPath, new DateTime(2026, 10, 5), new DateTime(2026, 10, 9), "Freizeitausgleich", true, true, 0);

        var balance = DatabaseService.GetVacationBalance(db.DbPath, 2026, Today);

        Assert.True(balance.IsTracked);
        Assert.Equal(30.0, balance.Entitlement);
        Assert.Equal(2.0, balance.CarryOver);
        Assert.Equal(5.0, balance.Taken);
        Assert.Equal(3.5, balance.Planned);
        Assert.Equal(23.5, balance.Remaining);
    }

    [Fact]
    public void Balance_ChainsIntoTheNextYear()
    {
        using var db = new TestDatabase();
        db.SetTargetHours(new TargetHoursConfig { VacationDaysPerYear = 30, VacationStartYear = 2025 });
        DatabaseService.SaveAbsenceRange(db.DbPath, new DateTime(2025, 7, 7), new DateTime(2025, 7, 18), "Urlaub", true, true, 0);   // 10 days

        var y2026 = DatabaseService.GetVacationBalance(db.DbPath, 2026, Today);

        Assert.Equal(20.0, y2026.CarryOver);
        Assert.Equal(50.0, y2026.Remaining);
    }

    [Fact]
    public void Balance_NotConfigured_DoesNotTouchTheData()
    {
        using var db = new TestDatabase();
        DatabaseService.SaveAbsenceRange(db.DbPath, new DateTime(2026, 6, 1), new DateTime(2026, 6, 5), "Urlaub", true, true, 0);

        var balance = DatabaseService.GetVacationBalance(db.DbPath, 2026, Today);

        Assert.False(balance.IsConfigured);
    }

    [Fact]
    public void Balance_HolidayInsideAnOldBooking_IsNotCounted()
    {
        using var db = new TestDatabase();
        // Booked before holidays were switched on: Urlaub on Fri 1 May and Mon 4 May.
        DatabaseService.SaveAbsenceRange(db.DbPath, new DateTime(2026, 5, 1), new DateTime(2026, 5, 4), "Urlaub", true, true, 0);
        db.SetTargetHours(new TargetHoursConfig { VacationDaysPerYear = 30, VacationStartYear = 2026, HolidayRegion = "DE-NW" });

        var balance = DatabaseService.GetVacationBalance(db.DbPath, 2026, Today);

        Assert.Equal(1.0, balance.Taken);
    }
}
