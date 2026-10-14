using ArbeitszeitBericht.Models;

namespace ArbeitszeitBericht.Helpers
{
    /// <summary>The overtime account at the end of one calendar day, and what that day added to it.</summary>
    public sealed record OvertimeTrendPoint(DateTime Date, TimeSpan Balance, TimeSpan DayDelta);

    /// <summary>
    /// The data of the experimental "Überstunden-Verlauf" chart: the real account balance (the start value plus
    /// every day's delta up to that day), one value per calendar day. Pure, so it can be tested.
    /// </summary>
    public static class OvertimeTrend
    {
        /// <summary>
        /// One point per calendar day from <paramref name="from"/> to the earlier of <paramref name="to"/> and
        /// <paramref name="today"/> (days in the future have no value). A day without entries keeps the previous
        /// value. <paramref name="startBalance"/> is the balance before <paramref name="from"/>
        /// (<see cref="Services.DatabaseService.GetOvertimeBalanceBefore"/>).
        /// </summary>
        public static List<OvertimeTrendPoint> Build(DateTime from, DateTime to, DateTime today, IEnumerable<DayBalance> dayBalances, TimeSpan startBalance)
        {
            var points = new List<OvertimeTrendPoint>();
            DateTime last = to.Date < today.Date ? to.Date : today.Date;

            var deltaByDate = new Dictionary<DateTime, TimeSpan>();
            foreach (var day in dayBalances)
            {
                deltaByDate[day.Date.Date] = deltaByDate.GetValueOrDefault(day.Date.Date) + day.Delta;
            }

            TimeSpan balance = startBalance;
            for (DateTime date = from.Date; date <= last; date = date.AddDays(1))
            {
                TimeSpan delta = deltaByDate.GetValueOrDefault(date);
                balance += delta;
                points.Add(new OvertimeTrendPoint(date, balance, delta));
            }
            return points;
        }

        /// <summary>
        /// The first day that has entries, or <paramref name="from"/> when there are none: a long period
        /// ("Alle bis heute" starts in 1970) would otherwise open with years of one flat line.
        /// </summary>
        public static DateTime FirstDayWithEntries(DateTime from, IEnumerable<DayBalance> dayBalances)
        {
            DateTime? first = null;
            foreach (var day in dayBalances)
            {
                if (first == null || day.Date.Date < first.Value) first = day.Date.Date;
            }
            return first.HasValue && first.Value > from.Date ? first.Value : from.Date;
        }
    }
}
