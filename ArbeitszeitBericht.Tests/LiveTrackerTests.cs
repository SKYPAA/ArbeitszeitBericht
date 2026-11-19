using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Tests;

public class LiveTrackerTests
{
    private static TimeSpan T(string text) => TimeSpan.Parse(text);

    private static List<(string Time, string Project)> Rows(params (string Time, string Project)[] rows) => rows.ToList();

    // ---- Compute -------------------------------------------------------------------------

    [Fact]
    public void NoRows_IsNotStarted_WithFullTargetRemaining()
    {
        var s = LiveTracker.Compute(Rows(), T("07:30"), 8, isHoliday: false, checkBreakRules: true);

        Assert.Equal(TrackerState.NotStarted, s.State);
        Assert.Equal(TimeSpan.Zero, s.Work);
        Assert.Equal(T("08:00"), s.Remaining);
        Assert.Null(s.EstimatedEnd);
        Assert.Equal(0.0, s.Progress);
    }

    [Fact]
    public void BlankEditorRow_IsIgnored()
    {
        var s = LiveTracker.Compute(Rows(("", "ProjA")), T("07:30"), 8, false, true);

        Assert.Equal(TrackerState.NotStarted, s.State);
    }

    [Fact]
    public void RunningProject_CountsUntilNow_AndEstimatesTheEnd_WithTheMissingBreak()
    {
        // 08:00 - 10:30 ProjA, 10:30 - now (11:00) ProjB = 3 h work, no break yet.
        var s = LiveTracker.Compute(Rows(("08:00", "ProjA"), ("10:30", "ProjB")), T("11:00"), 8, false, true);

        Assert.Equal(TrackerState.Working, s.State);
        Assert.Equal("ProjB", s.CurrentProject);
        Assert.Equal(T("10:30"), s.CurrentSince);
        Assert.Equal(T("00:30"), s.CurrentElapsed);
        Assert.Equal(T("03:00"), s.Work);
        Assert.Equal(T("05:00"), s.Remaining);
        // 8 h in total need 30 min break (ArbZG §4): 11:00 + 5:00 + 0:30.
        Assert.Equal(T("00:30"), s.MissingBreak);
        Assert.Equal(T("16:30"), s.EstimatedEnd);
        Assert.Equal(-T("05:00"), s.Delta);
    }

    [Fact]
    public void BreakAlreadyTaken_IsNotAddedAgain()
    {
        var rows = Rows(("08:00", "ProjA"), ("12:00", "Pause"), ("12:30", "ProjA"));
        var s = LiveTracker.Compute(rows, T("13:00"), 8, false, true);

        Assert.Equal(T("04:30"), s.Work);
        Assert.Equal(T("00:30"), s.Breaks);
        Assert.Equal(TimeSpan.Zero, s.MissingBreak);
        Assert.Equal(T("16:30"), s.EstimatedEnd);
    }

    [Fact]
    public void OnBreak_TheRunningBreakCounts()
    {
        var rows = Rows(("08:00", "ProjA"), ("12:00", "Pause"));
        var s = LiveTracker.Compute(rows, T("12:20"), 8, false, true);

        Assert.Equal(TrackerState.OnBreak, s.State);
        Assert.Equal(T("04:00"), s.Work);
        Assert.Equal(T("00:20"), s.Breaks);
        // Resuming now: 4 h to go and 10 more minutes of break.
        Assert.Equal(T("00:10"), s.MissingBreak);
        Assert.Equal(T("16:30"), s.EstimatedEnd);
    }

    [Fact]
    public void Feierabend_StopsTheClock()
    {
        var rows = Rows(("08:00", "ProjA"), ("12:00", "Pause"), ("12:30", "ProjA"), ("16:45", "Feierabend"));
        var s = LiveTracker.Compute(rows, T("19:00"), 8, false, true);

        Assert.Equal(TrackerState.Finished, s.State);
        Assert.Equal(T("08:15"), s.Work);
        Assert.Equal(TimeSpan.Zero, s.Remaining);
        Assert.Null(s.EstimatedEnd);
        Assert.Equal(T("00:15"), s.Delta);
        Assert.Equal(1.0, s.Progress);
    }

