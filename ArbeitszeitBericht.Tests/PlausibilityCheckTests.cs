using System.IO;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Tests;

/// <summary>
/// The data check ("Datenprüfung"): every rule on its own (only that rule enabled), plus today, public
/// holidays, the year boundary of the rest-period rule, the empty period and the DB read. 2026-03-02 is a
/// Monday; "today" of these tests is Tuesday 2026-03-10, so 2026-03-02..2026-03-09 is the past.
/// </summary>
public class PlausibilityCheckTests
{
    private static readonly DateTime Today = new(2026, 3, 10);
    private static readonly DateTime Mon = new(2026, 3, 2);
    private static readonly DateTime Tue = new(2026, 3, 3);
    private static readonly DateTime Wed = new(2026, 3, 4);
    private static readonly DateTime Thu = new(2026, 3, 5);
    private static readonly DateTime Fri = new(2026, 3, 6);
    private static readonly DateTime Sat = new(2026, 3, 7);

    /// <summary>A day as the editor's save stores it: one block per row up to the next row's time, then the cap row (Start = End, no duration).</summary>
    private static PlausibilityDay Stored(DateTime date, params (string Time, string Project)[] rows)
    {
        var list = new List<StoredRow>();
        TimeSpan? previousTime = null;
        string previousProject = string.Empty;
        foreach (var (time, project) in rows)
        {
            var t = TimeSpan.Parse(time);
            if (previousTime != null) list.Add(new StoredRow(previousTime.Value, t, t - previousTime.Value, previousProject));
            previousTime = t;
            previousProject = project;
        }
        list.Add(new StoredRow(previousTime!.Value, previousTime.Value, TimeSpan.Zero, previousProject));
        return new PlausibilityDay(date, list);
    }

    private static List<PlausibilityFinding> Run(PlausibilityRule rule, IEnumerable<PlausibilityDay> days, DateTime from, DateTime to,
        DateTime? earliest = null, TargetHoursConfig? config = null, double longBlockHours = 6, DateTime? today = null)
    {
        var list = days.ToList();
        earliest ??= list.Count == 0 ? null : list.Min(d => d.Date);
        var context = new PlausibilityContext(list, from, to, today ?? Today, earliest, config ?? new TargetHoursConfig(), PlausibilityOptions.Only(rule, longBlockHours));
        return PlausibilityCheck.Run(context);
    }

    private static List<PlausibilityFinding> Run(PlausibilityRule rule, params PlausibilityDay[] days) =>
        Run(rule, days, Mon, Today);

    // ------------------------------------------------------------------ rule 1: no Feierabend

    [Fact]
    public void NoFeierabend_FlagsAPastDayThatEndsWithoutIt()
    {
        var findings = Run(PlausibilityRule.NoFeierabend, Stored(Mon, ("08:00", "ProjA"), ("12:00", "Pause")));

        var f = Assert.Single(findings);
        Assert.Equal(Mon, f.Date);
        Assert.Equal(PlausibilitySeverity.Warning, f.Severity);
        Assert.Contains("Pause", f.Message);
    }

    [Fact]
    public void NoFeierabend_AcceptsAProperlyClosedDay()
    {
        Assert.Empty(Run(PlausibilityRule.NoFeierabend, Stored(Mon, ("08:00", "ProjA"), ("12:00", "Pause"), ("12:30", "ProjA"), ("17:00", "feierabend"))));
    }

    [Fact]
    public void NoFeierabend_SkipsToday()
    {
        Assert.Empty(Run(PlausibilityRule.NoFeierabend, Stored(Today, ("08:00", "ProjA"), ("12:00", "ProjA"))));
    }

    [Fact]
    public void NoFeierabend_FlagsAFeierabendThatIsNotTheLastRow()
    {
        var findings = Run(PlausibilityRule.NoFeierabend,
            Stored(Mon, ("08:00", "ProjA"), ("12:00", "Feierabend"), ("13:00", "ProjA"), ("17:00", "Feierabend")));

        var f = Assert.Single(findings);
        Assert.Contains("nicht am Ende", f.Message);
    }

