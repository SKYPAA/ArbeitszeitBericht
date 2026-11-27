using System.Globalization;
using ArbeitszeitBericht.Models;

namespace ArbeitszeitBericht.Helpers
{
  /// <summary>How the dashboard picks its period: the Tag/Woche/Monat/Jahr/Alle buttons or a calendar.</summary>
  public enum PeriodSelectionMode
  {
    Buttons,
    Calendar
  }

  /// <summary>What a from/to range is: one day, one whole calendar week/month/year, or anything else.</summary>
  public enum PeriodKind
  {
    Day,
    Week,
    Month,
    Year,
    Custom
  }

  /// <summary>
  /// The arithmetic of the calendar period selection (pure, no UI): which kind of period a range is, how to
  /// step to the previous/next one, the period around a date and the title shown for it. In calendar mode
  /// there is no preset button that remembers the kind, so it is always inferred from the two dates.
  /// </summary>
  public static class PeriodSelection
  {
    public static PeriodSelectionMode ParseMode(string? text) =>
      Enum.TryParse<PeriodSelectionMode>(text, true, out var mode) ? mode : PeriodSelectionMode.Buttons;

    public static PeriodKind Infer(DateTime from, DateTime to)
    {
      from = from.Date;
      to = to.Date;
      if (to < from) (from, to) = (to, from);

      if (from == to) return PeriodKind.Day;
      if (from.DayOfWeek == DayOfWeek.Monday && to == from.AddDays(6)) return PeriodKind.Week;
      if (from.Day == 1 && to == from.AddMonths(1).AddDays(-1)) return PeriodKind.Month;
      if (from.Month == 1 && from.Day == 1 && to == new DateTime(from.Year, 12, 31)) return PeriodKind.Year;
      return PeriodKind.Custom;
    }

    public static (DateTime From, DateTime To) WeekContaining(DateTime date)
    {
      int offset = ((int)date.DayOfWeek + 6) % 7; // Monday = 0
      DateTime monday = date.Date.AddDays(-offset);
      return (monday, monday.AddDays(6));
    }

    public static (DateTime From, DateTime To) MonthContaining(DateTime date)
    {
      var first = new DateTime(date.Year, date.Month, 1);
      return (first, first.AddMonths(1).AddDays(-1));
    }

    public static (DateTime From, DateTime To) YearContaining(DateTime date) =>
      (new DateTime(date.Year, 1, 1), new DateTime(date.Year, 12, 31));

    /// <summary>
    /// The previous (direction &lt; 0) or next (direction &gt; 0) period of the same kind. A day steps to the
    /// previous/next day with target hours (weekends and public holidays are skipped, like the Tag button
    /// does), a week/month/year by one unit, any other range by its own length.
    /// </summary>
    public static (DateTime From, DateTime To) Step(DateTime from, DateTime to, int direction, TargetHoursConfig? targetConfig = null)
    {
      from = from.Date;
      to = to.Date;
      if (to < from) (from, to) = (to, from);
      int step = direction > 0 ? 1 : -1;

      switch (Infer(from, to))
      {
        case PeriodKind.Day:
          DateTime day = from;
          int iterations = 0;
          do
          {
            day = day.AddDays(step);
            iterations++;
            if (targetConfig == null) break;
            if (targetConfig.GetTargetHoursForDate(day) > 0) break;
          } while (iterations < 14);
          return (day, day);

        case PeriodKind.Week:
          return (from.AddDays(7 * step), to.AddDays(7 * step));

        case PeriodKind.Month:
          return MonthContaining(from.AddMonths(step));

        case PeriodKind.Year:
          return YearContaining(from.AddYears(step));

        default:
          int span = (to - from).Days + 1;
          return (from.AddDays(span * step), to.AddDays(span * step));
      }
    }

    /// <summary>
    /// "Heute": the period of the same kind that contains today. A custom range has no kind to keep,
    /// it becomes today.
    /// </summary>
    public static (DateTime From, DateTime To) ContainingToday(DateTime from, DateTime to, DateTime today)
    {
      today = today.Date;
      return Infer(from, to) switch
      {
        PeriodKind.Week => WeekContaining(today),
        PeriodKind.Month => MonthContaining(today),
        PeriodKind.Year => YearContaining(today),
        _ => (today, today)
      };
    }

    /// <summary>The title of a period; a custom range is two lines (from / to).</summary>
    public static string Title(DateTime from, DateTime to)
    {
      from = from.Date;
      to = to.Date;
      if (to < from) (from, to) = (to, from);

      return Infer(from, to) switch
      {
        PeriodKind.Day => from.ToString("dd.MM.yyyy (ddd)"),
        PeriodKind.Week => $"{ISOWeek.GetYear(from)} KW {ISOWeek.GetWeekOfYear(from)}",
        PeriodKind.Month => from.ToString("MMMM yyyy"),
        PeriodKind.Year => $"Jahr {from.Year}",
        _ => $"{from:dd.MM.yyyy}\n{to:dd.MM.yyyy}"
      };
    }
  }
}