    [Fact]
    public void Absence_Credits_ButNotOnAHoliday_AndFreizeitausgleichNever()
    {
        var vacation = Rows(("08:00", "Urlaub"), ("16:00", "Feierabend"));
        Assert.Equal(T("08:00"), LiveTracker.Compute(vacation, T("18:00"), 8, false, true).AbsenceCredit);
        Assert.Equal(TimeSpan.Zero, LiveTracker.Compute(vacation, T("18:00"), 0, isHoliday: true, true).AbsenceCredit);

        var reduction = Rows(("08:00", "Freizeitausgleich"), ("16:00", "Feierabend"));
        var s = LiveTracker.Compute(reduction, T("18:00"), 8, false, true);
        Assert.Equal(TimeSpan.Zero, s.AbsenceCredit);
        Assert.Equal(-T("08:00"), s.Delta);
    }

    [Fact]
    public void DayWithoutTarget_ShowsProgressAsSoonAsWorked()
    {
        var s = LiveTracker.Compute(Rows(("10:00", "ProjA")), T("11:00"), 0, false, true);

        Assert.Equal(1.0, s.Progress);
        Assert.Null(s.EstimatedEnd);
        Assert.Equal(T("01:00"), s.Delta);
    }

    [Theory]
    [InlineData("13:40", null)]                 // 5:40 work
    [InlineData("13:50", "Bald 6 Std.")]        // 5:50: within 15 min of the 6 h limit
    [InlineData("14:10", "Pause fehlt")]        // 6:10 without break
    public void BreakHints(string now, string? expectedStart)
    {
        var s = LiveTracker.Compute(Rows(("08:00", "ProjA")), T(now), 8, false, checkBreakRules: true);

        if (expectedStart == null) Assert.Null(s.BreakHint);
        else Assert.StartsWith(expectedStart, s.BreakHint);
    }

    [Fact]
    public void BreakHints_Off_WhenTheWarningsAreOff()
    {
        var s = LiveTracker.Compute(Rows(("08:00", "ProjA")), T("15:00"), 8, false, checkBreakRules: false);

        Assert.Null(s.BreakHint);
    }

    [Fact]
    public void MoreThanTenHours_IsSevere()
    {
        var s = LiveTracker.Compute(Rows(("06:00", "ProjA"), ("12:00", "Pause"), ("12:45", "ProjA")), T("17:00"), 8, false, true);

        Assert.True(s.BreakHintSevere);
        Assert.Contains("10 Std.", s.BreakHint);
    }

    [Fact]
    public void BelowOrAtTarget_HasNoMarker()
    {
        var below = LiveTracker.Compute(Rows(("08:00", "ProjA")), T("15:00"), 8, false, true);
        Assert.Null(below.TargetMarker);
        Assert.Null(below.TargetReachedAt);

        var exactly = LiveTracker.Compute(Rows(("08:00", "ProjA"), ("16:00", "Feierabend")), T("17:00"), 8, false, true);
        Assert.Null(exactly.TargetMarker);
        Assert.Equal(T("16:00"), exactly.TargetReachedAt);
    }

    [Fact]
    public void OverTarget_MarkerSitsWhereTheTargetWasReached()
    {
        // 07:00 - 12:00 work (5 h), 12:00 - 12:30 Pause, 12:30 - now (17:30) work (5 h) = 10 h of 8 h.
        var rows = Rows(("07:00", "ProjA"), ("12:00", "Pause"), ("12:30", "ProjB"));
        var s = LiveTracker.Compute(rows, T("17:30"), 8, false, true);

        Assert.Equal(1.0, s.Progress);
        Assert.Equal(0.8, s.TargetMarker!.Value, 3);
        // 5 h before the break, the remaining 3 h after it: 12:30 + 3:00.
        Assert.Equal(T("15:30"), s.TargetReachedAt);
    }

