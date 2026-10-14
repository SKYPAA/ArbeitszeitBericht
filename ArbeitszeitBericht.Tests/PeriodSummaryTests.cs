using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Tests;

/// <summary>
/// Characterization tests: they pin down what CalculatePeriodSummary produces today (see
/// SampleData for the week). They must keep passing unchanged when public holidays are switched
/// off (the default), whatever is restructured underneath.
/// </summary>
public class PeriodSummaryTests
{
    private static PeriodSummary Summarize(TestDatabase db) =>
        DatabaseService.CalculatePeriodSummary(db.DbPath, SampleData.Monday, SampleData.Saturday);

    [Fact]
    public void SampleWeek_Totals()
    {
        using var db = new TestDatabase();
        SampleData.BuildCharacterizationWeek(db);

        var summary = Summarize(db);

        // Work: Mon 8:30 + Tue 4:00 + Sat 2:00. Absence credit: Urlaub 8:00 + Feiertag 8:00
        // (Freizeitausgleich gives no credit).
        Assert.Equal(TimeSpan.FromHours(14.5), summary.TotalActualDuration);
        Assert.Equal(TimeSpan.FromHours(16), summary.TotalAbsenceDuration);

        // Target counts only for days that have entries: Mon-Fri 5 x 8 h, Saturday 0 h.
        Assert.Equal(TimeSpan.FromHours(40), summary.RawTargetDuration);
        Assert.Equal(TimeSpan.FromHours(24), summary.TotalTargetDuration);

        // (14.5 + 16) - 40
        Assert.Equal(TimeSpan.FromHours(-9.5), summary.OvertimeDelta);
        Assert.Equal(TimeSpan.FromHours(-4.5), summary.TotalOvertimeBalance); // initial balance 5 h

        Assert.Equal(6, summary.WorkedDays);
        Assert.Equal(TimeSpan.FromHours(0.5), summary.TotalBreaks);
        Assert.Equal(TimeSpan.FromHours(30.5).Ticks / 6, summary.AverageWorkdayDuration.Ticks);
    }

    [Fact]
    public void SampleWeek_ProjectAndDailySummaries()
    {
        using var db = new TestDatabase();
        SampleData.BuildCharacterizationWeek(db);

        var summary = Summarize(db);

        var projects = summary.ProjectSummaries.ToDictionary(p => p.Name, p => p.Duration);
        Assert.Equal(TimeSpan.FromHours(10), projects["ProjA"]);      // 4 + 4 + 2
        Assert.Equal(TimeSpan.FromHours(4.5), projects["ProjB"]);
        Assert.Equal(TimeSpan.FromHours(8), projects["Urlaub"]);
        Assert.Equal(TimeSpan.FromHours(8), projects["Freizeitausgleich"]);
        Assert.Equal(TimeSpan.FromHours(8), projects["Feiertag"]);
        Assert.False(projects.ContainsKey("Pause"));
        Assert.False(projects.ContainsKey("Feierabend"));

        Assert.Equal(6, summary.DailySummaries.Count);
        Assert.Equal(new[] { "20260302", "20260303", "20260304", "20260305", "20260306", "20260307" },
                     summary.DailySummaries.Select(d => d.FilePath));
    }

    [Fact]
    public void InitialOvertimeBalance_IsCarriedIntoTheBalance_NotTheDelta()
    {
        using var db = new TestDatabase();
        SampleData.BuildCharacterizationWeek(db, initialOvertimeHours: -3.25);

        var summary = Summarize(db);

        Assert.Equal(TimeSpan.FromHours(-9.5), summary.OvertimeDelta);
        Assert.Equal(TimeSpan.FromHours(-12.75), summary.TotalOvertimeBalance);
    }

    [Fact]
    public void WorkOnWeekend_CountsFullyAsOvertime()
    {
        using var db = new TestDatabase();
        db.SaveDay(SampleData.Saturday, ("08:00", "ProjA"), ("10:00", "Feierabend"));

        var summary = DatabaseService.CalculatePeriodSummary(db.DbPath, SampleData.Saturday, SampleData.Saturday);

        Assert.Equal(TimeSpan.Zero, summary.RawTargetDuration);
        Assert.Equal(TimeSpan.FromHours(2), summary.OvertimeDelta);
    }

