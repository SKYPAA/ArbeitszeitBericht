using ArbeitszeitBericht.Forms;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;
using Serilog;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace ArbeitszeitBericht.ViewModels
{
  public static class TextEditorViewModel
  {
    public static void CreatePreviewForFile(UserControlOverviews OverviewControl, string[] lines, string? filePath = null)
    {
      List<SummaryObject> projectSummaries = [];
      List<SummaryObject> dailySummaries = [];

      TimeSpan dailyTotal = FileService.ReadProjectsFromLines(lines, projectSummaries);
      if (!string.IsNullOrEmpty(filePath))
      {
        DateTime fileDate = DateTime.ParseExact(FileService.GetFileName(filePath)[..8], "yyyyMMdd", null);
        dailySummaries.Add(new SummaryObject(TimeHelper.FormatDateTime(fileDate), dailyTotal));
      }
      else
      {
        dailySummaries.Add(new SummaryObject(string.Empty, dailyTotal));
      }

      OverviewControl.BindProjectSummaries(projectSummaries);
      OverviewControl.BindDailySummaries(dailySummaries);
    }

    public static bool FileExists(string filePath)
    {
      return FileService.FileExists(filePath);
    }

    public static string? GetDirectoryName(string filePath)
    {
      return FileService.GetDirectoryName(filePath);
    }

    public static string GetFileName(string filePath)
    {
      return FileService.GetFileName(filePath);
    }

    public static string[] ReadAllLinesFromFile(string filePath)
    {
      return FileService.ReadAllLinesFromFile(filePath);
    }

    public static bool WriteToFile(string filePath, string[] lines)
    {
      try
      {
        FileService.WriteToFile(filePath, lines);
        Log.Information($"Datei {filePath} erfolgreich geschrieben.");
      }
      catch (Exception ex)
      {
        Log.Error($"Fehler beim Schreiben der Datei: {filePath}\n\nDetails:\n{ex.Message}");
        return false;
      }

      return true;
    }

    public static bool FileChanged(string filePath)
     {
      var changed = FileService.GetFileChangedDate(filePath);
      var accessed = FileService.GetFileAccessDate(filePath);

      return accessed.CompareTo(changed) <= 0;
    }
  }
}
