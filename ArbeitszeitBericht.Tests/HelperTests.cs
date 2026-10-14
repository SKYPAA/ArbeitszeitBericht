using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;

namespace ArbeitszeitBericht.Tests;

public class ChangePeriodTests
{
    private static DatePreset Preset(string name) => new(name, DateTime.Today, DateTime.Today);

    private static readonly DateTime Friday = new(2026, 3, 6);
    private static readonly DateTime Monday = new(2026, 3, 9);

    [Fact]
    public void Tag_WithoutConfig_StepsOneCalendarDay()
    {
        Assert.Equal((new DateTime(2026, 3, 7), new DateTime(2026, 3, 7)), TimeHelper.ChangePeriod(Preset("Tag"), Friday, 1));
        Assert.Equal((new DateTime(2026, 3, 5), new DateTime(2026, 3, 5)), TimeHelper.ChangePeriod(Preset("Tag"), Friday, -1));
    }

    [Fact]
    public void Tag_WithConfig_SkipsDaysWithoutTarget()
    {
        var config = new TargetHoursConfig(); // Sat/Sun = 0

        Assert.Equal((Monday, Monday), TimeHelper.ChangePeriod(Preset("Tag"), Friday, 1, config));
        Assert.Equal((Friday, Friday), TimeHelper.ChangePeriod(Preset("Tag"), Monday, -1, config));
    }

    [Fact]
    public void Tag_WithConfig_StopsAfterTwoWeeksWhenNoDayHasATarget()
    {
        var config = new TargetHoursConfig
        {
            Monday = 0, Tuesday = 0, Wednesday = 0, Thursday = 0, Friday = 0, Saturday = 0, Sunday = 0
        };

        var (from, to) = TimeHelper.ChangePeriod(Preset("Tag"), Friday, 1, config);

        Assert.Equal(Friday.AddDays(14), from);
        Assert.Equal(from, to);
    }

    [Fact]
    public void Tag_AnyNonPositiveDirectionStepsBackwards()
    {
        Assert.Equal(new DateTime(2026, 3, 5), TimeHelper.ChangePeriod(Preset("Tag"), Friday, 0).FromDate);
    }

    [Fact]
    public void Woche_MovesBySevenDays()
    {
        var monday = new DateTime(2026, 3, 2);

        Assert.Equal((monday.AddDays(7), monday.AddDays(13)), TimeHelper.ChangePeriod(Preset("Woche"), monday, 1));
        Assert.Equal((monday.AddDays(-7), monday.AddDays(-1)), TimeHelper.ChangePeriod(Preset("Woche"), monday, -1));
    }

    [Theory]
    [InlineData(2026, 3, 15, 1, 2026, 4, 1, 2026, 4, 30)]
    [InlineData(2026, 3, 15, -1, 2026, 2, 1, 2026, 2, 28)]
    [InlineData(2028, 1, 31, 1, 2028, 2, 1, 2028, 2, 29)]   // leap year
    [InlineData(2026, 1, 10, -1, 2025, 12, 1, 2025, 12, 31)] // across the year boundary
    [InlineData(2026, 12, 31, 1, 2027, 1, 1, 2027, 1, 31)]
    public void Monat_ReturnsTheWholeNeighborMonth(int y, int m, int d, int dir, int fy, int fm, int fd, int ty, int tm, int td) =>
        Assert.Equal((new DateTime(fy, fm, fd), new DateTime(ty, tm, td)),
                     TimeHelper.ChangePeriod(Preset("Monat"), new DateTime(y, m, d), dir));

    [Theory]
    [InlineData(2026, 3, 20, 1, 2026, 4, 20, 2026, 5, 19)]
    [InlineData(2026, 3, 20, -1, 2026, 2, 20, 2026, 3, 19)]
    [InlineData(2026, 3, 25, 1, 2026, 4, 20, 2026, 5, 19)]  // always anchored on the 20th of the given month
    [InlineData(2026, 12, 20, 1, 2027, 1, 20, 2027, 2, 19)]
    public void EEvoMonat_RunsFromThe20thTo19thOfTheNextMonth(int y, int m, int d, int dir, int fy, int fm, int fd, int ty, int tm, int td) =>
        Assert.Equal((new DateTime(fy, fm, fd), new DateTime(ty, tm, td)),
                     TimeHelper.ChangePeriod(Preset("eEvo Monat"), new DateTime(y, m, d), dir));