    [Fact]
    public void DaysWithoutEntries_HaveNoTarget()
    {
        using var db = new TestDatabase();
        db.SaveDay(SampleData.Monday, ("08:00", "ProjA"), ("16:00", "Feierabend"));

        // Tue-Fri have no entries at all: they neither add target nor count as worked.
        var summary = DatabaseService.CalculatePeriodSummary(db.DbPath, SampleData.Monday, SampleData.Friday);

        Assert.Equal(TimeSpan.FromHours(8), summary.RawTargetDuration);
        Assert.Equal(TimeSpan.Zero, summary.OvertimeDelta);
        Assert.Equal(1, summary.WorkedDays);
    }

    [Fact]
    public void CustomTargetHours_AreUsedPerWeekday()
    {
        using var db = new TestDatabase();
        db.SetTargetHours(new TargetHoursConfig { Monday = 6.0, Tuesday = 4.5 });
        db.SaveDay(SampleData.Monday, ("08:00", "ProjA"), ("14:00", "Feierabend"));
        db.SaveDay(SampleData.Tuesday, ("08:00", "ProjA"), ("12:00", "Feierabend"));

        var summary = DatabaseService.CalculatePeriodSummary(db.DbPath, SampleData.Monday, SampleData.Tuesday);

        Assert.Equal(TimeSpan.FromHours(10.5), summary.RawTargetDuration);
        Assert.Equal(TimeSpan.FromHours(-0.5), summary.OvertimeDelta);
    }

    [Fact]
    public void EmptyDatabase_GivesAnEmptySummary()
    {
        using var db = new TestDatabase();

        var summary = Summarize(db);

        Assert.Equal(0, summary.WorkedDays);
        Assert.Equal(TimeSpan.Zero, summary.RawTargetDuration);
        Assert.Equal(TimeSpan.Zero, summary.OvertimeDelta);
        Assert.Equal(TimeSpan.Zero, summary.TotalOvertimeBalance);
    }

    [Fact]
    public void TargetHoursConfig_RoundTripsAndDefaultsToEightHoursOnWeekdays()
    {
        using var db = new TestDatabase();

        var defaults = DatabaseService.GetTargetHoursConfig(db.DbPath);
        Assert.Equal(8.0, defaults.Monday);
        Assert.Equal(8.0, defaults.Friday);
        Assert.Equal(0.0, defaults.Saturday);
        Assert.Equal(0.0, defaults.Sunday);
        Assert.Equal(0.0, defaults.InitialOvertimeHours);

        db.SetTargetHours(new TargetHoursConfig { Wednesday = 4.5, Sunday = 1.25, InitialOvertimeHours = 12.5 });

        var saved = DatabaseService.GetTargetHoursConfig(db.DbPath);
        Assert.Equal(4.5, saved.Wednesday);
        Assert.Equal(1.25, saved.Sunday);
        Assert.Equal(12.5, saved.InitialOvertimeHours);
        Assert.Equal(8.0, saved.Monday);
    }

    [Theory]
    [InlineData("Urlaub", true)]
    [InlineData("  urlaub ", true)]
    [InlineData("Krankheit", true)]
    [InlineData("krank", true)]
    [InlineData("Feiertag", true)]
    [InlineData("Berufsschule", true)]
    [InlineData("Schule", true)]
    [InlineData("Freizeitausgleich", true)]
    [InlineData("Zeitausgleich", true)]
    [InlineData("Sonstiges", false)] // listed in the docs, but not recognized by the code today
    [InlineData("ProjA", false)]
    [InlineData("", false)]
    public void IsAbsenceProject(string name, bool expected) =>
        Assert.Equal(expected, DatabaseService.IsAbsenceProject(name));

    [Theory]
    [InlineData("Freizeitausgleich", true)]
    [InlineData("zeitausgleich", true)]
    [InlineData("Urlaub", false)]
    [InlineData("ProjA", false)]
    public void IsOvertimeReductionAbsence(string name, bool expected) =>
        Assert.Equal(expected, DatabaseService.IsOvertimeReductionAbsence(name));
}
