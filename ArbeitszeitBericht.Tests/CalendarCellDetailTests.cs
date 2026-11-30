using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Tests;

/// <summary>
/// What a day cell of the period calendar shows (the detail level by cell size) and the numbers behind the new
/// content of the cells: the day's projects and the weekly sums. Pure arithmetic and database reads, no window.
/// </summary>
public class CalendarCellDetailTests
{
    [Theory]
    [InlineData(0, 53, 30, 1)]     // the hours need ~53 px
    [InlineData(0, 52, 30, 0)]
    [InlineData(1, 61, 54, 2)]     // + the holiday name
    [InlineData(1, 61, 53, 1)]
    [InlineData(2, 78, 58, 3)]     // + project, color strip, absence name, weekly sums
    [InlineData(2, 77, 70, 2)]
    [InlineData(2, 90, 57, 2)]
    [InlineData(0, 100, 70, 3)]    // a big cell goes straight to the top level
    public void GoingUp_NeedsTheFullSize(int current, double width, double height, int expected) =>
        Assert.Equal(expected, CalendarCellDetail.Resolve(current, width, height));

    [Theory]
    [InlineData(3, 70, 52, 3)]     // staying needs less than getting there
    [InlineData(3, 69, 70, 2)]
    [InlineData(3, 100, 51, 2)]
    [InlineData(3, 100, 45, 1)]
    [InlineData(3, 54, 70, 1)]
    [InlineData(3, 46, 70, 0)]
    [InlineData(2, 55, 46, 2)]
    [InlineData(2, 54, 70, 1)]
    public void Staying_NeedsLessThanGettingThere(int current, double width, double height, int expected) =>
        Assert.Equal(expected, CalendarCellDetail.Resolve(current, width, height));

    [Fact]
    public void ScrollBarComingAndGoing_DoesNotFlipTheLevel()
    {
        // A vertical scroll bar of the host takes ~17 px of the width: 2-3 px per cell. And at level 3 the KW column is
        // 16 px wider, which is 2 px per cell again.
        int level = CalendarCellDetail.Resolve(0, 82, 70);
        Assert.Equal(3, level);

        for (int i = 0; i < 4; i++)
        {
            level = CalendarCellDetail.Resolve(level, 82 - 3, 70);
            Assert.Equal(3, level);
            level = CalendarCellDetail.Resolve(level, 82, 70);
            Assert.Equal(3, level);
        }
    }

    [Fact]
    public void EveryResult_IsAFixedPoint_ForEverySizeAndStartingLevel()
    {
        // Applying the rule to its own result must change nothing, otherwise a layout pass could keep rebuilding the grid.
        for (double w = 30; w <= 130; w += 0.5)
        {
            for (double h = 30; h <= 120; h += 0.5)
            {
                for (int start = 0; start <= CalendarCellDetail.MaxLevel; start++)
                {
                    int level = CalendarCellDetail.Resolve(start, w, h);
                    Assert.Equal(level, CalendarCellDetail.Resolve(level, w, h));
                }
            }
        }
    }

    [Fact]
    public void KwColumn_IsWiderOnlyWhileItShowsTheWeeklySums()
    {
        Assert.Equal(CalendarCellDetail.KwColumnWidth, CalendarCellDetail.KwColumnWidthFor(0));
        Assert.Equal(CalendarCellDetail.KwColumnWidth, CalendarCellDetail.KwColumnWidthFor(2));
        Assert.Equal(CalendarCellDetail.KwColumnWidthWithSums, CalendarCellDetail.KwColumnWidthFor(3));
    }

    // --- The numbers behind the cells (the characterization week: see SampleData) ---

    [Fact]
    public void DayDetails_CarryTheWorkProjects_LargestFirst_WithoutPauseOrAbsences()
    {
        using var db = new TestDatabase();
        SampleData.BuildCharacterizationWeek(db);

        var details = DatabaseService.LoadMonthDayDetails(db.DbPath, SampleData.Monday);

        var monday = details[SampleData.Monday];
        Assert.Equal(new[] { "ProjB", "ProjA" }, monday.Projects.Select(p => p.Name));
        Assert.Equal(TimeSpan.FromHours(4.5), monday.Projects[0].Duration);
        Assert.Equal(TimeSpan.FromHours(8.5), monday.Work);
        Assert.Equal(TimeSpan.FromHours(0.5), monday.Delta);

        // A day of absences only has no work project.
        Assert.Empty(details[SampleData.Wednesday].Projects);
        Assert.Equal("Urlaub", details[SampleData.Wednesday].PrimaryAbsence);
    }

