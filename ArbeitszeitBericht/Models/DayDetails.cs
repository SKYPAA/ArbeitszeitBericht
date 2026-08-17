using System;

namespace ArbeitszeitBericht.Models
{
    public class DayDetails
    {
        public TimeSpan Duration { get; set; } = TimeSpan.Zero;
        public string PrimaryAbsence { get; set; } = string.Empty;
        public bool IsAbsence => !string.IsNullOrEmpty(PrimaryAbsence);
    }
}
