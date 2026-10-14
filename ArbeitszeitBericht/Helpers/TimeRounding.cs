namespace ArbeitszeitBericht.Helpers
{
    public enum RoundingMode
    {
        /// <summary>Keep the minute as it is (only the seconds are dropped).</summary>
        None,
        /// <summary>Kaufmännisch: to the nearest step, a tie (exactly half a step) rounds up.</summary>
        Nearest,
        Down,
        Up
    }

    /// <summary>Rounding of a time of day to a minute step; shared by the editor's time boxes and the "Jetzt" button.</summary>
    public static class TimeRounding
    {
        /// <summary>The last minute of a day: a rounded time never wraps past midnight.</summary>
        public const int LastMinuteOfDay = 23 * 60 + 59;

        /// <summary>
        /// Rounds <paramref name="time"/> (a time of day) to a multiple of <paramref name="stepMinutes"/>.
        /// The seconds are dropped first; a step of 1 or less (or <see cref="RoundingMode.None"/>) keeps
        /// the minute. The result is capped at 23:59, so 23:58 rounded up to 5 minutes is 23:59, not 00:00.
        /// </summary>
        public static TimeSpan Round(TimeSpan time, int stepMinutes, RoundingMode mode)
        {
            int minutes = (int)Math.Floor(time.TotalMinutes);
            minutes = Math.Clamp(minutes, 0, LastMinuteOfDay);

            if (mode == RoundingMode.None || stepMinutes <= 1)
            {
                return TimeSpan.FromMinutes(minutes);
            }

            int rounded = mode switch
            {
                RoundingMode.Down => minutes / stepMinutes * stepMinutes,
                RoundingMode.Up => (minutes + stepMinutes - 1) / stepMinutes * stepMinutes,
                _ => (int)(Math.Round(minutes / (double)stepMinutes, MidpointRounding.AwayFromZero) * stepMinutes)
            };

            return TimeSpan.FromMinutes(Math.Min(rounded, LastMinuteOfDay));
        }

        /// <summary>The mode stored in the settings ("None", "Nearest", "Down", "Up"); anything else is the default, Nearest.</summary>
        public static RoundingMode ParseMode(string? text) =>
            Enum.TryParse(text, ignoreCase: true, out RoundingMode mode) && Enum.IsDefined(mode) ? mode : RoundingMode.Nearest;
    }
}