    [Fact]
    public void NoFeierabend_IgnoresAbsenceOnlyDays()
    {
        // A booked absence is a block plus a cap row of the same project, never a Feierabend.
        Assert.Empty(Run(PlausibilityRule.NoFeierabend, Stored(Mon, ("08:00", "Urlaub"), ("16:00", "Urlaub"))));
    }

    [Fact]
    public void NoFeierabend_TreatsALegacyDayWithoutCapRowAsEnded()
    {
        var legacy = new PlausibilityDay(Mon, [new StoredRow(new(8, 0, 0), new(12, 0, 0), TimeSpan.FromHours(4), "ProjA")]);
        Assert.Empty(Run(PlausibilityRule.NoFeierabend, legacy));
    }

    // ------------------------------------------------------------------ rule 2: missing working day

    [Fact]
    public void MissingDay_ReportsWorkdaysWithoutEntriesAndSkipsTheWeekend()
    {
        var days = new[] { Stored(Mon, ("08:00", "A"), ("16:00", "Feierabend")), Stored(Thu, ("08:00", "A"), ("16:00", "Feierabend")) };

        var findings = Run(PlausibilityRule.MissingDay, days, Mon, new DateTime(2026, 3, 8));

        Assert.Equal([Tue, Wed, Fri], findings.Select(f => f.Date).ToArray());
    }

    [Fact]
    public void MissingDay_OnlyChecksFromTheFirstEntryOn()
    {
        var days = new[] { Stored(Wed, ("08:00", "A"), ("16:00", "Feierabend")) };

        Assert.Empty(Run(PlausibilityRule.MissingDay, days, Mon, Tue, earliest: Wed));
        Assert.Empty(Run(PlausibilityRule.MissingDay, [], Mon, Today, earliest: null));
    }

    [Fact]
    public void MissingDay_NeverReportsTodayOrTheFuture()
    {
        var findings = Run(PlausibilityRule.MissingDay, [], Mon, new DateTime(2026, 3, 14), earliest: Mon);

        Assert.DoesNotContain(findings, f => f.Date >= Today);
        Assert.Equal(6, findings.Count); // Mon..Fri before today: 2, 3, 4, 5, 6, 9
    }

    [Fact]
    public void MissingDay_RespectsPublicHolidaysAndWeekdayTargets()
    {
        DateTime may1 = new(2026, 5, 1); // Friday, Tag der Arbeit
        DateTime later = new(2026, 6, 1);

        var without = Run(PlausibilityRule.MissingDay, [], may1, may1, earliest: new DateTime(2026, 4, 1), today: later);
        var with = Run(PlausibilityRule.MissingDay, [], may1, may1, earliest: new DateTime(2026, 4, 1), config: new TargetHoursConfig { HolidayRegion = "DE-NW" }, today: later);
        var noFridayTarget = Run(PlausibilityRule.MissingDay, [], may1, may1, earliest: new DateTime(2026, 4, 1), config: new TargetHoursConfig { Friday = 0 }, today: later);

        Assert.Single(without);
        Assert.Empty(with);
        Assert.Empty(noFridayTarget);
    }

    // ------------------------------------------------------------------ rule 3: ArbZG

