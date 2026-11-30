using ArbeitszeitBericht.Models;

namespace ArbeitszeitBericht.Helpers
{
    /// <summary>
    /// How much a day cell of the period calendar shows, by the room it has (pure, so the thresholds can be tested):
    /// 0 = the day number (the heat color still tells the hours), 1 = + hours / absence icon, 2 = + holiday name,
    /// 3 = + the day's main project, a strip of the project colors, the absence name and the weekly sums in a wider
    /// KW column. Going up to a level needs a few pixels more than staying on it does: the cell width changes by 2-3 px
    /// when a scroll bar of the host comes or goes (and by 2 px when the KW column widens at level 3), and the size and
    /// the structure must not chase each other.
    /// </summary>
    public static class CalendarCellDetail
    {
        public const int MaxLevel = 3;

        /// <summary>The width of the KW column: wide enough for "39,5h" and "-0:30" at level 3.</summary>
        public const double KwColumnWidth = 30;
        public const double KwColumnWidthWithSums = 46;

        public static double KwColumnWidthFor(int level) => level >= 3 ? KwColumnWidthWithSums : KwColumnWidth;

        /// <summary>The level for cells of the given size, starting from <paramref name="current"/> (the band is relative to it).</summary>
        public static int Resolve(int current, double cellWidth, double cellHeight)
        {
            int level = current;
            if (level == 0 && cellWidth >= 53) level = 1;
            else if (level >= 1 && cellWidth < 47) level = 0;

            if (level == 1 && cellWidth >= 61 && cellHeight >= 54) level = 2;
            else if (level >= 2 && (cellWidth < 55 || cellHeight < 46)) level = 1;

            if (level == 2 && cellWidth >= 78 && cellHeight >= 58) level = 3;
            else if (level == 3 && (cellWidth < 70 || cellHeight < 52)) level = 2;

            return level;
        }

        /// <summary>
        /// What the week starting on <paramref name="monday"/> added up to: the hours worked and the difference to the
        /// target (work + absence credit - target), over the days that have entries - the same rule as the overtime
        /// balance, where a day without entries has no target. Null when no day of the week has entries (or the data
        /// is not loaded yet), so an empty week shows nothing.
        /// </summary>
        public static (TimeSpan Work, TimeSpan Delta)? WeekSum(IReadOnlyDictionary<DateTime, DayDetails>? details, DateTime monday)
        {
            if (details == null) return null;

            TimeSpan work = TimeSpan.Zero, delta = TimeSpan.Zero;
            bool any = false;
            for (int i = 0; i < 7; i++)
            {
                if (!details.TryGetValue(monday.Date.AddDays(i), out var day) || day.Duration <= TimeSpan.Zero) continue;
                work += day.Work;
                delta += day.Delta;
                any = true;
            }
            return any ? (work, delta) : null;
        }
    }
}
