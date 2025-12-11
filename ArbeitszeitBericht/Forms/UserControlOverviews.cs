using ArbeitszeitBericht.Classes;
using ArbeitszeitBericht.Daten;
using ArbeitszeitBericht.Helpers;
using Serilog;

namespace ArbeitszeitBericht.Forms
{
  public partial class UserControlOverviews : UserControl
  {
    public string? DirectoryPath;

    public UserControlOverviews()
    {
      this.InitializeComponent();
    }

    public void BindDailySummaries(List<SummaryObject> dataSource)
    {
      this.BindDataToDataGridView(this.DataGridViewDaily, dataSource);
    }

    public void BindProjectSummaries(List<SummaryObject> dataSource)
    {
      this.BindDataToDataGridView(this.DataGridViewProjects, dataSource);
    }

    public void BindDataToDataGridView(DataGridView dataGridView, List<SummaryObject> dataList)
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

      DateTime date = DateTime.Parse(this.DataGridViewDaily.Rows[e.RowIndex].Cells[0].Value.ToString() ?? "");

      var (_, projects) = MainViewModel.ReadFilesInRange(this.DirectoryPath, date, date);

      new frmSingleProject(date.ToString("ddd dd.MM.yyyy"), projects);
    }

    private void DataGridViewProjects_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
    {
      if (e.RowIndex < 0 || this.DirectoryPath is null)
      {
        Log.Warning("Übersicht konnte nicht generiert werden, da kein Pfad festgelegt wurde.");
        return;
      }

      string projectName = this.DataGridViewProjects.Rows[e.RowIndex].Cells[0].Value.ToString() ?? "";

      var (_, matches) = MainViewModel.ReadFilesInRange(path: this.DirectoryPath, fromDate: new DateTime(1970, 1, 1), toDate: DateTime.Today, searchProject: projectName);

      new frmSingleProject(projectName, matches);
    }
  }
}
