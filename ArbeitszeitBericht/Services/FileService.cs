using ArbeitszeitBericht.Daten;
using ArbeitszeitBericht.Forms;
using Serilog;
using static System.Windows.Forms.LinkLabel;

namespace ArbeitszeitBericht.Services
{
  public static class FileService
  {
    private static readonly List<string> excludedProjects = new() { "Pause", "Feierabend" };

    private static string? dataPath;

    private static void AddOrUpdateSummaryObject(List<SummaryObject> summaryObjects, string summaryObjectName, TimeSpan duration)
    {
      var matchingSummaryObject = summaryObjects.FirstOrDefault(p => p.Name == summaryObjectName);
      if (matchingSummaryObject is not null)
      {
        matchingSummaryObject.Duration += duration;
        Log.Debug($"Aktualisiert: (+{TimeHelper.FormatTimeSpan(duration)}) (\u03A3{TimeHelper.FormatTimeSpan(matchingSummaryObject.Duration)}) {summaryObjectName}");
      }
      else
      {
        summaryObjects.Add(new SummaryObject(summaryObjectName, duration));
        Log.Debug($"Neu: ({TimeHelper.FormatTimeSpan(duration)}) {summaryObjectName}");
      }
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

    public static (List<SummaryObject> dailySummaries, List<SummaryObject> projectSummaries) ReadDailyFilesInRange(DateTime fromDate, DateTime toDate)
    {
      List<SummaryObject> dailySummaries = new();
      List<SummaryObject> projectSummaries = new();

      for (DateTime date = fromDate; date <= toDate; date = date.AddDays(1))
      {

        string filePath = Path.Combine(dataPath!, $"{date:yyyyMMdd}_AZ.txt");

        if (!File.Exists(filePath))
        {
          continue;
        }

        Log.Debug($"Lese Datei: {filePath}");

        string[] lines = File.ReadAllLines(filePath);

        TimeSpan dailyTotal = ReadDataFromLines(lines, projectSummaries);

        dailySummaries.Add(new SummaryObject(date.ToString("ddd dd.MM.yyyy"), dailyTotal));
      }

      return (dailySummaries, projectSummaries);
    }

    public static TimeSpan ReadDataFromLines(string[] lines, List<SummaryObject> projectSummaries)
    {
      TimeSpan dailyTotal = TimeSpan.Zero;
      TimeSpan previousTime = TimeSpan.Zero;
      string previousName = string.Empty;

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

      return dailyTotal;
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
        string datekey = date.ToString("ddd dd.MM.yyyy");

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

            AddOrUpdateSummaryObject(matches, datekey, duration);
          }

          previousTime = currentTime;
          previousName = currentName;
        }
      }

      return matches;
    }
  }
}
