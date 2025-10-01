namespace ArbeitszeitBericht
{
  public partial class frmMain
  {
    /// <summary>
    ///  Required designer variable.
    /// </summary>
    private System.ComponentModel.IContainer components = null;

    /// <summary>
    ///  Clean up any resources being used.
    /// </summary>
    /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
    protected override void Dispose(bool disposing)
    {
      if (disposing && (components != null))
      {
        components.Dispose();
      }
      base.Dispose(disposing);
    }

    #region Windows Form Designer generated code

    /// <summary>
    ///  Required method for Designer support - do not modify
    ///  the contents of this method with the code editor.
    /// </summary>
    private void InitializeComponent()
    {
      this.DateTimePickerFromDate = new DateTimePicker();
      this.label1 = new Label();
      this.label2 = new Label();
      this.DateTimePickerToDate = new DateTimePicker();
      this.label3 = new Label();
      this.ComboBoxPresets = new ComboBox();
      this.DataGridViewDaily = new DataGridView();
      this.DataGridViewProjects = new DataGridView();
      this.ButtonGenerateReport = new Button();
      this.LabelAdditionalInfo = new Label();
      this.ButtonPreviousPeriod = new Button();
      this.ButtonNextPeriod = new Button();
      this.PanelOverviews = new Panel();
      this.GroupBoxDailyOverview = new GroupBox();
      this.GroupBoxProjectOverview = new GroupBox();
      this.GroupBoxSettings = new GroupBox();
      this.GroupBoxSummary = new GroupBox();
      ((System.ComponentModel.ISupportInitialize)this.DataGridViewDaily).BeginInit();
      ((System.ComponentModel.ISupportInitialize)this.DataGridViewProjects).BeginInit();
      this.PanelOverviews.SuspendLayout();
      this.GroupBoxDailyOverview.SuspendLayout();
      this.GroupBoxProjectOverview.SuspendLayout();
      this.GroupBoxSettings.SuspendLayout();
      this.GroupBoxSummary.SuspendLayout();
      this.SuspendLayout();
      // 
      // DateTimePickerFromDate
      // 
      this.DateTimePickerFromDate.Anchor = AnchorStyles.Top | AnchorStyles.Right;
      this.DateTimePickerFromDate.Format = DateTimePickerFormat.Short;
      this.DateTimePickerFromDate.Location = new Point(61, 83);
      this.DateTimePickerFromDate.Margin = new Padding(3, 4, 3, 4);
      this.DateTimePickerFromDate.Name = "DateTimePickerFromDate";
      this.DateTimePickerFromDate.Size = new Size(115, 27);
      this.DateTimePickerFromDate.TabIndex = 1;
      // 
      // label1
      // 
      this.label1.AutoSize = true;
      this.label1.Location = new Point(6, 88);
      this.label1.Name = "label1";
      this.label1.Size = new Size(37, 20);
      this.label1.TabIndex = 2;
      this.label1.Text = "Von:";
      // 
      // label2
      // 
      this.label2.AutoSize = true;
      this.label2.Location = new Point(6, 123);
      this.label2.Name = "label2";
      this.label2.Size = new Size(31, 20);
      this.label2.TabIndex = 3;
      this.label2.Text = "Bis:";
      // 
      // DateTimePickerToDate
      // 
      this.DateTimePickerToDate.Anchor = AnchorStyles.Top | AnchorStyles.Right;
      this.DateTimePickerToDate.Format = DateTimePickerFormat.Short;
      this.DateTimePickerToDate.Location = new Point(61, 118);
      this.DateTimePickerToDate.Margin = new Padding(3, 4, 3, 4);
      this.DateTimePickerToDate.Name = "DateTimePickerToDate";
      this.DateTimePickerToDate.Size = new Size(115, 27);
      this.DateTimePickerToDate.TabIndex = 2;
      // 
      // label3
      // 
      this.label3.AutoSize = true;
      this.label3.Location = new Point(6, 23);
      this.label3.Name = "label3";
      this.label3.Size = new Size(106, 20);
      this.label3.TabIndex = 6;
      this.label3.Text = "Voreinstellung:";
      // 
      // ComboBoxPresets
      // 
      this.ComboBoxPresets.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
      this.ComboBoxPresets.DropDownStyle = ComboBoxStyle.DropDownList;
      this.ComboBoxPresets.FormattingEnabled = true;
      this.ComboBoxPresets.Location = new Point(6, 47);
      this.ComboBoxPresets.Margin = new Padding(3, 4, 3, 4);
      this.ComboBoxPresets.Name = "ComboBoxPresets";
      this.ComboBoxPresets.Size = new Size(170, 28);
      this.ComboBoxPresets.TabIndex = 0;
      this.ComboBoxPresets.SelectedIndexChanged += this.ComboboxPresets_SelectedIndexChanged;
      // 
      // DataGridViewDaily
      // 
      this.DataGridViewDaily.AllowUserToAddRows = false;
      this.DataGridViewDaily.AllowUserToDeleteRows = false;
      this.DataGridViewDaily.AllowUserToResizeColumns = false;
      this.DataGridViewDaily.AllowUserToResizeRows = false;
      this.DataGridViewDaily.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
      this.DataGridViewDaily.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
      this.DataGridViewDaily.Dock = DockStyle.Fill;
      this.DataGridViewDaily.Location = new Point(3, 23);
      this.DataGridViewDaily.Margin = new Padding(3, 4, 3, 4);
      this.DataGridViewDaily.Name = "DataGridViewDaily";
      this.DataGridViewDaily.ReadOnly = true;
      this.DataGridViewDaily.RowHeadersVisible = false;
      this.DataGridViewDaily.RowHeadersWidth = 51;
      this.DataGridViewDaily.Size = new Size(614, 266);
      this.DataGridViewDaily.TabIndex = 6;
      this.DataGridViewDaily.CellDoubleClick += this.DataGridViewDaily_CellDoubleClick;
      // 
      // DataGridViewProjects
      // 
      this.DataGridViewProjects.AllowUserToAddRows = false;
      this.DataGridViewProjects.AllowUserToDeleteRows = false;
      this.DataGridViewProjects.AllowUserToResizeColumns = false;
      this.DataGridViewProjects.AllowUserToResizeRows = false;
      this.DataGridViewProjects.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
      this.DataGridViewProjects.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
      this.DataGridViewProjects.Dock = DockStyle.Fill;
      this.DataGridViewProjects.Location = new Point(3, 23);
      this.DataGridViewProjects.Margin = new Padding(3, 4, 3, 4);
      this.DataGridViewProjects.Name = "DataGridViewProjects";
      this.DataGridViewProjects.ReadOnly = true;
      this.DataGridViewProjects.RowHeadersVisible = false;
      this.DataGridViewProjects.RowHeadersWidth = 51;
      this.DataGridViewProjects.Size = new Size(614, 265);
      this.DataGridViewProjects.TabIndex = 7;
      // 
      // ButtonGenerateReport
      // 
      this.ButtonGenerateReport.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
      this.ButtonGenerateReport.Location = new Point(6, 192);
      this.ButtonGenerateReport.Margin = new Padding(3, 4, 3, 4);
      this.ButtonGenerateReport.Name = "ButtonGenerateReport";
      this.ButtonGenerateReport.Size = new Size(170, 31);
      this.ButtonGenerateReport.TabIndex = 5;
      this.ButtonGenerateReport.Text = "Übersicht erstellen";
      this.ButtonGenerateReport.UseVisualStyleBackColor = true;
      this.ButtonGenerateReport.Click += this.ButtonGenerateReport_Click;
      // 
      // LabelAdditionalInfo
      // 
      this.LabelAdditionalInfo.Dock = DockStyle.Fill;
      this.LabelAdditionalInfo.Location = new Point(3, 23);
      this.LabelAdditionalInfo.Name = "LabelAdditionalInfo";
      this.LabelAdditionalInfo.Size = new Size(176, 74);
      this.LabelAdditionalInfo.TabIndex = 13;
      this.LabelAdditionalInfo.Text = "Σ  __:__ h an _ Tagen\r\nØ __:__ h pro Tag\r\nΣ  __:__ h Überstunden";
      // 
      // ButtonPreviousPeriod
      // 
      this.ButtonPreviousPeriod.Location = new Point(6, 153);
      this.ButtonPreviousPeriod.Margin = new Padding(3, 4, 3, 4);
      this.ButtonPreviousPeriod.Name = "ButtonPreviousPeriod";
      this.ButtonPreviousPeriod.Size = new Size(82, 31);
      this.ButtonPreviousPeriod.TabIndex = 3;
      this.ButtonPreviousPeriod.Text = "◀️";
      this.ButtonPreviousPeriod.UseVisualStyleBackColor = true;
      this.ButtonPreviousPeriod.Click += this.ButtonPreviousPeriod_Click;
      // 
      // ButtonNextPeriod
      // 
      this.ButtonNextPeriod.Location = new Point(94, 153);
      this.ButtonNextPeriod.Margin = new Padding(3, 4, 3, 4);
      this.ButtonNextPeriod.Name = "ButtonNextPeriod";
      this.ButtonNextPeriod.Size = new Size(82, 31);
      this.ButtonNextPeriod.TabIndex = 4;
      this.ButtonNextPeriod.Text = "▶️";
      this.ButtonNextPeriod.UseVisualStyleBackColor = true;
      this.ButtonNextPeriod.Click += this.ButtonNextPeriod_Click;
      // 
      // PanelOverviews
      // 
      this.PanelOverviews.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
      this.PanelOverviews.Controls.Add(this.GroupBoxDailyOverview);
      this.PanelOverviews.Location = new Point(200, 12);
      this.PanelOverviews.Name = "PanelOverviews";
      this.PanelOverviews.Size = new Size(620, 589);
      this.PanelOverviews.TabIndex = 14;
      // 
      // GroupBoxDailyOverview
      // 
      this.GroupBoxDailyOverview.Controls.Add(this.DataGridViewDaily);
      this.GroupBoxDailyOverview.Location = new Point(0, 0);
      this.GroupBoxDailyOverview.Name = "GroupBoxDailyOverview";
      this.GroupBoxDailyOverview.Size = new Size(620, 292);
      this.GroupBoxDailyOverview.TabIndex = 16;
      this.GroupBoxDailyOverview.TabStop = false;
      this.GroupBoxDailyOverview.Text = "Tagesübersicht";
      // 
      // GroupBoxProjectOverview
      // 
      this.GroupBoxProjectOverview.Controls.Add(this.DataGridViewProjects);
      this.GroupBoxProjectOverview.Location = new Point(200, 310);
      this.GroupBoxProjectOverview.Name = "GroupBoxProjectOverview";
      this.GroupBoxProjectOverview.Size = new Size(620, 291);
      this.GroupBoxProjectOverview.TabIndex = 17;
      this.GroupBoxProjectOverview.TabStop = false;
      this.GroupBoxProjectOverview.Text = "Projektübersicht";
      // 
      // GroupBoxSettings
      // 
      this.GroupBoxSettings.Controls.Add(this.label3);
      this.GroupBoxSettings.Controls.Add(this.ComboBoxPresets);
      this.GroupBoxSettings.Controls.Add(this.label2);
      this.GroupBoxSettings.Controls.Add(this.ButtonNextPeriod);
      this.GroupBoxSettings.Controls.Add(this.DateTimePickerToDate);
      this.GroupBoxSettings.Controls.Add(this.DateTimePickerFromDate);
      this.GroupBoxSettings.Controls.Add(this.ButtonPreviousPeriod);
      this.GroupBoxSettings.Controls.Add(this.ButtonGenerateReport);
      this.GroupBoxSettings.Controls.Add(this.label1);
      this.GroupBoxSettings.Location = new Point(12, 12);
      this.GroupBoxSettings.Name = "GroupBoxSettings";
      this.GroupBoxSettings.Size = new Size(182, 292);
      this.GroupBoxSettings.TabIndex = 18;
      this.GroupBoxSettings.TabStop = false;
      this.GroupBoxSettings.Text = "Einstellungen";
      // 
      // GroupBoxSummary
      // 
      this.GroupBoxSummary.Controls.Add(this.LabelAdditionalInfo);
      this.GroupBoxSummary.Location = new Point(12, 498);
      this.GroupBoxSummary.Name = "GroupBoxSummary";
      this.GroupBoxSummary.Size = new Size(182, 100);
      this.GroupBoxSummary.TabIndex = 19;
      this.GroupBoxSummary.TabStop = false;
      this.GroupBoxSummary.Text = "Zusammenfassung";
      // 
      // frmMain
      // 
      this.AutoScaleDimensions = new SizeF(8F, 20F);
      this.AutoScaleMode = AutoScaleMode.Font;
      this.ClientSize = new Size(832, 613);
      this.Controls.Add(this.GroupBoxSummary);
      this.Controls.Add(this.GroupBoxSettings);
      this.Controls.Add(this.GroupBoxProjectOverview);
      this.Controls.Add(this.PanelOverviews);
      this.FormBorderStyle = FormBorderStyle.FixedSingle;
      this.Margin = new Padding(3, 4, 3, 4);
      this.Name = "frmMain";
      this.Text = "Arbeitszeit Bericht";
      ((System.ComponentModel.ISupportInitialize)this.DataGridViewDaily).EndInit();
      ((System.ComponentModel.ISupportInitialize)this.DataGridViewProjects).EndInit();
      this.PanelOverviews.ResumeLayout(false);
      this.GroupBoxDailyOverview.ResumeLayout(false);
      this.GroupBoxProjectOverview.ResumeLayout(false);
      this.GroupBoxSettings.ResumeLayout(false);
      this.GroupBoxSettings.PerformLayout();
      this.GroupBoxSummary.ResumeLayout(false);
      this.ResumeLayout(false);
    }

    #endregion

    private DateTimePicker DateTimePickerFromDate;
    private Label label1;
    private Label label2;
    private DateTimePicker DateTimePickerToDate;
    private Label label3;
    private ComboBox ComboBoxPresets;
    private DataGridView DataGridViewDaily;
    private DataGridView DataGridViewProjects;
    private Button ButtonGenerateReport;
    private Label LabelAdditionalInfo;
    private Button ButtonPreviousPeriod;
    private Button ButtonNextPeriod;
    private Panel PanelOverviews;
    private GroupBox GroupBoxDailyOverview;
    private GroupBox GroupBoxProjectOverview;
    private GroupBox GroupBoxSettings;
    private GroupBox GroupBoxSummary;
  }
}
