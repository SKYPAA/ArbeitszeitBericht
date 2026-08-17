namespace ArbeitszeitBericht.Helpers
{
  using ArbeitszeitBericht.Models;

  public static class TimeHelper
  {
    #region Methods

    public static (DateTime FromDate, DateTime ToDate) ChangePeriod(DatePreset? selectedPreset, DateTime previousDate, int prevOrNext, TargetHoursConfig? targetConfig = null)
    {
      switch (selectedPreset?.Name)
      {
        case "Tag":
          DateTime targetDay = previousDate;
          int step = prevOrNext > 0 ? 1 : -1;
          int iterations = 0;
          do
          {
            targetDay = targetDay.AddDays(step);
            iterations++;
            if (targetConfig == null) break;
            if (targetConfig.GetTargetHoursForDay(targetDay.DayOfWeek) > 0) break;
          } while (iterations < 14);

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
          throw new ArgumentOutOfRangeException(nameof(selectedPreset), "Ungültige Zeitraumänderung");
      }
    }

    public static string FormatDateTime(DateTime date)
    {
      return date.ToString("dd.MM.yyyy (ddd)");
    }

    public static string FormatFileName(DateTime date)
    {
      return $"{date:yyyyMMdd}_AZ.txt";
    }

    public static string FormatTimeSpan(TimeSpan timeSpan)
    {
      var absTimeSpan = timeSpan.Duration();
      string formatted = $"{(int)absTimeSpan.TotalHours}:{absTimeSpan.Minutes:D2}";
      return timeSpan < TimeSpan.Zero ? $"-{formatted}" : formatted;
    }

    #endregion Methods
  }
}