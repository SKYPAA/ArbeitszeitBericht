using ArbeitszeitBericht.Forms;
using ArbeitszeitBericht.Globals;

namespace ArbeitszeitBericht
{
  public partial class MainView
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
      var resources = new System.ComponentModel.ComponentResourceManager(typeof(MainView));
      this.DateTimePickerFromDate = new DateTimePicker();
      this.label1 = new Label();
      this.label2 = new Label();
      this.DateTimePickerToDate = new DateTimePicker();
      this.label3 = new Label();
      this.ComboBoxPresets = new ComboBox();
      this.ButtonCreateOverview = new Button();
      this.LabelAdditionalInfo = new Label();
      this.ButtonPreviousPeriod = new Button();
      this.ButtonNextPeriod = new Button();
      this.GroupBoxSettings = new GroupBox();
      this.tableLayoutPanel1 = new TableLayoutPanel();
      this.ButtonSelectPath = new Button();
      this.GroupBoxSummary = new GroupBox();
      this.FolderBrowserDialog = new FolderBrowserDialog();
      this.TextBoxDataPath = new TextBox();
      this.label4 = new Label();
      this.ToolStrip = new ToolStrip();
      this.ToolStripDropDownButtonFile = new ToolStripDropDownButton();
      this.ToolStripMenuItemNew = new ToolStripMenuItem();
      this.ToolStripMenuItemOpen = new ToolStripMenuItem();
      this.toolStripSeparator1 = new ToolStripSeparator();
      this.ToolStripMenuItemClose = new ToolStripMenuItem();
      this.ToolStripDropDownButtonView = new ToolStripDropDownButton();
      this.ToolStripMenuItemViewLog = new ToolStripMenuItem();
      this.ToolStripDropDownButtonHelp = new ToolStripDropDownButton();
      this.ToolStripMenuItemAbout = new ToolStripMenuItem();
      this.ToolStripButtonPin = new ToolStripButton();
      this.RichTextBoxLog = new RichTextBox();
      this.OpenFileDialog = new OpenFileDialog();
      this.userControlOverviews = new UserControlOverviews();
      this.panel1 = new Panel();
      this.panel2 = new Panel();
      this.GroupBoxLog = new GroupBox();
      this.GroupBoxSettings.SuspendLayout();
      this.tableLayoutPanel1.SuspendLayout();
      this.GroupBoxSummary.SuspendLayout();
      this.ToolStrip.SuspendLayout();
      this.panel1.SuspendLayout();
      this.panel2.SuspendLayout();
      this.GroupBoxLog.SuspendLayout();
      this.SuspendLayout();
      // 
      // DateTimePickerFromDate
      // 
      this.DateTimePickerFromDate.Anchor = AnchorStyles.Top | AnchorStyles.Right;
      this.DateTimePickerFromDate.Format = DateTimePickerFormat.Short;
      this.DateTimePickerFromDate.Location = new Point(53, 43);
      this.DateTimePickerFromDate.Name = "DateTimePickerFromDate";
      this.DateTimePickerFromDate.Size = new Size(100, 23);
      this.DateTimePickerFromDate.TabIndex = 1;
      // 
      // label1
      // 
      this.label1.AutoSize = true;
      this.label1.Location = new Point(5, 47);
      this.label1.Name = "label1";
      this.label1.Size = new Size(30, 15);
      this.label1.TabIndex = 2;
      this.label1.Text = "Von:";
      // 
      // label2
      // 
      this.label2.AutoSize = true;
      this.label2.Location = new Point(5, 73);
      this.label2.Name = "label2";
      this.label2.Size = new Size(25, 15);
      this.label2.TabIndex = 3;
      this.label2.Text = "Bis:";
      // 
      // DateTimePickerToDate
      // 
      this.DateTimePickerToDate.Anchor = AnchorStyles.Top | AnchorStyles.Right;
      this.DateTimePickerToDate.Format = DateTimePickerFormat.Short;
      this.DateTimePickerToDate.Location = new Point(53, 69);
      this.DateTimePickerToDate.Name = "DateTimePickerToDate";
      this.DateTimePickerToDate.Size = new Size(100, 23);
      this.DateTimePickerToDate.TabIndex = 2;
      // 
      // label3
      // 
      this.label3.AutoSize = true;
      this.label3.Location = new Point(5, 17);
      this.label3.Name = "label3";
      this.label3.Size = new Size(58, 15);
      this.label3.TabIndex = 6;
      this.label3.Text = "Zeitraum:";
      // 
      // ComboBoxPresets
      // 
      this.ComboBoxPresets.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
      this.ComboBoxPresets.DropDownStyle = ComboBoxStyle.DropDownList;
      this.ComboBoxPresets.FormattingEnabled = true;
      this.ComboBoxPresets.Location = new Point(69, 14);
      this.ComboBoxPresets.Name = "ComboBoxPresets";
      this.ComboBoxPresets.Size = new Size(85, 23);
      this.ComboBoxPresets.TabIndex = 0;
      this.ComboBoxPresets.SelectedIndexChanged += this.ComboboxPresets_SelectedIndexChanged;
      // 
      // ButtonCreateOverview
      // 
      this.ButtonCreateOverview.Location = new Point(10, 133);
      this.ButtonCreateOverview.Name = "ButtonCreateOverview";
      this.ButtonCreateOverview.Size = new Size(149, 23);
      this.ButtonCreateOverview.TabIndex = 1;
      this.ButtonCreateOverview.Text = "Übersicht erstellen";
      this.ButtonCreateOverview.UseVisualStyleBackColor = true;
      this.ButtonCreateOverview.Click += this.ButtonCreateOverview_Click;
      // 
      // LabelAdditionalInfo
      // 
      this.LabelAdditionalInfo.Dock = DockStyle.Fill;
      this.LabelAdditionalInfo.Location = new Point(3, 18);
      this.LabelAdditionalInfo.Name = "LabelAdditionalInfo";
      this.LabelAdditionalInfo.Size = new Size(153, 55);
      this.LabelAdditionalInfo.TabIndex = 13;
      this.LabelAdditionalInfo.Text = "Σ  __:__ h an _ Tagen\r\nØ __:__ h pro Tag\r\nΣ  __:__ h Überstunden";
      // 
      // ButtonPreviousPeriod
      // 
      this.ButtonPreviousPeriod.Dock = DockStyle.Fill;
      this.ButtonPreviousPeriod.Location = new Point(0, 0);
      this.ButtonPreviousPeriod.Margin = new Padding(0, 0, 3, 0);
      this.ButtonPreviousPeriod.Name = "ButtonPreviousPeriod";
      this.ButtonPreviousPeriod.Size = new Size(70, 25);
      this.ButtonPreviousPeriod.TabIndex = 0;
      this.ButtonPreviousPeriod.Text = "◀️";
      this.ButtonPreviousPeriod.UseVisualStyleBackColor = true;
      this.ButtonPreviousPeriod.Click += this.ButtonPreviousPeriod_Click;
      // 
      // ButtonNextPeriod
      // 
      this.ButtonNextPeriod.Dock = DockStyle.Fill;
      this.ButtonNextPeriod.Location = new Point(76, 0);
      this.ButtonNextPeriod.Margin = new Padding(3, 0, 0, 0);
      this.ButtonNextPeriod.Name = "ButtonNextPeriod";
      this.ButtonNextPeriod.Size = new Size(71, 25);
      this.ButtonNextPeriod.TabIndex = 1;
      this.ButtonNextPeriod.Text = "▶️";
      this.ButtonNextPeriod.UseVisualStyleBackColor = true;
      this.ButtonNextPeriod.Click += this.ButtonNextPeriod_Click;
      // 
      // GroupBoxSettings
      // 
      this.GroupBoxSettings.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
      this.GroupBoxSettings.Controls.Add(this.tableLayoutPanel1);
      this.GroupBoxSettings.Controls.Add(this.label3);
      this.GroupBoxSettings.Controls.Add(this.ComboBoxPresets);
      this.GroupBoxSettings.Controls.Add(this.label2);
      this.GroupBoxSettings.Controls.Add(this.DateTimePickerToDate);
      this.GroupBoxSettings.Controls.Add(this.DateTimePickerFromDate);
      this.GroupBoxSettings.Controls.Add(this.label1);
      this.GroupBoxSettings.Location = new Point(5, 2);
      this.GroupBoxSettings.Margin = new Padding(3, 2, 3, 2);
      this.GroupBoxSettings.Name = "GroupBoxSettings";
      this.GroupBoxSettings.Padding = new Padding(3, 2, 3, 2);
      this.GroupBoxSettings.Size = new Size(159, 126);
      this.GroupBoxSettings.TabIndex = 0;
      this.GroupBoxSettings.TabStop = false;
      this.GroupBoxSettings.Text = "Einstellungen";
      // 
      // tableLayoutPanel1
      // 
      this.tableLayoutPanel1.ColumnCount = 2;
      this.tableLayoutPanel1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
      this.tableLayoutPanel1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
      this.tableLayoutPanel1.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 20F));
      this.tableLayoutPanel1.Controls.Add(this.ButtonPreviousPeriod, 0, 0);
      this.tableLayoutPanel1.Controls.Add(this.ButtonNextPeriod, 1, 0);
      this.tableLayoutPanel1.Location = new Point(6, 98);
      this.tableLayoutPanel1.Name = "tableLayoutPanel1";
      this.tableLayoutPanel1.RowCount = 1;
      this.tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
      this.tableLayoutPanel1.Size = new Size(147, 25);
      this.tableLayoutPanel1.TabIndex = 3;
      // 
      // ButtonSelectPath
      // 
      this.ButtonSelectPath.Anchor = AnchorStyles.Top | AnchorStyles.Right;
      this.ButtonSelectPath.FlatStyle = FlatStyle.Flat;
      this.ButtonSelectPath.Image = Properties.Resources.folder_open;
      this.ButtonSelectPath.Location = new Point(699, 31);
      this.ButtonSelectPath.Name = "ButtonSelectPath";
      this.ButtonSelectPath.Size = new Size(23, 23);
      this.ButtonSelectPath.TabIndex = 2;
      this.ButtonSelectPath.UseVisualStyleBackColor = true;
      this.ButtonSelectPath.Click += this.ButtonSelectPath_Click;
      // 
      // GroupBoxSummary
      // 
      this.GroupBoxSummary.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
      this.GroupBoxSummary.Controls.Add(this.LabelAdditionalInfo);
      this.GroupBoxSummary.Location = new Point(5, 361);
      this.GroupBoxSummary.Margin = new Padding(3, 2, 3, 2);
      this.GroupBoxSummary.Name = "GroupBoxSummary";
      this.GroupBoxSummary.Padding = new Padding(3, 2, 3, 2);
      this.GroupBoxSummary.Size = new Size(159, 75);
      this.GroupBoxSummary.TabIndex = 3;
      this.GroupBoxSummary.TabStop = false;
      this.GroupBoxSummary.Text = "Zusammenfassung";
      // 
      // TextBoxDataPath
      // 
      this.TextBoxDataPath.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
      this.TextBoxDataPath.Location = new Point(183, 32);
      this.TextBoxDataPath.Name = "TextBoxDataPath";
      this.TextBoxDataPath.Size = new Size(510, 23);
      this.TextBoxDataPath.TabIndex = 1;
      this.TextBoxDataPath.TextChanged += this.TextBoxDataPath_TextChanged;
      // 
      // label4
      // 
      this.label4.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
      this.label4.AutoSize = true;
      this.label4.Location = new Point(10, 36);
      this.label4.Name = "label4";
      this.label4.Size = new Size(125, 15);
      this.label4.TabIndex = 20;
      this.label4.Text = "Pfad der Arbeitszeiten:";
      // 
      // ToolStrip
      // 
      this.ToolStrip.Items.AddRange(new ToolStripItem[] { this.ToolStripDropDownButtonFile, this.ToolStripDropDownButtonView, this.ToolStripDropDownButtonHelp, this.ToolStripButtonPin });
      this.ToolStrip.Location = new Point(0, 0);
      this.ToolStrip.Name = "ToolStrip";
      this.ToolStrip.Size = new Size(734, 25);
      this.ToolStrip.TabIndex = 0;
      this.ToolStrip.Text = "toolStrip1";
      // 
      // ToolStripDropDownButtonFile
      // 
      this.ToolStripDropDownButtonFile.AutoToolTip = false;
      this.ToolStripDropDownButtonFile.DisplayStyle = ToolStripItemDisplayStyle.Text;
      this.ToolStripDropDownButtonFile.DropDownItems.AddRange(new ToolStripItem[] { this.ToolStripMenuItemNew, this.ToolStripMenuItemOpen, this.toolStripSeparator1, this.ToolStripMenuItemClose });
      this.ToolStripDropDownButtonFile.Image = (Image)resources.GetObject("ToolStripDropDownButtonFile.Image");
      this.ToolStripDropDownButtonFile.ImageTransparentColor = Color.Magenta;
      this.ToolStripDropDownButtonFile.Name = "ToolStripDropDownButtonFile";
      this.ToolStripDropDownButtonFile.ShowDropDownArrow = false;
      this.ToolStripDropDownButtonFile.Size = new Size(38, 22);
      this.ToolStripDropDownButtonFile.Text = "Datei";
      // 
      // ToolStripMenuItemNew
      // 
      this.ToolStripMenuItemNew.Name = "ToolStripMenuItemNew";
      this.ToolStripMenuItemNew.ShortcutKeys = Keys.Control | Keys.N;
      this.ToolStripMenuItemNew.Size = new Size(165, 22);
      this.ToolStripMenuItemNew.Text = "Neu";
      this.ToolStripMenuItemNew.Click += this.ToolStripMenuItemNew_Click;
      // 
      // ToolStripMenuItemOpen
      // 
      this.ToolStripMenuItemOpen.Name = "ToolStripMenuItemOpen";
      this.ToolStripMenuItemOpen.ShortcutKeys = Keys.Control | Keys.O;
      this.ToolStripMenuItemOpen.Size = new Size(165, 22);
      this.ToolStripMenuItemOpen.Text = "Öffnen...";
      this.ToolStripMenuItemOpen.Click += this.ToolStripMenuItemOpen_Click;
      // 
      // toolStripSeparator1
      // 
      this.toolStripSeparator1.Name = "toolStripSeparator1";
      this.toolStripSeparator1.Size = new Size(162, 6);
      // 
      // ToolStripMenuItemClose
      // 
      this.ToolStripMenuItemClose.Name = "ToolStripMenuItemClose";
      this.ToolStripMenuItemClose.ShortcutKeys = Keys.Alt | Keys.F4;
      this.ToolStripMenuItemClose.Size = new Size(165, 22);
      this.ToolStripMenuItemClose.Text = "Beenden";
      this.ToolStripMenuItemClose.Click += this.ToolStripMenuItemClose_Click;
      // 
      // ToolStripDropDownButtonView
      // 
      this.ToolStripDropDownButtonView.AutoToolTip = false;
      this.ToolStripDropDownButtonView.DisplayStyle = ToolStripItemDisplayStyle.Text;
      this.ToolStripDropDownButtonView.DropDownItems.AddRange(new ToolStripItem[] { this.ToolStripMenuItemViewLog });
      this.ToolStripDropDownButtonView.Image = (Image)resources.GetObject("ToolStripDropDownButtonView.Image");
      this.ToolStripDropDownButtonView.ImageTransparentColor = Color.Magenta;
      this.ToolStripDropDownButtonView.Name = "ToolStripDropDownButtonView";
      this.ToolStripDropDownButtonView.ShowDropDownArrow = false;
      this.ToolStripDropDownButtonView.Size = new Size(51, 22);
      this.ToolStripDropDownButtonView.Text = "Ansicht";
      // 
      // ToolStripMenuItemViewLog
      // 
      this.ToolStripMenuItemViewLog.CheckOnClick = true;
      this.ToolStripMenuItemViewLog.Name = "ToolStripMenuItemViewLog";
      this.ToolStripMenuItemViewLog.ShortcutKeys = Keys.Control | Keys.L;
      this.ToolStripMenuItemViewLog.Size = new Size(136, 22);
      this.ToolStripMenuItemViewLog.Text = "Log";
      this.ToolStripMenuItemViewLog.CheckedChanged += this.ToolStripMenuItemViewLog_CheckedChanged;
      // 
      // ToolStripDropDownButtonHelp
      // 
      this.ToolStripDropDownButtonHelp.AutoToolTip = false;
      this.ToolStripDropDownButtonHelp.DisplayStyle = ToolStripItemDisplayStyle.Text;
      this.ToolStripDropDownButtonHelp.DropDownItems.AddRange(new ToolStripItem[] { this.ToolStripMenuItemAbout });
      this.ToolStripDropDownButtonHelp.Image = (Image)resources.GetObject("ToolStripDropDownButtonHelp.Image");
      this.ToolStripDropDownButtonHelp.ImageTransparentColor = Color.Magenta;
      this.ToolStripDropDownButtonHelp.Name = "ToolStripDropDownButtonHelp";
      this.ToolStripDropDownButtonHelp.ShowDropDownArrow = false;
      this.ToolStripDropDownButtonHelp.Size = new Size(36, 22);
      this.ToolStripDropDownButtonHelp.Text = "Hilfe";
      // 
      // ToolStripMenuItemAbout
      // 
      this.ToolStripMenuItemAbout.Name = "ToolStripMenuItemAbout";
      this.ToolStripMenuItemAbout.ShortcutKeys = Keys.F1;
      this.ToolStripMenuItemAbout.Size = new Size(213, 22);
      this.ToolStripMenuItemAbout.Text = "Über ArbeitszeitBericht";
      this.ToolStripMenuItemAbout.Click += this.ToolStripMenuItemAbout_Click;
      // 
      // ToolStripButtonPin
      // 
      this.ToolStripButtonPin.Alignment = ToolStripItemAlignment.Right;
      this.ToolStripButtonPin.CheckOnClick = true;
      this.ToolStripButtonPin.DisplayStyle = ToolStripItemDisplayStyle.Image;
      this.ToolStripButtonPin.Image = Properties.Resources.pin;
      this.ToolStripButtonPin.ImageTransparentColor = Color.Magenta;
      this.ToolStripButtonPin.Name = "ToolStripButtonPin";
      this.ToolStripButtonPin.Size = new Size(23, 22);
      this.ToolStripButtonPin.Text = "Pin";
      this.ToolStripButtonPin.ToolTipText = "Dieses Fenster im Vordergrund halten";
      this.ToolStripButtonPin.CheckedChanged += this.ToolStripButtonPin_CheckedChanged;
      // 
      // RichTextBoxLog
      // 
      this.RichTextBoxLog.Dock = DockStyle.Fill;
      this.RichTextBoxLog.Font = new Font("Segoe UI", 9F);
      this.RichTextBoxLog.Location = new Point(3, 19);
      this.RichTextBoxLog.Name = "RichTextBoxLog";
      this.RichTextBoxLog.ReadOnly = true;
      this.RichTextBoxLog.Size = new Size(153, 172);
      this.RichTextBoxLog.TabIndex = 0;
      this.RichTextBoxLog.Text = "";
      this.RichTextBoxLog.Visible = false;
      // 
      // userControlOverviews
      // 
      this.userControlOverviews.Dock = DockStyle.Fill;
      this.userControlOverviews.Location = new Point(0, 0);
      this.userControlOverviews.Name = "userControlOverviews";
      this.userControlOverviews.Size = new Size(539, 438);
      this.userControlOverviews.TabIndex = 4;
      // 
      // panel1
      // 
      this.panel1.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
      this.panel1.Controls.Add(this.userControlOverviews);
      this.panel1.Location = new Point(183, 61);
      this.panel1.Name = "panel1";
      this.panel1.Size = new Size(539, 438);
      this.panel1.TabIndex = 23;
      // 
      // panel2
      // 
      this.panel2.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
      this.panel2.Controls.Add(this.GroupBoxLog);
      this.panel2.Controls.Add(this.GroupBoxSettings);
      this.panel2.Controls.Add(this.ButtonCreateOverview);
      this.panel2.Controls.Add(this.GroupBoxSummary);
      this.panel2.Location = new Point(10, 61);
      this.panel2.Name = "panel2";
      this.panel2.Size = new Size(167, 438);
      this.panel2.TabIndex = 3;
      // 
      // GroupBoxLog
      // 
      this.GroupBoxLog.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
      this.GroupBoxLog.Controls.Add(this.RichTextBoxLog);
      this.GroupBoxLog.Location = new Point(5, 162);
      this.GroupBoxLog.Name = "GroupBoxLog";
      this.GroupBoxLog.Size = new Size(159, 194);
      this.GroupBoxLog.TabIndex = 2;
      this.GroupBoxLog.TabStop = false;
      this.GroupBoxLog.Text = "Log";
      this.GroupBoxLog.Visible = false;
      // 
      // MainView
      // 
      this.AutoScaleDimensions = new SizeF(7F, 15F);
      this.AutoScaleMode = AutoScaleMode.Font;
      this.ClientSize = new Size(734, 511);
      this.Controls.Add(this.panel2);
      this.Controls.Add(this.panel1);
      this.Controls.Add(this.ToolStrip);
      this.Controls.Add(this.label4);
      this.Controls.Add(this.TextBoxDataPath);
      this.Controls.Add(this.ButtonSelectPath);
      this.Icon = (Icon)resources.GetObject("$this.Icon");
      this.MinimumSize = new Size(450, 350);
      this.Name = "MainView";
      this.Text = Const.ApplicationName;
      this.FormClosing += this.MainView_FormClosing;
      this.GroupBoxSettings.ResumeLayout(false);
      this.GroupBoxSettings.PerformLayout();
      this.tableLayoutPanel1.ResumeLayout(false);
      this.GroupBoxSummary.ResumeLayout(false);
      this.ToolStrip.ResumeLayout(false);
      this.ToolStrip.PerformLayout();
      this.panel1.ResumeLayout(false);
      this.panel2.ResumeLayout(false);
      this.GroupBoxLog.ResumeLayout(false);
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
    private Button ButtonCreateOverview;
    private Label LabelAdditionalInfo;
    private Button ButtonPreviousPeriod;
    private Button ButtonNextPeriod;
    private GroupBox GroupBoxSettings;
    private GroupBox GroupBoxSummary;
    private Button ButtonSelectPath;
    private FolderBrowserDialog FolderBrowserDialog;
    private TextBox TextBoxDataPath;
    private Label label4;
    private ToolStrip ToolStrip;
    private ToolStripDropDownButton ToolStripDropDownButtonFile;
    private ToolStripDropDownButton ToolStripDropDownButtonView;
    private RichTextBox RichTextBoxLog;
    private ToolStripMenuItem ToolStripMenuItemViewLog;
    private ToolStripDropDownButton ToolStripDropDownButtonHelp;
    private ToolStripMenuItem ToolStripMenuItemAbout;
    private ToolStripMenuItem ToolStripMenuItemNew;
    private ToolStripMenuItem ToolStripMenuItemOpen;
    private ToolStripMenuItem ToolStripMenuItemClose;
    private ToolStripSeparator toolStripSeparator1;
    private OpenFileDialog OpenFileDialog;
    private Panel panel1;
    private UserControlOverviews userControlOverviews;
    private ToolStripButton ToolStripButtonPin;
    private Panel panel2;
    private GroupBox GroupBoxLog;
    private TableLayoutPanel tableLayoutPanel1;
  }
}
