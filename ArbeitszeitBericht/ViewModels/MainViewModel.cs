using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;
using Serilog;
using System.Data;

namespace ArbeitszeitBericht.ViewModels
{
  public static class MainViewModel
  {
    public static string FormatTimeSpan(TimeSpan timeSpan)
    {
      return TimeHelper.FormatTimeSpan(timeSpan);
    }

    public static (DateTime FromDate, DateTime ToDate) ChangePeriod(DatePreset? selectedPreset, DateTime previousDate, int prevOrNext)
    {
      return TimeHelper.ChangePeriod(selectedPreset, previousDate, prevOrNext);
    }

    public static (List<SummaryObject> dailySummaries, List<SummaryObject> projectSummaries) ReadFilesInRange(string path, DateTime fromDate, DateTime toDate, string searchProject = "")
    {
      List<SummaryObject> dailySummaries = [];
      List<SummaryObject> projectSummaries = [];

      Log.Debug($"Ordnerpfad: {path}");

      for (DateTime date = fromDate; date <= toDate; date = date.AddDays(1))
      {
        string filePath = Path.Combine(path, TimeHelper.FormatFileName(date));

        TimeSpan dailyTotal = FileService.ReadProjectsFromFile(filePath, projectSummaries, searchProject, date);

        if (dailyTotal > TimeSpan.Zero)
        {
          dailySummaries.Add(new SummaryObject(TimeHelper.FormatDateTime(date), dailyTotal));
        }
      }

      return (dailySummaries, projectSummaries);
    }

    public static bool DirectoryExists(string directoryPath)
    {
      return FileService.DirectoryExists(directoryPath);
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