    [Fact]
    public void ArbZg_UsesTheHelpersThresholdsAndMessages()
    {
        var tooLong = Stored(Mon, ("07:00", "A"), ("18:30", "Feierabend"));        // 11:30 h
        var noBreak = Stored(Tue, ("08:00", "A"), ("15:00", "Feierabend"));         // 7:00 h, no break
        var fine = Stored(Wed, ("08:00", "A"), ("12:00", "Pause"), ("12:30", "A"), ("16:00", "Feierabend")); // 7:30 h, 30 min break

        var findings = Run(PlausibilityRule.ArbZg, tooLong, noBreak, fine);

        Assert.Equal(2, findings.Count);
        Assert.Equal(PlausibilitySeverity.Error, findings[0].Severity);
        Assert.Equal(ArbZgHelper.CheckRules(TimeSpan.FromHours(11.5), TimeSpan.Zero).Message, findings[0].Message);
        Assert.Equal(PlausibilitySeverity.Warning, findings[1].Severity);
        Assert.Equal(ArbZgHelper.CheckRules(TimeSpan.FromHours(7), TimeSpan.Zero).Message, findings[1].Message);
    }

    [Fact]
    public void ArbZg_TodayOnlyReportsTheMaximumNotAMissingBreak()
    {
        // The break of today may not have been taken yet.
        Assert.Empty(Run(PlausibilityRule.ArbZg, Stored(Today, ("08:00", "A"), ("16:00", "A"))));

        var severe = Run(PlausibilityRule.ArbZg, Stored(Today, ("06:00", "A"), ("18:00", "A")));
        Assert.Equal(PlausibilitySeverity.Error, Assert.Single(severe).Severity);
    }

    [Fact]
    public void ArbZg_AbsenceHoursAreNotWork()
    {
        Assert.Empty(Run(PlausibilityRule.ArbZg, Stored(Mon, ("08:00", "Urlaub"), ("18:00", "Urlaub"))));
    }

    // ------------------------------------------------------------------ rule 4: rest period

    [Fact]
    public void RestPeriod_ReportsLessThanElevenHoursOnTheLaterDay()
    {
        var findings = Run(PlausibilityRule.RestPeriod,
            Stored(Mon, ("12:00", "A"), ("20:00", "Feierabend")),
            Stored(Tue, ("06:00", "A"), ("14:00", "Feierabend")));

        var f = Assert.Single(findings);
        Assert.Equal(Tue, f.Date);
        Assert.Contains("10:00", f.Message);
    }

    [Fact]
    public void RestPeriod_ExactlyElevenHoursIsFine()
    {
        Assert.Empty(Run(PlausibilityRule.RestPeriod,
            Stored(Mon, ("12:00", "A"), ("19:00", "Feierabend")),
            Stored(Tue, ("06:00", "A"), ("14:00", "Feierabend"))));
    }

    [Fact]
    public void RestPeriod_WorksAcrossTheYearBoundary()
    {
        var days = new[]
        {
            Stored(new DateTime(2025, 12, 31), ("14:00", "A"), ("22:00", "Feierabend")),
            Stored(new DateTime(2026, 1, 1), ("07:00", "A"), ("12:00", "Feierabend")),
        };

        // The period starts on 1 January: 31 December is only loaded for the comparison and is not reported itself.
        var findings = Run(PlausibilityRule.RestPeriod, days, new DateTime(2026, 1, 1), new DateTime(2026, 1, 31));

        var f = Assert.Single(findings);
        Assert.Equal(new DateTime(2026, 1, 1), f.Date);
        Assert.Contains("09:00", f.Message);
    }

    [Fact]
    public void RestPeriod_NeedsConsecutiveDaysWithWorkOnBoth()
    {
        Assert.Empty(Run(PlausibilityRule.RestPeriod,
            Stored(Mon, ("12:00", "A"), ("23:00", "Feierabend")),
            Stored(Wed, ("05:00", "A"), ("10:00", "Feierabend"))));

        Assert.Empty(Run(PlausibilityRule.RestPeriod,
            Stored(Mon, ("08:00", "Urlaub"), ("23:00", "Urlaub")),
            Stored(Tue, ("05:00", "A"), ("10:00", "Feierabend"))));
    }

    [Fact]
    public void RestPeriod_IncludesToday()
    {
        var findings = Run(PlausibilityRule.RestPeriod,
            Stored(Mon.AddDays(7), ("14:00", "A"), ("23:00", "Feierabend")),
            Stored(Today, ("05:00", "A"), ("06:00", "A")));

        Assert.Equal(Today, Assert.Single(findings).Date);
    }

