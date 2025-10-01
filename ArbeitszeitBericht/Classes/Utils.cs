using ArbeitszeitBericht.Daten;
using System.Data;

namespace ArbeitszeitBericht.Classes
{
  public static class Utils
  {
    private static void AddOrUpdateProject(List<SummaryObject> projects, string projectName, TimeSpan duration)
    {
      var existingProject = projects.FirstOrDefault(p => p.Name == projectName);
      if (existingProject != null)
      {
        existingProject.Duration += duration;
      }
      else
      {
        projects.Add(new SummaryObject(projectName, duration));
      }
    }

    public static string FormatTimeSpan(TimeSpan timeSpan)
    {
      bool isNegative = timeSpan.Ticks < 0;
      string formatted = $"{(int)timeSpan.Duration().TotalHours:D2}:{timeSpan.Duration().Minutes:D2}";
      return isNegative ? $"-{formatted}" : formatted;
    }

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
          DateTime eEvoMonthStart = previousDate.Day >= 20
              ? new DateTime(previousDate.Year, previousDate.Month, 20)
              : new DateTime(previousDate.Year, previousDate.Month, 20).AddMonths(prevOrNext);
          return (eEvoMonthStart, eEvoMonthStart.AddMonths(1).AddDays(prevOrNext));
        case "Jahr":
          DateTime targetYearStart = new DateTime(previousDate.Year, 1, 1).AddYears(prevOrNext);
          return (targetYearStart, new DateTime(targetYearStart.Year, 12, 31));
        default:
          return (new DateTime(1970, 1, 1), previousDate);
      }
    }

    public static TimeSpan ChangePeriodUsingTimeSpan(DatePreset? selectedPreset, DateTime previousDate)
    {
      switch (selectedPreset?.Name)
      {
        case "Tag":
          return TimeSpan.FromDays(1);
        case "Woche":
          return TimeSpan.FromDays(7);
        case "Monat":
        case "eEvo Monat":
          return TimeSpan.FromDays(DateTime.DaysInMonth(previousDate.Year, previousDate.Month));
        case "Jahr":
          return DateTime.IsLeapYear(DateTime.Today.Year)
            ? TimeSpan.FromDays(366)
            : TimeSpan.FromDays(365);
        default:
          return TimeSpan.Zero;
      }
    }

    public static TimeSpan ReadDailyFile(DateTime date, List<SummaryObject> projects, TimeSpan previousTime, string previousName)
    {
      string filePath = $@"C:\Users\papp\Documents\Arbeitszeiten\{date:yyyyMMdd}_AZ.txt";

      if (!File.Exists(filePath))
      {
        return TimeSpan.Zero;
      }

      TimeSpan dailyTotal = TimeSpan.Zero;

      string[] lines = File.ReadAllLines(filePath);
      foreach (string line in lines.Skip(1))
      {
        if (line.Length < 4)
          continue;

        var currentTime = TimeSpan.ParseExact(line.Substring(0, 4), "hhmm", null);
        string projectName = line.Length > 5 ? line.Substring(5).Trim() : string.Empty;

        if (previousTime != TimeSpan.Zero)
        {
          var duration = currentTime - previousTime;

          if (!string.IsNullOrEmpty(previousName) && previousName != "Pause" && previousName != "Feierabend")
          {
            dailyTotal += duration;
            AddOrUpdateProject(projects, previousName, duration);
          }
        }

        previousTime = currentTime;
        previousName = projectName;
      }

      return dailyTotal;
    }

    public static DataTable ToDataTable(IEnumerable<SummaryObject> items)
    {
      DataTable table = new DataTable();
      table.Columns.Add("Name", typeof(string));
      table.Columns.Add("Duration", typeof(TimeSpan));
      table.Columns.Add("Dauer", typeof(string));

      foreach (var item in items)
      {
        table.Rows.Add(item.Name, item.Duration, item.Dauer);
      }

      return table;
    }
  }
}