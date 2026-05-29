namespace ArbeitszeitBericht.Services
{
  using System;
  using System.IO;
  using System.Linq;
  using System.Collections.Generic;
  using ArbeitszeitBericht.Helpers;
  using ArbeitszeitBericht.Models;
  using Serilog;

  public class FileService
  {
    #region Fields

    private static readonly List<string> excludedProjects = ["Pause", "Feierabend"];

    private readonly string path;

    #endregion Fields

    #region Constructors

    public FileService(string path)
    {
      this.path = path;
    }

    #endregion Constructors

    #region Methods

    public static TimeSpan ReadAllLines(string[] lines, List<SummaryObject> projectSummaries, string search = "", DateTime fileDate = default)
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

        if (previousTime != TimeSpan.Zero
            && !string.IsNullOrEmpty(previousName)
            && !excludedProjects.Contains(previousName))
        {
          var duration = currentTime - previousTime;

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

        previousTime = currentTime;
        previousName = currentName;
      }

      return dailyTotal;
    }

    public static (List<SummaryObject> dailySummaries, List<SummaryObject> projectSummaries) ReadFilesInRange(string directoryPath, DateTime fromDate, DateTime toDate, string searchProject = "")
    {
      List<SummaryObject> dailySummaries = [];
      List<SummaryObject> projectSummaries = [];

      Log.Debug($"Ordnerpfad: {directoryPath}");

      for (DateTime date = fromDate; date <= toDate; date = date.AddDays(1))
      {
        string filePath = Path.Combine(directoryPath, TimeHelper.FormatFileName(date));
        var fileService = new FileService(filePath);

        string[]? lines = fileService.ReadFile(projectSummaries, searchProject, date);

        if (lines is null)
        {
          continue;
        }

        var dailyTotal = ReadAllLines(lines, projectSummaries, searchProject, date);

        if (dailyTotal > TimeSpan.Zero)
        {
          dailySummaries.Add(new SummaryObject(TimeHelper.FormatDateTime(date), dailyTotal));
        }
      }

      return (dailySummaries, projectSummaries);
    }

    public bool DirectoryExists()
    {
      return Directory.Exists(this.path);
    }

    public bool FileExists()
    {
      return File.Exists(this.path);
    }

    public string GetDirectoryName()
    {
      return Path.GetDirectoryName(this.path) ?? "";
    }

    public DateTime GetFileAccessDate()
    {
      return File.GetLastAccessTime(this.path);
    }

    public DateTime GetFileChangedDate()
    {
      return File.GetLastWriteTime(this.path);
    }

    public string GetFileName()
    {
      return Path.GetFileName(this.path);
    }

    public string[] ReadAllLinesFromFile()
    {
      return File.ReadAllLines(this.path);
    }

    public void RenameProject(string oldProjectName, string newProjectName, List<string> daysToEdit)
    {
      foreach (string day in daysToEdit)
      {
        if (!DateTime.TryParse(day, out var date))
        {
          continue;
        }

        string fileName = TimeHelper.FormatFileName(date);
        string filePath = Path.Combine(this.path, fileName);

        if (!File.Exists(filePath))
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

    public void WriteLinesToFile(string[] lines)
    {
      File.WriteAllLines(this.path, lines);
    }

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

    private string[]? ReadFile(List<SummaryObject> projectSummaries, string searchProject, DateTime fileDate)
    {
      if (!File.Exists(this.path))
      {
        return null;
      }

      Log.Debug($"Lese Datei: {Path.GetFileName(this.path)}");

      return File.ReadAllLines(this.path);
    }

    #endregion Methods
  }
}