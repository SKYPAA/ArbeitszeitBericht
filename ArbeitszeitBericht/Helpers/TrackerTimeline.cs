using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Helpers
{
    /// <summary>How the collapsed live tracker looks (setting EdgeTrackerStyle).</summary>
    public enum TrackerStyle
    {
        /// <summary>Thin progress bar in the heatmap color (the original look).</summary>
        Line,
        /// <summary>A slightly wider bar showing the day's blocks in project colors, breaks in the warning color.</summary>
        Timeline,
        /// <summary>A small tab with the worked time, the target and the current project.</summary>
        Label
    }

    public enum TimelineSegmentKind
    {
        Work,
        Absence,
        Pause
    }

    /// <summary>One block of the day on the timeline bar; Start/End are 0..1 along the bar.</summary>
    public readonly record struct TimelineSegment(double Start, double End, string Project, TimelineSegmentKind Kind);

    /// <summary>
    /// The day as the "Zeitleiste" style draws it. The bar spans from the first entry to the later of "now" (or
    /// Feierabend) and the estimated end of the day, so it fills up as the day goes on; <see cref="Now"/> is where
    /// the day stands, <see cref="TargetReached"/> where the target was reached (null until then).
    /// </summary>
    public sealed record TimelineLayout(IReadOnlyList<TimelineSegment> Segments, double Now, double? TargetReached, TimeSpan From, TimeSpan To);

    public static class TrackerTimeline
    {
        /// <summary>The stored setting; anything unknown is the default <see cref="TrackerStyle.Line"/>.</summary>
        public static TrackerStyle ParseStyle(string? text) =>
            Enum.TryParse(text, ignoreCase: true, out TrackerStyle style) && Enum.IsDefined(style) ? style : TrackerStyle.Line;

        /// <summary>The German name shown in the settings and the strip's context menu.</summary>
        public static string DisplayName(TrackerStyle style) => style switch
        {
            TrackerStyle.Timeline => "Zeitleiste",
            TrackerStyle.Label => "Anzeige",
            _ => "Linie"
        };

        /// <summary>The blocks of the day for the timeline bar, or null when no row has a time yet.</summary>
        public static TimelineLayout? Build(IReadOnlyList<(string Time, string Project)> rows, TimeSpan now, TrackerStatus status)
        {
            var timed = new List<(TimeSpan Time, string Project)>();
            foreach (var (time, project) in rows)
            {
                if (TimeEntryItem.TryParseTime(time ?? string.Empty, out var t))
                {
                    timed.Add((t, (project ?? string.Empty).Trim()));
                }
            }
            if (timed.Count == 0) return null;

            bool running = status.State is TrackerState.Working or TrackerState.OnBreak;
            TimeSpan from = timed[0].Time;
            TimeSpan last = timed[^1].Time;
            TimeSpan dayEnd = running && now > last ? now : last;
            TimeSpan to = status.EstimatedEnd is TimeSpan end && end > dayEnd ? end : dayEnd;
            if (to <= from) to = from + TimeSpan.FromMinutes(1);

            double span = (to - from).TotalMinutes;
            double Pos(TimeSpan t) => Math.Clamp((t - from).TotalMinutes / span, 0.0, 1.0);

            var segments = new List<TimelineSegment>();
            for (int i = 0; i < timed.Count; i++)
            {
                TimeSpan start = timed[i].Time;
                TimeSpan stop = i + 1 < timed.Count ? timed[i + 1].Time : (running ? dayEnd : start);
                if (stop <= start) continue;

                string project = timed[i].Project;
                if (string.IsNullOrEmpty(project) || LiveTracker.IsFeierabend(project)) continue;

                var kind = LiveTracker.IsPause(project) ? TimelineSegmentKind.Pause
                    : DatabaseService.IsAbsenceProject(project) ? TimelineSegmentKind.Absence
                    : TimelineSegmentKind.Work;
                segments.Add(new TimelineSegment(Pos(start), Pos(stop), project, kind));
            }

            double? target = status.TargetReachedAt is TimeSpan reached ? Pos(reached) : null;
            return new TimelineLayout(segments, Pos(dayEnd), target, from, to);
        }
    }
}
