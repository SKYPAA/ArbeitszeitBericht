using ArbeitszeitBericht.Classes;
using ArbeitszeitBericht.Daten;
using ArbeitszeitBericht.Helpers;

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
      this.Init();
      this.OpenFile(filePath);
    }

    private bool CloseFile()
    {
      if (!this.IsFileSaved())
      {
        DialogResult dialogResult = MessageBox.Show("Möchten Sie die Änderungen speichern?", "Ungespeicherte Änderungen", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Information);
        switch (dialogResult)
        {
          case DialogResult.Yes:
            this.Save();
            break;
          case DialogResult.Cancel:
            return false;
        }
      }

      this.richTextBox1.Text = String.Empty;
      this.filePath = String.Empty;
      this.userControlOverviews.DirectoryPath = null;

      return true;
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

      return File.ReadAllLines(filePath).SequenceEqual(richTextBox1.Lines);
    }

    private void NewFile()
    {
      this.richTextBox1.Text = String.Empty;
      this.filePath = String.Empty;
      this.formTitle = "Neu";
    }

    private void OpenFile(string filePath)
    {
      this.Enabled = false;
      this.filePath = filePath;
      this.userControlOverviews.DirectoryPath = Path.GetDirectoryName(this.filePath);

      this.richTextBox1.Lines = TextEditorViewModel.ReadAllLines(this.filePath);
      this.formTitle = TextEditorViewModel.GetFileName(this.filePath);

      this.Enabled = true;
    }

    private void Save()
    {
      if (TextEditorViewModel.FileExists(this.filePath))
      {
        this.WriteToFile();
      }
      else
      {
        this.SaveAs();
      }
    }

    private void SaveAs()
    {
      this.SaveFileDialog.FileName = TimeHelper.FormatFileName(DateTime.Today);
      this.SaveFileDialog.Filter = "Textdateien (*.txt)|*.txt";

      if (this.SaveFileDialog.ShowDialog() == DialogResult.OK)
      {
        this.filePath = this.SaveFileDialog.FileName;
        this.WriteToFile();
      }
    }

    private void UpdateFormText()
    {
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

    private void WriteToFile()
    {
      if (TextEditorViewModel.WriteToFile(filePath, this.richTextBox1.Lines))
      {
        this.formTitle = TextEditorViewModel.GetFileName(this.filePath);
      }
      else
      {
        MessageBox.Show($"Beim Speichern der Datei ist ein Fehler aufgetreten. Siehe Log für Details: {Services.LoggingService.GetCurrentLogPath}",
                        "Fehler",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
      }
    }

    private void PreviewTimer_Tick(object sender, EventArgs e)
    {
      this.previewTimer.Stop();

      List<SummaryObject> projectSummaries = new();
      List<SummaryObject> dailySummaries = new();

      TextEditorViewModel.CreateOverviewTables(this.richTextBox1.Lines, projectSummaries, dailySummaries, this.filePath);

      this.userControlOverviews.BindProjectSummaries(projectSummaries);
      this.userControlOverviews.BindDailySummaries(dailySummaries);

      this.UpdateFormText();
    }

    private void RichTextBox1_TextChanged(object sender, EventArgs e)
    {
      this.previewTimer.Stop();
      this.previewTimer.Start();
    }

    private void ToolStripMenuItemClose_Click(object sender, EventArgs e)
    {
      if (this.CloseFile())
      {
        this.Close();
      }
    }

    private void ToolStripMenuItemNew_Click(object sender, EventArgs e)
    {
      if (this.CloseFile())
      {
        this.NewFile();
      }
    }

    private void ToolStripMenuItemOpen_Click(object sender, EventArgs e)
    {
      DialogResult result = this.OpenFileDialog.ShowDialog();
      if (result == DialogResult.OK && this.CloseFile())
      {
        this.OpenFile(this.OpenFileDialog.FileName);
      }
    }

    private void ToolStripMenuItemSave_Click(object sender, EventArgs e)
    {
      if (!this.IsFileSaved())
      {
        this.Save();
        this.UpdateFormText();
      }
    }

    private void ToolStripMenuItemSaveAs_Click(object sender, EventArgs e)
    {
      this.SaveAs();
    }
  }
}
