namespace ArbeitszeitBericht.Models
{
    /// <summary>One work project of a day and the time spent on it (never Pause, Feierabend or an absence).</summary>
    public record DayProject(string Name, TimeSpan Duration);

    public class DayDetails
    {
        public TimeSpan Duration { get; set; } = TimeSpan.Zero;
        public string PrimaryAbsence { get; set; } = string.Empty;
        public bool IsAbsence => !string.IsNullOrEmpty(PrimaryAbsence);
        public double TargetHours { get; set; } = 8.0;

        /// <summary>The actual work of the day: <see cref="Duration"/> without any booked absence.</summary>
        public TimeSpan Work { get; set; } = TimeSpan.Zero;

        /// <summary>
        /// What the booked absences credit against the target (Freizeitausgleich/Zeitausgleich credit nothing, and a
        /// public holiday credits nothing either) - the same rule as <see cref="DayBalance"/>.
        /// </summary>
        public TimeSpan AbsenceCredit { get; set; } = TimeSpan.Zero;

        /// <summary>The work projects of the day, the one with the most time first. Empty for a day of absences only.</summary>
        public IReadOnlyList<DayProject> Projects { get; set; } = Array.Empty<DayProject>();

        /// <summary>Over or under the day's target, like <see cref="DayBalance.Delta"/> (only meaningful for a day with entries).</summary>
        public TimeSpan Delta => Work + AbsenceCredit - TimeSpan.FromHours(TargetHours);
    }
}
