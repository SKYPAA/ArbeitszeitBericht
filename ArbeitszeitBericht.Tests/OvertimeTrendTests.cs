using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Tests;

public class OvertimeTrendTests
{
    private static readonly DateTime Mon = new(2026, 3, 2);

    private static DayBalance Day(DateTime date, double workHours, double creditHours = 0, double targetHours = 8) =>
        new(date, TimeSpan.FromHours(workHours), TimeSpan.FromHours(creditHours), TimeSpan.FromHours(targetHours));

    [Fact]
    public void OnePointPerCalendarDay_DaysWithoutEntriesKeepTheBalance()
    {
        var balances = new[] { Day(Mon, 9), Day(Mon.AddDays(3), 7) };   // Mon +1, Thu -1

        var points = OvertimeTrend.Build(Mon, Mon.AddDays(4), new DateTime(2026, 12, 31), balances, TimeSpan.FromHours(5));

        Assert.Equal(5, points.Count);
        Assert.Equal(new[] { 6.0, 6.0, 6.0, 5.0, 5.0 }, points.Select(p => p.Balance.TotalHours));
        Assert.Equal(new[] { 1.0, 0.0, 0.0, -1.0, 0.0 }, points.Select(p => p.DayDelta.TotalHours));
        Assert.Equal(Enumerable.Range(0, 5).Select(i => Mon.AddDays(i)), points.Select(p => p.Date));
    }

    [Fact]
    public void TheSeriesEndsAtToday()
    {
        var points = OvertimeTrend.Build(Mon, Mon.AddDays(30), Mon.AddDays(2), new[] { Day(Mon, 8) }, TimeSpan.Zero);

        Assert.Equal(3, points.Count);
        Assert.Equal(Mon.AddDays(2), points[^1].Date);
    }

    [Fact]
    public void AnEarlierEndOfThePeriodWins()
    {
        var points = OvertimeTrend.Build(Mon, Mon.AddDays(1), new DateTime(2030, 1, 1), new[] { Day(Mon, 8) }, TimeSpan.Zero);

        Assert.Equal(2, points.Count);
    }

    [Fact]
    public void APeriodInTheFuture_HasNoPoints()
    {
        var points = OvertimeTrend.Build(Mon.AddDays(10), Mon.AddDays(20), Mon, Array.Empty<DayBalance>(), TimeSpan.FromHours(3));

        Assert.Empty(points);
    }

    [Fact]
    public void ASingleDay_IsOnePoint()
    {
        var points = OvertimeTrend.Build(Mon, Mon, new DateTime(2026, 12, 31), new[] { Day(Mon, 10) }, TimeSpan.FromHours(-2));

        var point = Assert.Single(points);
        Assert.Equal(0.0, point.Balance.TotalHours);
    }

    [Fact]
    public void SeveralRecordsOfOneDay_AreAdded()
    {
        var points = OvertimeTrend.Build(Mon, Mon.AddDays(1), new DateTime(2026, 12, 31), new[] { Day(Mon, 9), Day(Mon, 8.5) }, TimeSpan.Zero);

        Assert.Equal(1.5, points[0].DayDelta.TotalHours);
        Assert.Equal(1.5, points[1].Balance.TotalHours);
    }

    [Fact]
    public void NegativeBalances_Work()
    {
        var points = OvertimeTrend.Build(Mon, Mon.AddDays(1), new DateTime(2026, 12, 31), new[] { Day(Mon, 0, 0, 8), Day(Mon.AddDays(1), 4) }, TimeSpan.Zero);

        Assert.Equal(new[] { -8.0, -12.0 }, points.Select(p => p.Balance.TotalHours));
    }

    [Fact]
    public void FirstDayWithEntries_SkipsTheLeadingEmptyDays()
    {
        var balances = new[] { Day(Mon.AddDays(5), 8), Day(Mon.AddDays(3), 8) };

        Assert.Equal(Mon.AddDays(3), OvertimeTrend.FirstDayWithEntries(Mon, balances));
        Assert.Equal(Mon, OvertimeTrend.FirstDayWithEntries(Mon, Array.Empty<DayBalance>()));
        Assert.Equal(Mon.AddDays(3), OvertimeTrend.FirstDayWithEntries(Mon.AddDays(3), balances));   // never before the period's own start
        Assert.Equal(Mon.AddDays(10), OvertimeTrend.FirstDayWithEntries(Mon.AddDays(10), balances)); // entries before the period start are ignored
    }
}

public class OvertimeBalanceTests
{
    [Fact]
    public void WithoutEntries_ItIsTheInitialBalance()
    {
        using var db = new TestDatabase();
        db.SetTargetHours(new TargetHoursConfig { InitialOvertimeHours = 7.5 });

        Assert.Equal(TimeSpan.FromHours(7.5), DatabaseService.GetOvertimeBalanceBefore(db.DbPath, new DateTime(2026, 3, 4)));
    }

    [Fact]
    public void BeforeTheFirstEntry_ItIsTheInitialBalance()
    {
        using var db = new TestDatabase();
        SampleData.BuildCharacterizationWeek(db);   // initial 5 h, first entry Mon 2026-03-02

        Assert.Equal(TimeSpan.FromHours(5), DatabaseService.GetOvertimeBalanceBefore(db.DbPath, SampleData.Monday));
        Assert.Equal(TimeSpan.FromHours(5), DatabaseService.GetOvertimeBalanceBefore(db.DbPath, SampleData.Monday.AddDays(-30)));
    }

