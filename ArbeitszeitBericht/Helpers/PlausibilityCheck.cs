using System.Globalization;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Helpers
{
    /// <summary>How serious a finding is. The German words are what the view shows.</summary>
    public enum PlausibilitySeverity
    {
        /// <summary>Fehler: the data is wrong or breaks a legal hard limit.</summary>
        Error = 0,
        /// <summary>Warnung: very probably something to fix.</summary>
        Warning = 1,
        /// <summary>Hinweis: unusual, but can be right.</summary>
        Hint = 2
    }

    /// <summary>
    /// The rules of the data check. The name is what is stored in the setting <c>PlausibilityDisabledRules</c>
    /// (the rules hidden in the view's rule filter; the setting name dates from when it was a check box in the settings).
    /// </summary>
    public enum PlausibilityRule
    {
        NoFeierabend,
        MissingDay,
        /// <summary>ArbZG §3: more than 10 hours of work in a day.</summary>
        ArbZgMaxHours,
        /// <summary>ArbZG §4: too little break for the hours worked.</summary>
        ArbZgBreak,
        RestPeriod,
        LongBlock,
        DeletedProject,
        Unusual,
        BrokenRows
    }

    /// <summary>One stored row of a day, exactly as the database holds it (a block from Start to End; the cap row has Start = End and Duration 0).</summary>
    public sealed record StoredRow(TimeSpan Start, TimeSpan End, TimeSpan Duration, string Project);

    /// <summary>All rows of one date, ordered by start time.</summary>
    public sealed record PlausibilityDay(DateTime Date, IReadOnlyList<StoredRow> Rows);

    public sealed record PlausibilityFinding(DateTime Date, PlausibilitySeverity Severity, PlausibilityRule Rule, string Message);

    /// <summary>Which rules run and the one number a rule needs. The app always runs every rule; the view only hides findings.</summary>
    public sealed class PlausibilityOptions
    {
        public const double DefaultLongBlockHours = 6.0;

        public HashSet<PlausibilityRule> Enabled { get; init; } = [.. Enum.GetValues<PlausibilityRule>()];

        /// <summary>A single work block longer than this many hours is reported (rule LongBlock).</summary>
        public double LongBlockHours { get; init; } = DefaultLongBlockHours;

        public static PlausibilityOptions Default => new();

        public static PlausibilityOptions Only(PlausibilityRule rule, double longBlockHours = DefaultLongBlockHours) =>
            new() { Enabled = [rule], LongBlockHours = longBlockHours };

        /// <summary>Every rule on, the "Sehr langer Block" limit from the stored number (invalid values fall back to the default).</summary>
        public static PlausibilityOptions FromStored(double longBlockHours)
        {
            if (double.IsNaN(longBlockHours) || longBlockHours <= 0) longBlockHours = DefaultLongBlockHours;
            return new PlausibilityOptions { LongBlockHours = Math.Min(longBlockHours, 24.0) };
        }

        /// <summary>
        /// The rules named in the stored text (comma-separated; unknown names are ignored). The old combined rule
        /// "ArbZg" (before §3 and §4 were split) stands for both of its successors.
        /// </summary>
        public static List<PlausibilityRule> ParseHidden(string? stored)
        {
            var result = new List<PlausibilityRule>();
            foreach (var part in (stored ?? string.Empty).Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (string.Equals(part, "ArbZg", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var successor in new[] { PlausibilityRule.ArbZgMaxHours, PlausibilityRule.ArbZgBreak })
                    {
                        if (!result.Contains(successor)) result.Add(successor);
                    }
                }
                else if (Enum.TryParse(part, ignoreCase: true, out PlausibilityRule rule) && Enum.IsDefined(rule) && !result.Contains(rule))
                {
                    result.Add(rule);
                }
            }
            return result;
        }

        public static string SerializeHidden(IEnumerable<PlausibilityRule> hidden) =>
            string.Join(",", hidden.Distinct().OrderBy(r => (int)r).Select(r => r.ToString()));
    }

    /// <summary>Everything a rule may look at. Plain data: no database, no settings.</summary>
    public sealed class PlausibilityContext
    {
        public PlausibilityContext(IEnumerable<PlausibilityDay> days, DateTime from, DateTime to, DateTime today, DateTime? earliestEntry, TargetHoursConfig config, PlausibilityOptions options)
        {
            this.Days = [];
            foreach (var day in days) this.Days[day.Date.Date] = day;
            this.From = from.Date;
            this.To = to.Date;
            this.Today = today.Date;
            this.EarliestEntry = earliestEntry?.Date;
            this.Config = config;
            this.Options = options;
        }

        /// <summary>The rows by date. May hold the day BEFORE <see cref="From"/> (the rest-period rule needs it); findings are only reported for From..To.</summary>
        public Dictionary<DateTime, PlausibilityDay> Days { get; }
        public DateTime From { get; }
        public DateTime To { get; }
        public DateTime Today { get; }
        public DateTime? EarliestEntry { get; }
        public TargetHoursConfig Config { get; }
        public PlausibilityOptions Options { get; }

        public bool InRange(DateTime date) => date.Date >= this.From && date.Date <= this.To;

        /// <summary>The days of the period that have rows, in date order.</summary>
        public IEnumerable<PlausibilityDay> PeriodDays() =>
            this.Days.Values.Where(d => this.InRange(d.Date) && d.Rows.Count > 0).OrderBy(d => d.Date);
    }

    /// <summary>
    /// The plausibility check ("Datenprüfung"): one pure function per rule over the rows of a period.
    /// Pause, Feierabend and the absence projects follow the same semantics as
    /// <c>DatabaseService.ReadRange</c> and <see cref="LiveTracker"/> (<see cref="LiveTracker.IsWorkProject"/>,
    /// <see cref="DatabaseService.IsAbsenceProject"/>, the holiday rules of <see cref="TargetHoursConfig"/>).
    /// <para>Today is a day in progress, so it is skipped by the rules that need a finished day: NoFeierabend,
    /// ArbZG §4 break shortage (the §3 maximum is reported even today, it can only get worse), the "only Pause" check
    /// of BrokenRows.</para>
    /// </summary>
    public static class PlausibilityCheck
    {
        public static readonly TimeSpan MinimumRest = TimeSpan.FromHours(11);

        private static readonly IReadOnlyList<(PlausibilityRule Rule, Func<PlausibilityContext, IEnumerable<PlausibilityFinding>> Check)> Rules =
        [
            (PlausibilityRule.NoFeierabend, NoFeierabend),
            (PlausibilityRule.MissingDay, MissingDay),
            (PlausibilityRule.ArbZgMaxHours, ArbZgMaxHours),
            (PlausibilityRule.ArbZgBreak, ArbZgBreak),
            (PlausibilityRule.RestPeriod, RestPeriod),
            (PlausibilityRule.LongBlock, LongBlock),
            (PlausibilityRule.DeletedProject, DeletedProject),
            (PlausibilityRule.Unusual, Unusual),
            (PlausibilityRule.BrokenRows, BrokenRows),
        ];

        /// <summary>German name of a rule (the finding list and its rule filter).</summary>
        public static string Title(PlausibilityRule rule) => rule switch
        {
            PlausibilityRule.NoFeierabend => "Kein Feierabend",
            PlausibilityRule.MissingDay => "Fehlender Arbeitstag",
            PlausibilityRule.ArbZgMaxHours => "Höchstarbeitszeit (ArbZG §3)",
            PlausibilityRule.ArbZgBreak => "Ruhepausen (ArbZG §4)",
            PlausibilityRule.RestPeriod => "Ruhezeit (ArbZG §5)",
            PlausibilityRule.LongBlock => "Sehr langer Block",
            PlausibilityRule.DeletedProject => "Projekt „Gelöscht“",
            PlausibilityRule.Unusual => "Ungewöhnliche Buchung",
            PlausibilityRule.BrokenRows => "Defekte Zeilen",
            _ => rule.ToString()
        };

        /// <summary>One sentence about what a rule finds (tooltip of the rule filter).</summary>
        public static string Description(PlausibilityRule rule) => rule switch
        {
            PlausibilityRule.NoFeierabend => "Ein vergangener Tag mit Arbeit endet nicht mit „Feierabend“.",
            PlausibilityRule.MissingDay => "Ein vergangener Arbeitstag (Soll > 0) ohne jeden Eintrag.",
            PlausibilityRule.ArbZgMaxHours => "Mehr als 10 Std. Arbeit an einem Tag.",
            PlausibilityRule.ArbZgBreak => "Zu wenig Pause: unter 30 Min. bei mehr als 6 Std., unter 45 Min. bei mehr als 9 Std. Arbeit.",
            PlausibilityRule.RestPeriod => "Weniger als 11 Std. zwischen Feierabend und Arbeitsbeginn am nächsten Tag.",
            PlausibilityRule.LongBlock => "Ein einzelner Arbeitsblock ist länger als der eingestellte Wert (vergessener Projektwechsel).",
            PlausibilityRule.DeletedProject => "Buchungen auf „Gelöscht“ (Reste gelöschter Projekte).",
            PlausibilityRule.Unusual => "Arbeit am Wochenende oder Feiertag, oder an einem ganztägig abwesenden Tag.",
            PlausibilityRule.BrokenRows => "Doppelte Startzeiten, Einträge ohne Dauer, Tage mit nur Pause.",
            _ => string.Empty
        };

        public static string SeverityTitle(PlausibilitySeverity severity) => severity switch
        {
            PlausibilitySeverity.Error => "Fehler",
            PlausibilitySeverity.Warning => "Warnung",
            _ => "Hinweis"
        };

        /// <summary>Runs every enabled rule; the result is ordered by date, then severity (errors first), then rule.</summary>
        public static List<PlausibilityFinding> Run(PlausibilityContext context, CancellationToken cancellationToken = default)
        {
            var findings = new List<PlausibilityFinding>();
            foreach (var (rule, check) in Rules)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!context.Options.Enabled.Contains(rule)) continue;
                findings.AddRange(check(context).Where(f => context.InRange(f.Date)));
            }

            return [.. findings.OrderBy(f => f.Date).ThenBy(f => (int)f.Severity).ThenBy(f => (int)f.Rule)];
        }

        // ---------------------------------------------------------------- row helpers

        private static bool IsPause(StoredRow r) => LiveTracker.IsPause(r.Project);
        private static bool IsFeierabend(StoredRow r) => LiveTracker.IsFeierabend(r.Project);
        private static bool IsWork(StoredRow r) => LiveTracker.IsWorkProject(r.Project);
        private static bool IsAbsence(StoredRow r) => DatabaseService.IsAbsenceProject(r.Project);
        private static bool IsDeleted(StoredRow r) => string.Equals(r.Project?.Trim(), "Gelöscht", StringComparison.OrdinalIgnoreCase);

        private static bool HasWork(PlausibilityDay day) => day.Rows.Any(r => IsWork(r) && r.Duration > TimeSpan.Zero);

        private static TimeSpan WorkOf(PlausibilityDay day) =>
            day.Rows.Where(r => IsWork(r) && r.Duration > TimeSpan.Zero).Aggregate(TimeSpan.Zero, (sum, r) => sum + r.Duration);

        private static TimeSpan BreakOf(PlausibilityDay day) =>
            day.Rows.Where(r => IsPause(r) && r.Duration > TimeSpan.Zero).Aggregate(TimeSpan.Zero, (sum, r) => sum + r.Duration);

        /// <summary>The cap row: the last row of a day when it has Start = End and no duration.</summary>
        private static bool IsCap(PlausibilityDay day, int index) =>
            index == day.Rows.Count - 1 && day.Rows[index].Duration == TimeSpan.Zero && day.Rows[index].Start == day.Rows[index].End;

        private static string Clock(TimeSpan time) => $"{(int)time.TotalHours:D2}:{time.Minutes:D2}";
        private static string Hours(TimeSpan span) => TimeHelper.FormatTimeSpan(span);
        private static string Day(DateTime date) => date.ToString("dd.MM.", CultureInfo.InvariantCulture);

        private static PlausibilityFinding Finding(DateTime date, PlausibilitySeverity severity, PlausibilityRule rule, string message) =>
            new(date.Date, severity, rule, message);

        // ---------------------------------------------------------------- rule 1

        /// <summary>
        /// A past day with work rows that does not end with "Feierabend", or has a "Feierabend" that is not the last
        /// row. A legacy day without a cap row counts as ended (the editor shows its end time as Feierabend).
        /// </summary>
        public static IEnumerable<PlausibilityFinding> NoFeierabend(PlausibilityContext c)
        {
            foreach (var day in c.PeriodDays())
            {
                if (day.Date >= c.Today || !HasWork(day)) continue;

                var last = day.Rows[^1];
                bool hasCap = last.Start == last.End;
                if (hasCap && !IsFeierabend(last))
                {
                    yield return Finding(day.Date, PlausibilitySeverity.Warning, PlausibilityRule.NoFeierabend,
                        $"Kein Feierabend: der Tag endet mit „{last.Project}“ um {Clock(last.Start)}.");
                }

                foreach (var row in day.Rows)
                {
                    // A "Feierabend" row that has a duration is followed by another row.
                    if (IsFeierabend(row) && row.Duration > TimeSpan.Zero)
                    {
                        yield return Finding(day.Date, PlausibilitySeverity.Warning, PlausibilityRule.NoFeierabend,
                            $"Feierabend um {Clock(row.Start)} steht nicht am Ende des Tages (danach noch Einträge bis {Clock(last.End)}).");
                        break;
                    }
                }
            }
        }

        // ---------------------------------------------------------------- rule 2

        /// <summary>A past day with target hours and no entries, from the first entry of the database on.</summary>
        public static IEnumerable<PlausibilityFinding> MissingDay(PlausibilityContext c)
        {
            if (c.EarliestEntry is not DateTime earliest) yield break;

            DateTime start = c.From > earliest ? c.From : earliest;
            DateTime end = c.To < c.Today.AddDays(-1) ? c.To : c.Today.AddDays(-1);

            for (DateTime date = start; date <= end; date = date.AddDays(1))
            {
                if (c.Days.TryGetValue(date, out var day) && day.Rows.Count > 0) continue;

                double target = c.Config.GetTargetHoursForDate(date);
                if (target > 0)
                {
                    yield return Finding(date, PlausibilitySeverity.Warning, PlausibilityRule.MissingDay,
                        $"Kein Eintrag an einem Arbeitstag (Soll {Hours(TimeSpan.FromHours(target))} Std.).");
                }
            }
        }

        // ---------------------------------------------------------------- rule 3

        /// <summary>ArbZG §3: more than 10 hours of work in a day (<see cref="ArbZgHelper.CheckMaxWorkTime"/>; reported even today, it can only get worse).</summary>
        public static IEnumerable<PlausibilityFinding> ArbZgMaxHours(PlausibilityContext c)
        {
            foreach (var day in c.PeriodDays())
            {
                var warning = ArbZgHelper.CheckMaxWorkTime(WorkOf(day));
                if (!warning.HasWarning || warning.Message == null) continue;

                yield return Finding(day.Date, PlausibilitySeverity.Error, PlausibilityRule.ArbZgMaxHours, warning.Message);
            }
        }

        // ---------------------------------------------------------------- rule 3b

        /// <summary>
        /// ArbZG §4: too little break for the hours worked (<see cref="ArbZgHelper.CheckBreak"/>). Independent of §3, so a
        /// day over 10 hours without a break is reported by both rules. Today's break may simply not have been taken yet,
        /// so today is skipped.
        /// </summary>
        public static IEnumerable<PlausibilityFinding> ArbZgBreak(PlausibilityContext c)
        {
            foreach (var day in c.PeriodDays())
            {
                if (day.Date >= c.Today) continue;

                TimeSpan work = WorkOf(day);
                if (work <= TimeSpan.Zero) continue;

                var warning = ArbZgHelper.CheckBreak(work, BreakOf(day));
                if (!warning.HasWarning || warning.Message == null) continue;

                yield return Finding(day.Date, PlausibilitySeverity.Warning, PlausibilityRule.ArbZgBreak, warning.Message);
            }
        }

        // ---------------------------------------------------------------- rule 4

        /// <summary>
        /// ArbZG §5: less than 11 hours between the end of a day's last row and the first work row of the NEXT
        /// calendar day. Reported on the later day; the earlier day may lie before the period (hence the extra day
        /// the reader loads), and the year boundary needs nothing special.
        /// </summary>
        public static IEnumerable<PlausibilityFinding> RestPeriod(PlausibilityContext c)
        {
            foreach (var day in c.PeriodDays())
            {
                if (!HasWork(day)) continue;
                if (!c.Days.TryGetValue(day.Date.AddDays(-1), out var previous) || !HasWork(previous)) continue;

                TimeSpan previousEnd = previous.Rows.Max(r => r.End);
                TimeSpan start = day.Rows.Where(r => IsWork(r) && r.Duration > TimeSpan.Zero).Min(r => r.Start);
                TimeSpan rest = TimeSpan.FromHours(24) - previousEnd + start;

                if (rest < MinimumRest)
                {
                    yield return Finding(day.Date, PlausibilitySeverity.Warning, PlausibilityRule.RestPeriod,
                        $"Ruhezeit unterschritten (ArbZG §5): nur {Hours(rest)} Std. zwischen Ende am {Day(previous.Date)} ({Clock(previousEnd)}) und Beginn um {Clock(start)} (mind. {Hours(MinimumRest)} Std.).");
                }
            }
        }

        // ---------------------------------------------------------------- rule 5

        /// <summary>A single work block longer than <see cref="PlausibilityOptions.LongBlockHours"/> (usually a forgotten project switch).</summary>
        public static IEnumerable<PlausibilityFinding> LongBlock(PlausibilityContext c)
        {
            var limit = TimeSpan.FromHours(c.Options.LongBlockHours);
            foreach (var day in c.PeriodDays())
            {
                foreach (var row in day.Rows)
                {
                    if (IsWork(row) && row.Duration > limit)
                    {
                        yield return Finding(day.Date, PlausibilitySeverity.Warning, PlausibilityRule.LongBlock,
                            $"Sehr langer Block: „{row.Project}“ {Clock(row.Start)}–{Clock(row.End)} ({Hours(row.Duration)} Std. am Stück) – Projektwechsel vergessen?");
                    }
                }
            }
        }

        // ---------------------------------------------------------------- rule 6

        /// <summary>Time booked on "Gelöscht", where the entries of a deleted project were moved to.</summary>
        public static IEnumerable<PlausibilityFinding> DeletedProject(PlausibilityContext c)
        {
            foreach (var day in c.PeriodDays())
            {
                TimeSpan sum = day.Rows.Where(r => IsDeleted(r) && r.Duration > TimeSpan.Zero).Aggregate(TimeSpan.Zero, (s, r) => s + r.Duration);
                if (sum > TimeSpan.Zero)
                {
                    yield return Finding(day.Date, PlausibilitySeverity.Warning, PlausibilityRule.DeletedProject,
                        $"{Hours(sum)} Std. auf „Gelöscht“ gebucht – bitte einem Projekt zuordnen.");
                }
            }
        }

        // ---------------------------------------------------------------- rule 7

        /// <summary>Hints only: work on a public holiday, on a weekend day without target, or on a day with a full-day absence.</summary>
        public static IEnumerable<PlausibilityFinding> Unusual(PlausibilityContext c)
        {
            foreach (var day in c.PeriodDays())
            {
                if (!HasWork(day)) continue;

                string? holiday = c.Config.GetHolidayName(day.Date);
                if (holiday != null)
                {
                    yield return Finding(day.Date, PlausibilitySeverity.Hint, PlausibilityRule.Unusual, $"Arbeit an einem Feiertag ({holiday}).");
                }
                else if (day.Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday && c.Config.GetTargetHoursForDay(day.Date.DayOfWeek) <= 0)
                {
                    string name = day.Date.DayOfWeek == DayOfWeek.Saturday ? "Samstag" : "Sonntag";
                    yield return Finding(day.Date, PlausibilitySeverity.Hint, PlausibilityRule.Unusual, $"Arbeit am Wochenende ({name}).");
                }

                // A full-day absence: its time reaches the day's target (a holiday has target 0 and is reported above).
                double target = c.Config.GetTargetHoursForDate(day.Date);
                if (target <= 0) continue;

                foreach (var group in day.Rows.Where(r => IsAbsence(r) && r.Duration > TimeSpan.Zero).GroupBy(r => r.Project.Trim(), StringComparer.OrdinalIgnoreCase))
                {
                    TimeSpan absence = group.Aggregate(TimeSpan.Zero, (s, r) => s + r.Duration);
                    if (absence >= TimeSpan.FromHours(target))
                    {
                        yield return Finding(day.Date, PlausibilitySeverity.Hint, PlausibilityRule.Unusual,
                            $"Arbeit gebucht, obwohl der Tag ganztägig als „{group.Key}“ eingetragen ist.");
                    }
                }
            }
        }

        // ---------------------------------------------------------------- rule 8

        /// <summary>Duplicate start times, blocks with no or a negative duration, and a day that holds only Pause.</summary>
        public static IEnumerable<PlausibilityFinding> BrokenRows(PlausibilityContext c)
        {
            foreach (var day in c.PeriodDays())
            {
                var duplicateStarts = new HashSet<TimeSpan>();
                foreach (var group in day.Rows.GroupBy(r => r.Start).Where(g => g.Count() > 1))
                {
                    duplicateStarts.Add(group.Key);
                    string projects = string.Join(", ", group.Select(r => $"„{r.Project}“").Distinct());
                    yield return Finding(day.Date, PlausibilitySeverity.Error, PlausibilityRule.BrokenRows,
                        $"Doppelte Startzeit {Clock(group.Key)} ({projects}).");
                }

                for (int i = 0; i < day.Rows.Count; i++)
                {
                    var row = day.Rows[i];
                    if (row.Duration < TimeSpan.Zero)
                    {
                        yield return Finding(day.Date, PlausibilitySeverity.Error, PlausibilityRule.BrokenRows,
                            $"Endzeit vor Startzeit: „{row.Project}“ {Clock(row.Start)}–{Clock(row.End)}.");
                    }
                    else if (row.Duration == TimeSpan.Zero && !IsCap(day, i) && !duplicateStarts.Contains(row.Start))
                    {
                        yield return Finding(day.Date, PlausibilitySeverity.Warning, PlausibilityRule.BrokenRows,
                            $"Eintrag ohne Dauer: „{row.Project}“ um {Clock(row.Start)}.");
                    }
                }

                if (day.Date < c.Today && BreakOf(day) > TimeSpan.Zero
                    && !day.Rows.Any(r => (IsWork(r) || IsAbsence(r)) && r.Duration > TimeSpan.Zero))
                {
                    yield return Finding(day.Date, PlausibilitySeverity.Warning, PlausibilityRule.BrokenRows, "Der Tag enthält nur Pause.");
                }
            }
        }
    }
}
