namespace ArbeitszeitBericht
{
  using System.Diagnostics;
  using System.Runtime.InteropServices;

  using ArbeitszeitBericht.Forms;
  using ArbeitszeitBericht.Globals;
  using ArbeitszeitBericht.Models;
  using ArbeitszeitBericht.Services;
  using ArbeitszeitBericht.ViewModels;

  using Serilog;
  using Serilog.Events;

  public partial class MainView : Form
  {
    #region Constructors

    public MainView()
    {
      this.InitializeComponent();
      this.Init();
    }

    #endregion Constructors

    #region Methods

    private static Color GetColorForLevel(LogEventLevel level)
    {
      return level switch
      {
        LogEventLevel.Verbose => Color.DimGray,
        LogEventLevel.Debug => Color.Gray,
        LogEventLevel.Information => Color.DarkGreen,
        LogEventLevel.Warning => Color.Orange,
        LogEventLevel.Error => Color.Red,
        LogEventLevel.Fatal => Color.DarkRed,
        _ => Color.Black
      };
    }

    private void AddPresetsToCombobox()
    {
      this.ComboBoxPresets.DataSource = DatePreset.Presets;
      this.ComboBoxPresets.DisplayMember = "Name";
    }

    private void AppendColoredText(string text, Color color)
    {
      this.RichTextBoxLog.SelectionStart = this.RichTextBoxLog.TextLength;
      this.RichTextBoxLog.SelectionLength = 0;
      this.RichTextBoxLog.SelectionColor = color;
      this.RichTextBoxLog.AppendText(text);
      this.RichTextBoxLog.SelectionColor = Color.Black;
    }

    private void AppendLogToTextBox(string timestamp, LogEventLevel level, string message)
    {
      if (this.RichTextBoxLog.InvokeRequired)
      {
        this.RichTextBoxLog.Invoke(
            new Action(() => this.AppendLogToTextBox(timestamp, level, message))
        );
        return;
      }

      this.AppendColoredText($"{timestamp} ", Color.Blue);
      this.AppendColoredText($"[{level}] ", GetColorForLevel(level));
      this.AppendColoredText(message + Environment.NewLine, Color.Black);

      this.RichTextBoxLog.ScrollToCaret();
    }

