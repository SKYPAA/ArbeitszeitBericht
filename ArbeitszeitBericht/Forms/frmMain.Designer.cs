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
      this.label4 = new Label();
      this.DataGridViewProjects = new DataGridView();
      this.label5 = new Label();
      this.ButtonGenerateReport = new Button();
      this.LabelAdditionalInfo = new Label();
      this.ButtonPreviousPeriod = new Button();
      this.ButtonNextPeriod = new Button();
      ((System.ComponentModel.ISupportInitialize)this.DataGridViewDaily).BeginInit();
      ((System.ComponentModel.ISupportInitialize)this.DataGridViewProjects).BeginInit();
      this.SuspendLayout();
      // 
      // DateTimePickerFromDate
      // 
      this.DateTimePickerFromDate.Format = DateTimePickerFormat.Short;
      this.DateTimePickerFromDate.Location = new Point(48, 62);
      this.DateTimePickerFromDate.Name = "DateTimePickerFromDate";
      this.DateTimePickerFromDate.Size = new Size(100, 23);
      this.DateTimePickerFromDate.TabIndex = 1;
      // 
      // label1
      // 
      this.label1.AutoSize = true;
      this.label1.Location = new Point(12, 68);
      this.label1.Name = "label1";
      this.label1.Size = new Size(30, 15);
      this.label1.TabIndex = 2;
      this.label1.Text = "Von:";
      // 
      // label2
      // 
      this.label2.AutoSize = true;
      this.label2.Location = new Point(12, 97);
      this.label2.Name = "label2";
      this.label2.Size = new Size(25, 15);
      this.label2.TabIndex = 3;
      this.label2.Text = "Bis:";
      // 
      // DateTimePickerToDate
      // 
      this.DateTimePickerToDate.Format = DateTimePickerFormat.Short;
      this.DateTimePickerToDate.Location = new Point(48, 91);
      this.DateTimePickerToDate.Name = "DateTimePickerToDate";
      this.DateTimePickerToDate.Size = new Size(100, 23);
      this.DateTimePickerToDate.TabIndex = 2;
      // 
      // label3
      // 
      this.label3.AutoSize = true;
      this.label3.Location = new Point(12, 9);
      this.label3.Name = "label3";
      this.label3.Size = new Size(85, 15);
      this.label3.TabIndex = 6;
      this.label3.Text = "Voreinstellung:";
      // 
      // ComboBoxPresets
      // 
      this.ComboBoxPresets.DropDownStyle = ComboBoxStyle.DropDownList;
      this.ComboBoxPresets.FormattingEnabled = true;
      this.ComboBoxPresets.Location = new Point(12, 27);
      this.ComboBoxPresets.Name = "ComboBoxPresets";
      this.ComboBoxPresets.Size = new Size(136, 23);
      this.ComboBoxPresets.TabIndex = 0;
      this.ComboBoxPresets.SelectedIndexChanged += this.ComboboxPresets_SelectedIndexChanged;
      // 
      // DataGridViewDaily
      // 
      this.DataGridViewDaily.AllowUserToAddRows = false;
      this.DataGridViewDaily.AllowUserToDeleteRows = false;
      this.DataGridViewDaily.AllowUserToResizeColumns = false;
      this.DataGridViewDaily.AllowUserToResizeRows = false;
      this.DataGridViewDaily.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
      this.DataGridViewDaily.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
      this.DataGridViewDaily.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
      this.DataGridViewDaily.Location = new Point(154, 27);
      this.DataGridViewDaily.Name = "DataGridViewDaily";
      this.DataGridViewDaily.ReadOnly = true;
      this.DataGridViewDaily.RowHeadersVisible = false;
      this.DataGridViewDaily.Size = new Size(518, 200);
      this.DataGridViewDaily.TabIndex = 6;
      this.DataGridViewDaily.CellDoubleClick += this.DataGridViewDaily_CellDoubleClick;
      // 
      // label4
      // 
      this.label4.AutoSize = true;
      this.label4.Location = new Point(154, 9);
      this.label4.Name = "label4";
      this.label4.Size = new Size(86, 15);
      this.label4.TabIndex = 9;
      this.label4.Text = "Tagesübersicht";
      // 
      // DataGridViewProjects
      // 
      this.DataGridViewProjects.AllowUserToAddRows = false;
      this.DataGridViewProjects.AllowUserToDeleteRows = false;
      this.DataGridViewProjects.AllowUserToResizeColumns = false;
      this.DataGridViewProjects.AllowUserToResizeRows = false;
      this.DataGridViewProjects.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
      this.DataGridViewProjects.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
      this.DataGridViewProjects.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
      this.DataGridViewProjects.Location = new Point(154, 248);
      this.DataGridViewProjects.Name = "DataGridViewProjects";
      this.DataGridViewProjects.ReadOnly = true;
      this.DataGridViewProjects.RowHeadersVisible = false;
      this.DataGridViewProjects.Size = new Size(518, 200);
      this.DataGridViewProjects.TabIndex = 7;
      // 
      // label5
      // 
      this.label5.AutoSize = true;
      this.label5.Location = new Point(154, 230);
      this.label5.Name = "label5";
      this.label5.Size = new Size(93, 15);
      this.label5.TabIndex = 11;
      this.label5.Text = "Projektübersicht";
      // 
      // ButtonGenerateReport
      // 
      this.ButtonGenerateReport.Location = new Point(12, 149);
      this.ButtonGenerateReport.Name = "ButtonGenerateReport";
      this.ButtonGenerateReport.Size = new Size(136, 23);
      this.ButtonGenerateReport.TabIndex = 5;
      this.ButtonGenerateReport.Text = "Übersicht erstellen";
      this.ButtonGenerateReport.UseVisualStyleBackColor = true;
      this.ButtonGenerateReport.Click += this.ButtonGenerateReport_Click;
      // 
      // LabelAdditionalInfo
      // 
      this.LabelAdditionalInfo.Location = new Point(12, 182);
      this.LabelAdditionalInfo.Name = "LabelAdditionalInfo";
      this.LabelAdditionalInfo.Size = new Size(136, 45);
      this.LabelAdditionalInfo.TabIndex = 13;
      this.LabelAdditionalInfo.Text = "Σ  __:__ h an _ Tagen\r\nØ __:__ h pro Tag\r\nΣ  __:__ h Überstunden";
      // 
      // ButtonPreviousPeriod
      // 
      this.ButtonPreviousPeriod.Location = new Point(12, 120);
      this.ButtonPreviousPeriod.Name = "ButtonPreviousPeriod";
      this.ButtonPreviousPeriod.Size = new Size(65, 23);
      this.ButtonPreviousPeriod.TabIndex = 3;
      this.ButtonPreviousPeriod.Text = "◀️";
      this.ButtonPreviousPeriod.UseVisualStyleBackColor = true;
      this.ButtonPreviousPeriod.Click += this.ButtonPreviousPeriod_Click;
      // 
      // ButtonNextPeriod
      // 
      this.ButtonNextPeriod.Location = new Point(83, 120);
      this.ButtonNextPeriod.Name = "ButtonNextPeriod";
      this.ButtonNextPeriod.Size = new Size(65, 23);
      this.ButtonNextPeriod.TabIndex = 4;
      this.ButtonNextPeriod.Text = "▶️";
      this.ButtonNextPeriod.UseVisualStyleBackColor = true;
      this.ButtonNextPeriod.Click += this.ButtonNextPeriod_Click;
      // 
      // frmMain
      // 
      this.AutoScaleDimensions = new SizeF(7F, 15F);
      this.AutoScaleMode = AutoScaleMode.Font;
      this.ClientSize = new Size(684, 460);
      this.Controls.Add(this.ButtonNextPeriod);
      this.Controls.Add(this.ButtonPreviousPeriod);
      this.Controls.Add(this.LabelAdditionalInfo);
      this.Controls.Add(this.ButtonGenerateReport);
      this.Controls.Add(this.label5);
      this.Controls.Add(this.DataGridViewProjects);
      this.Controls.Add(this.label4);
      this.Controls.Add(this.DataGridViewDaily);
      this.Controls.Add(this.ComboBoxPresets);
      this.Controls.Add(this.label3);
      this.Controls.Add(this.DateTimePickerToDate);
      this.Controls.Add(this.label2);
      this.Controls.Add(this.label1);
      this.Controls.Add(this.DateTimePickerFromDate);
      this.FormBorderStyle = FormBorderStyle.FixedSingle;
      this.Name = "frmMain";
      this.Text = "Arbeitszeit Bericht";
      ((System.ComponentModel.ISupportInitialize)this.DataGridViewDaily).EndInit();
      ((System.ComponentModel.ISupportInitialize)this.DataGridViewProjects).EndInit();
      this.ResumeLayout(false);
      this.PerformLayout();
    }

    #endregion

    private DateTimePicker DateTimePickerFromDate;
    private Label label1;
    private Label label2;
    private DateTimePicker DateTimePickerToDate;
    private Label label3;
    private ComboBox ComboBoxPresets;
    private DataGridView DataGridViewDaily;
    private Label label4;
    private DataGridView DataGridViewProjects;
    private Label label5;
    private Button ButtonGenerateReport;
    private Label LabelAdditionalInfo;
    private Button ButtonPreviousPeriod;
    private Button ButtonNextPeriod;
  }
}
