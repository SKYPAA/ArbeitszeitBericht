using ArbeitszeitBericht.Daten;
using ArbeitszeitBericht.Services;
using System.Data;

namespace ArbeitszeitBericht.Classes
{
  public static class Utils
  {
    public static string FormatTimeSpan(TimeSpan timeSpan)
    {
      return TimeHelper.FormatTimeSpan(timeSpan);
    }

    public static (DateTime FromDate, DateTime ToDate) ChangePeriodUsingDateTime(DatePreset? selectedPreset, DateTime previousDate, int prevOrNext)
    {
      return TimeHelper.ChangePeriodUsingDateTime(selectedPreset, previousDate, prevOrNext);
    }

    public static (List<SummaryObject> dailySummaries, List<SummaryObject> projectSummaries) ReadDailyFilesInRange(DateTime fromDate, DateTime toDate)
    {
      return FileService.ReadDailyFilesInRange(fromDate, toDate);
    }

    public static TimeSpan ReadDataFromLines(string[] lines, List<SummaryObject> projectSummaries)
    {
      return FileService.ReadDataFromLines(lines, projectSummaries);
    }

    public static bool ProcessDataPath(string path)
    {
      return FileService.ProcessDataPath(path);
    }

    public static List<SummaryObject> SearchForProject(string searchName, DateTime startDate, DateTime endDate)
    {
      return FileService.SearchForProject(searchName, startDate, endDate);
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