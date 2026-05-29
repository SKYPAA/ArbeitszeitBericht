namespace ArbeitszeitBericht.ViewModels
{
  using ArbeitszeitBericht.Views;
  using ArbeitszeitBericht.Helpers;
  using ArbeitszeitBericht.Models;
  using ArbeitszeitBericht.Services;

  using Serilog;

  public class TextEditorViewModel
  {
    #region Fields

    public string filePath;
    private FileService fileService;

    #endregion Fields

    #region Constructors

    public TextEditorViewModel(string filePath)
    {
      this.filePath = filePath;
      this.fileService = new FileService(filePath);
    }

    #endregion Constructors

    #region Methods

    //public void CreatePreviewForFile(UserControlOverviews OverviewControl, string[] lines)
    //{
    //  List<SummaryObject> projectSummaries = [];
    //  List<SummaryObject> dailySummaries = [];

    //  TimeSpan dailyTotal = FileService.ReadAllLines(lines, projectSummaries);
    //  if (!string.IsNullOrEmpty(this.filePath))
    //  {
    //    DateTime fileDate = DateTime.ParseExact(this.fileService.GetFileName()[..8], "yyyyMMdd", null);
    //    dailySummaries.Add(new SummaryObject(TimeHelper.FormatDateTime(fileDate), dailyTotal));
    //  }
    //  else
    //  {
    //    dailySummaries.Add(new SummaryObject("Neu", dailyTotal));
    //  }

    //  OverviewControl.BindProjectSummaries(projectSummaries);
    //  OverviewControl.BindDailySummaries(dailySummaries);
    //}

    public static void CreatePreviewForLines(OverviewsControl OverviewControl, string[] lines, string? filePath = null)
    {
      List<SummaryObject> projectSummaries = [];
      List<SummaryObject> dailySummaries = [];

      TimeSpan dailyTotal = FileService.ReadAllLines(lines, projectSummaries);
      if (string.IsNullOrEmpty(filePath))
      {
        dailySummaries.Add(new SummaryObject("Neu", dailyTotal));
      }
      else
      {

      }

      OverviewControl.BindProjectSummaries(projectSummaries);
      OverviewControl.BindDailySummaries(dailySummaries);
    }

    public void CreatePreviewForFile(OverviewsControl OverviewControl)
    {
      List<SummaryObject> projectSummaries = [];
      List<SummaryObject> dailySummaries = [];

      var lines = this.fileService.ReadAllLinesFromFile();

      TimeSpan dailyTotal = FileService.ReadAllLines(lines, projectSummaries);

      DateTime fileDate = DateTime.ParseExact(this.fileService.GetFileName()[..8], "yyyyMMdd", null);

      dailySummaries.Add(new SummaryObject(TimeHelper.FormatDateTime(fileDate), dailyTotal));

      OverviewControl.BindProjectSummaries(projectSummaries);
      OverviewControl.BindDailySummaries(dailySummaries);
    }

    public bool FileChanged()
    {
      var changed = this.fileService.GetFileChangedDate();
      var accessed = this.fileService.GetFileAccessDate();

      return changed.CompareTo(accessed) <= 0;
    }

    public bool FileExists()
    {
      return this.fileService.FileExists();
    }

    public string? GetDirectoryName()
    {
      return this.fileService.GetDirectoryName();
    }

    public string GetFileName()
    {
      return this.fileService.GetFileName();
    }

    public string[] ReadAllLinesFromFile()
    {
      return this.fileService.ReadAllLinesFromFile();
    }

    public bool WriteToFile(string[] lines)
    {
      try
      {
        this.fileService.WriteLinesToFile(lines);
        Log.Information($"Datei {this.filePath} erfolgreich geschrieben.");
      }
      catch (Exception ex)
      {
        Log.Error($"Fehler beim Schreiben der Datei: {this.filePath}\n\nDetails:\n{ex.Message}");
        return false;
      }

      return true;
    }

    #endregion Methods
  }
}