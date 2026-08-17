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
    public static DayStat ReadAllLines(string[] lines, List<SummaryObject> projectSummaries, string search = "", DateTime fileDate = default)
    {
      TimeSpan dailyTotal = TimeSpan.Zero;
      TimeSpan breakTotal = TimeSpan.Zero;
      TimeSpan previousTime = TimeSpan.Zero;
      TimeSpan startTime = TimeSpan.Zero;
      TimeSpan endTime = TimeSpan.Zero;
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

        if (startTime == TimeSpan.Zero) startTime = currentTime;
        endTime = currentTime;

        string currentName = line.Length > 5 ? line[5..].Trim() : string.Empty;

        if (previousTime != TimeSpan.Zero && !string.IsNullOrEmpty(previousName))
        {
          var duration = currentTime - previousTime;
          if (previousName.Equals("Pause", StringComparison.OrdinalIgnoreCase))
          {
            breakTotal += duration;
          }
          else if (!excludedProjects.Contains(previousName))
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

      return new DayStat(dailyTotal, breakTotal, startTime, endTime);
    }

    public static (List<SummaryObject> dailySummaries, List<SummaryObject> projectSummaries, List<DayStat> dayStats) ReadFilesInRange(string directoryPath, DateTime fromDate, DateTime toDate, string searchProject = "")
    {
      List<SummaryObject> dailySummaries = [];
      List<SummaryObject> projectSummaries = [];
      List<DayStat> dayStats = [];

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

        var stat = ReadAllLines(lines, projectSummaries, searchProject, date);

        if (stat.WorkDuration > TimeSpan.Zero)
        {
          dailySummaries.Add(new SummaryObject(TimeHelper.FormatDateTime(date), stat.WorkDuration, filePath));
          dayStats.Add(stat);
        }
      }
      return (dailySummaries, projectSummaries, dayStats);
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

    public static List<string> GetUniqueProjects(string directoryPath)
    {
      var projects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

      // Standard common entries
      projects.Add("Pause");
      projects.Add("Feierabend");

      if (string.IsNullOrEmpty(directoryPath) || !Directory.Exists(directoryPath))
      {
        return projects.OrderBy(p => p).ToList();
      }

      try
      {
        var files = Directory.GetFiles(directoryPath, "*_AZ.txt");
        foreach (var file in files)
        {
          string[] lines = File.ReadAllLines(file);
          foreach (var line in lines)
          {
            if (line.Length > 5)
            {
              string projectName = line[5..].Trim();
              if (!string.IsNullOrEmpty(projectName))
              {
                projects.Add(projectName);
              }
            }
          }
        }
      }
      catch (Exception ex)
      {
        Log.Warning($"Fehler beim Ermitteln der Projektnamen: {ex.Message}");
      }

      return projects.OrderBy(p => p).ToList();
    }

    public static List<SummaryObject> GetProjectDays(string directoryPath, string projectName)
    {
      List<SummaryObject> days = new List<SummaryObject>();
      if (string.IsNullOrEmpty(directoryPath) || !Directory.Exists(directoryPath))
      {
        return days;
      }

      var files = Directory.GetFiles(directoryPath, "*_AZ.txt")
                           .OrderByDescending(f => Path.GetFileName(f))
                           .ToList();

      foreach (var file in files)
      {
        string fileName = Path.GetFileName(file);
        if (fileName.Length >= 8 && DateTime.TryParseExact(fileName[..8], "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out var date))
        {
          string[] lines = File.ReadAllLines(file);
          List<SummaryObject> projectSummaries = new List<SummaryObject>();
          var stat = ReadAllLines(lines, projectSummaries, projectName, date);

          var match = projectSummaries.FirstOrDefault(x => x.Name != "Gesamt");
          if (match != null)
          {
            days.Add(new SummaryObject(TimeHelper.FormatDateTime(date), match.Duration, file));
          }
        }
      }
      return days;
    }

    public static void RenameProjectInAllFiles(string directoryPath, string oldProjectName, string newProjectName)
    {
      if (string.IsNullOrEmpty(directoryPath) || !Directory.Exists(directoryPath))
      {
        return;
      }

      Log.Information($"Starte Projektumbenennung: '{oldProjectName}' -> '{newProjectName}' in '{directoryPath}'");

      var files = Directory.GetFiles(directoryPath, "*_AZ.txt");
      int modifiedCount = 0;
      foreach (var file in files)
      {
        string[] lines = File.ReadAllLines(file);
        bool modified = false;
        for (int i = 0; i < lines.Length; i++)
        {
          string line = lines[i];
          if (line.Length > 5 && line[5..].Trim() == oldProjectName)
          {
            lines[i] = line[..5] + newProjectName;
            modified = true;
          }
        }

        if (modified)
        {
          File.WriteAllLines(file, lines);
          modifiedCount++;
          Log.Information($"Projektname in Datei '{Path.GetFileName(file)}' geändert.");
        }
      }
      Log.Information($"Projektumbenennung abgeschlossen. {modifiedCount} von {files.Length} Dateien wurden geändert.");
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

    public static void MigrateToSqlite(string directoryPath)
    {
      if (DatabaseService.DatabaseExists(directoryPath)) return;

      var txtFiles = Directory.GetFiles(directoryPath, "*_AZ.txt");
      if (txtFiles.Length == 0) return;

      Log.Information($"Starte Migration von {txtFiles.Length} .txt Dateien zu SQLite in {directoryPath}");
      DatabaseService.InitializeDatabase(directoryPath);

      using var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={DatabaseService.GetDatabasePath(directoryPath)}");
      connection.Open();
      using var transaction = connection.BeginTransaction();

      try
      {
        foreach (var file in txtFiles)
        {
          string fileName = Path.GetFileName(file);
          if (fileName.Length < 8 || !DateTime.TryParseExact(fileName[..8], "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out var date))
          {
            continue;
          }

          string dateStr = date.ToString("yyyy-MM-dd");
          string[] lines = File.ReadAllLines(file);

          TimeSpan previousTime = TimeSpan.Zero;
          string previousName = string.Empty;

          foreach (string line in lines)
          {
            if (string.IsNullOrEmpty(line)) continue;
            if (line.Length < 4 || !TimeSpan.TryParseExact(line[..4], "hhmm", null, out var currentTime)) continue;

            string currentName = line.Length > 5 ? line[5..].Trim() : string.Empty;

            if (previousTime != TimeSpan.Zero && !string.IsNullOrEmpty(previousName))
            {
              var duration = currentTime - previousTime;
              long projectId = DatabaseService.GetOrCreateProjectId(connection, transaction, previousName);

              var cmd = connection.CreateCommand();
              cmd.Transaction = transaction;
              cmd.CommandText = "INSERT INTO TimeEntries (EntryDate, StartTime, EndTime, DurationTicks, ProjectId) VALUES (@date, @start, @end, @ticks, @projectId)";
              cmd.Parameters.AddWithValue("@date", dateStr);
              cmd.Parameters.AddWithValue("@start", previousTime.ToString());
              cmd.Parameters.AddWithValue("@end", currentTime.ToString());
              cmd.Parameters.AddWithValue("@ticks", duration.Ticks);
              cmd.Parameters.AddWithValue("@projectId", projectId);
              cmd.ExecuteNonQuery();
            }

            previousTime = currentTime;
            previousName = currentName;
          }
        }
        transaction.Commit();
        Log.Information("Migration erfolgreich abgeschlossen. Die originalen .txt Dateien wurden beibehalten.");
      }
      catch (Exception ex)
      {
        transaction.Rollback();
        Log.Error($"Fehler bei der Migration zu SQLite: {ex.Message}");
      }
    }

    #endregion Methods
  }
}