    [Theory]
    [InlineData(2026, 6, 1, 1, 2027)]
    [InlineData(2026, 6, 1, -1, 2025)]
    [InlineData(2026, 1, 1, 0, 2026)]
    public void Jahr_ReturnsTheWholeYear(int y, int m, int d, int dir, int expectedYear) =>
        Assert.Equal((new DateTime(expectedYear, 1, 1), new DateTime(expectedYear, 12, 31)),
                     TimeHelper.ChangePeriod(Preset("Jahr"), new DateTime(y, m, d), dir));

    [Theory]
    [InlineData("Alle bis heute")]
    [InlineData("Unbekannt")]
    public void OtherPresets_AreRejected(string name) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => TimeHelper.ChangePeriod(Preset(name), Friday, 1));

    [Fact]
    public void NoPreset_IsRejected() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => TimeHelper.ChangePeriod(null, Friday, 1));

    [Theory]
    [InlineData(0, "00:00")]
    [InlineData(8.5, "08:30")]
    [InlineData(-9.5, "-09:30")]
    [InlineData(100.25, "100:15")]
    [InlineData(-0.25, "-00:15")]
    public void FormatTimeSpan(double hours, string expected) =>
        Assert.Equal(expected, TimeHelper.FormatTimeSpan(TimeSpan.FromHours(hours)));
}

public class TimeEntryParsingTests
{
    [Theory]
    [InlineData("8", 8, 0)]
    [InlineData("08", 8, 0)]
    [InlineData("17", 17, 0)]
    [InlineData("0", 0, 0)]
    [InlineData("830", 8, 30)]
    [InlineData("1345", 13, 45)]
    [InlineData("0800", 8, 0)]
    [InlineData("2359", 23, 59)]
    [InlineData("8:30", 8, 30)]
    [InlineData("13:45", 13, 45)]
    [InlineData("08 30", 8, 30)]
    [InlineData("  9  ", 9, 0)]
    public void TryParseTime_AcceptsTheEditorFormats(string input, int hours, int minutes)
    {
        Assert.True(TimeEntryItem.TryParseTime(input, out var result));
        Assert.Equal(new TimeSpan(hours, minutes, 0), result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("24")]
    [InlineData("2400")]
    [InlineData("860")]
    [InlineData("0860")]
    [InlineData("abc")]
    [InlineData("-5")]
    [InlineData("12345")]
    [InlineData("08:30:15")]
    public void TryParseTime_RejectsEverythingElse(string input)
    {
        Assert.False(TimeEntryItem.TryParseTime(input, out _));
    }

    [Fact]
    public void FormattedTime_NormalizesOrKeepsTheTextAsTyped()
    {
        Assert.Equal("08:30", new TimeEntryItem { Time = "830" }.FormattedTime);
        Assert.Equal("17:00", new TimeEntryItem { Time = "17" }.FormattedTime);
        Assert.Equal("xx", new TimeEntryItem { Time = "xx" }.FormattedTime);
    }

    [Theory]
    [InlineData("Pause", true, false, false)]
    [InlineData("pause", true, false, false)]
    [InlineData("Feierabend", false, true, false)]
    [InlineData("ProjA", false, false, true)]
    [InlineData("", false, false, false)]
    public void ProjectKind(string project, bool pause, bool feierabend, bool normal)
    {
        var item = new TimeEntryItem { Project = project };

        Assert.Equal(pause, item.IsPause);
        Assert.Equal(feierabend, item.IsFeierabend);
        Assert.Equal(normal, item.IsNormalProject);
    }
}

public class ArbZgHelperTests
{
    private static ArbZgWarning Check(double workHours, double breakMinutes) =>
        ArbZgHelper.CheckRules(TimeSpan.FromHours(workHours), TimeSpan.FromMinutes(breakMinutes));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, 0)]
    [InlineData(6, 0)]       // exactly 6 h needs no break
    [InlineData(6.01, 30)]
    [InlineData(9, 30)]      // exactly 9 h: 30 min are enough
    [InlineData(9.01, 45)]
    [InlineData(10, 45)]     // exactly 10 h is still allowed
    public void NoWarning(double workHours, double breakMinutes)
    {
        var result = Check(workHours, breakMinutes);

        Assert.False(result.HasWarning);
        Assert.Null(result.Message);
        Assert.False(result.IsSevere);
    }

    [Fact]
    public void OverSixHours_NeedsThirtyMinutes()
    {
        var result = Check(6.5, 29);

        Assert.True(result.HasWarning);
        Assert.False(result.IsSevere);
        Assert.Contains("§4", result.Message);
        Assert.Contains("fehlend: 1 Min.", result.Message);
    }

    [Fact]
    public void OverNineHours_NeedsFortyFiveMinutes()
    {
        var result = Check(9.5, 30);

        Assert.True(result.HasWarning);
        Assert.False(result.IsSevere);
        Assert.Contains("fehlend: 15 Min.", result.Message);
    }

    [Fact]
    public void OverTenHours_IsSevere_RegardlessOfBreaks()
    {
        var result = Check(10.01, 120);

        Assert.True(result.HasWarning);
        Assert.True(result.IsSevere);
        Assert.Contains("§3", result.Message);
    }
}

