namespace ArbeitszeitBericht.ViewModels
{
  using ArbeitszeitBericht.Helpers;
  using ArbeitszeitBericht.Models;
  using ArbeitszeitBericht.Services;
  using System.Data;

  public static class MainViewModel
  {
    #region Methods

    public static (DateTime FromDate, DateTime ToDate) ChangePeriod(DatePreset? selectedPreset, DateTime previousDate, int prevOrNext, TargetHoursConfig? targetConfig = null)
    {
      return TimeHelper.ChangePeriod(selectedPreset, previousDate, prevOrNext, targetConfig);
    }

    public static bool DirectoryExists(string path)
    {
      if (string.IsNullOrWhiteSpace(path)) return false;
      return System.IO.Directory.Exists(path) || System.IO.File.Exists(path);
    }

    public static string FormatTimeSpan(TimeSpan timeSpan)
    {
      return TimeHelper.FormatTimeSpan(timeSpan);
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

    #endregion Methods
  }
}