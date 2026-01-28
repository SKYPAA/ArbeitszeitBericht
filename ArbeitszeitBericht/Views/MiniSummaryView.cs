namespace ArbeitszeitBericht.Forms
{
  using ArbeitszeitBericht.Models;
  using ArbeitszeitBericht.Services;
  using ArbeitszeitBericht.ViewModels;

  public partial class MiniSummaryView : Form
  {
    #region Fields

    private readonly string? directoryPath;
    private readonly bool editable;
    private readonly List<SummaryObject> matches;

    private string projectName;

    #endregion Fields

    #region Constructors

    public MiniSummaryView(string projectName, List<SummaryObject> matches, bool editable = false, string? directoryPath = null)
    {
      this.InitializeComponent();
      this.Text = projectName;
      this.projectName = projectName;
      this.matches = matches;
      this.editable = editable;
      this.directoryPath = directoryPath;

      this.InitUi();
      this.directoryPath = directoryPath;
    }

    #endregion Constructors

    #region Methods

    private void ButtonSaveChanges_Click(object sender, EventArgs e)
    {
      var newProjectName = this.TextBoxName.Text.Trim();
      if (!newProjectName.Equals(this.projectName) && this.directoryPath is not null)
      {
        new FileService(this.directoryPath).RenameProject(this.projectName, newProjectName, this.matches.Select(x => x.Name).ToList());
        this.projectName = newProjectName;
        this.Text = newProjectName;

        this.ButtonSaveChanges.Enabled = false;
      }
    }

    private void InitUi()
    {
      this.DataGridViewMatches.DataSource = MainViewModel.ToDataTable(this.matches);
      this.DataGridViewMatches.Columns["Duration"].Visible = false;

      if (this.editable)
      {
        this.GroupBoxProperties.Visible = true;
        this.TextBoxName.Text = this.projectName;
      }
    }

    private void TextBoxName_TextChanged(object sender, EventArgs e)
    {
      bool textChanged = !this.TextBoxName.Text.Trim().Equals(this.projectName);

      this.ButtonSaveChanges.Enabled = textChanged;
    }

    #endregion Methods
  }
}