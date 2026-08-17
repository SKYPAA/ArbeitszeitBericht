namespace ArbeitszeitBericht.ViewModels
{
  using System;
  using System.Collections.Generic;
  using System.IO;
  using System.Linq;
  using Helpers;
  using Models;
  using Services;
  using Views;
  using Serilog;

  public class TextEditorViewModel
  {
    public string DirectoryPath { get; set; }
    public DateTime CurrentDate { get; set; }

    public TextEditorViewModel(string directoryPath, DateTime date)
    {
      this.DirectoryPath = directoryPath;
      this.CurrentDate = date;
    }

    public static TimeSpan CalculateTotalDuration(List<TimeEntryItem> entries)
    {
      var (workDuration, _) = CalculateWorkAndBreakDuration(entries);
      return workDuration;
    }

    public static (TimeSpan workDuration, TimeSpan breakDuration) CalculateWorkAndBreakDuration(List<TimeEntryItem> entries)
    {
      TimeSpan dailyTotal = TimeSpan.Zero;
      TimeSpan breakTotal = TimeSpan.Zero;
      TimeSpan previousTime = TimeSpan.Zero;
      string previousProject = string.Empty;

      foreach (var entry in entries)
      {
        if (string.IsNullOrEmpty(entry.Time) || entry.Time.Length < 4) continue;
        string timeString = entry.Time.Replace(":", "");
        if (!TimeSpan.TryParseExact(timeString, "hhmm", null, out var currentTime)) continue;

        if (previousTime != TimeSpan.Zero && !string.IsNullOrEmpty(previousProject))
        {
          TimeSpan duration = currentTime - previousTime;
          if (duration > TimeSpan.Zero)
          {
            if (previousProject.Equals("Pause", StringComparison.OrdinalIgnoreCase))
            {
              breakTotal += duration;
            }
            else if (!previousProject.Equals("Feierabend", StringComparison.OrdinalIgnoreCase) && 
                     !DatabaseService.IsAbsenceProject(previousProject))
            {
              dailyTotal += duration;
            }
          }
        }

        previousTime = currentTime;
        previousProject = entry.Project ?? string.Empty;
      }

      return (dailyTotal, breakTotal);
    }

    public static TimeSpan CreatePreviewForEntries(OverviewsControl OverviewControl, List<TimeEntryItem> entries, DateTime date)
    {
      List<SummaryObject> projectSummaries = [];
      List<SummaryObject> dailySummaries = [];

      TimeSpan dailyTotal = TimeSpan.Zero;
      TimeSpan previousTime = TimeSpan.Zero;
      string previousProject = string.Empty;

      foreach (var entry in entries)
      {
        if (string.IsNullOrEmpty(entry.Time) || entry.Time.Length < 4) continue;
        string timeString = entry.Time.Replace(":", "");
        if (!TimeSpan.TryParseExact(timeString, "hhmm", null, out var currentTime)) continue;

        if (previousTime != TimeSpan.Zero && !string.IsNullOrEmpty(previousProject))
        {
          TimeSpan duration = currentTime - previousTime;
          if (!previousProject.Equals("Pause", StringComparison.OrdinalIgnoreCase) && 
              !previousProject.Equals("Feierabend", StringComparison.OrdinalIgnoreCase) &&
              !DatabaseService.IsAbsenceProject(previousProject))
          {
            dailyTotal += duration;
            var match = projectSummaries.FirstOrDefault(x => x.Name == previousProject);
            if (match != null)
            {
              match.Duration += duration;
            }
            else
            {
              int? tfsId = null;
              if (OverviewControl != null && !string.IsNullOrEmpty(OverviewControl.DirectoryPath))
              {
                try
                {
                  tfsId = DatabaseService.GetProjectTfsId(OverviewControl.DirectoryPath, previousProject);
                }
                catch (Exception ex)
                {
                  Log.Warning($"Fehler beim Laden der TFS ID für Projekt '{previousProject}': {ex.Message}");
                }
              }
              projectSummaries.Add(new SummaryObject(previousProject, duration, tfsId: tfsId));
            }
          }
        }

        previousTime = currentTime;
        previousProject = entry.Project ?? string.Empty;
      }

      dailySummaries.Add(new SummaryObject(TimeHelper.FormatDateTime(date), dailyTotal, date.ToString("yyyyMMdd")));

      if (OverviewControl != null)
      {
        OverviewControl.BindProjectSummaries(projectSummaries);
        OverviewControl.BindDailySummaries(dailySummaries);
      }

      return dailyTotal;
    }

    public List<TimeEntryItem> GetEntries()
    {
      return DatabaseService.GetEntriesForDate(this.DirectoryPath, this.CurrentDate);
    }

    public bool SaveEntries(List<TimeEntryItem> entries)
    {
      try
      {
        DatabaseService.SaveEntriesForDate(this.DirectoryPath, this.CurrentDate, entries);
        Log.Information($"Einträge für {this.CurrentDate:yyyy-MM-dd} gespeichert.");
        return true;
      }
      catch (Exception ex)
      {
        Log.Error($"Fehler beim Speichern der Einträge: {ex.Message}");
        return false;
      }
    }
  }
}