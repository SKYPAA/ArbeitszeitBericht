using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Tests;

public class HolidayCalculatorTests
{
    [Theory]
    [InlineData(2008, 3, 23)]
    [InlineData(2019, 4, 21)]
    [InlineData(2024, 3, 31)]
    [InlineData(2025, 4, 20)]
    [InlineData(2026, 4, 5)]
    [InlineData(2027, 3, 28)]
    [InlineData(2038, 4, 25)]
    public void EasterSunday(int year, int month, int day) =>
        Assert.Equal(new DateTime(year, month, day), HolidayCalculator.EasterSunday(year));

    [Theory]
    [InlineData(2024, 11, 20)]
    [InlineData(2025, 11, 19)]
    [InlineData(2026, 11, 18)]
    public void BussUndBettag_IsTheWednesdayBefore23November(int year, int month, int day)
    {
        Assert.Equal(new DateTime(year, month, day), HolidayCalculator.BussUndBettag(year));
        Assert.Equal(DayOfWeek.Wednesday, HolidayCalculator.BussUndBettag(year).DayOfWeek);
    }

    // The 2026 list of every region (Easter 2026-04-05): the nine holidays of all German states
    // plus the regional ones.
    private const string AllStates = "01-01,04-03,04-06,05-01,05-14,05-25,10-03,12-25,12-26";

    private static string Sorted(string commaSeparated) =>
        string.Join(",", commaSeparated.Split(',').OrderBy(x => x, StringComparer.Ordinal));

    [Theory]
    [InlineData("DE-BW", AllStates + ",01-06,06-04,11-01")]
    [InlineData("DE-BY", AllStates + ",01-06,06-04,08-15,11-01")]
    [InlineData("DE-BE", AllStates + ",03-08")]
    [InlineData("DE-BB", AllStates + ",04-05,05-24,10-31")]
    [InlineData("DE-HB", AllStates + ",10-31")]
    [InlineData("DE-HH", AllStates + ",10-31")]
    [InlineData("DE-HE", AllStates + ",04-05,05-24,06-04")]
    [InlineData("DE-MV", AllStates + ",03-08,10-31")]
    [InlineData("DE-NI", AllStates + ",10-31")]
    [InlineData("DE-NW", AllStates + ",06-04,11-01")]
    [InlineData("DE-RP", AllStates + ",06-04,11-01")]
    [InlineData("DE-SL", AllStates + ",06-04,08-15,11-01")]
    [InlineData("DE-SN", AllStates + ",10-31,11-18")]
    [InlineData("DE-ST", AllStates + ",01-06,10-31")]
    [InlineData("DE-SH", AllStates + ",10-31")]
    [InlineData("DE-TH", AllStates + ",09-20,10-31")]
    [InlineData("AT", "01-01,01-06,04-06,05-01,05-14,05-25,06-04,08-15,10-26,11-01,12-08,12-25,12-26")]
    public void Holidays2026(string region, string expected)
    {
        var dates = HolidayCalculator.GetHolidays(region, 2026)
            .Keys.OrderBy(d => d).Select(d => d.ToString("MM-dd"));

        Assert.Equal(Sorted(expected).Split(','), dates.OrderBy(x => x, StringComparer.Ordinal));
    }

    [Fact]
    public void EveryRegionIsKnown()
    {
        Assert.Equal(17, HolidayCalculator.Regions.Count);
        Assert.Equal("Österreich", HolidayCalculator.Regions[^1].Name);
        Assert.All(HolidayCalculator.Regions, r => Assert.NotEmpty(HolidayCalculator.GetHolidays(r.Code, 2026)));
        // 16 states alphabetically, then Austria
        var states = HolidayCalculator.Regions.Take(16).Select(r => r.Name).ToList();
        Assert.Equal(states.OrderBy(n => n, StringComparer.CurrentCulture), states);
    }

