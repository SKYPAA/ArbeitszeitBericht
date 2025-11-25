using ArbeitszeitBericht.Classes;
using ArbeitszeitBericht.Daten;

namespace ArbeitszeitBericht.Forms
{
  public partial class frmTextEditor : Form
  {
    private System.Windows.Forms.Timer previewTimer = new();
    private const short previewDelay = 1000;
    private string filePath = String.Empty;

    public frmTextEditor()
    {
      this.Init();
    }

    public frmTextEditor(string filePath)
    {
      this.filePath = filePath;
      this.Init();
      this.OpenFile(this.filePath);
    }

    private void Init()
    {
      this.InitializeComponent();
      this.Show();

      this.previewTimer.Interval = previewDelay;
      this.previewTimer.Tick += this.previewTimer_Tick!;
    }

    private async void OpenFile(string filePath)
    {
      if (File.Exists(filePath))
      {
        this.Enabled = false;

        string fileText = await File.ReadAllTextAsync(filePath);
        this.richTextBox1.Text = fileText;

        this.Enabled = true;
      }
      else
      {
        MessageBox.Show($"Es existiert keine Datei unter folgendem Dateipfad: {filePath}", "Ungültiger Dateipfad", MessageBoxButtons.OK, MessageBoxIcon.Error);
      }
    }

    private void SaveFile()
    {
      File.WriteAllText(this.filePath, this.richTextBox1.Text);
    }

    private void SaveFileAs()
    {
      this.DialogResult = this.SaveFileDialog.ShowDialog();
      if (this.DialogResult == DialogResult.OK)
      {
        this.filePath = this.SaveFileDialog.FileName;
        this.SaveFile();
      }
    }

    private void previewTimer_Tick(object sender, EventArgs e)
    {
      this.previewTimer.Stop();

      List<SummaryObject> dailySummaries = new();
      List<SummaryObject> projectSummaries = new();

      TimeSpan dailyTotal = Utils.ReadDataFromLines(this.richTextBox1.Lines, projectSummaries);
      dailySummaries.Add(new SummaryObject("", dailyTotal));

      this.userControlOverviews.BindDailySummaries(dailySummaries);
      this.userControlOverviews.BindProjectSummaries(projectSummaries);
    }

    private void RichTextBox1_TextChanged(object sender, EventArgs e)
    {
      this.previewTimer.Stop();
      this.previewTimer.Start();
    }

    private void ToolStripMenuItemNew_Click(object sender, EventArgs e)
    {
      this.richTextBox1.Text = String.Empty;
      this.filePath = String.Empty;
    }

    private void ToolStripMenuItemOpen_Click(object sender, EventArgs e)
    {
      DialogResult result = this.OpenFileDialog.ShowDialog();
      if (result == DialogResult.OK)
      {
        this.OpenFile(this.OpenFileDialog.FileName);
      }
    }

    private void ToolStripMenuItemSave_Click(object sender, EventArgs e)
    {
      if (File.Exists(this.filePath))
      {
        this.SaveFile();
      }
      else
      {
        this.SaveFileAs();
      }
    }

    private void ToolStripMenuItemSaveAs_Click(object sender, EventArgs e)
    {
      this.SaveFileAs();
    }
  }
}
