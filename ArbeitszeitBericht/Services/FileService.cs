using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;
using Serilog;

namespace ArbeitszeitBericht.Services
{
  public static class FileService
  {
    private static readonly List<string> excludedProjects = ["Pause", "Feierabend"];

    private static void AddOrUpdateSummaryObject(List<SummaryObject> summaryObjects, string summaryObjectName, TimeSpan duration)
    {
      var matchingSummaryObject = summaryObjects.FirstOrDefault(x => x.Name == summaryObjectName);
      if (matchingSummaryObject is not null)
      {
        matchingSummaryObject.Duration += duration;
        //Log.Debug($"Aktualisiert: (+{TimeHelper.FormatTimeSpan(duration)}) (\u03A3{TimeHelper.FormatTimeSpan(matchingSummaryObject.Duration)}) {summaryObjectName}");
      }
      else
      {
        summaryObjects.Add(new SummaryObject(summaryObjectName, duration));
        //Log.Debug($"Neu: ({TimeHelper.FormatTimeSpan(duration)}) {summaryObjectName}");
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

    public static string GetDirectoryName(string filePath)
    {
      return Path.GetDirectoryName(filePath) ?? "";
    }

    public static string[] ReadAllLinesFromFile(string filePath)
    {
      return File.ReadAllLines(filePath);
    }

    public static TimeSpan ReadProjectsFromFile(string filePath, List<SummaryObject> projectSummaries, string searchProject, DateTime fileDate)
    {
      if (!File.Exists(filePath))
      {
        return TimeSpan.Zero;
      }

      Log.Debug($"Lese Datei: {Path.GetFileName(filePath)}");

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
        if (string.IsNullOrEmpty(line))
        {
          continue;
        }

        if (line.Length < 4 || !TimeSpan.TryParseExact(line[..4], "hhmm", null, out var currentTime))
        {
          Log.Warning($"Die folgende Zeile enthielt kein gültiges Zeitformat: {line}");
          continue;
        }

        string currentName = line.Length > 5 ? line[5..].Trim() : string.Empty;

        if (previousTime != TimeSpan.Zero)
        {
          var duration = currentTime - previousTime;

          if (!string.IsNullOrEmpty(previousName)
              && !excludedProjects.Contains(previousName))
          {

            if (string.IsNullOrEmpty(search))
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

    public static bool DirectoryExists(string directoryPath)
    {
      return Directory.Exists(directoryPath);
    }

    public static void WriteToFile(string filePath, string[] lines)
    {
      File.WriteAllLines(filePath, lines);
    }

    public static void RenameProject(string oldProjectName, string newProjectName, List<string> daysToEdit, string directoryPath)
    {
      foreach (string day in daysToEdit)
      {
        if (!DateTime.TryParse(day, out var date))
        {
          continue;
        }

        string fileName = TimeHelper.FormatFileName(date);
        string filePath = Path.Combine(directoryPath, fileName);

        if (!FileService.FileExists(filePath))
        {
          continue;
        }

        //string[] lines = File.ReadAllLines(filePath);
        //string[] newLines = [];
        //foreach (string line in lines)
        //{
        //  if (line.Contains(oldProjectName))
        //  {
        //    newLines.Append(line.Replace(oldProjectName, newProjectName));
        //  }
        //}

        var fileContent = File.ReadAllText(filePath);
        fileContent = fileContent.Replace(oldProjectName, newProjectName);

        File.WriteAllText(filePath, fileContent);
      }
    }

    public static DateTime GetFileChangedDate(string filePath)
    {
      return File.GetLastWriteTime(filePath);
    }

    public static DateTime GetFileAccessDate(string filePath)
    {
      return File.GetLastAccessTime(filePath);
    }
  }
}