    [Fact]
    public void TargetReachedAt_CountsAbsenceCredit_ButNotPauseOrFreizeitausgleich()
    {
        // 4 h Urlaub (credited) + work from 13:00: the 8 h are reached at 17:00.
        var rows = Rows(("08:00", "Urlaub"), ("12:00", "Pause"), ("13:00", "ProjA"));
        Assert.Equal(T("17:00"), LiveTracker.Compute(rows, T("18:00"), 8, false, true).TargetReachedAt);

        var reduction = Rows(("08:00", "Freizeitausgleich"), ("12:00", "ProjA"));
        Assert.Equal(T("20:00"), LiveTracker.Compute(reduction, T("21:00"), 8, false, true).TargetReachedAt);
    }

    [Fact]
    public void NoTarget_NoMarker()
    {
        var s = LiveTracker.Compute(Rows(("10:00", "ProjA")), T("15:00"), 0, false, true);

        Assert.Null(s.TargetMarker);
        Assert.Null(s.TargetReachedAt);
    }

    [Fact]
    public void EstimatedEnd_PastMidnight_IsNotShown()
    {
        var s = LiveTracker.Compute(Rows(("22:00", "ProjA")), T("22:30"), 8, false, true);

        Assert.Null(s.EstimatedEnd);
    }

    // ---- Plan / Apply --------------------------------------------------------------------

    private static List<(string Time, string Project)> PlanAndApply(List<(string Time, string Project)> rows, string time, string project, TrackerEditKind expected)
    {
        var edit = LiveTracker.Plan(rows, T(time), project);
        Assert.Equal(expected, edit.Kind);
        var result = new List<(string Time, string Project)>(rows);
        LiveTracker.Apply(result, edit, project);
        return result;
    }

    [Fact]
    public void FirstEntryOfTheDay_IsAppended()
    {
        var result = PlanAndApply(Rows(), "07:45", "ProjA", TrackerEditKind.Appended);

        Assert.Equal(Rows(("07:45", "ProjA")), result);
    }

    [Fact]
    public void BlankLastRow_IsFilled()
    {
        var result = PlanAndApply(Rows(("", "Default")), "07:45", "ProjA", TrackerEditKind.FilledLast);

        Assert.Equal(Rows(("07:45", "ProjA")), result);
    }

    [Fact]
    public void LaterTime_AppendsARow()
    {
        var result = PlanAndApply(Rows(("08:00", "ProjA")), "12:00", "Pause", TrackerEditKind.Appended);

        Assert.Equal(Rows(("08:00", "ProjA"), ("12:00", "Pause")), result);
    }

    [Fact]
    public void SameOrEarlierTime_ChangesTheLastRowsProject()
    {
        // e.g. rounded to the same 5 minutes right after logging the wrong project
        var result = PlanAndApply(Rows(("08:00", "ProjA"), ("09:40", "ProjB")), "09:40", "ProjC", TrackerEditKind.ChangedLastProject);

        Assert.Equal(Rows(("08:00", "ProjA"), ("09:40", "ProjC")), result);
    }

    [Fact]
    public void SameProject_ChangesNothing()
    {
        var edit = LiveTracker.Plan(Rows(("08:00", "ProjA")), T("10:00"), "proja");

        Assert.Equal(TrackerEditKind.Unchanged, edit.Kind);
        Assert.Contains("läuft bereits", edit.Message);
    }

    [Fact]
    public void FeierabendAgain_MovesItToNow()
    {
        var result = PlanAndApply(Rows(("08:00", "ProjA"), ("16:00", "Feierabend")), "16:30", "Feierabend", TrackerEditKind.MovedFeierabend);

        Assert.Equal(Rows(("08:00", "ProjA"), ("16:30", "Feierabend")), result);
    }

    [Fact]
    public void FeierabendAgain_NotLater_ChangesNothing()
    {
        var edit = LiveTracker.Plan(Rows(("08:00", "ProjA"), ("16:00", "Feierabend")), T("16:00"), "Feierabend");

        Assert.Equal(TrackerEditKind.Unchanged, edit.Kind);
    }

    [Fact]
    public void WorkAfterFeierabend_IsAppended()
    {
        var result = PlanAndApply(Rows(("08:00", "ProjA"), ("16:00", "Feierabend")), "19:00", "ProjB", TrackerEditKind.Appended);

        Assert.Equal(("19:00", "ProjB"), result[^1]);
    }