public class MigrationTests
{
    [Fact]
    public void FreshDatabase_EndsAtSchemaV6_WithBothIndexes()
    {
        using var db = new TestDatabase();

        Assert.Equal(6L, db.Scalar("PRAGMA user_version"));
        Assert.Equal(1L, db.Scalar("SELECT COUNT(*) FROM sqlite_master WHERE type = 'index' AND name = 'IX_TimeEntries_EntryDate_StartTime'"));
        Assert.Equal(1L, db.Scalar("SELECT COUNT(*) FROM sqlite_master WHERE type = 'index' AND name = 'IX_TimeEntries_ProjectId'"));
    }

    [Fact]
    public void FreshDatabase_HasAllTables()
    {
        using var db = new TestDatabase();

        foreach (var table in new[] { "Projects", "TimeEntries", "AppSettings", "KeystrokeActivity" })
        {
            Assert.Equal(1L, db.Scalar($"SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = '{table}'"));
        }
    }

    [Fact]
    public void LegacyV0Database_IsMigratedAndKeepsItsData()
    {
        using var db = new TestDatabase(initialize: false);
        // v0: the project name is a text column of TimeEntries, no Projects table, user_version 0.
        db.Execute(@"
            CREATE TABLE TimeEntries (
                Id            INTEGER PRIMARY KEY AUTOINCREMENT,
                EntryDate     TEXT NOT NULL,
                StartTime     TEXT NOT NULL,
                EndTime       TEXT NOT NULL,
                DurationTicks INTEGER NOT NULL,
                ProjectName   TEXT
            );
            INSERT INTO TimeEntries (EntryDate, StartTime, EndTime, DurationTicks, ProjectName)
                VALUES ('2026-03-02', '08:00:00', '12:00:00', 144000000000, 'ProjA');
            INSERT INTO TimeEntries (EntryDate, StartTime, EndTime, DurationTicks, ProjectName)
                VALUES ('2026-03-02', '12:00:00', '12:00:00', 0, 'Feierabend');");

        Services.DatabaseService.InitializeDatabase(db.DbPath);

        Assert.Equal(6L, db.Scalar("PRAGMA user_version"));
        var rows = Services.DatabaseService.GetEntriesForDate(db.DbPath, new DateTime(2026, 3, 2));
        Assert.Equal(new[] { ("08:00", "ProjA"), ("12:00", "Feierabend") }, rows.Select(r => (r.Time, r.Project)));
    }

    [Fact]
    public void InitializingTwice_ChangesNothing()
    {
        using var db = new TestDatabase();
        db.SaveDay(new DateTime(2026, 3, 2), ("08:00", "ProjA"), ("12:00", "Feierabend"));

        Services.DatabaseService.ResetDatabaseInitialization(db.DbPath);
        Services.DatabaseService.InitializeDatabase(db.DbPath);

        Assert.Equal(6L, db.Scalar("PRAGMA user_version"));
        Assert.Equal(2L, db.Scalar("SELECT COUNT(*) FROM TimeEntries"));
    }
}