    private void ButtonCreateOverview_Click(object sender, EventArgs e)
    {
      this.ButtonCreateOverview.Enabled = false;
      string path = this.TextBoxDataPath.Text;
      if (!MainViewModel.DirectoryExists(path))
      {
        MessageBox.Show("Ungültiger Dateipfad", "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
        return;
      }

      this.ReadDataFromDateRange(path);
      Properties.Settings.Default.FolderPath = this.TextBoxDataPath.Text;
      Properties.Settings.Default.Save();
      this.ButtonCreateOverview.Enabled = true;
    }

    private void ButtonNextPeriod_Click(object sender, EventArgs e)
    {
      var selectedPreset = this.ComboBoxPresets.SelectedItem as DatePreset;
      DateTime previousDate = this.DateTimePickerFromDate.Value;

      (DateTime fromDate, DateTime toDate) = MainViewModel.ChangePeriod(selectedPreset, previousDate, 1);

      this.DateTimePickerFromDate.Value = fromDate;
      this.DateTimePickerToDate.Value = toDate;
    }

    private void ButtonPreviousPeriod_Click(object sender, EventArgs e)
    {
      var selectedPreset = this.ComboBoxPresets.SelectedItem as DatePreset;
      DateTime previousDate = this.DateTimePickerFromDate.Value;
      (DateTime fromDate, DateTime toDate) = MainViewModel.ChangePeriod(selectedPreset, previousDate, -1);

      this.DateTimePickerFromDate.Value = fromDate;
      this.DateTimePickerToDate.Value = toDate;
    }

    private void ButtonSelectPath_Click(object sender, EventArgs e)
    {
      this.userControlOverviews.ClearDataGrids();

      if (this.FolderBrowserDialog.ShowDialog() == DialogResult.OK)
      {
        this.TextBoxDataPath.Text = this.FolderBrowserDialog.SelectedPath;
      }
    }

    private void ComboboxPresets_SelectedIndexChanged(object sender, EventArgs e)
    {
      if (this.ComboBoxPresets.SelectedItem is not DatePreset selectedPreset)
      {
        MessageBox.Show("Ungültiges Preset ausgewählt.", "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
        return;
      }
      if (selectedPreset.Name == "Alle bis heute")
      {
        this.ButtonNextPeriod.Enabled = false;
        this.ButtonPreviousPeriod.Enabled = false;
      }
      else
      {
        this.ButtonNextPeriod.Enabled = true;
        this.ButtonPreviousPeriod.Enabled = true;
      }

      this.DateTimePickerFromDate.Value = selectedPreset.FromDate;
      this.DateTimePickerToDate.Value = selectedPreset.ToDate;
    }

    private void Init()
    {
      LoggingService.InitializeLogger(this.AppendLogToTextBox);
      Log.Information("Anwendung gestartet.");

      this.InitializePresets();
      this.LoadUserConfig();
    }

    private void InitializePresets()
    {
      this.AddPresetsToCombobox();
    }

    private void LoadUserConfig()
    {
      Log.Debug("Lade user.config...");
      var config = Properties.Settings.Default;

      this.TextBoxDataPath.Text = config.FolderPath;
      this.ToolStripMenuItemViewLog.Checked = config.IsLogVisible;

      Log.Debug("user.config geladen.");
    }

    private void MainView_FormClosing(object sender, FormClosingEventArgs e)
    {
      Log.Information("Anwendung beendet.");
    }

    private void ReadDataFromDateRange(string path)
    {
      DateTime fromDate = this.DateTimePickerFromDate.Value.Date;
      DateTime toDate = this.DateTimePickerToDate.Value.Date;
      if (fromDate > toDate)
      {
        MessageBox.Show("Das Startdatum muss vor dem Enddatum liegen.", "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
        return;
      }

      Stopwatch stopwatch = new();
      stopwatch.Start();

      var (dailySummaries, projectSummaries) = FileService.ReadFilesInRange(path, fromDate, toDate);

      TimeSpan totalTime = dailySummaries.Aggregate(TimeSpan.Zero, (sum, day) => sum + day.Duration);

      if (dailySummaries.Count == 0)
      {
        MessageBox.Show("Keine Arbeitszeiten im ausgewählten Zeitraum gefunden.", "Information", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return;
      }

      stopwatch.Stop();
      Log.Information($"Übersicht erzeugen dauerte {stopwatch.ElapsedMilliseconds} ms");

      this.UpdateSummaryLabels(totalTime, dailySummaries.Count);
      this.userControlOverviews.BindDailySummaries(dailySummaries);
      this.userControlOverviews.BindProjectSummaries(projectSummaries);
    }

    private void TextBoxDataPath_TextChanged(object sender, EventArgs e)
    {
      this.userControlOverviews.DirectoryPath = this.TextBoxDataPath.Text;
    }

    private void ToolStripButtonPin_CheckedChanged(object sender, EventArgs e)
    {
      this.TopMost = !this.TopMost;
      this.ToolStripButtonPin.Image = this.TopMost ? Properties.Resources.unpin : Properties.Resources.pin;
    }

    private void ToolStripMenuItemAbout_Click(object sender, EventArgs e)
    {
      MessageBox.Show(this,
                     $"Version: {Const.Version}\n" +
                     $"Datum: {File.GetLastWriteTime(System.Reflection.Assembly.GetExecutingAssembly().Location)}\n\n" +
                     $"Umgebung: {RuntimeInformation.FrameworkDescription}\n" +
                     $"OS: {RuntimeInformation.OSDescription}",
                     "Über ArbeitszeitBericht");
    }

    private void ToolStripMenuItemClose_Click(object sender, EventArgs e)
    {
      this.Close();
    }

    private void ToolStripMenuItemNew_Click(object sender, EventArgs e)
    {
      new TextEditorView().Show();
    }

    private void ToolStripMenuItemOpen_Click(object sender, EventArgs e)
    {
      if (this.OpenFileDialog.ShowDialog() == DialogResult.OK)
      {
        new TextEditorView(this.OpenFileDialog.FileName).Show();
      }
    }

    private void ToolStripMenuItemViewLog_CheckedChanged(object sender, EventArgs e)
    {
      bool isChecked = this.ToolStripMenuItemViewLog.Checked;

      this.RichTextBoxLog.Visible = isChecked;
      this.GroupBoxLog.Visible = isChecked;
      Properties.Settings.Default.IsLogVisible = isChecked;
      Properties.Settings.Default.Save();
    }

    private void UpdateSummaryLabels(TimeSpan totalTime, int workedDays)
    {
      this.LabelAdditionalInfo.Text = string.Empty;

      if (workedDays > 0)
      {
        var averageTime = new TimeSpan(totalTime.Ticks / workedDays);
        var overtime = totalTime - TimeSpan.FromHours(8 * workedDays);

        this.LabelAdditionalInfo.Text += $"\u03A3  {MainViewModel.FormatTimeSpan(totalTime)} h an {workedDays} Tagen\n" +
                                         $"Ø {MainViewModel.FormatTimeSpan(averageTime)} h pro Tag\n" +
                                         $"\u03A3  {MainViewModel.FormatTimeSpan(overtime)} h Überstunden";
      }
    }

    #endregion Methods
  }
}