    [Fact]
    public void Names()
    {
        var holidays = HolidayCalculator.GetHolidays("DE-BW", 2026);

        Assert.Equal("Neujahr", holidays[new DateTime(2026, 1, 1)]);
        Assert.Equal("Karfreitag", holidays[new DateTime(2026, 4, 3)]);
        Assert.Equal("Ostermontag", holidays[new DateTime(2026, 4, 6)]);
        Assert.Equal("Tag der Arbeit", holidays[new DateTime(2026, 5, 1)]);
        Assert.Equal("Christi Himmelfahrt", holidays[new DateTime(2026, 5, 14)]);
        Assert.Equal("Pfingstmontag", holidays[new DateTime(2026, 5, 25)]);
        Assert.Equal("Fronleichnam", holidays[new DateTime(2026, 6, 4)]);
        Assert.Equal("1. Weihnachtstag", holidays[new DateTime(2026, 12, 25)]);

        var austria = HolidayCalculator.GetHolidays("AT", 2026);
        Assert.Equal("Staatsfeiertag", austria[new DateTime(2026, 5, 1)]);
        Assert.Equal("Christtag", austria[new DateTime(2026, 12, 25)]);
        Assert.Equal("Stefanitag", austria[new DateTime(2026, 12, 26)]);
    }

    [Fact]
    public void Austria_HasNoKarfreitagAndNoSundayHolidays()
    {
        var holidays = HolidayCalculator.GetHolidays("AT", 2026);

        Assert.DoesNotContain(new DateTime(2026, 4, 3), holidays.Keys);   // Karfreitag
        Assert.DoesNotContain(new DateTime(2026, 4, 5), holidays.Keys);   // Ostersonntag
        Assert.DoesNotContain(new DateTime(2026, 5, 24), holidays.Keys);  // Pfingstsonntag
        Assert.Equal(13, holidays.Count);
    }

    [Fact]
    public void EasterAndWhitSunday_AreHolidaysOnlyInBrandenburgAndHessen()
    {
        foreach (var region in HolidayCalculator.Regions.Where(r => r.Code.StartsWith("DE-")))
        {
            var holidays = HolidayCalculator.GetHolidays(region.Code, 2026);
            bool expected = region.Code is "DE-BB" or "DE-HE";
            Assert.Equal(expected, holidays.ContainsKey(new DateTime(2026, 4, 5)));
            Assert.Equal(expected, holidays.ContainsKey(new DateTime(2026, 5, 24)));
        }
    }

    [Fact]
    public void Frauentag_Berlin2019_MecklenburgVorpommern2023()
    {
        Assert.False(HolidayCalculator.GetHolidays("DE-BE", 2018).ContainsKey(new DateTime(2018, 3, 8)));
        Assert.True(HolidayCalculator.GetHolidays("DE-BE", 2019).ContainsKey(new DateTime(2019, 3, 8)));
        Assert.False(HolidayCalculator.GetHolidays("DE-MV", 2022).ContainsKey(new DateTime(2022, 3, 8)));
        Assert.True(HolidayCalculator.GetHolidays("DE-MV", 2023).ContainsKey(new DateTime(2023, 3, 8)));
        Assert.False(HolidayCalculator.GetHolidays("DE-BW", 2026).ContainsKey(new DateTime(2026, 3, 8)));
    }

    [Fact]
    public void Reformationstag_Validity()
    {
        var oct31 = (int year) => new DateTime(year, 10, 31);

        // 2017: every German state (500 years of the Reformation), not Austria
        foreach (var region in HolidayCalculator.Regions.Where(r => r.Code.StartsWith("DE-")))
        {
            Assert.True(HolidayCalculator.GetHolidays(region.Code, 2017).ContainsKey(oct31(2017)), region.Code);
        }
        Assert.False(HolidayCalculator.GetHolidays("AT", 2017).ContainsKey(oct31(2017)));

        // The northern states only from 2018 on (and 2017), the eastern ones always
        Assert.False(HolidayCalculator.GetHolidays("DE-NI", 2016).ContainsKey(oct31(2016)));
        Assert.True(HolidayCalculator.GetHolidays("DE-NI", 2018).ContainsKey(oct31(2018)));
        Assert.False(HolidayCalculator.GetHolidays("DE-BW", 2018).ContainsKey(oct31(2018)));
        Assert.True(HolidayCalculator.GetHolidays("DE-SN", 2016).ContainsKey(oct31(2016)));
    }

