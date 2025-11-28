using ArbeitszeitBericht.Classes;
using ArbeitszeitBericht.Daten;
using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Forms
{
  public partial class frmTextEditor : Form
  {
    private const short PreviewDelay = 1000;

    private string filePath = String.Empty;
    private string formTitle = String.Empty;
    private System.Windows.Forms.Timer previewTimer = new();

    public frmTextEditor()
    {
      this.Init();
      this.NewFile();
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

      this.previewTimer.Interval = PreviewDelay;
      this.previewTimer.Tick += this.PreviewTimer_Tick!;
    }

    private bool IsFileSaved()
    {
      if (!File.Exists(this.filePath))
      {
        return false;
      }

      return String.Equals(File.ReadAllText(this.filePath), this.richTextBox1.Text);
    }

    private void NewFile()
    {
      this.richTextBox1.Text = String.Empty;
      this.filePath = String.Empty;
      this.formTitle = "Neu";
    }

    private async void OpenFile(string filePath)
    {
      if (File.Exists(filePath))
      {
        this.Enabled = false;

        string fileText = await File.ReadAllTextAsync(filePath);
        this.richTextBox1.Text = fileText;
        this.filePath = filePath;
        this.formTitle = Path.GetFileName(filePath);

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

      this.formTitle = Path.GetFileName(filePath);
      this.Text = this.formTitle + " - gespeichert";
    }

    private void SaveFileAs()
    {
      this.SaveFileDialog.FileName = TimeHelper.FormatFileName(DateTime.Today);
      this.SaveFileDialog.Filter = "*.txt";
      this.DialogResult = this.SaveFileDialog.ShowDialog();
      if (this.DialogResult == DialogResult.OK)
      {
        this.filePath = this.SaveFileDialog.FileName;
        this.SaveFile();
      }
    }

    private void PreviewTimer_Tick(object sender, EventArgs e)
    {
      this.previewTimer.Stop();

      List<SummaryObject> dailySummaries = new();
      List<SummaryObject> projectSummaries = new();

      TimeSpan dailyTotal = Utils.ReadDataFromLines(this.richTextBox1.Lines, projectSummaries);
      dailySummaries.Add(new SummaryObject("", dailyTotal));

      this.userControlOverviews.BindDailySummaries(dailySummaries);
      this.userControlOverviews.BindProjectSummaries(projectSummaries);

      this.Text = this.formTitle;

      if (this.IsFileSaved())
      {
        this.Text += " - gespeichert";
      }
      else
      {
        this.Text += " - ungespeicherte Änderungen";
      }
    }

    private void RichTextBox1_TextChanged(object sender, EventArgs e)
    {
      this.previewTimer.Stop();
      this.previewTimer.Start();
    }

    private void ToolStripMenuItemClose_Click(object sender, EventArgs e)
    {
      if (!this.IsFileSaved())
      {
        DialogResult dialogResult = MessageBox.Show("Möchten Sie die Änderungen speichern?", "Ungespeicherte Änderungen", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Information);
        switch (dialogResult)
        {
          case DialogResult.Yes:
            this.SaveFile();
            break;
          case DialogResult.Cancel:
            return;
        }
      }

      this.Close();
    }

    private void ToolStripMenuItemNew_Click(object sender, EventArgs e)
    {
      this.NewFile();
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
      if (this.IsFileSaved())
      {
        return;
      }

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
