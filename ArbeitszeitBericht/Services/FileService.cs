using ArbeitszeitBericht.Daten;
using ArbeitszeitBericht.Helpers;
using Serilog;

namespace ArbeitszeitBericht.Services
{
  public static class FileService
  {
    private static readonly List<string> excludedProjects = new() { "Pause", "Feierabend" };

    private static void AddOrUpdateSummaryObject(List<SummaryObject> summaryObjects, string summaryObjectName, TimeSpan duration)
    {
      var matchingSummaryObject = summaryObjects.FirstOrDefault(x => x.Name == summaryObjectName);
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

    public static bool FileExists(string filePath)
    {
      return File.Exists(filePath);
    }

    public static string GetFileName(string filePath)
    {
      return Path.GetFileName(filePath);
    }

    public static string[] ReadAllLines(string filePath)
    {
      return File.ReadAllLines(filePath);
    }

    public static TimeSpan ReadProjectsFromFile(string filePath, List<SummaryObject> projectSummaries, string searchProject, DateTime fileDate)
    {
      if (!File.Exists(filePath))
      {
        return TimeSpan.Zero;
      }

      Log.Debug($"Lese Datei: {filePath}");

      string[] lines = File.ReadAllLines(filePath);

      TimeSpan totalTime = ReadProjectsFromLines(lines, projectSummaries, searchProject, fileDate);

      return totalTime;
    }

    public static TimeSpan ReadProjectsFromLines(string[] lines, List<SummaryObject> projectSummaries, string search = "", DateTime fileDate = default)
    {
      TimeSpan dailyTotal = TimeSpan.Zero;
      TimeSpan previousTime = TimeSpan.Zero;
      string previousName = string.Empty;

      foreach (string line in lines)
      {
        if (line.Length < 4 || !TimeSpan.TryParseExact(line.Substring(0, 4), "hhmm", null, out var currentTime))
        {
          Log.Warning($"Die folgende Zeile enthielt kein gültiges Zeitformat: {line}");
          continue;
        }

        string currentName = line.Length > 5 ? line.Substring(5).Trim() : string.Empty;

        if (previousTime != TimeSpan.Zero)
        {
          var duration = currentTime - previousTime;

          if (!string.IsNullOrEmpty(previousName)
              && !excludedProjects.Contains(previousName))
          {

            if (String.IsNullOrEmpty(search))
            {
              dailyTotal += duration;
              AddOrUpdateSummaryObject(projectSummaries, previousName, duration);
            }
            else
            {
              if (search == previousName)
              {
                dailyTotal += duration;
                AddOrUpdateSummaryObject(projectSummaries, "Gesamt", duration);
                AddOrUpdateSummaryObject(projectSummaries, fileDate.ToString("ddd dd.MM.yyyy"), duration);
              }
            }
          }
        }

        previousTime = currentTime;
        previousName = currentName;
      }

      return dailyTotal;
    }

    public static bool ValidatePath(string folderPath)
    {
      return Directory.Exists(folderPath);
    }

    public static bool WriteToFile(string filePath, string[] lines)
    {
      try
      {
        Log.Debug($"Datei {filePath} erfolgreich geschrieben.");
        File.WriteAllLines(filePath, lines);
      }
      catch (Exception ex)
      {
        Log.Error($"Fehler beim Schreiben der Datei: {filePath}\n\nDetails:\n{ex.Message}");
        return false;
      }

      return true;
    }
  }
}
