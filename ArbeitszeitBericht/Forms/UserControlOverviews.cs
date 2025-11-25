using ArbeitszeitBericht.Classes;
using ArbeitszeitBericht.Daten;

namespace ArbeitszeitBericht.Forms
{
  public partial class UserControlOverviews : UserControl
  {
    public UserControlOverviews()
    {
      this.InitializeComponent();
    }

    public void BindDataToDataGridView(DataGridView dataGridView, List<SummaryObject> dataList)
    {
      dataGridView.DataSource = Utils.ToDataTable(dataList);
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
      if (e.RowIndex < 0)
      {
        return;
      }
      DateTime date = DateTime.Parse(this.DataGridViewDaily.Rows[e.RowIndex].Cells[0].Value.ToString() ?? "");

      var (_, projects) = Utils.ReadDailyFilesInRange(date, date);

      new frmSingleProject(date.ToString("ddd dd.MM.yyyy"), projects);
    }

    private void DataGridViewProjects_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
    {
      if (e.RowIndex < 0)
      {
        return;
      }
      string projectName = this.DataGridViewProjects.Rows[e.RowIndex].Cells[0].Value.ToString() ?? "";

      var matches = Utils.SearchForProject(projectName, new DateTime(1970, 1, 1), DateTime.Today);

      new frmSingleProject(projectName, matches);
    }
  }
}
