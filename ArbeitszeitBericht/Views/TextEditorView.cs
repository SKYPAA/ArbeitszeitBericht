namespace ArbeitszeitBericht.Forms
{
  using ArbeitszeitBericht.Helpers;
  using ArbeitszeitBericht.Models;
  using ArbeitszeitBericht.ViewModels;

  using Serilog;

  public partial class TextEditorView : Form
  {
    #region Fields

    private readonly System.Windows.Forms.Timer previewTimer = new();

    private string filePath = string.Empty;
    private string formTitle = string.Empty;
    private bool textChanged = false;
    private TextEditorViewModel? viewModel;

    #endregion Fields

    #region Constructors

    public TextEditorView()
    {
      this.InitializeComponent();
      this.NewFile();

      this.Load += this.TextEditorView_Load;
    }

    public TextEditorView(string filePath)
    {
      this.filePath = filePath;

      this.InitializeComponent();
      this.OpenFile();

      this.Load += this.TextEditorView_Load;
    }

    #endregion Constructors

    #region Methods

    private bool CloseFile()
    {
      if (!this.IsFileSaved())
      {
        DialogResult result = MessageBox.Show("Möchten Sie die Änderungen speichern?",
                                              "Ungespeicherte Änderungen",
                                              MessageBoxButtons.YesNoCancel,
                                              MessageBoxIcon.Information);
        switch (result)
        {
          case DialogResult.Yes:
            this.Save();
            break;
          case DialogResult.Cancel:
            return false;
        }
      }

      this.RichTextBox.Text = string.Empty;
      this.filePath = string.Empty;
      this.userControlOverviews.DirectoryPath = null;

      return true;
    }

    private void InitializePreviewDelayComboBox()
    {
      this.ToolStripComboBoxPreviewDelay.ComboBox.DisplayMember = "Text";
      this.ToolStripComboBoxPreviewDelay.ComboBox.ValueMember = "Delay";

      BindingSource bs = new()
      {
        DataSource = PreviewDelayPreset.Presets
      };

      this.ToolStripComboBoxPreviewDelay.ComboBox.DataSource = bs;
      this.ToolStripComboBoxPreviewDelay.ComboBox.BindingContext = new BindingContext();
      this.ToolStripComboBoxPreviewDelay.ComboBox.SelectedValue = Properties.Settings.Default.PreviewDelay;
    }

    private void InitializePreviewTimer()
    {
      this.previewTimer.Interval = this.ToolStripComboBoxPreviewDelay.ComboBox.SelectedValue as int? ?? 1000;
      this.previewTimer.Tick += this.PreviewTimer_Tick!;
    }

    private bool IsFileSaved()
    {
      return this.viewModel!.FileExists()
          //&& !this.viewModel.FileChanged();
          && !this.textChanged;
    }

    private void NewFile()
    {
      this.RichTextBox.Text = string.Empty;
      this.filePath = string.Empty;
      this.formTitle = "Neu";
    }

    private void OpenFile()
    {
      this.Enabled = false;
      this.viewModel = new TextEditorViewModel(this.filePath);

      this.userControlOverviews.DirectoryPath = this.viewModel.GetDirectoryName();
      this.RichTextBox.Lines = this.viewModel.ReadAllLinesFromFile();
      this.formTitle = this.viewModel.GetFileName();

      this.viewModel.CreatePreviewForFile(OverviewControl: this.userControlOverviews, lines: this.RichTextBox.Lines);

      this.Enabled = true;
    }

    private void PreviewTimer_Tick(object sender, EventArgs e)
    {
      this.previewTimer.Stop();

      this.viewModel!.CreatePreviewForFile(OverviewControl: this.userControlOverviews, lines: this.RichTextBox.Lines);

      this.UpdateFormText();
    }

    private void RichTextBox1_TextChanged(object sender, EventArgs e)
    {
      this.previewTimer.Stop();
      this.textChanged = true;
      this.previewTimer.Start();
    }

    private void Save()
    {
      if (this.viewModel!.FileExists())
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

    private void TextEditorView_Load(object? sender, EventArgs e)
    {
      this.ToolStripComboBoxPreviewDelay.ComboBox.SelectedValueChanged -= this.ToolStripComboBoxPreviewDelay_SelectedValueChanged;

      this.InitializePreviewDelayComboBox();
      this.InitializePreviewTimer();

      this.ToolStripComboBoxPreviewDelay.ComboBox.SelectedValueChanged += this.ToolStripComboBoxPreviewDelay_SelectedValueChanged;
    }

    private void ToolStripButtonPin_CheckedChanged(object sender, EventArgs e)
    {
      this.TopMost = !this.TopMost;
      this.ToolStripButtonPin.Image = this.TopMost ? Properties.Resources.unpin : Properties.Resources.pin;
    }

    private void ToolStripComboBoxPreviewDelay_SelectedValueChanged(object? sender, EventArgs e)
    {
      var selectedValue = this.ToolStripComboBoxPreviewDelay.ComboBox.SelectedValue;
      if (selectedValue is null)
      {
        return;
      }

      this.previewTimer.Interval = (int)selectedValue;
      Properties.Settings.Default.PreviewDelay = (int)selectedValue;
      Properties.Settings.Default.Save();
      Log.Debug($"{Properties.Settings.Default.PreviewDelay}");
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
      if (this.OpenFileDialog.ShowDialog() == DialogResult.OK && this.CloseFile())
      {
        this.filePath = this.OpenFileDialog.FileName;
        this.OpenFile();
      }
    }

    private void ToolStripMenuItemPreview_CheckedChanged(object sender, EventArgs e)
    {
      this.tableLayoutPanel1.ColumnCount = this.ToolStripMenuItemPreview.Checked ? 2 : 1;
    }

    private void ToolStripMenuItemSaveAs_Click(object sender, EventArgs e)
    {
      this.SaveAs();
    }

    private void ToolStripMenuItemSave_Click(object sender, EventArgs e)
    {
      if (!this.IsFileSaved())
      {
        this.Save();
        this.UpdateFormText();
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
      if (this.viewModel!.WriteToFile(this.RichTextBox.Lines))
      {
        this.userControlOverviews.DirectoryPath = this.viewModel.GetDirectoryName();
        this.formTitle = this.viewModel.GetFileName();
        this.textChanged = false;
      }
      else
      {
        MessageBox.Show($"Beim Speichern der Datei ist ein Fehler aufgetreten. Siehe Log für Details: {Services.LoggingService.GetCurrentLogPath}",
                        "Fehler",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
      }
    }

    #endregion Methods
  }
}