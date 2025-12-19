using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.ViewModels;

namespace ArbeitszeitBericht.Forms
{
  public partial class MiniSummaryView : Form
  {
    public MiniSummaryView(string projectName, List<SummaryObject> matches)
    {
      this.InitializeComponent();
      this.Text = projectName;

      this.DataGridViewMatches.DataSource = MainViewModel.ToDataTable(matches);
      this.DataGridViewMatches.Columns["Duration"].Visible = false;
    }
  }
}
