using ArbeitszeitBericht.Daten;
using Serilog;
using System.Data;

namespace ArbeitszeitBericht.Classes
{
  public static class Utils
  {
    public static string? dataPath;
    private static readonly List<string> excludedProjects = new() { "Pause", "Feierabend" };

    private static void AddOrUpdateSummaryObject(List<SummaryObject> summaryObjects, string summaryObjectName, TimeSpan duration)
    {
      var matchingSummaryObject = summaryObjects.FirstOrDefault(p => p.Name == summaryObjectName);
      if (matchingSummaryObject is not null)
      {
        matchingSummaryObject.Duration += duration;
        Log.Debug($"Aktualisiert: (+{FormatTimeSpan(duration)}) (\u03A3{FormatTimeSpan(matchingSummaryObject.Duration)}) {summaryObjectName}");
      }
      else
      {
        summaryObjects.Add(new SummaryObject(summaryObjectName, duration));
        Log.Debug($"Neu: ({FormatTimeSpan(duration)}) {summaryObjectName}");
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
          DateTime eEvoMonthStart = new DateTime(previousDate.Year, previousDate.Month, 20).AddMonths(prevOrNext);
          return (eEvoMonthStart, eEvoMonthStart.AddMonths(1).AddDays(-1));
        case "Jahr":
          DateTime targetYearStart = new DateTime(previousDate.Year, 1, 1).AddYears(prevOrNext);
          return (targetYearStart, new DateTime(targetYearStart.Year, 12, 31));
        default:
          throw new ArgumentOutOfRangeException("Ungültiger Zeitraum");
      }
    }

    public static (List<SummaryObject> dailySummaries, List<SummaryObject> projectSummaries) ReadDailyFilesInRange(DateTime fromDate, DateTime toDate)
    {
      List<SummaryObject> dailySummaries = new();
      List<SummaryObject> projectSummaries = new();

      for (DateTime date = fromDate; date <= toDate; date = date.AddDays(1))
      {
        TimeSpan previousTime = TimeSpan.Zero;
        string previousName = string.Empty;

        string filePath = Path.Combine(dataPath!, $"{date:yyyyMMdd}_AZ.txt");

        if (!File.Exists(filePath))
        {
          continue;
        }

        Log.Debug($"Lese Datei: {filePath}");
        TimeSpan dailyTotal = TimeSpan.Zero;

        string[] lines = File.ReadAllLines(filePath);
        foreach (string line in lines.Skip(1))
        {
          if (line.Length < 4)
          {
            continue;
          }

          var currentTime = TimeSpan.ParseExact(line.Substring(0, 4), "hhmm", null);
          string currentName = line.Length > 5 ? line.Substring(5).Trim() : string.Empty;

          if (previousTime != TimeSpan.Zero)
          {
            var duration = currentTime - previousTime;

            if (!string.IsNullOrEmpty(previousName) && !excludedProjects.Contains(previousName))
            {
              dailyTotal += duration;

              AddOrUpdateSummaryObject(projectSummaries, previousName, duration);
            }
          }

          previousTime = currentTime;
          previousName = currentName;
        }

        dailySummaries.Add(new SummaryObject(date.ToString("ddd dd.MM.yyyy"), dailyTotal));
      }

      return (dailySummaries, projectSummaries);
    }

    public static bool ProcessDataPath(string path)
    {
      if (!Directory.Exists(path))
      {
        return false;
      }

      dataPath = path;
      Log.Information($"Datenpfad: {dataPath}");
      return true;
    }

    public static List<SummaryObject> SearchForProject(string searchName, DateTime startDate, DateTime endDate)
    {
      List<SummaryObject> matches = new();
      for (DateTime date = startDate; date <= endDate; date = date.AddDays(1))
      {
        TimeSpan previousTime = TimeSpan.Zero;
        string previousName = string.Empty;

        string filePath = Path.Combine(dataPath!, $"{date:yyyyMMdd}_AZ.txt");

        if (!File.Exists(filePath))
        {
          continue;
        }

        string[] lines = File.ReadAllLines(filePath);
        foreach (string line in lines.Skip(1))
        {
          if (line.Length < 4)
          {
            continue;
          }

          var currentTime = TimeSpan.ParseExact(line.Substring(0, 4), "hhmm", null);
          string currentName = line.Length > 5 ? line.Substring(5).Trim() : string.Empty;

          if (previousName == searchName)
          {
            var duration = currentTime - previousTime;

            AddOrUpdateSummaryObject(matches, date.ToString("ddd dd.MM.yyyy"), duration);
          }

          previousTime = currentTime;
          previousName = currentName;
        }
      }

      return matches;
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