using ArbeitszeitBericht.Daten;
using ArbeitszeitBericht.Services;
using Serilog;

namespace ArbeitszeitBericht.Classes
{
  public class TextEditorViewModel
  {
    public static TimeSpan CreateOverviewTables(string[] lines, List<SummaryObject> projectSummaries, List<SummaryObject> dailySummaries, string filePath)
    {
      TimeSpan dailyTotal = FileService.ReadProjectsFromLines(lines, projectSummaries);
      var date = DateTime.ParseExact(Path.GetFileName(filePath).Substring(0, 8), "yyyyMMdd", null);
      dailySummaries.Add(new SummaryObject(date.ToString("ddd dd.MM.yyyy") ?? String.Empty, dailyTotal));

      return dailyTotal;
    }

    public static bool FileExists(string filePath)
    {
      return FileService.FileExists(filePath);
    }

    public static string GetFileName(string filePath)
    {
      return FileService.GetFileName(filePath);
    }

    public static string[] ReadAllLines(string filePath)
    {
      return FileService.ReadAllLines(filePath);
    }

    public static bool WriteToFile(string filePath, string[] lines)
    {
      try
      {
        Log.Debug($"Datei {filePath} erfolgreich geschrieben.");
        FileService.WriteToFile(filePath, lines);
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
