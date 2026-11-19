using ArbeitszeitBericht.Helpers;

namespace ArbeitszeitBericht.Tests;

public class TrackerStyleTests
{
    private static TimeSpan T(string text) => TimeSpan.Parse(text);

    private static List<(string Time, string Project)> Rows(params (string Time, string Project)[] rows) => rows.ToList();

    private static TimelineLayout Build(List<(string Time, string Project)> rows, string now, double target = 8)
    {
        var status = LiveTracker.Compute(rows, T(now), target, false, true);
        return TrackerTimeline.Build(rows, T(now), status)!;
    }

    [Theory]
    [InlineData("Line", TrackerStyle.Line)]
    [InlineData("timeline", TrackerStyle.Timeline)]
    [InlineData("Label", TrackerStyle.Label)]
    [InlineData("Ring", TrackerStyle.Line)]      // the removed style: a saved "Ring" falls back to Linie
    [InlineData("", TrackerStyle.Line)]
    [InlineData(null, TrackerStyle.Line)]
    [InlineData("Countdown", TrackerStyle.Line)]
    [InlineData("7", TrackerStyle.Line)]
    public void ParseStyle_FallsBackToLine(string? text, TrackerStyle expected)
    {
        Assert.Equal(expected, TrackerTimeline.ParseStyle(text));
    }

    [Fact]
    public void NoTimedRows_NoTimeline()
    {
        var rows = Rows(("", "ProjA"));
        var status = LiveTracker.Compute(rows, T("08:00"), 8, false, true);

        Assert.Null(TrackerTimeline.Build(rows, T("08:00"), status));
    }

    [Fact]
    public void RunningDay_SpansToTheEstimatedEnd()
    {
        // 08:00 - 10:00 ProjA, 10:00 - now (12:00) ProjB: 4 h done, 4 h + 30 min break to go -> ends 16:30.
        var layout = Build(Rows(("08:00", "ProjA"), ("10:00", "ProjB")), "12:00");

        Assert.Equal(T("08:00"), layout.From);
        Assert.Equal(T("16:30"), layout.To);
        Assert.Equal(2, layout.Segments.Count);
        Assert.Equal(0.0, layout.Segments[0].Start, 3);
        Assert.Equal(2.0 / 8.5, layout.Segments[0].End, 3);
        Assert.Equal("ProjB", layout.Segments[1].Project);
        Assert.Equal(4.0 / 8.5, layout.Segments[1].End, 3);   // the running block reaches "now"
        Assert.Equal(4.0 / 8.5, layout.Now, 3);
        Assert.Null(layout.TargetReached);
    }

    [Fact]
    public void Pause_IsItsOwnKind_AndFeierabendIsNotDrawn()
    {
        var rows = Rows(("08:00", "ProjA"), ("12:00", "Pause"), ("12:30", "Urlaub"), ("13:00", "ProjA"), ("17:00", "Feierabend"));
        var layout = Build(rows, "19:00");

        Assert.Equal(new[] { TimelineSegmentKind.Work, TimelineSegmentKind.Pause, TimelineSegmentKind.Absence, TimelineSegmentKind.Work },
            layout.Segments.Select(s => s.Kind));
        // Finished: the bar ends at Feierabend, not at "now".
        Assert.Equal(T("17:00"), layout.To);
        Assert.Equal(1.0, layout.Now, 3);
    }

    [Fact]
    public void OverTarget_MarksWhereTheTargetWasReached()
    {
        // 07:00 - 12:00, Pause, 12:30 - 17:30: 10 h, the 8 h were reached at 15:30.
        var layout = Build(Rows(("07:00", "ProjA"), ("12:00", "Pause"), ("12:30", "ProjB")), "17:30");

        Assert.Equal(T("17:30"), layout.To);
        Assert.Equal((15.5 - 7) / 10.5, layout.TargetReached!.Value, 3);
    }

    [Fact]
    public void ProjectColors_AreStableAndCaseInsensitive()
    {
        Assert.Equal(ProjectColors.IndexFor("Kunde X"), ProjectColors.IndexFor("kunde x "));
        Assert.Same(ProjectColors.ForName("Kunde X"), ProjectColors.ForName("Kunde X"));
        Assert.InRange(ProjectColors.IndexFor(null), 0, ProjectColors.PaletteHex.Count - 1);
        // Not every name on the same color.
        var indexes = new[] { "A", "B", "C", "D", "E", "F", "G", "H" }.Select(ProjectColors.IndexFor).Distinct().Count();
        Assert.True(indexes > 1);
    }
}
