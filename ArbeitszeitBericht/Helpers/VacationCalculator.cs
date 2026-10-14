using ArbeitszeitBericht.Models;

namespace ArbeitszeitBericht.Helpers
{
    /// <summary>
    /// The vacation account ("Urlaubskonto") of one year. <see cref="Taken"/> counts the days up to
    /// and including today, <see cref="Planned"/> the days after today; <see cref="Remaining"/> may be
    /// negative (more vacation booked than entitled). Expiry of carried-over days is not modeled.
    /// </summary>
    public sealed record VacationBalance(int Year, bool IsConfigured, bool IsTracked, double Entitlement, double CarryOver, double Taken, double Planned)
    {
      public double Remaining => this.Entitlement + this.CarryOver - this.Taken - this.Planned;
    }

    /// <summary>The arithmetic of the vacation account, pure so it can be tested without a database.</summary>
    public static class VacationCalculator
    {
      /// <summary>
      /// The vacation days of one date: the "Urlaub" hours of that day divided by the day's target
      /// hours, clamped to 1 and rounded to the nearest half day. A day with no target (weekend,
      /// public holiday) counts 0.
      /// </summary>
      public static double DayShare(TimeSpan vacationOnThatDay, double targetHoursOfThatDay)
      {
        if (targetHoursOfThatDay <= 0 || vacationOnThatDay <= TimeSpan.Zero) return 0.0;
        double share = Math.Min(1.0, vacationOnThatDay.TotalHours / targetHoursOfThatDay);
        return Math.Round(share * 2.0, MidpointRounding.AwayFromZero) / 2.0;
      }

      /// <summary>
      /// The balance of <paramref name="year"/>. <paramref name="vacationByDate"/> holds the "Urlaub"
      /// duration per date from 1 January of the start year to 31 December of the year. The carry-over
      /// of the start year is configured; the carry-over of every later year is the previous year's
      /// remaining vacation.
      /// </summary>
      public static VacationBalance Calculate(TargetHoursConfig config, IReadOnlyDictionary<DateTime, TimeSpan> vacationByDate, int year, DateTime today)
      {
        if (!config.VacationConfigured)
        {
          return new VacationBalance(year, false, false, 0, 0, 0, 0);
        }

        int startYear = config.VacationStartYear > 0 ? config.VacationStartYear : year;
        if (year < startYear)
        {
          return new VacationBalance(year, true, false, 0, 0, 0, 0);
        }

        // Taken/planned days per year in one pass over the booked days.
        var taken = new Dictionary<int, double>();
        var planned = new Dictionary<int, double>();
        foreach (var (date, duration) in vacationByDate)
        {
          if (date.Year < startYear || date.Year > year) continue;

          double days = DayShare(duration, config.GetTargetHoursForDate(date));
          if (days <= 0) continue;

          var bucket = date.Date <= today.Date ? taken : planned;
          bucket[date.Year] = bucket.GetValueOrDefault(date.Year) + days;
        }

        double carryOver = config.VacationCarryOverDays;
        VacationBalance? balance = null;
        for (int y = startYear; y <= year; y++)
        {
          balance = new VacationBalance(y, true, true, config.GetVacationEntitlement(y), carryOver,
                                        taken.GetValueOrDefault(y), planned.GetValueOrDefault(y));
          carryOver = balance.Remaining;
        }

        return balance!;
      }
    }
}