    [Fact]
    public void DayDetails_FollowTheOvertimeRule_ForAbsencesAndWorkOnADayOff()
    {
        using var db = new TestDatabase();
        SampleData.BuildCharacterizationWeek(db);

        var details = DatabaseService.LoadMonthDayDetails(db.DbPath, SampleData.Monday);

        Assert.Equal(TimeSpan.FromHours(8), details[SampleData.Wednesday].AbsenceCredit);   // Urlaub: neutral
        Assert.Equal(TimeSpan.Zero, details[SampleData.Wednesday].Delta);

        Assert.Equal(TimeSpan.Zero, details[SampleData.Thursday].AbsenceCredit);            // Freizeitausgleich: no credit
        Assert.Equal(TimeSpan.FromHours(-8), details[SampleData.Thursday].Delta);

        Assert.Equal(TimeSpan.FromHours(2), details[SampleData.Saturday].Delta);             // work on a day without target
    }

    [Fact]
    public void WeekSum_IsTheOvertimeOfThePeriodSummary()
    {
        using var db = new TestDatabase();
        SampleData.BuildCharacterizationWeek(db);

        var details = DatabaseService.LoadMonthDayDetails(db.DbPath, SampleData.Monday);
        var week = CalendarCellDetail.WeekSum(details, SampleData.Monday);

        Assert.NotNull(week);
        Assert.Equal(TimeSpan.FromHours(14.5), week!.Value.Work);   // 8:30 + 4:00 + 2:00, no absences

        // The same number the dashboard's overtime card is built from.
        var summary = DatabaseService.CalculatePeriodSummary(db.DbPath, SampleData.Monday, SampleData.Monday.AddDays(6));
        Assert.Equal(TimeSpan.FromHours(-9.5), week.Value.Delta);
        Assert.Equal(summary.DayBalances.Aggregate(TimeSpan.Zero, (sum, day) => sum + day.Delta), week.Value.Delta);
    }

    [Fact]
    public void WeekSum_IsNull_ForAWeekWithoutEntries_AndWithoutData()
    {
        using var db = new TestDatabase();
        SampleData.BuildCharacterizationWeek(db);
        var details = DatabaseService.LoadMonthDayDetails(db.DbPath, SampleData.Monday);

        Assert.Null(CalendarCellDetail.WeekSum(details, SampleData.Monday.AddDays(14)));
        Assert.Null(CalendarCellDetail.WeekSum(null, SampleData.Monday));
    }

    [Fact]
    public void ManualFeiertagOnAComputedHoliday_CreditsNothing_InTheDayDetails()
    {
        using var db = new TestDatabase();
        db.SetTargetHours(new TargetHoursConfig { HolidayRegion = "DE-BY" });
        var mayDay = new DateTime(2026, 5, 1);   // Friday, a public holiday everywhere in Germany
        db.SaveDay(mayDay, ("08:00", "Feiertag"), ("16:00", "Feierabend"));

        var day = DatabaseService.LoadMonthDayDetails(db.DbPath, mayDay)[mayDay];

        Assert.Equal(TimeSpan.Zero, day.AbsenceCredit);
        Assert.Equal(TimeSpan.Zero, day.Delta);   // target 0 on a holiday, nothing credited on top
    }

    [Fact]
    public void MonthRead_CoversTheWholeSixthRow_OfAMonthThatStartsOnAMonday()
    {
        // February 2027 starts on a Monday: the 42 cells run from 1 Feb to 14 Mar, and the weekly sums need the whole
        // last week.
        using var db = new TestDatabase();
        var lastCell = new DateTime(2027, 3, 14);
        var lastFriday = new DateTime(2027, 3, 12);
        db.SaveDay(lastFriday, ("08:00", "ProjA"), ("12:00", "Feierabend"));

        var details = DatabaseService.LoadMonthDayDetails(db.DbPath, new DateTime(2027, 2, 1));

        Assert.True(details.ContainsKey(lastFriday));
        Assert.True(lastFriday <= lastCell);
    }
}
