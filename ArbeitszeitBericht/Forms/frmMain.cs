using ArbeitszeitBericht.Classes;
using ArbeitszeitBericht.Daten;
using ArbeitszeitBericht.Forms;
using ArbeitszeitBericht.Services;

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

    private void AppendLogToTextBox(string logMessage)
    {
      if (this.RichTextBoxLog.InvokeRequired)
      {
        this.RichTextBoxLog.Invoke(new Action(() => this.RichTextBoxLog.AppendText(logMessage)));
      }
      else
      {
        this.RichTextBoxLog.AppendText(logMessage);
        this.RichTextBoxLog.ScrollToCaret();
      }
    }

    private void BindDataToDataGridView(DataGridView dataGridView, List<SummaryObject> dataList)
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

    private void ClearDataGrids()
    {
      this.DataGridViewDaily.DataSource = null;
      this.DataGridViewProjects.DataSource = null;
    }

    private void ReadDataFromDateRange()
    {
      DateTime fromDate = this.DateTimePickerFromDate.Value.Date;
      DateTime toDate = this.DateTimePickerToDate.Value.Date;
      if (fromDate > toDate)
      {
        MessageBox.Show("Das Startdatum muss vor dem Enddatum liegen.", "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
        return;
      }

      var (dailySummaries, projectSummaries) = Utils.ReadDailyFilesInRange(fromDate, toDate);

      TimeSpan totalTime = dailySummaries.Aggregate(TimeSpan.Zero, (sum, day) => sum + day.Duration);

      if (dailySummaries.Count == 0)
      {
        MessageBox.Show("Keine Arbeitszeiten im ausgewählten Zeitraum gefunden.", "Information", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return;
      }

      this.UpdateSummaryLabels(totalTime, dailySummaries.Count);
      this.BindDataToDataGridView(this.DataGridViewDaily, dailySummaries);
      this.BindDataToDataGridView(this.DataGridViewProjects, projectSummaries);
    }

    private void UpdateSummaryLabels(TimeSpan totalTime, int workedDays)
    {
      this.LabelAdditionalInfo.Text = string.Empty;

      if (workedDays > 0)
      {
        var averageTime = new TimeSpan(totalTime.Ticks / workedDays);
        var overtime = totalTime - TimeSpan.FromHours(8 * workedDays);

        this.LabelAdditionalInfo.Text += $"\u03A3  {Utils.FormatTimeSpan(totalTime)} h an {workedDays} Tagen\n" +
                                         $"Ø {Utils.FormatTimeSpan(averageTime)} h pro Tag\n" +
                                         $"\u03A3  {Utils.FormatTimeSpan(overtime)} h Überstunden";
      }
    }

    private void ButtonGenerateReport_Click(object sender, EventArgs e)
    {
      if (!Utils.ProcessDataPath(this.TextBoxDataPath.Text))
      {
        MessageBox.Show("Ungültiger Dateipfad", "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
        return;
      }

      this.ReadDataFromDateRange();
    }

    private void ButtonNextPeriod_Click(object sender, EventArgs e)
    {
      DatePreset? selectedPreset = this.ComboBoxPresets.SelectedItem as DatePreset;
      DateTime previousDate = this.DateTimePickerFromDate.Value;

      (DateTime fromDate, DateTime toDate) = Utils.ChangePeriodUsingDateTime(selectedPreset, previousDate, 1);

      this.DateTimePickerFromDate.Value = fromDate;
      this.DateTimePickerToDate.Value = toDate;
    }

    private void ButtonPreviousPeriod_Click(object sender, EventArgs e)
    {
      DatePreset? selectedPreset = this.ComboBoxPresets.SelectedItem as DatePreset;
      DateTime previousDate = this.DateTimePickerFromDate.Value;
      (DateTime fromDate, DateTime toDate) = Utils.ChangePeriodUsingDateTime(selectedPreset, previousDate, -1);

      this.DateTimePickerFromDate.Value = fromDate;
      this.DateTimePickerToDate.Value = toDate;
    }

    private void ButtonSelectPath_Click(object sender, EventArgs e)
    {
      this.ClearDataGrids();

      DialogResult result = this.FolderBrowserDialog.ShowDialog();
      if (result == DialogResult.OK)
      {
        this.TextBoxDataPath.Text = this.FolderBrowserDialog.SelectedPath;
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

    private void ToolStripMenuItemAbout_Click(object sender, EventArgs e)
    {
      MessageBox.Show(this,
                     $"Version: {Const.Version}\n" +
                     $"Datum: {File.GetLastWriteTime(System.Reflection.Assembly.GetExecutingAssembly().Location).ToString()}\n",
                      "Über ArbeitszeitBericht");
    }

    private void ToolStripMenuItemViewLog_Click(object sender, EventArgs e)
    {
      this.RichTextBoxLog.Visible = this.ToolStripMenuItemViewLog.Checked;
    }
  }
}
