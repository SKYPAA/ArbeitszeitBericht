namespace ArbeitszeitBericht.Helpers
{
    /// <summary>
    /// Suggests the start of the day and a forgotten "Feierabend" from the per-minute keystroke
    /// counts of the optional activity timeline (minute of day -> number of key presses). Pure, so the
    /// detection can be tested with synthetic minute maps. Stray keystrokes (someone briefly touching
    /// the keyboard at 03:00) are ignored: an activity only counts when the following (or preceding)
    /// <see cref="WindowMinutes"/> minutes hold at least <see cref="MinKeysInWindow"/> key presses.
    /// </summary>
    public static class ActivitySuggestions
    {
        /// <summary>Length of the window, in minutes, that has to hold enough keys for an activity to count.</summary>
        public const int WindowMinutes = 10;

        /// <summary>Keys the window must hold.</summary>
        public const long MinKeysInWindow = 30;

        /// <summary>
        /// The first minute m with a count above 0 for which the minutes m .. m+9 hold at least 30 keys,
        /// or null. The result is the start of that minute.
        /// </summary>
        public static TimeSpan? FindFirstActivity(IReadOnlyDictionary<int, long> minuteCounts)
        {
            foreach (int minute in ActiveMinutes(minuteCounts).OrderBy(m => m))
            {
                if (KeysInWindow(minuteCounts, minute, minute + WindowMinutes - 1) >= MinKeysInWindow)
                {
                    return TimeSpan.FromMinutes(minute);
                }
            }
            return null;
        }

        /// <summary>
        /// The last minute m with a count above 0 for which the minutes m-9 .. m hold at least 30 keys,
        /// or null. The result is the start of that minute.
        /// </summary>
        public static TimeSpan? FindLastActivity(IReadOnlyDictionary<int, long> minuteCounts)
        {
            foreach (int minute in ActiveMinutes(minuteCounts).OrderByDescending(m => m))
            {
                if (KeysInWindow(minuteCounts, minute - WindowMinutes + 1, minute) >= MinKeysInWindow)
                {
                    return TimeSpan.FromMinutes(minute);
                }
            }
            return null;
        }

        private static IEnumerable<int> ActiveMinutes(IReadOnlyDictionary<int, long> minuteCounts) =>
            minuteCounts.Where(kvp => kvp.Value > 0).Select(kvp => kvp.Key);

        private static long KeysInWindow(IReadOnlyDictionary<int, long> minuteCounts, int fromMinute, int toMinute)
        {
            long keys = 0;
            for (int minute = fromMinute; minute <= toMinute; minute++)
            {
                if (minuteCounts.TryGetValue(minute, out long count) && count > 0)
                {
                    keys += count;
                }
            }
            return keys;
        }
    }
}
