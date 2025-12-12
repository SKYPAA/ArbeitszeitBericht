using ArbeitszeitBericht.Classes;
using ArbeitszeitBericht.Daten;
using ArbeitszeitBericht.Forms;
using ArbeitszeitBericht.Services;
using Serilog;
using Serilog.Events;
using System.Diagnostics;

namespace ArbeitszeitBericht
{
  public partial class frmMain : Form
  {
    public frmMain()
    {
      this.InitializeComponent();
      this.InitializePresets();
      LoggingService.InitializeLogger(this.AppendLogToTextBox);
    }

    private void InitializePresets()
    {
      this.AddPresetsToCombobox();
    }

    private void AddPresetsToCombobox()
    {
      this.ComboBoxPresets.DataSource = DatePreset.Presets;
      this.ComboBoxPresets.DisplayMember = "Name";
    }

    private void AppendLogToTextBox(string timestamp, LogEventLevel level, string message)
    {
      if (this.RichTextBoxLog.InvokeRequired)
      {
        this.RichTextBoxLog.Invoke(
            new Action(() => AppendLogToTextBox(timestamp, level, message))
        );
        return;
      }

      AppendColoredText($"{timestamp} ", Color.Blue);
      AppendColoredText($"[{level}] ", GetColorForLevel(level));
      AppendColoredText(message + Environment.NewLine, Color.Black);

      this.RichTextBoxLog.ScrollToCaret();
    }

    private void AppendColoredText(string text, Color color)
    {
      RichTextBoxLog.SelectionStart = RichTextBoxLog.TextLength;
      RichTextBoxLog.SelectionLength = 0;
      RichTextBoxLog.SelectionColor = color;
      RichTextBoxLog.AppendText(text);
      RichTextBoxLog.SelectionColor = Color.Black;
    }

    private Color GetColorForLevel(LogEventLevel level)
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

      var (dailySummaries, projectSummaries) = MainViewModel.ReadFilesInRange(path, fromDate, toDate);

      TimeSpan totalTime = dailySummaries.Aggregate(TimeSpan.Zero, (sum, day) => sum + day.Duration);

      if (dailySummaries.Count == 0)
      {
        MessageBox.Show("Keine Arbeitszeiten im ausgewählten Zeitraum gefunden.", "Information", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return;
      }

      stopwatch.Stop();
      Log.Debug($"Übersicht erzeugen dauerte {stopwatch.ElapsedMilliseconds} ms");

      this.UpdateSummaryLabels(totalTime, dailySummaries.Count);
      this.userControlOverviews.BindDailySummaries(dailySummaries);
      this.userControlOverviews.BindProjectSummaries(projectSummaries);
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

    private void ButtonCreateOverview_Click(object sender, EventArgs e)
    {
      this.ButtonCreateOverview.Enabled = false;
      string path = this.TextBoxDataPath.Text;
      if (!MainViewModel.ValidatePath(path))
      {
        MessageBox.Show("Ungültiger Dateipfad", "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
        return;
      }

      this.ReadDataFromDateRange(path);
      this.ButtonCreateOverview.Enabled = true;
    }

    private void ButtonNextPeriod_Click(object sender, EventArgs e)
    {
      DatePreset? selectedPreset = this.ComboBoxPresets.SelectedItem as DatePreset;
      DateTime previousDate = this.DateTimePickerFromDate.Value;

      (DateTime fromDate, DateTime toDate) = MainViewModel.ChangePeriodUsingDateTime(selectedPreset, previousDate, 1);

      this.DateTimePickerFromDate.Value = fromDate;
      this.DateTimePickerToDate.Value = toDate;
    }

    private void ButtonPreviousPeriod_Click(object sender, EventArgs e)
    {
      DatePreset? selectedPreset = this.ComboBoxPresets.SelectedItem as DatePreset;
      DateTime previousDate = this.DateTimePickerFromDate.Value;
      (DateTime fromDate, DateTime toDate) = MainViewModel.ChangePeriodUsingDateTime(selectedPreset, previousDate, -1);

      this.DateTimePickerFromDate.Value = fromDate;
      this.DateTimePickerToDate.Value = toDate;
    }

    private void ButtonSelectPath_Click(object sender, EventArgs e)
    {
      this.userControlOverviews.ClearDataGrids();

      DialogResult result = this.FolderBrowserDialog.ShowDialog();
      if (result == DialogResult.OK)
      {
        string path = this.FolderBrowserDialog.SelectedPath;
        this.TextBoxDataPath.Text = path;
        this.userControlOverviews.DirectoryPath = path;
      }
    }

    private void ComboboxPresets_SelectedIndexChanged(object sender, EventArgs e)
    {
      DatePreset? selectedPreset = this.ComboBoxPresets.SelectedItem as DatePreset;
      if (selectedPreset is null)
      {
        MessageBox.Show("Ungültiges Preset ausgewählt.", "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
        return;
      }
      if (selectedPreset.Name == "Alle bis heute")
      {
        this.ButtonNextPeriod.Enabled = false;
        this.ButtonPreviousPeriod.Enabled = false;
        this.DateTimePickerFromDate.Enabled = false;
        this.DateTimePickerToDate.Enabled = false;
      }
      else
      {
        this.ButtonNextPeriod.Enabled = true;
        this.ButtonPreviousPeriod.Enabled = true;
        this.DateTimePickerFromDate.Enabled = true;
        this.DateTimePickerToDate.Enabled = true;
      }

      this.DateTimePickerFromDate.Value = selectedPreset.FromDate;
      this.DateTimePickerToDate.Value = selectedPreset.ToDate;
    }

    private void ToolStripMenuItemAbout_Click(object sender, EventArgs e)
    {
      MessageBox.Show(this,
                     $"Version: {Const.Version}\n" +
                     $"Datum: {File.GetLastWriteTime(System.Reflection.Assembly.GetExecutingAssembly().Location).ToString()}\n",
                      "Über ArbeitszeitBericht");
    }

    private void ToolStripMenuItemClose_Click(object sender, EventArgs e)
    {
      this.Close();
    }

    private void ToolStripMenuItemNew_Click(object sender, EventArgs e)
    {
      new frmTextEditor();
    }

    private void ToolStripMenuItemOpen_Click(object sender, EventArgs e)
    {
      DialogResult result = this.OpenFileDialog.ShowDialog();
      if (result == DialogResult.OK)
      {
        new frmTextEditor(this.OpenFileDialog.FileName);
      }
    }

    private void ToolStripMenuItemViewLog_Click(object sender, EventArgs e)
    {
      this.RichTextBoxLog.Visible = this.ToolStripMenuItemViewLog.Checked;
    }
  }
}
