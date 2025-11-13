using ArbeitszeitBericht.Daten;

namespace ArbeitszeitBericht.Services
{
  public static class TimeHelper
  {
    public static (DateTime FromDate, DateTime ToDate) ChangePeriodUsingDateTime(DatePreset? selectedPreset, DateTime previousDate, int prevOrNext)
    {
      switch (selectedPreset?.Name)
      {
        case "Tag":
          DateTime targetDay = previousDate.AddDays(prevOrNext);
          return (targetDay, targetDay);
        case "Woche":
          DateTime targetWeekStart = previousDate.AddDays(7 * prevOrNext);
          return (targetWeekStart, targetWeekStart.AddDays(6));
        case "Monat":
          DateTime targetMonthStart = new DateTime(previousDate.Year, previousDate.Month, 1).AddMonths(prevOrNext);
          return (targetMonthStart, targetMonthStart.AddDays(DateTime.DaysInMonth(targetMonthStart.Year, targetMonthStart.Month) - 1));
        case "eEvo Monat":
          DateTime eEvoMonthStart = new DateTime(previousDate.Year, previousDate.Month, 20).AddMonths(prevOrNext);
          return (eEvoMonthStart, eEvoMonthStart.AddMonths(1).AddDays(-1));
        case "Jahr":
          DateTime targetYearStart = new DateTime(previousDate.Year, 1, 1).AddYears(prevOrNext);
          return (targetYearStart, new DateTime(targetYearStart.Year, 12, 31));
        default:
          throw new ArgumentOutOfRangeException("Ungültiger Zeitraum");
      }
    }

    public static string FormatTimeSpan(TimeSpan timeSpan)
    {
      bool isNegative = timeSpan.Ticks < 0;
      string formatted = $"{(int)timeSpan.Duration().TotalHours:D2}:{timeSpan.Duration().Minutes:D2}";
      return isNegative ? $"-{formatted}" : formatted;
    }
  }
}
