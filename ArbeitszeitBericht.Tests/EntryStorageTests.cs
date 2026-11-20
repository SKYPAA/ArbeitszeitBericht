using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Tests;

public class EntryStorageTests
{
    private static readonly DateTime Day = new(2026, 3, 2);

    private static List<(string Time, string Project)> Read(TestDatabase db, DateTime date) =>
        DatabaseService.GetEntriesForDate(db.DbPath, date).Select(e => (e.Time, e.Project)).ToList();

    [Fact]
    public void SaveThenGet_RoundTripsTheRows()
    {
        using var db = new TestDatabase();
        var rows = new[]
        {
            ("08:00", "ProjA"), ("12:00", "Pause"), ("12:30", "ProjB"), ("17:00", "Feierabend")
        };

        db.SaveDay(Day, rows);

        Assert.Equal(rows, Read(db, Day));
    }

    [Fact]
    public void Save_StoresTheLastRowAsAZeroLengthCap()
    {
        using var db = new TestDatabase();

        db.SaveDay(Day, ("08:00", "ProjA"), ("12:00", "Feierabend"));

        Assert.Equal(2L, db.Scalar("SELECT COUNT(*) FROM TimeEntries"));
        Assert.Equal(1L, db.Scalar("SELECT COUNT(*) FROM TimeEntries WHERE DurationTicks = 0 AND StartTime = EndTime"));
        Assert.Equal(TimeSpan.FromHours(4).Ticks, db.Scalar("SELECT MAX(DurationTicks) FROM TimeEntries"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Save_LastRowWithoutProject_DoesNotCreateAnEmptyProject(string blank)
    {
        using var db = new TestDatabase();

        db.SaveDay(Day, ("08:00", "ProjA"), ("12:00", blank));

        Assert.Equal(0L, db.Scalar("SELECT COUNT(*) FROM Projects WHERE TRIM(Name) = ''"));
        Assert.Equal(TimeSpan.FromHours(4).Ticks, db.Scalar("SELECT MAX(DurationTicks) FROM TimeEntries"));
    }

    [Fact]
    public void Save_ReplacesThePreviousEntriesOfThatDayOnly()
    {
        using var db = new TestDatabase();
        var other = Day.AddDays(1);
        db.SaveDay(Day, ("08:00", "ProjA"), ("12:00", "Feierabend"));
        db.SaveDay(other, ("09:00", "ProjC"), ("10:00", "Feierabend"));

        db.SaveDay(Day, ("07:00", "ProjB"), ("09:30", "Feierabend"));

        Assert.Equal(new[] { ("07:00", "ProjB"), ("09:30", "Feierabend") }, Read(db, Day));
        Assert.Equal(new[] { ("09:00", "ProjC"), ("10:00", "Feierabend") }, Read(db, other));
    }

    [Fact]
    public void Save_WithNoRows_ClearsTheDay()
    {
        using var db = new TestDatabase();
        db.SaveDay(Day, ("08:00", "ProjA"), ("12:00", "Feierabend"));

        db.SaveDay(Day);

        Assert.Empty(Read(db, Day));
    }

    [Fact]
    public void Save_SkipsRowsWithoutAUsableTime()
    {
        using var db = new TestDatabase();

        db.SaveDay(Day, ("08:00", "ProjA"), ("", "Pause"), ("12", "Pause"), ("12:00", "Feierabend"));

        Assert.Equal(new[] { ("08:00", "ProjA"), ("12:00", "Feierabend") }, Read(db, Day));
    }

    [Fact]
    public void Get_AppendsFeierabendToLegacyRowsWithoutACap()
    {
        using var db = new TestDatabase();
        db.SaveDay(Day, ("08:00", "ProjA"), ("12:00", "Feierabend"));
        // A legacy day: the last row has a duration and no zero-length cap behind it.
        db.Execute("DELETE FROM TimeEntries WHERE DurationTicks = 0");

        Assert.Equal(new[] { ("08:00", "ProjA"), ("12:00", "Feierabend") }, Read(db, Day));
    }

    [Fact]
    public void Get_ForADayWithoutEntries_IsEmpty()
    {
        using var db = new TestDatabase();

        Assert.Empty(Read(db, Day));
    }

    [Fact]
    public void ProjectNamesAreCreatedOncePerName()
    {
        using var db = new TestDatabase();

        db.SaveDay(Day, ("08:00", "ProjA"), ("09:00", "ProjB"), ("10:00", "ProjA"), ("11:00", "Feierabend"));
        db.SaveDay(Day.AddDays(1), ("08:00", "ProjA"), ("09:00", "Feierabend"));

        var names = DatabaseService.GetAllProjects(db.DbPath).Select(p => p.Name).ToList();
        Assert.Equal(new[] { "Feierabend", "ProjA", "ProjB" }, names);
    }

    [Fact]
    public void UniqueProjects_ContainTheDefaultsAndTheUsedNames()
    {
        using var db = new TestDatabase();
        db.SaveDay(Day, ("08:00", "ProjA"), ("12:00", "Feierabend"));

        var names = DatabaseService.GetUniqueProjects(db.DbPath);

        Assert.Contains("ProjA", names);
        Assert.Contains("Urlaub", names);
        Assert.Contains("Pause", names);
        Assert.Contains("Feierabend", names);
    }

    [Fact]
    public void EarliestEntryDate_IsTheMinimum()
    {
        using var db = new TestDatabase();
        Assert.Null(DatabaseService.GetEarliestEntryDate(db.DbPath));

        db.SaveDay(Day.AddDays(5), ("08:00", "ProjA"), ("09:00", "Feierabend"));
        db.SaveDay(Day, ("08:00", "ProjA"), ("09:00", "Feierabend"));

        Assert.Equal(Day, DatabaseService.GetEarliestEntryDate(db.DbPath));
    }

    [Fact]
    public void MonthDetails_SumWorkWithoutBreaksAndFlagTheAbsence()
    {
        using var db = new TestDatabase();
        db.SaveDay(SampleData.Monday, ("08:00", "ProjA"), ("12:00", "Pause"), ("12:30", "ProjB"), ("17:00", "Feierabend"));
        DatabaseService.SaveAbsenceRange(db.DbPath, SampleData.Wednesday, SampleData.Wednesday, "Urlaub", true, true, 0);

        var details = DatabaseService.LoadMonthDayDetails(db.DbPath, SampleData.Monday);

        Assert.Equal(TimeSpan.FromHours(8.5), details[SampleData.Monday].Duration);   // break not counted
        Assert.Equal(string.Empty, details[SampleData.Monday].PrimaryAbsence);
        Assert.Equal(8.0, details[SampleData.Monday].TargetHours);
        Assert.Equal("Urlaub", details[SampleData.Wednesday].PrimaryAbsence);
        Assert.False(details.ContainsKey(SampleData.Tuesday));                         // no entries, no details
    }

    [Fact]
    public void ReadCache_IsDroppedByEveryWrite()
    {
        using var db = new TestDatabase();
        db.SaveDay(SampleData.Monday, ("08:00", "ProjA"), ("12:00", "Feierabend"));
        Assert.Equal(TimeSpan.FromHours(4), DatabaseService.LoadMonthDayDetails(db.DbPath, SampleData.Monday)[SampleData.Monday].Duration);

        db.SaveDay(SampleData.Monday, ("08:00", "ProjA"), ("10:00", "Feierabend"));

        Assert.Equal(TimeSpan.FromHours(2), DatabaseService.LoadMonthDayDetails(db.DbPath, SampleData.Monday)[SampleData.Monday].Duration);
    }
}

public class AbsenceRangeTests
{
    // Mon 2026-03-02 .. Sun 2026-03-08
    private static readonly DateTime Mon = new(2026, 3, 2);
    private static readonly DateTime Sun = new(2026, 3, 8);

    [Fact]
    public void TargetHours_SkipWeekendsBecauseTheirTargetIsZero()
    {
        using var db = new TestDatabase();

        int days = DatabaseService.SaveAbsenceRange(db.DbPath, Mon, Sun, "Urlaub", skipWeekends: false, useTargetHours: true, customHoursPerDay: 0);

        Assert.Equal(5, days);
        var details = DatabaseService.LoadMonthDayDetails(db.DbPath, Mon);
        Assert.Equal(5, details.Count(d => d.Value.PrimaryAbsence == "Urlaub"));
        Assert.All(details.Values, d => Assert.Equal(TimeSpan.FromHours(8), d.Duration));
    }

    [Fact]
    public void CustomHours_WithWeekendSkipping()
    {
        using var db = new TestDatabase();

        int days = DatabaseService.SaveAbsenceRange(db.DbPath, Mon, Sun, "Berufsschule", skipWeekends: true, useTargetHours: false, customHoursPerDay: 4.5);

        Assert.Equal(5, days);
        var details = DatabaseService.LoadMonthDayDetails(db.DbPath, Mon);
        Assert.Equal(5, details.Count);
        Assert.All(details.Values, d => Assert.Equal(TimeSpan.FromHours(4.5), d.Duration));
    }

    [Fact]
    public void CustomHours_WithoutWeekendSkipping_BooksTheWholeRange()
    {
        using var db = new TestDatabase();

        int days = DatabaseService.SaveAbsenceRange(db.DbPath, Mon, Sun, "Urlaub", skipWeekends: false, useTargetHours: false, customHoursPerDay: 4);

        Assert.Equal(7, days);
        Assert.Equal(7, DatabaseService.LoadMonthDayDetails(db.DbPath, Mon).Count);
    }

    [Fact]
    public void DaysWithZeroTargetHours_AreSkipped()
    {
        using var db = new TestDatabase();
        db.SetTargetHours(new TargetHoursConfig { Wednesday = 0.0, Friday = 4.0 });

        int days = DatabaseService.SaveAbsenceRange(db.DbPath, Mon, Sun, "Urlaub", skipWeekends: true, useTargetHours: true, customHoursPerDay: 0);

        Assert.Equal(4, days); // Mon, Tue, Thu, Fri (Wednesday has no target)
        var details = DatabaseService.LoadMonthDayDetails(db.DbPath, Mon);
        Assert.False(details.ContainsKey(new DateTime(2026, 3, 4)));
        Assert.Equal(TimeSpan.FromHours(4), details[new DateTime(2026, 3, 6)].Duration);
    }

    [Fact]
    public void ZeroCustomHours_BookNothing()
    {
        using var db = new TestDatabase();

        int days = DatabaseService.SaveAbsenceRange(db.DbPath, Mon, Sun, "Urlaub", skipWeekends: false, useTargetHours: false, customHoursPerDay: 0);

        Assert.Equal(0, days);
    }

    [Fact]
    public void Booking_WritesTheEntryFromEightAndAZeroLengthCap()
    {
        using var db = new TestDatabase();

        DatabaseService.SaveAbsenceRange(db.DbPath, Mon, Mon, "Urlaub", skipWeekends: true, useTargetHours: true, customHoursPerDay: 0);

        Assert.Equal(2L, db.Scalar("SELECT COUNT(*) FROM TimeEntries"));
        Assert.Equal("08:00:00", db.Scalar("SELECT StartTime FROM TimeEntries WHERE DurationTicks > 0"));
        Assert.Equal("16:00:00", db.Scalar("SELECT EndTime FROM TimeEntries WHERE DurationTicks > 0"));
        Assert.Equal("16:00:00", db.Scalar("SELECT StartTime FROM TimeEntries WHERE DurationTicks = 0"));
        Assert.Equal(1L, db.Scalar("SELECT COUNT(*) FROM TimeEntries WHERE DurationTicks = 0 AND StartTime = EndTime"));
    }

    [Fact]
    public void Booking_OverwritesTheExistingEntriesOfThatDay()
    {
        using var db = new TestDatabase();
        db.SaveDay(Mon, ("08:00", "ProjA"), ("12:00", "Feierabend"));

        DatabaseService.SaveAbsenceRange(db.DbPath, Mon, Mon, "Urlaub", skipWeekends: true, useTargetHours: true, customHoursPerDay: 0);

        var rows = DatabaseService.GetEntriesForDate(db.DbPath, Mon);
        Assert.All(rows, r => Assert.Equal("Urlaub", r.Project));
        Assert.Equal(TimeSpan.FromHours(8), DatabaseService.LoadMonthDayDetails(db.DbPath, Mon)[Mon].Duration);
    }

    [Fact]
    public void GetDatesWithExistingEntries_ListsTheBookedDays()
    {
        using var db = new TestDatabase();
        DatabaseService.SaveAbsenceRange(db.DbPath, Mon, Mon.AddDays(1), "Urlaub", true, true, 0);
        db.SaveDay(Sun, ("08:00", "ProjA"), ("09:00", "Feierabend"));

        var all = DatabaseService.GetDatesWithExistingEntries(db.DbPath, Mon, Sun, skipWeekends: false);
        var weekdays = DatabaseService.GetDatesWithExistingEntries(db.DbPath, Mon, Sun, skipWeekends: true);

        Assert.Equal(new[] { Mon, Mon.AddDays(1), Sun }, all);
        Assert.Equal(new[] { Mon, Mon.AddDays(1) }, weekdays);
    }

    [Fact]
    public void Delete_RemovesEveryEntryInTheRangeAndCountsTheDays()
    {
        using var db = new TestDatabase();
        DatabaseService.SaveAbsenceRange(db.DbPath, Mon, Mon.AddDays(1), "Urlaub", true, true, 0);
        db.SaveDay(Mon.AddDays(2), ("08:00", "ProjA"), ("12:00", "Feierabend"));
        db.SaveDay(Mon.AddDays(4), ("08:00", "ProjA"), ("12:00", "Feierabend"));

        int deleted = DatabaseService.DeleteAbsenceRange(db.DbPath, Mon, Mon.AddDays(3), skipWeekends: true);

        Assert.Equal(3, deleted); // Mon, Tue (absences) and Wed (work); Thu had nothing
        Assert.Empty(DatabaseService.GetEntriesForDate(db.DbPath, Mon.AddDays(2)));
        Assert.NotEmpty(DatabaseService.GetEntriesForDate(db.DbPath, Mon.AddDays(4)));
    }

    [Fact]
    public void Delete_SkipsWeekendsOnlyWhenAsked()
    {
        using var db = new TestDatabase();
        db.SaveDay(Sun, ("08:00", "ProjA"), ("09:00", "Feierabend"));

        Assert.Equal(0, DatabaseService.DeleteAbsenceRange(db.DbPath, Mon, Sun, skipWeekends: true));
        Assert.NotEmpty(DatabaseService.GetEntriesForDate(db.DbPath, Sun));

        Assert.Equal(1, DatabaseService.DeleteAbsenceRange(db.DbPath, Mon, Sun, skipWeekends: false));
        Assert.Empty(DatabaseService.GetEntriesForDate(db.DbPath, Sun));
    }
}
