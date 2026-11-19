using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Helpers
{
    /// <summary>What the day looks like right now, from the point of view of its last row.</summary>
    public enum TrackerState
    {
        /// <summary>No row with a time yet.</summary>
        NotStarted,
        /// <summary>The last row is a work project: its time is running.</summary>
        Working,
        /// <summary>The last row is "Pause".</summary>
        OnBreak,
        /// <summary>The last row is an absence (Urlaub, Krankheit, ...).</summary>
        Absent,
        /// <summary>The last row is "Feierabend".</summary>
        Finished
    }

    /// <summary>The live numbers of one day for the edge tracker. All times are times of day / durations.</summary>
    public sealed record TrackerStatus(
        TrackerState State,
        string? CurrentProject,
        TimeSpan? CurrentSince,
        TimeSpan CurrentElapsed,
        TimeSpan Work,
        TimeSpan Breaks,
        TimeSpan AbsenceCredit,
        TimeSpan Target,
        TimeSpan Remaining,
        TimeSpan? EstimatedEnd,
        TimeSpan MissingBreak,
        string? BreakHint,
        bool BreakHintSevere,
        TimeSpan? TargetReachedAt = null)
    {
        /// <summary>Work plus absence credit: what counts against the target.</summary>
        public TimeSpan Credited => Work + AbsenceCredit;

        /// <summary>Overtime of this day alone (may be negative).</summary>
        public TimeSpan Delta => Credited - Target;

        /// <summary>0..1 share of the target reached (1 on a day without target as soon as anything was worked).</summary>
        public double Progress => Target > TimeSpan.Zero
            ? Math.Clamp(Credited.TotalMinutes / Target.TotalMinutes, 0.0, 1.0)
            : (Credited > TimeSpan.Zero ? 1.0 : 0.0);

        /// <summary>
        /// Once the target is exceeded the bar is full and stands for the whole credited time; this is where on it
        /// (0..1) the target was reached, e.g. 0.8 for 10 h of 8 h. Null while the target is not exceeded (or 0).
        /// </summary>
        public double? TargetMarker => Target > TimeSpan.Zero && Credited > Target
            ? Target.TotalMinutes / Credited.TotalMinutes
            : null;
    }

    /// <summary>How a tracker action changes the rows of the day.</summary>
    public enum TrackerEditKind
    {
        /// <summary>A new row (time, project) at the end.</summary>
        Appended,
        /// <summary>The last row had no time: it gets the time and the project.</summary>
        FilledLast,
        /// <summary>The time is not later than the last row's (e.g. rounding): the last row gets the new project.</summary>
        ChangedLastProject,
        /// <summary>"Feierabend" again while the day already ends with it: its time moves to now.</summary>
        MovedFeierabend,
        /// <summary>Nothing to do (<see cref="TrackerEdit.Message"/> says why).</summary>
        Unchanged
    }

    public sealed record TrackerEdit(TrackerEditKind Kind, TimeSpan Time, string Message);

    /// <summary>
    /// The pure logic behind the edge tracker (<see cref="Views.EdgeTrackerWindow"/>): the live status of a day
    /// from its rows (time, project) as the editor holds them, and how "switch to project X now" changes those
    /// rows. The rows are in editor form: each row starts a segment that lasts until the next row's time; the
    /// last row is open (it runs until now).
    /// </summary>
    public static class LiveTracker
    {
        public const string Pause = "Pause";
        public const string Feierabend = "Feierabend";

        // How long before an ArbZG limit the tracker starts to warn.
        private static readonly TimeSpan HintLead = TimeSpan.FromMinutes(15);

        public static bool IsPause(string? project) => string.Equals(project?.Trim(), Pause, StringComparison.OrdinalIgnoreCase);
        public static bool IsFeierabend(string? project) => string.Equals(project?.Trim(), Feierabend, StringComparison.OrdinalIgnoreCase);

        /// <summary>A project that counts as work: not Pause, not Feierabend, not an absence, not empty.</summary>
        public static bool IsWorkProject(string? project) =>
            !string.IsNullOrWhiteSpace(project) && !IsPause(project) && !IsFeierabend(project) && !DatabaseService.IsAbsenceProject(project);

        /// <summary>The rows that have a valid time, with the time parsed and the project trimmed.</summary>
        internal static List<(TimeSpan Time, string Project)> ParseTimed(IReadOnlyList<(string Time, string Project)> rows)
        {
            var timed = new List<(TimeSpan Time, string Project)>();
            foreach (var (time, project) in rows)
            {
                if (TimeEntryItem.TryParseTime(time ?? string.Empty, out var t))
                {
                    timed.Add((t, (project ?? string.Empty).Trim()));
                }
            }
            return timed;
        }

        /// <summary>
        /// The status of the day at <paramref name="now"/>. Rows without a valid time are ignored.
        /// <paramref name="targetHours"/> is the target of that date (0 on a holiday, see
        /// <see cref="TargetHoursConfig.GetTargetHoursForDate"/>); on a holiday the absence credit is ignored,
        /// like in the period summary. <paramref name="checkBreakRules"/> = the "ArbZG" warnings are on.
        /// </summary>
        public static TrackerStatus Compute(IReadOnlyList<(string Time, string Project)> rows, TimeSpan now, double targetHours, bool isHoliday, bool checkBreakRules)
        {
            var timed = ParseTimed(rows);

            TimeSpan target = TimeSpan.FromHours(Math.Max(0.0, targetHours));
            TimeSpan work = TimeSpan.Zero, breaks = TimeSpan.Zero, credit = TimeSpan.Zero;

            // The time of day at which work + credit reached the target (walking the segments in order).
            TimeSpan counted = TimeSpan.Zero;
            TimeSpan? reachedAt = null;

            void AddSegment(TimeSpan start, string project, TimeSpan duration)
            {
                if (duration <= TimeSpan.Zero) return;
                bool counts = false;
                if (IsPause(project)) breaks += duration;
                else if (IsFeierabend(project) || string.IsNullOrEmpty(project)) { }
                else if (DatabaseService.IsAbsenceProject(project))
                {
                    if (!DatabaseService.IsOvertimeReductionAbsence(project))
                    {
                        credit += duration;
                        counts = !isHoliday;
                    }
                }
                else
                {
                    work += duration;
                    counts = true;
                }

                if (counts)
                {
                    if (reachedAt == null && target > TimeSpan.Zero && counted + duration >= target)
                    {
                        reachedAt = start + (target - counted);
                    }
                    counted += duration;
                }
            }

            for (int i = 0; i + 1 < timed.Count; i++)
            {
                AddSegment(timed[i].Time, timed[i].Project, timed[i + 1].Time - timed[i].Time);
            }

            TrackerState state = TrackerState.NotStarted;
            string? current = null;
            TimeSpan? since = null;
            TimeSpan elapsed = TimeSpan.Zero;

            if (timed.Count > 0)
            {
                var last = timed[^1];
                current = last.Project;
                since = last.Time;
                elapsed = now > last.Time ? now - last.Time : TimeSpan.Zero;

                if (IsFeierabend(last.Project)) state = TrackerState.Finished;
                else if (IsPause(last.Project)) state = TrackerState.OnBreak;
                else if (DatabaseService.IsAbsenceProject(last.Project)) state = TrackerState.Absent;
                else state = TrackerState.Working;

                // The open last segment runs until now (only work and breaks run; an absence row is a booking).
                if (state is TrackerState.Working or TrackerState.OnBreak)
                {
                    AddSegment(last.Time, last.Project, elapsed);
                }
            }

            if (isHoliday) credit = TimeSpan.Zero;

            TimeSpan remaining = target - work - credit;
            if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;

            // The break the law requires for the whole day (work so far + what is still to do).
            TimeSpan required = RequiredBreak(work + remaining);
            TimeSpan missing = required > breaks ? required - breaks : TimeSpan.Zero;

            TimeSpan? end = null;
            if (state is TrackerState.Working or TrackerState.OnBreak && remaining > TimeSpan.Zero)
            {
                TimeSpan candidate = now + remaining + missing;
                if (candidate < TimeSpan.FromDays(1)) end = candidate;
            }

            (string? hint, bool severe) = checkBreakRules ? BreakHintFor(work, breaks, state == TrackerState.Working) : (null, false);

            return new TrackerStatus(state, current, since, elapsed, work, breaks, credit, target, remaining, end, missing, hint, severe, reachedAt);
        }

        /// <summary>ArbZG §4: 30 minutes after more than 6 hours of work, 45 minutes after more than 9.</summary>
        public static TimeSpan RequiredBreak(TimeSpan work) =>
            work > TimeSpan.FromHours(9) ? TimeSpan.FromMinutes(45)
            : work > TimeSpan.FromHours(6) ? TimeSpan.FromMinutes(30)
            : TimeSpan.Zero;

        // A short line for the tracker card. Violations first; "soon" hints only while work is running.
        private static (string?, bool) BreakHintFor(TimeSpan work, TimeSpan breaks, bool running)
        {
            if (work > TimeSpan.FromHours(10)) return ("Höchstarbeitszeit von 10 Std. überschritten", true);

            TimeSpan required = RequiredBreak(work);
            if (required > breaks)
            {
                int minutes = (int)Math.Ceiling((required - breaks).TotalMinutes);
                string limit = required.TotalMinutes >= 45 ? "9" : "6";
                return ($"Pause fehlt: noch {minutes} Min. (ab {limit} Std. Arbeit)", false);
            }

            if (!running) return (null, false);

            if (work > TimeSpan.FromHours(10) - HintLead) return ("Bald 10 Std. – Höchstarbeitszeit", true);
            if (work > TimeSpan.FromHours(9) - HintLead && breaks < TimeSpan.FromMinutes(45)) return ("Bald 9 Std. – 45 Min. Pause fällig", false);
            if (work > TimeSpan.FromHours(6) - HintLead && breaks < TimeSpan.FromMinutes(30)) return ("Bald 6 Std. – 30 Min. Pause fällig", false);
            return (null, false);
        }

        /// <summary>
        /// How "<paramref name="project"/> from <paramref name="time"/> on" changes the rows (nothing is changed
        /// here; <see cref="Apply"/> or the editor carries it out). Rules: an empty last row is filled; a later
        /// time appends a row; a time that is not later than the last row's (rounding, a quick correction)
        /// changes the last row's project instead; "Feierabend" on a day that already ends with it moves it to
        /// now; the same project as the running one changes nothing.
        /// </summary>
        public static TrackerEdit Plan(IReadOnlyList<(string Time, string Project)> rows, TimeSpan time, string project)
        {
            project = (project ?? string.Empty).Trim();
            string timeText = Format(time);

            if (rows.Count == 0)
            {
                return new TrackerEdit(TrackerEditKind.Appended, time, $"{Describe(project)} um {timeText} eingetragen");
            }

            var last = rows[^1];
            if (string.IsNullOrWhiteSpace(last.Time))
            {
                return new TrackerEdit(TrackerEditKind.FilledLast, time, $"{Describe(project)} um {timeText} eingetragen");
            }

            if (!TimeEntryItem.TryParseTime(last.Time, out var lastTime))
            {
                return new TrackerEdit(TrackerEditKind.Unchanged, time, "Der letzte Eintrag hat keine gültige Uhrzeit.");
            }

            bool sameProject = string.Equals(last.Project?.Trim(), project, StringComparison.OrdinalIgnoreCase);

            if (IsFeierabend(project) && sameProject)
            {
                return time > lastTime
                    ? new TrackerEdit(TrackerEditKind.MovedFeierabend, time, $"Feierabend auf {timeText} verschoben")
                    : new TrackerEdit(TrackerEditKind.Unchanged, time, $"Feierabend ist bereits um {Format(lastTime)} eingetragen");
            }

            if (sameProject)
            {
                return new TrackerEdit(TrackerEditKind.Unchanged, time, $"{Describe(project)} läuft bereits seit {Format(lastTime)}");
            }

            if (time > lastTime)
            {
                return new TrackerEdit(TrackerEditKind.Appended, time, $"{Describe(project)} um {timeText} eingetragen");
            }

            return new TrackerEdit(TrackerEditKind.ChangedLastProject, lastTime, $"Eintrag um {Format(lastTime)} auf {Describe(project)} geändert");
        }

        /// <summary>Carries out <paramref name="edit"/> on <paramref name="rows"/> (the database path; the editor does the same on its rows).</summary>
        public static void Apply(List<(string Time, string Project)> rows, TrackerEdit edit, string project)
        {
            project = (project ?? string.Empty).Trim();
            string timeText = Format(edit.Time);
            switch (edit.Kind)
            {
                case TrackerEditKind.Appended:
                    rows.Add((timeText, project));
                    break;
                case TrackerEditKind.FilledLast:
                    rows[^1] = (timeText, project);
                    break;
                case TrackerEditKind.ChangedLastProject:
                    rows[^1] = (rows[^1].Time, project);
                    break;
                case TrackerEditKind.MovedFeierabend:
                    rows[^1] = (timeText, rows[^1].Project);
                    break;
            }
        }

        /// <summary>The last work project before the end of the day (what "Weiter" after a pause resumes), or null.</summary>
        public static string? LastWorkProject(IReadOnlyList<(string Time, string Project)> rows)
        {
            for (int i = rows.Count - 1; i >= 0; i--)
            {
                if (IsWorkProject(rows[i].Project)) return rows[i].Project.Trim();
            }
            return null;
        }

        public static string Format(TimeSpan time) => time.ToString(@"hh\:mm");

        /// <summary>A duration as h:mm (hours may exceed 24), with a sign when <paramref name="signed"/>.</summary>
        public static string FormatDuration(TimeSpan duration, bool signed = false)
        {
            string sign = duration < TimeSpan.Zero ? "−" : (signed ? "+" : string.Empty);
            TimeSpan abs = duration.Duration();
            return $"{sign}{(int)abs.TotalHours}:{abs.Minutes:00}";
        }

        /// <summary>A duration as hh:mm:ss (the "Anzeige" style), with a sign when <paramref name="signed"/>.</summary>
        public static string FormatClock(TimeSpan duration, bool signed = false)
        {
            string sign = duration < TimeSpan.Zero ? "−" : (signed ? "+" : string.Empty);
            TimeSpan abs = duration.Duration();
            return $"{sign}{(int)abs.TotalHours:00}:{abs.Minutes:00}:{abs.Seconds:00}";
        }

        private static string Describe(string project) =>
            IsPause(project) ? "Pause" : IsFeierabend(project) ? "Feierabend" : $"'{project}'";
    }
}