    [Theory]
    [InlineData(2, 5.5)]    // through Monday the 2nd: initial 5 + Monday's +0:30
    [InlineData(3, 1.5)]    // through Tuesday: + Tuesday's -4:00
    [InlineData(4, 1.5)]    // through Wednesday: Urlaub is neutral
    [InlineData(5, -6.5)]   // through Thursday: Freizeitausgleich is -8:00
    [InlineData(6, -6.5)]   // through Friday: Feiertag is neutral
    [InlineData(7, -4.5)]   // through Saturday: +2:00 (no target)
    public void SumsTheDeltasOfEveryDayUpToThatOne(int lastDayOfMarch, double expectedHours)
    {
        using var db = new TestDatabase();
        SampleData.BuildCharacterizationWeek(db);

        var balance = DatabaseService.GetOvertimeBalanceBefore(db.DbPath, new DateTime(2026, 3, lastDayOfMarch + 1));

        Assert.Equal(TimeSpan.FromHours(expectedHours), balance);
    }

    [Fact]
    public void TheBalanceAfterTheWholeWeek_EqualsThePeriodSummaryBalance()
    {
        using var db = new TestDatabase();
        SampleData.BuildCharacterizationWeek(db);

        var summary = DatabaseService.CalculatePeriodSummary(db.DbPath, SampleData.Monday, SampleData.Saturday);

        Assert.Equal(summary.TotalOvertimeBalance, DatabaseService.GetOvertimeBalanceBefore(db.DbPath, SampleData.Saturday.AddDays(1)));
    }

    [Fact]
    public void BalanceBefore_PlusThePeriodsDelta_IsTheBalanceAfterIt()
    {
        using var db = new TestDatabase();
        SampleData.BuildCharacterizationWeek(db);
        var from = new DateTime(2026, 3, 4);
        var to = new DateTime(2026, 3, 6);

        var delta = DatabaseService.CalculatePeriodSummary(db.DbPath, from, to).OvertimeDelta;

        Assert.Equal(DatabaseService.GetOvertimeBalanceBefore(db.DbPath, to.AddDays(1)),
                     DatabaseService.GetOvertimeBalanceBefore(db.DbPath, from) + delta);
    }

    [Fact]
    public void PeriodDeltaIsTheSumOfTheDayDeltas_ForAnyPeriod()
    {
        using var db = new TestDatabase();
        SampleData.BuildCharacterizationWeek(db);

        foreach (var (from, to) in new[] { (SampleData.Monday, SampleData.Friday), (SampleData.Tuesday, SampleData.Thursday), (SampleData.Wednesday, SampleData.Wednesday) })
        {
            var summary = DatabaseService.CalculatePeriodSummary(db.DbPath, from, to);
            Assert.Equal(summary.OvertimeDelta, summary.DayBalances.Aggregate(TimeSpan.Zero, (sum, d) => sum + d.Delta));
        }
    }

    // The day deltas are cached per database (performance): every write and every target-hours change
    // must still show up in the next balance.
    [Fact]
    public void TheCachedBalance_FollowsSavesAndTargetHourChanges()
    {
        using var db = new TestDatabase();
        SampleData.BuildCharacterizationWeek(db);
        var after = SampleData.Saturday.AddDays(1);
        Assert.Equal(TimeSpan.FromHours(-4.5), DatabaseService.GetOvertimeBalanceBefore(db.DbPath, after));   // fills the cache

        db.SaveDay(SampleData.Tuesday, ("08:00", "ProjA"), ("16:00", "Feierabend"));   // Tuesday 4:00 -> 8:00 work
        Assert.Equal(TimeSpan.FromHours(-0.5), DatabaseService.GetOvertimeBalanceBefore(db.DbPath, after));

        var config = DatabaseService.GetTargetHoursConfig(db.DbPath);
        config.InitialOvertimeHours = 0;
        config.Tuesday = 6;   // Tuesday now +2:00 instead of 0:00
        db.SetTargetHours(config);
        Assert.Equal(TimeSpan.FromHours(-3.5), DatabaseService.GetOvertimeBalanceBefore(db.DbPath, after));
    }

    [Fact]
    public void TheCachedBalance_MatchesAFreshReadForEveryDate()
    {
        using var db = new TestDatabase();
        SampleData.BuildCharacterizationWeek(db);
        var dates = Enumerable.Range(-3, 14).Select(i => SampleData.Monday.AddDays(i)).ToList();

        var warm = dates.Select(d => DatabaseService.GetOvertimeBalanceBefore(db.DbPath, d)).ToList();
        DatabaseService.InvalidateReadCache(db.DbPath);
        var cold = dates.Select(d => { DatabaseService.InvalidateReadCache(db.DbPath); return DatabaseService.GetOvertimeBalanceBefore(db.DbPath, d); }).ToList();

        Assert.Equal(cold, warm);
    }

    [Fact]
    public void TheTrendEndsOnTheRealBalance_NotOnTheCardValue()
    {
        using var db = new TestDatabase();
        SampleData.BuildCharacterizationWeek(db);
        var from = new DateTime(2026, 3, 4);   // a period that does not start at the first entry
        var to = new DateTime(2026, 3, 7);

        var summary = DatabaseService.CalculatePeriodSummary(db.DbPath, from, to);
        var start = DatabaseService.GetOvertimeBalanceBefore(db.DbPath, from);
        var points = OvertimeTrend.Build(from, to, new DateTime(2026, 12, 31), summary.DayBalances, start);

        // The card shows the initial 5 h plus the period's own delta; the trend carries on from the real balance.
        Assert.Equal(DatabaseService.GetOvertimeBalanceBefore(db.DbPath, to.AddDays(1)), points[^1].Balance);
        Assert.NotEqual(summary.TotalOvertimeBalance, points[^1].Balance);
        Assert.Equal(4, points.Count);
    }
}