    // ------------------------------------------------------------------ rule 5: long block

    [Fact]
    public void LongBlock_ReportsBlocksAboveTheThreshold()
    {
        var day = Stored(Mon, ("08:00", "ProjA"), ("15:00", "Feierabend")); // one 7 h block

        var f = Assert.Single(Run(PlausibilityRule.LongBlock, [day], Mon, Today, longBlockHours: 6));
        Assert.Contains("ProjA", f.Message);

        Assert.Empty(Run(PlausibilityRule.LongBlock, [day], Mon, Today, longBlockHours: 7)); // exactly the limit is fine
        Assert.Empty(Run(PlausibilityRule.LongBlock, [day], Mon, Today, longBlockHours: 8));
    }

    [Fact]
    public void LongBlock_IgnoresPauseAndAbsences()
    {
        Assert.Empty(Run(PlausibilityRule.LongBlock, Stored(Mon, ("08:00", "Pause"), ("16:00", "Feierabend"))));
        Assert.Empty(Run(PlausibilityRule.LongBlock, Stored(Tue, ("08:00", "Urlaub"), ("16:00", "Urlaub"))));
    }

    // ------------------------------------------------------------------ rule 6: deleted project

    [Fact]
    public void DeletedProject_SumsTheHoursBookedOnGeloescht()
    {
        var findings = Run(PlausibilityRule.DeletedProject,
            Stored(Mon, ("08:00", "gelöscht"), ("10:00", "ProjA"), ("11:00", "Gelöscht"), ("12:30", "Feierabend")),
            Stored(Tue, ("08:00", "ProjA"), ("12:00", "Feierabend")));

        var f = Assert.Single(findings);
        Assert.Equal(Mon, f.Date);
        Assert.Contains("03:30", f.Message);
    }

    // ------------------------------------------------------------------ rule 7: unusual bookings (hints)

    [Fact]
    public void Unusual_HintsAtWeekendWorkOnlyWhenThereIsNoTarget()
    {
        var saturday = Stored(Sat, ("08:00", "A"), ("10:00", "Feierabend"));

        var hint = Assert.Single(Run(PlausibilityRule.Unusual, [saturday], Sat, Sat));
        Assert.Equal(PlausibilitySeverity.Hint, hint.Severity);
        Assert.Contains("Samstag", hint.Message);

        Assert.Empty(Run(PlausibilityRule.Unusual, [saturday], Sat, Sat, config: new TargetHoursConfig { Saturday = 4 }));
    }

    [Fact]
    public void Unusual_HintsAtWorkOnAComputedHoliday()
    {
        var day = Stored(new DateTime(2026, 5, 1), ("08:00", "A"), ("12:00", "Feierabend"));
        var config = new TargetHoursConfig { HolidayRegion = "DE-NW" };

        var hint = Assert.Single(Run(PlausibilityRule.Unusual, [day], day.Date, day.Date, config: config, today: new DateTime(2026, 6, 1)));
        Assert.Contains("Tag der Arbeit", hint.Message);

        Assert.Empty(Run(PlausibilityRule.Unusual, [day], day.Date, day.Date, today: new DateTime(2026, 6, 1))); // holidays off: a plain Friday
    }