    [Fact]
    public void Weltkindertag_Thueringen_From2019()
    {
        Assert.False(HolidayCalculator.GetHolidays("DE-TH", 2018).ContainsKey(new DateTime(2018, 9, 20)));
        Assert.True(HolidayCalculator.GetHolidays("DE-TH", 2019).ContainsKey(new DateTime(2019, 9, 20)));
        Assert.False(HolidayCalculator.GetHolidays("DE-BE", 2019).ContainsKey(new DateTime(2019, 9, 20)));
    }

    [Fact]
    public void TagDerBefreiung_BerlinOnlyIn2020And2025()
    {
        Assert.True(HolidayCalculator.GetHolidays("DE-BE", 2020).ContainsKey(new DateTime(2020, 5, 8)));
        Assert.True(HolidayCalculator.GetHolidays("DE-BE", 2025).ContainsKey(new DateTime(2025, 5, 8)));
        Assert.False(HolidayCalculator.GetHolidays("DE-BE", 2021).ContainsKey(new DateTime(2021, 5, 8)));
        Assert.False(HolidayCalculator.GetHolidays("DE-BE", 2026).ContainsKey(new DateTime(2026, 5, 8)));
        Assert.False(HolidayCalculator.GetHolidays("DE-BB", 2020).ContainsKey(new DateTime(2020, 5, 8)));
    }

    [Fact]
    public void MariaeHimmelfahrt_InBayernOnlyWithTheAssumption()
    {
        var aug15 = new DateTime(2026, 8, 15);

        Assert.True(HolidayCalculator.GetHolidays("DE-BY", 2026, bavariaAssumption: true).ContainsKey(aug15));
        Assert.False(HolidayCalculator.GetHolidays("DE-BY", 2026, bavariaAssumption: false).ContainsKey(aug15));
        // The flag changes nothing elsewhere
        Assert.True(HolidayCalculator.GetHolidays("DE-SL", 2026, bavariaAssumption: false).ContainsKey(aug15));
        Assert.False(HolidayCalculator.GetHolidays("DE-NW", 2026, bavariaAssumption: true).ContainsKey(aug15));
    }

    [Fact]
    public void BussUndBettag_OnlyInSachsen()
    {
        Assert.True(HolidayCalculator.GetHolidays("DE-SN", 2025).ContainsKey(new DateTime(2025, 11, 19)));
        Assert.False(HolidayCalculator.GetHolidays("DE-BY", 2025).ContainsKey(new DateTime(2025, 11, 19)));
    }

