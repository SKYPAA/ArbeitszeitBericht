using ArbeitszeitBericht.Classes;
using ArbeitszeitBericht.Daten;

namespace ArbeitszeitBericht.Forms
{
  public partial class frmSingleProject : Form
  {
    public frmSingleProject(string projectName, List<SummaryObject> matches)
    {
      this.InitializeComponent();
      this.Text = projectName;

      this.DataGridViewMatches.DataSource = MainViewModel.ToDataTable(matches);
      this.DataGridViewMatches.Columns["Duration"].Visible = false;

      this.Show();
    }
  }
}
