using ArbeitszeitBericht.Daten;
using Serilog;
using System.Data;

namespace ArbeitszeitBericht.Classes
{
  public static class Utils
  {
    public static string? dataPath;
    private static readonly List<string> excludedProjects = new() { "Pause", "Feierabend" };

    private static void AddOrUpdateProject(List<SummaryObject> projects, string projectName, TimeSpan duration)
    {
      var existingProject = projects.FirstOrDefault(p => p.Name == projectName);
      if (existingProject != null)
      {
        existingProject.Duration += duration;
        Log.Debug($"Projekt aktualisiert: (+{FormatTimeSpan(duration)}) (\u03A3{FormatTimeSpan(existingProject.Duration)}) {projectName}");
      }
      else
      {
        projects.Add(new SummaryObject(projectName, duration));
        Log.Debug($"Neues Projekt: ({FormatTimeSpan(duration)}) {projectName}");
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

    public static TimeSpan ReadDailyFile(DateTime date, List<SummaryObject> projects, TimeSpan previousTime, string previousName)
    {
      string filePath = Path.Combine(dataPath!, $"{date:yyyyMMdd}_AZ.txt");

      if (!File.Exists(filePath))
      {
        return TimeSpan.Zero;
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
        string projectName = line.Length > 5 ? line.Substring(5).Trim() : string.Empty;

        if (previousTime != TimeSpan.Zero)
        {
          var duration = currentTime - previousTime;

          if (!string.IsNullOrEmpty(previousName) && !excludedProjects.Contains(previousName))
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