    [Fact]
    public void TwoHolidaysOnTheSameDate_AreJoined()
    {
        // Easter 2008 was 23 March, so Christi Himmelfahrt fell on 1 May.
        Assert.Equal("Tag der Arbeit / Christi Himmelfahrt", HolidayCalculator.GetHolidayName("DE-NW", new DateTime(2008, 5, 1)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("DE-XX")]
    [InlineData("Bayern")]
    public void NoOrUnknownRegion_HasNoHolidays(string? region)
    {
        Assert.Empty(HolidayCalculator.GetHolidays(region, 2026));
        Assert.Null(HolidayCalculator.GetHolidayName(region, new DateTime(2026, 12, 25)));
    }

    [Fact]
    public void RegionCodes_AreCaseInsensitive()
    {
        Assert.Equal("DE-BY", HolidayCalculator.NormalizeRegion(" de-by "));
        Assert.Equal("Bayern", HolidayCalculator.GetRegionName("de-by"));
        Assert.Equal(string.Empty, HolidayCalculator.NormalizeRegion("de-xx"));
    }

    [Fact]
    public void GetHolidayName_IgnoresTheTimeOfDay() =>
        Assert.Equal("Neujahr", HolidayCalculator.GetHolidayName("AT", new DateTime(2026, 1, 1, 13, 45, 0)));
}

public class HolidayTargetHoursTests
{
    private static readonly DateTime Apr30 = new(2026, 4, 30);   // Thursday
    private static readonly DateTime May1 = new(2026, 5, 1);     // Friday, Tag der Arbeit
    private static readonly DateTime May4 = new(2026, 5, 4);     // Monday

    [Fact]
    public void Disabled_ChangesNothing()
    {
        var config = new TargetHoursConfig();

        Assert.False(config.HolidaysEnabled);
        Assert.Null(config.GetHolidayName(May1));
        Assert.Equal(8.0, config.GetTargetHoursForDate(May1));
        Assert.Empty(config.GetHolidayNames(Apr30, May4));
    }

    [Fact]
    public void Enabled_HolidayHasZeroTarget_OtherDaysKeepTheirWeekdayTarget()
    {
        var config = new TargetHoursConfig { HolidayRegion = "DE-NW", Friday = 6.0, Thursday = 7.5 };

        Assert.Equal("Tag der Arbeit", config.GetHolidayName(May1));
        Assert.Equal(0.0, config.GetTargetHoursForDate(May1));
        Assert.Equal(7.5, config.GetTargetHoursForDate(Apr30));
        Assert.Equal(6.0, config.GetTargetHoursForDay(DayOfWeek.Friday));
        Assert.Equal(new[] { May1 }, config.GetHolidayNames(Apr30, May4).Keys);
    }

    [Fact]
    public void ChangePeriod_Tag_SkipsHolidays()
    {
        var preset = new DatePreset("Tag", Apr30, Apr30);
        var config = new TargetHoursConfig { HolidayRegion = "DE-NW" };

        // Thursday -> (Friday holiday, Saturday, Sunday) -> Monday
        Assert.Equal((May4, May4), TimeHelper.ChangePeriod(preset, Apr30, 1, config));
        Assert.Equal((Apr30, Apr30), TimeHelper.ChangePeriod(preset, May4, -1, config));

        // Without holidays Friday is a normal working day
        Assert.Equal((May1, May1), TimeHelper.ChangePeriod(preset, Apr30, 1, new TargetHoursConfig()));
    }

    [Fact]
    public void Clone_KeepsTheHolidaySettings()
    {
        var clone = new TargetHoursConfig { HolidayRegion = "AT", HolidayAssumptionBavaria = false }.Clone();

        Assert.Equal("AT", clone.HolidayRegion);
        Assert.False(clone.HolidayAssumptionBavaria);
    }
}

public class HolidayDatabaseTests
{
    private static readonly DateTime Apr30 = new(2026, 4, 30);   // Thursday
    private static readonly DateTime May1 = new(2026, 5, 1);     // Friday, Tag der Arbeit (all German states)
    private static readonly DateTime May4 = new(2026, 5, 4);     // Monday

    private static PeriodSummary Summarize(TestDatabase db, DateTime from, DateTime to) =>
        DatabaseService.CalculatePeriodSummary(db.DbPath, from, to);

    private static void EnableHolidays(TestDatabase db, string region = "DE-NW") =>
        db.SetTargetHours(new TargetHoursConfig { HolidayRegion = region });

    [Fact]
    public void Config_RoundTripsRegionAndFlag()
    {
        using var db = new TestDatabase();
        Assert.Equal(string.Empty, DatabaseService.GetTargetHoursConfig(db.DbPath).HolidayRegion);
        Assert.True(DatabaseService.GetTargetHoursConfig(db.DbPath).HolidayAssumptionBavaria);

        db.SetTargetHours(new TargetHoursConfig { HolidayRegion = "DE-BY", HolidayAssumptionBavaria = false, Monday = 7.5 });

        var config = DatabaseService.GetTargetHoursConfig(db.DbPath);
        Assert.Equal("DE-BY", config.HolidayRegion);
        Assert.False(config.HolidayAssumptionBavaria);
        Assert.Equal(7.5, config.Monday);
        Assert.True(config.HolidaysEnabled);

        db.SetTargetHours(new TargetHoursConfig());
        Assert.False(DatabaseService.GetTargetHoursConfig(db.DbPath).HolidaysEnabled);
    }

    [Fact]
    public void Config_UnknownStoredRegionMeansOff()
    {
        using var db = new TestDatabase();
        db.Execute("INSERT INTO AppSettings (Key, Value) VALUES ('Holiday_Region', 'Narnia')");

        Assert.False(DatabaseService.GetTargetHoursConfig(db.DbPath).HolidaysEnabled);
    }

    [Fact]
    public void WorkOnAHoliday_CountsFullyAsOvertime()
    {
        using var db = new TestDatabase();
        EnableHolidays(db);
        db.SaveDay(Apr30, ("08:00", "ProjA"), ("16:00", "Feierabend"));
        db.SaveDay(May1, ("08:00", "ProjA"), ("12:00", "Feierabend"));

        var summary = Summarize(db, Apr30, May1);

        Assert.Equal(TimeSpan.FromHours(8), summary.RawTargetDuration);    // only Thursday has a target
        Assert.Equal(TimeSpan.FromHours(12), summary.TotalActualDuration);
        Assert.Equal(TimeSpan.FromHours(4), summary.OvertimeDelta);
        Assert.Equal(new[] { TimeSpan.Zero, TimeSpan.FromHours(4) }, summary.DayBalances.Select(d => d.Delta));
    }

    [Fact]
    public void WorkOnTheSameDay_IsNeutralWhileHolidaysAreOff()
    {
        using var db = new TestDatabase();
        db.SaveDay(Apr30, ("08:00", "ProjA"), ("16:00", "Feierabend"));
        db.SaveDay(May1, ("08:00", "ProjA"), ("12:00", "Feierabend"));

        var summary = Summarize(db, Apr30, May1);

        Assert.Equal(TimeSpan.FromHours(16), summary.RawTargetDuration);
        Assert.Equal(TimeSpan.FromHours(-4), summary.OvertimeDelta);
    }

    [Fact]
    public void ManualFeiertagOnAHoliday_IsNeutral_NotPlusEightHours()
    {
        using var db = new TestDatabase();
        // The editor/earlier versions booked "Feiertag" by hand: 8 h of absence credit on a day that
        // is now a computed holiday (target 0). The credit must not turn into +8 h.
        db.SaveDay(May1, ("08:00", "Feiertag"), ("16:00", "Feierabend"));

        var off = Summarize(db, May1, May1);
        Assert.Equal(TimeSpan.Zero, off.OvertimeDelta);
        Assert.Equal(TimeSpan.FromHours(8), off.TotalAbsenceDuration);

        EnableHolidays(db);
        var on = Summarize(db, May1, May1);
        Assert.Equal(TimeSpan.Zero, on.OvertimeDelta);
        Assert.Equal(TimeSpan.Zero, on.RawTargetDuration);
        Assert.Equal(TimeSpan.Zero, on.TotalAbsenceDuration);
    }

    [Fact]
    public void ManualFeiertagOnANonComputedDay_StillCredits()
    {
        using var db = new TestDatabase();
        EnableHolidays(db);
        // A regional holiday the calculator does not know (e.g. the Augsburger Friedensfest).
        db.SaveDay(new DateTime(2026, 8, 7), ("08:00", "Feiertag"), ("16:00", "Feierabend"));

        var summary = Summarize(db, new DateTime(2026, 8, 7), new DateTime(2026, 8, 7));

        Assert.Equal(TimeSpan.Zero, summary.OvertimeDelta);
        Assert.Equal(TimeSpan.FromHours(8), summary.TotalAbsenceDuration);
        Assert.Equal(TimeSpan.FromHours(8), summary.RawTargetDuration);
    }

    [Fact]
    public void TurningHolidaysOff_RestoresTheOldNumbersAtOnce()
    {
        using var db = new TestDatabase();
        db.SaveDay(Apr30, ("08:00", "ProjA"), ("16:00", "Feierabend"));
        db.SaveDay(May1, ("08:00", "ProjA"), ("12:00", "Feierabend"));
        var before = Summarize(db, Apr30, May1).OvertimeDelta;

        EnableHolidays(db);
        Assert.Equal(TimeSpan.FromHours(4), Summarize(db, Apr30, May1).OvertimeDelta);

        db.SetTargetHours(new TargetHoursConfig());
        Assert.Equal(before, Summarize(db, Apr30, May1).OvertimeDelta);
    }

    [Fact]
    public void DayBalances_SumUpToThePeriodTotals()
    {
        using var db = new TestDatabase();
        SampleData.BuildCharacterizationWeek(db);

        var summary = DatabaseService.CalculatePeriodSummary(db.DbPath, SampleData.Monday, SampleData.Saturday);

        Assert.Equal(6, summary.DayBalances.Count);
        Assert.Equal(summary.OvertimeDelta, summary.DayBalances.Aggregate(TimeSpan.Zero, (sum, d) => sum + d.Delta));
        Assert.Equal(summary.RawTargetDuration, summary.DayBalances.Aggregate(TimeSpan.Zero, (sum, d) => sum + d.Target));
        Assert.Equal(summary.TotalActualDuration, summary.DayBalances.Aggregate(TimeSpan.Zero, (sum, d) => sum + d.Work));
        Assert.Equal(summary.TotalAbsenceDuration, summary.DayBalances.Aggregate(TimeSpan.Zero, (sum, d) => sum + d.AbsenceCredit));

        // Per day: Mon +0:30, Tue -4:00, Wed (Urlaub) 0, Thu (Freizeitausgleich) -8:00, Fri (Feiertag) 0, Sat +2:00
        Assert.Equal(new[] { 0.5, -4.0, 0.0, -8.0, 0.0, 2.0 }, summary.DayBalances.Select(d => d.Delta.TotalHours));
        Assert.Equal(SampleData.Monday, summary.DayBalances[0].Date);
    }

    [Fact]
    public void SaveAbsenceRange_SkipsHolidays_InTargetHoursMode()
    {
        using var db = new TestDatabase();
        EnableHolidays(db);

        int days = DatabaseService.SaveAbsenceRange(db.DbPath, Apr30, May4, "Urlaub", skipWeekends: true, useTargetHours: true, customHoursPerDay: 0);

        Assert.Equal(2, days); // Thursday and Monday; Friday is a holiday, the weekend is skipped
        Assert.Empty(DatabaseService.GetEntriesForDate(db.DbPath, May1));
        Assert.NotEmpty(DatabaseService.GetEntriesForDate(db.DbPath, Apr30));
        Assert.NotEmpty(DatabaseService.GetEntriesForDate(db.DbPath, May4));
    }

    [Fact]
    public void SaveAbsenceRange_SkipsHolidays_InCustomHoursMode()
    {
        using var db = new TestDatabase();
        EnableHolidays(db);

        int days = DatabaseService.SaveAbsenceRange(db.DbPath, Apr30, May4, "Urlaub", skipWeekends: false, useTargetHours: false, customHoursPerDay: 4);

        Assert.Equal(4, days); // Thu, Sat, Sun, Mon; the holiday is skipped even in this mode
        Assert.Empty(DatabaseService.GetEntriesForDate(db.DbPath, May1));
    }

    [Fact]
    public void SaveAbsenceRange_BooksTheHolidayWhileHolidaysAreOff()
    {
        using var db = new TestDatabase();

        int days = DatabaseService.SaveAbsenceRange(db.DbPath, Apr30, May4, "Urlaub", skipWeekends: true, useTargetHours: true, customHoursPerDay: 0);

        Assert.Equal(3, days);
    }

    [Fact]
    public void DeleteAbsenceRange_StillRemovesAnOldManualFeiertag()
    {
        using var db = new TestDatabase();
        db.SaveDay(May1, ("08:00", "Feiertag"), ("16:00", "Feierabend"));
        EnableHolidays(db);

        Assert.Equal(1, DatabaseService.DeleteAbsenceRange(db.DbPath, May1, May1, skipWeekends: true));
        Assert.Empty(DatabaseService.GetEntriesForDate(db.DbPath, May1));
    }

    [Fact]
    public void MonthDetails_HolidayWithEntriesHasZeroTarget_AndDaysWithoutEntriesAreNotCreated()
    {
        using var db = new TestDatabase();
        EnableHolidays(db);
        db.SaveDay(May1, ("08:00", "ProjA"), ("10:00", "Feierabend"));

        var details = DatabaseService.LoadMonthDayDetails(db.DbPath, May1);

        Assert.Equal(0.0, details[May1].TargetHours);
        Assert.Equal(TimeSpan.FromHours(2), details[May1].Duration);
        // The Christi-Himmelfahrt holiday of the month has no entries and therefore no DayDetails
        // (they feed the DatePicker heatmaps); the host passes the names separately.
        Assert.False(details.ContainsKey(new DateTime(2026, 5, 14)));
    }
}
