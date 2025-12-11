using ArbeitszeitBericht.Daten;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Services;
using System.Data;

namespace ArbeitszeitBericht.Classes
{
  public static class MainViewModel
  {
    public static string FormatTimeSpan(TimeSpan timeSpan)
    {
      return TimeHelper.FormatTimeSpan(timeSpan);
    }

    public static (DateTime FromDate, DateTime ToDate) ChangePeriodUsingDateTime(DatePreset? selectedPreset, DateTime previousDate, int prevOrNext)
    {
      return TimeHelper.ChangePeriodUsingDateTime(selectedPreset, previousDate, prevOrNext);
    }

    public static (List<SummaryObject> dailySummaries, List<SummaryObject> projectSummaries) ReadFilesInRange(string path, DateTime fromDate, DateTime toDate, string searchProject = "")
    {
      List<SummaryObject> dailySummaries = new();
      List<SummaryObject> projectSummaries = new();

      for (DateTime date = fromDate; date <= toDate; date = date.AddDays(1))
      {
        string filePath = Path.Combine(path, TimeHelper.FormatFileName(date));

        TimeSpan dailyTotal = FileService.ReadProjectsFromFile(filePath, projectSummaries, searchProject, date);

        if (dailyTotal > TimeSpan.Zero)
        {
          dailySummaries.Add(new SummaryObject(date.ToString("ddd dd.MM.yyyy"), dailyTotal));
        }
      }

      return (dailySummaries, projectSummaries);
    }

    public static bool ValidatePath(string path)
    {
      return FileService.ValidatePath(path);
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