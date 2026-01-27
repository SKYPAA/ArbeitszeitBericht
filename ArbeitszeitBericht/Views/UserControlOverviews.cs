namespace ArbeitszeitBericht.Forms
{
  using ArbeitszeitBericht.Helpers;
  using ArbeitszeitBericht.Models;
  using ArbeitszeitBericht.Services;
  using ArbeitszeitBericht.ViewModels;

  using Serilog;

  public partial class UserControlOverviews : UserControl
  {
    #region Fields

    public string? DirectoryPath;

    #endregion Fields

    #region Constructors

    public UserControlOverviews()
    {
      this.InitializeComponent();
    }

    #endregion Constructors

    #region Methods

    public static void BindDataToDataGridView(DataGridView dataGridView, List<SummaryObject> dataList)
    {
      dataGridView.DataSource = MainViewModel.ToDataTable(dataList);
      dataGridView.Columns["Duration"].Visible = false;
      dataGridView.Columns["Dauer"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
      dataGridView.Columns["Dauer"].Width = 65;

      foreach (DataGridViewColumn col in dataGridView.Columns)
      {
        if (col.Name != "Dauer")
        {
          col.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        }
      }
    }

    public void BindDailySummaries(List<SummaryObject> dataSource)
    {
      BindDataToDataGridView(this.DataGridViewDaily, dataSource);
    }

    public void BindProjectSummaries(List<SummaryObject> dataSource)
    {
      BindDataToDataGridView(this.DataGridViewProjects, dataSource);
    }

    public void ClearDataGrids()
    {
      this.DataGridViewDaily.DataSource = null;
      this.DataGridViewProjects.DataSource = null;
    }

    private void DataGridViewDaily_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
    {
      if (e.RowIndex < 0 || this.DirectoryPath is null)
      {
        return;
      }

      DateTime date = DateTime.Parse(this.DataGridViewDaily.Rows[e.RowIndex].Cells[0].Value.ToString()!);

      var (_, projects) = FileService.ReadFilesInRange(this.DirectoryPath, date, date);

      new MiniSummaryView(TimeHelper.FormatDateTime(date), projects).Show();
    }

    private void DataGridViewProjects_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
    {
      if (e.RowIndex < 0 || this.DirectoryPath is null)
      {
        Log.Error("Übersicht konnte nicht generiert werden, da die Datei noch nicht gespeichert wurde.");
        return;
      }

      string projectName = this.DataGridViewProjects.Rows[e.RowIndex].Cells[0].Value.ToString() ?? "";

      var (_, matches) = FileService.ReadFilesInRange(path: this.DirectoryPath, fromDate: new DateTime(1970, 1, 1), toDate: DateTime.Today, searchProject: projectName);

      new MiniSummaryView(projectName, matches, editable: true, this.DirectoryPath).Show();
    }

    #endregion Methods
  }
}