    [Fact]
    public void Unusual_HintsAtWorkOnAFullDayAbsence()
    {
        // Urlaub is a block plus a cap row; work is added by a second booking at another time of the day.
        var full = new PlausibilityDay(Mon,
        [
            new StoredRow(new(6, 0, 0), new(8, 0, 0), TimeSpan.FromHours(2), "ProjA"),
            new StoredRow(new(8, 0, 0), new(16, 0, 0), TimeSpan.FromHours(8), "Urlaub"),
            new StoredRow(new(16, 0, 0), new(16, 0, 0), TimeSpan.Zero, "Urlaub"),
        ]);
        var half = new PlausibilityDay(Tue,
        [
            new StoredRow(new(6, 0, 0), new(10, 0, 0), TimeSpan.FromHours(4), "ProjA"),
            new StoredRow(new(10, 0, 0), new(14, 0, 0), TimeSpan.FromHours(4), "Urlaub"),
            new StoredRow(new(14, 0, 0), new(14, 0, 0), TimeSpan.Zero, "Urlaub"),
        ]);

        var findings = Run(PlausibilityRule.Unusual, [full, half], Mon, Tue);

        var f = Assert.Single(findings);
        Assert.Equal(Mon, f.Date);
        Assert.Contains("Urlaub", f.Message);
    }

    [Fact]
    public void Unusual_PlainWeekdayHasNoHint()
    {
        Assert.Empty(Run(PlausibilityRule.Unusual, Stored(Mon, ("08:00", "A"), ("16:00", "Feierabend"))));
    }

    // ------------------------------------------------------------------ rule 8: broken rows

    [Fact]
    public void BrokenRows_FlagsDuplicateStartTimes()
    {
        var findings = Run(PlausibilityRule.BrokenRows, Stored(Mon, ("08:00", "ProjA"), ("08:00", "ProjB"), ("12:00", "Feierabend")));

        var f = Assert.Single(findings); // the zero-length block of the duplicate is not reported a second time
        Assert.Equal(PlausibilitySeverity.Error, f.Severity);
        Assert.Contains("Doppelte Startzeit", f.Message);
    }

    [Fact]
    public void BrokenRows_FlagsABlockWithoutDurationButNotTheCapRow()
    {
        var day = new PlausibilityDay(Mon,
        [
            new StoredRow(new(8, 0, 0), new(12, 0, 0), TimeSpan.FromHours(4), "ProjA"),
            new StoredRow(new(12, 0, 0), new(12, 0, 0), TimeSpan.Zero, "Pause"),
            new StoredRow(new(12, 0, 0), new(16, 0, 0), TimeSpan.FromHours(4), "ProjA"), // starts at 12:00 too: duplicate start
            new StoredRow(new(16, 0, 0), new(16, 0, 0), TimeSpan.Zero, "Feierabend"),
        ]);
        var noDuplicate = new PlausibilityDay(Tue,
        [
            new StoredRow(new(8, 0, 0), new(12, 0, 0), TimeSpan.FromHours(4), "ProjA"),
            new StoredRow(new(12, 0, 0), new(12, 0, 0), TimeSpan.Zero, "Pause"),
            new StoredRow(new(13, 0, 0), new(16, 0, 0), TimeSpan.FromHours(3), "ProjA"),
            new StoredRow(new(16, 0, 0), new(16, 0, 0), TimeSpan.Zero, "Feierabend"),
        ]);

        var findings = Run(PlausibilityRule.BrokenRows, [day, noDuplicate], Mon, Tue);

        Assert.Equal(2, findings.Count);
        Assert.Equal(Mon, findings[0].Date);
        Assert.Contains("Doppelte Startzeit", findings[0].Message);
        Assert.Equal(Tue, findings[1].Date);
        Assert.Contains("ohne Dauer", findings[1].Message);
    }

    [Fact]
    public void BrokenRows_FlagsANegativeDuration()
    {
        var day = new PlausibilityDay(Mon,
        [
            new StoredRow(new(12, 0, 0), new(8, 0, 0), TimeSpan.FromHours(-4), "ProjA"),
            new StoredRow(new(8, 0, 0), new(8, 0, 0), TimeSpan.Zero, "Feierabend"),
        ]);

        Assert.Contains(Run(PlausibilityRule.BrokenRows, day), f => f.Severity == PlausibilitySeverity.Error && f.Message.Contains("Endzeit vor Startzeit"));
    }