    [Fact]
    public void InvalidLastTime_ChangesNothing()
    {
        var edit = LiveTracker.Plan(Rows(("abc", "ProjA")), T("10:00"), "ProjB");

        Assert.Equal(TrackerEditKind.Unchanged, edit.Kind);
    }

    [Fact]
    public void LastWorkProject_SkipsPauseAndFeierabend()
    {
        var rows = Rows(("08:00", "ProjA"), ("10:00", "ProjB"), ("12:00", "Pause"));

        Assert.Equal("ProjB", LiveTracker.LastWorkProject(rows));
        Assert.Null(LiveTracker.LastWorkProject(Rows(("08:00", "Urlaub"))));
    }

    [Theory]
    [InlineData(90, false, "1:30")]
    [InlineData(90, true, "+1:30")]
    [InlineData(-75, true, "−1:15")]
    [InlineData(1500, false, "25:00")]
    public void FormatDuration(int minutes, bool signed, string expected)
    {
        Assert.Equal(expected, LiveTracker.FormatDuration(TimeSpan.FromMinutes(minutes), signed));
    }

    [Theory]
    [InlineData(20412, false, "05:40:12")]
    [InlineData(1215, true, "+00:20:15")]
    [InlineData(-75, true, "−00:01:15")]
    [InlineData(90000, false, "25:00:00")]
    public void FormatClock(int seconds, bool signed, string expected)
    {
        Assert.Equal(expected, LiveTracker.FormatClock(TimeSpan.FromSeconds(seconds), signed));
    }

    [Fact]
    public void Compute_KeepsTheSecondsOfNow()
    {
        var s = LiveTracker.Compute(Rows(("08:00", "ProjA")), new TimeSpan(13, 40, 12), 8, false, true);

        Assert.Equal("05:40:12", LiveTracker.FormatClock(s.Credited));
        Assert.Equal("08:00", LiveTracker.FormatClockTarget(s.Target));
    }

    // ---- Through the database ------------------------------------------------------------

    [Fact]
    public void TrackerWrite_RoundTripsThroughTheEditorSavePath()
    {
        using var db = new TestDatabase();
        var day = new DateTime(2026, 11, 16);
        db.SaveDay(day, ("08:00", "ProjA"));

        var stored = DatabaseService.GetEntriesForDate(db.DbPath, day).Select(i => (i.Time, i.Project)).ToList();
        var edit = LiveTracker.Plan(stored, T("12:00"), "Pause");
        LiveTracker.Apply(stored, edit, "Pause");
        db.SaveDay(day, stored.ToArray());

        var reread = DatabaseService.GetEntriesForDate(db.DbPath, day).Select(i => (i.Time, i.Project)).ToList();
        Assert.Equal(Rows(("08:00", "ProjA"), ("12:00", "Pause")), reread);
        Assert.True(EditorUndoStack.AreEqual(reread, stored));
    }

    [Fact]
    public void RecentProjects_LatestFirst_WithoutSpecialsAndArchived()
    {
        using var db = new TestDatabase();
        var today = new DateTime(2026, 11, 17);
        db.SaveDay(today.AddDays(-3), ("08:00", "Old"), ("12:00", "Pause"), ("12:30", "Archived"), ("16:00", "Feierabend"));
        db.SaveDay(today.AddDays(-1), ("08:00", "Urlaub"), ("16:00", "Feierabend"));
        db.SaveDay(today, ("08:00", "Old"), ("09:00", "Newest"), ("10:00", "Newest"));
        db.SaveDay(today.AddDays(-100), ("08:00", "TooOld"), ("09:00", "Feierabend"));

        var archived = DatabaseService.GetAllProjects(db.DbPath).Single(p => p.Name == "Archived");
        Assert.True(DatabaseService.SetProjectArchived(db.DbPath, archived.Id, true));

        var recent = DatabaseService.GetRecentProjects(db.DbPath, today);

        Assert.Equal(new[] { "Newest", "Old" }, recent);
    }
}