    [Fact]
    public void BrokenRows_FlagsAPastDayWithOnlyPauseButNotToday()
    {
        var findings = Run(PlausibilityRule.BrokenRows, Stored(Mon, ("08:00", "Pause"), ("09:00", "Feierabend")));
        Assert.Contains("nur Pause", Assert.Single(findings).Message);

        Assert.Empty(Run(PlausibilityRule.BrokenRows, Stored(Today, ("08:00", "Pause"), ("09:00", "Feierabend"))));
    }

    [Fact]
    public void BrokenRows_AcceptsOrdinaryDays()
    {
        Assert.Empty(Run(PlausibilityRule.BrokenRows,
            Stored(Mon, ("08:00", "A"), ("12:00", "Pause"), ("12:30", "A"), ("17:00", "Feierabend")),
            Stored(Tue, ("08:00", "Urlaub"), ("16:00", "Urlaub"))));
    }

    // ------------------------------------------------------------------ Run, options

    [Fact]
    public void Run_EmptyPeriodGivesNoFindings()
    {
        var context = new PlausibilityContext([], Mon, Today, Today, null, new TargetHoursConfig(), PlausibilityOptions.Default);
        Assert.Empty(PlausibilityCheck.Run(context));

        var oneDay = new PlausibilityContext([], Mon, Mon, Today, Mon, new TargetHoursConfig(), PlausibilityOptions.Default);
        Assert.Single(PlausibilityCheck.Run(oneDay)); // the only finding: Monday is a missing working day
    }

    [Fact]
    public void Run_SortsByDateThenSeverityAndOnlyReportsThePeriod()
    {
        var days = new[]
        {
            Stored(Tue, ("06:00", "A"), ("18:30", "Pause")),     // 12:30 h: ArbZG error + no Feierabend warning
            Stored(Mon, ("08:00", "A"), ("12:00", "Pause")),     // no Feierabend
        };
        var context = new PlausibilityContext(days, Tue, Today, Today, Mon, new TargetHoursConfig(), PlausibilityOptions.Default);

        var findings = PlausibilityCheck.Run(context);

        Assert.All(findings, f => Assert.True(f.Date >= Tue));
        Assert.Equal(findings.OrderBy(f => f.Date).ThenBy(f => f.Severity).ToList(), findings.ToList());
        Assert.Equal(PlausibilitySeverity.Error, findings[0].Severity);
    }

    [Fact]
    public void Run_SkipsDisabledRules()
    {
        var day = Stored(Mon, ("08:00", "A"), ("12:00", "Pause"));
        var all = new PlausibilityContext([day], Mon, Mon, Today, Mon, new TargetHoursConfig(), PlausibilityOptions.Default);
        var none = new PlausibilityContext([day], Mon, Mon, Today, Mon, new TargetHoursConfig(),
            PlausibilityOptions.FromStored(PlausibilityOptions.SerializeDisabled(Enum.GetValues<PlausibilityRule>()), 6));

        Assert.NotEmpty(PlausibilityCheck.Run(all));
        Assert.Empty(PlausibilityCheck.Run(none));
    }

    [Fact]
    public void Options_StoreAndParseTheDisabledRules()
    {
        string stored = PlausibilityOptions.SerializeDisabled([PlausibilityRule.LongBlock, PlausibilityRule.NoFeierabend, PlausibilityRule.LongBlock]);
        Assert.Equal("NoFeierabend,LongBlock", stored);

        var options = PlausibilityOptions.FromStored(stored + ",NotARule", 8);
        Assert.DoesNotContain(PlausibilityRule.NoFeierabend, options.Enabled);
        Assert.DoesNotContain(PlausibilityRule.LongBlock, options.Enabled);
        Assert.Equal(Enum.GetValues<PlausibilityRule>().Length - 2, options.Enabled.Count);
        Assert.Equal(8, options.LongBlockHours);

        Assert.Equal(PlausibilityOptions.DefaultLongBlockHours, PlausibilityOptions.FromStored("", 0).LongBlockHours);
        Assert.Equal(PlausibilityOptions.DefaultLongBlockHours, PlausibilityOptions.FromStored(null, double.NaN).LongBlockHours);
        Assert.Equal(Enum.GetValues<PlausibilityRule>().Length, PlausibilityOptions.FromStored(null, 6).Enabled.Count);
    }

    [Fact]
    public void EveryRuleHasATitleAndADescription()
    {
        foreach (var rule in Enum.GetValues<PlausibilityRule>())
        {
            Assert.False(string.IsNullOrWhiteSpace(PlausibilityCheck.Title(rule)));
            Assert.False(string.IsNullOrWhiteSpace(PlausibilityCheck.Description(rule)));
        }
    }

    // ------------------------------------------------------------------ the database read

    [Fact]
    public void LoadDayRows_ReturnsTheStoredRowsPerDateInOrderWithTheCapRow()
    {
        using var db = new TestDatabase();
        db.SaveDay(Tue, ("08:00", "ProjA"), ("12:00", "Feierabend"));
        db.SaveDay(Mon, ("08:00", "ProjA"), ("12:00", "Pause"), ("12:30", "ProjB"), ("17:00", "Feierabend"));
        db.SaveDay(new DateTime(2026, 4, 1), ("08:00", "ProjA"), ("12:00", "Feierabend"));

        var days = DatabaseService.LoadDayRows(db.DbPath, Mon, Fri);

        Assert.Equal([Mon, Tue], days.Select(d => d.Date).ToArray());
        var monday = days[0].Rows;
        Assert.Equal(["ProjA", "Pause", "ProjB", "Feierabend"], monday.Select(r => r.Project).ToArray());
        Assert.Equal(TimeSpan.FromHours(4), monday[0].Duration);
        Assert.Equal(TimeSpan.Zero, monday[^1].Duration);
        Assert.Equal(monday[^1].Start, monday[^1].End);
    }

    [Fact]
    public void LoadDayRows_ObservesCancellation()
    {
        using var db = new TestDatabase();
        db.SaveDay(Mon, ("08:00", "ProjA"), ("12:00", "Feierabend"));
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() => DatabaseService.LoadDayRows(db.DbPath, Mon, Fri, cts.Token));
    }

    [Fact]
    public void Service_ChecksADatabaseIncludingTheDayBeforeThePeriod()
    {
        using var db = new TestDatabase();
        db.SetTargetHours(new TargetHoursConfig());
        db.SaveDay(Mon, ("12:00", "ProjA"), ("21:00", "Feierabend"));                                // ends 21:00
        db.SaveDay(Tue, ("06:30", "ProjA"), ("12:00", "Pause"), ("12:30", "ProjA"), ("15:00", "Feierabend")); // starts 06:30: 9:30 h rest
        db.SaveDay(Thu, ("08:00", "ProjA"), ("12:00", "Pause"));                                      // no Feierabend

        var findings = PlausibilityService.Check(db.DbPath, Tue, new DateTime(2026, 3, 8), Today, PlausibilityOptions.Default);

        Assert.Contains(findings, f => f.Date == Tue && f.Rule == PlausibilityRule.RestPeriod);
        Assert.Contains(findings, f => f.Date == Thu && f.Rule == PlausibilityRule.NoFeierabend);
        Assert.Contains(findings, f => f.Date == Wed && f.Rule == PlausibilityRule.MissingDay);
        Assert.DoesNotContain(findings, f => f.Date == Mon);
    }

    [Fact]
    public void Service_ReturnsNothingWithoutADatabase()
    {
        Assert.Empty(PlausibilityService.Check(string.Empty, Mon, Today, Today, PlausibilityOptions.Default));
        Assert.Empty(PlausibilityService.Check(Path.Combine(Path.GetTempPath(), "does-not-exist-" + Guid.NewGuid().ToString("N")), Mon, Today, Today, PlausibilityOptions.Default));
    }
}
