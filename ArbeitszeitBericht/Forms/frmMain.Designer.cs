using ArbeitszeitBericht.Forms;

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
      var resources = new System.ComponentModel.ComponentResourceManager(typeof(frmMain));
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
      this.RichTextBoxLog = new RichTextBox();
      this.OpenFileDialog = new OpenFileDialog();
      this.userControlOverviews = new UserControlOverviews();
      this.panel1 = new Panel();
      this.GroupBoxSettings.SuspendLayout();
      this.GroupBoxSummary.SuspendLayout();
      this.ToolStrip.SuspendLayout();
      this.panel1.SuspendLayout();
      this.SuspendLayout();
      // 
      // DateTimePickerFromDate
      // 
      this.DateTimePickerFromDate.Anchor = AnchorStyles.Top | AnchorStyles.Right;
      this.DateTimePickerFromDate.Format = DateTimePickerFormat.Short;
      this.DateTimePickerFromDate.Location = new Point(53, 43);
      this.DateTimePickerFromDate.Name = "DateTimePickerFromDate";
      this.DateTimePickerFromDate.Size = new Size(101, 23);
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
      this.DateTimePickerToDate.Size = new Size(101, 23);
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
      this.ButtonCreateOverview.Location = new Point(15, 192);
      this.ButtonCreateOverview.Name = "ButtonCreateOverview";
      this.ButtonCreateOverview.Size = new Size(149, 23);
      this.ButtonCreateOverview.TabIndex = 5;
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
      this.ButtonPreviousPeriod.Location = new Point(5, 96);
      this.ButtonPreviousPeriod.Name = "ButtonPreviousPeriod";
      this.ButtonPreviousPeriod.Size = new Size(72, 23);
      this.ButtonPreviousPeriod.TabIndex = 3;
      this.ButtonPreviousPeriod.Text = "◀️";
      this.ButtonPreviousPeriod.UseVisualStyleBackColor = true;
      this.ButtonPreviousPeriod.Click += this.ButtonPreviousPeriod_Click;
      // 
      // ButtonNextPeriod
      // 
      this.ButtonNextPeriod.Location = new Point(82, 96);
      this.ButtonNextPeriod.Name = "ButtonNextPeriod";
      this.ButtonNextPeriod.Size = new Size(72, 23);
      this.ButtonNextPeriod.TabIndex = 4;
      this.ButtonNextPeriod.Text = "▶️";
      this.ButtonNextPeriod.UseVisualStyleBackColor = true;
      this.ButtonNextPeriod.Click += this.ButtonNextPeriod_Click;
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
      this.GroupBoxSettings.Controls.Add(this.label1);
      this.GroupBoxSettings.Location = new Point(10, 63);
      this.GroupBoxSettings.Margin = new Padding(3, 2, 3, 2);
      this.GroupBoxSettings.Name = "GroupBoxSettings";
      this.GroupBoxSettings.Padding = new Padding(3, 2, 3, 2);
      this.GroupBoxSettings.Size = new Size(159, 124);
      this.GroupBoxSettings.TabIndex = 18;
      this.GroupBoxSettings.TabStop = false;
      this.GroupBoxSettings.Text = "Einstellungen";
      // 
      // ButtonSelectPath
      // 
      this.ButtonSelectPath.Anchor = AnchorStyles.Top | AnchorStyles.Right;
      this.ButtonSelectPath.FlatStyle = FlatStyle.Flat;
      this.ButtonSelectPath.Image = Properties.Resources.folder_open;
      this.ButtonSelectPath.Location = new Point(699, 31);
      this.ButtonSelectPath.Name = "ButtonSelectPath";
      this.ButtonSelectPath.Size = new Size(23, 23);
      this.ButtonSelectPath.TabIndex = 7;
      this.ButtonSelectPath.UseVisualStyleBackColor = true;
      this.ButtonSelectPath.Click += this.ButtonSelectPath_Click;
      // 
      // GroupBoxSummary
      // 
      this.GroupBoxSummary.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
      this.GroupBoxSummary.Controls.Add(this.LabelAdditionalInfo);
      this.GroupBoxSummary.Location = new Point(10, 424);
      this.GroupBoxSummary.Margin = new Padding(3, 2, 3, 2);
      this.GroupBoxSummary.Name = "GroupBoxSummary";
      this.GroupBoxSummary.Padding = new Padding(3, 2, 3, 2);
      this.GroupBoxSummary.Size = new Size(159, 75);
      this.GroupBoxSummary.TabIndex = 19;
      this.GroupBoxSummary.TabStop = false;
      this.GroupBoxSummary.Text = "Zusammenfassung";
      // 
      // TextBoxDataPath
      // 
      this.TextBoxDataPath.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
      this.TextBoxDataPath.Location = new Point(175, 32);
      this.TextBoxDataPath.Name = "TextBoxDataPath";
      this.TextBoxDataPath.Size = new Size(518, 23);
      this.TextBoxDataPath.TabIndex = 0;
      // 
      // label4
      // 
      this.label4.AutoSize = true;
      this.label4.Location = new Point(10, 36);
      this.label4.Name = "label4";
      this.label4.Size = new Size(125, 15);
      this.label4.TabIndex = 20;
      this.label4.Text = "Pfad der Arbeitszeiten:";
      // 
      // ToolStrip
      // 
      this.ToolStrip.Items.AddRange(new ToolStripItem[] { this.ToolStripDropDownButtonFile, this.ToolStripDropDownButtonView, this.ToolStripDropDownButtonHelp });
      this.ToolStrip.Location = new Point(0, 0);
      this.ToolStrip.Name = "ToolStrip";
      this.ToolStrip.Size = new Size(734, 25);
      this.ToolStrip.TabIndex = 21;
      this.ToolStrip.Text = "toolStrip1";
      // 
      // ToolStripDropDownButtonFile
      // 
      this.ToolStripDropDownButtonFile.DisplayStyle = ToolStripItemDisplayStyle.Text;
      this.ToolStripDropDownButtonFile.DropDownItems.AddRange(new ToolStripItem[] { this.ToolStripMenuItemNew, this.ToolStripMenuItemOpen, this.toolStripSeparator1, this.ToolStripMenuItemClose });
      this.ToolStripDropDownButtonFile.Image = (Image)resources.GetObject("ToolStripDropDownButtonFile.Image");
      this.ToolStripDropDownButtonFile.ImageTransparentColor = Color.Magenta;
      this.ToolStripDropDownButtonFile.Name = "ToolStripDropDownButtonFile";
      this.ToolStripDropDownButtonFile.Size = new Size(47, 22);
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
      this.ToolStripDropDownButtonView.DisplayStyle = ToolStripItemDisplayStyle.Text;
      this.ToolStripDropDownButtonView.DropDownItems.AddRange(new ToolStripItem[] { this.ToolStripMenuItemViewLog });
      this.ToolStripDropDownButtonView.Image = (Image)resources.GetObject("ToolStripDropDownButtonView.Image");
      this.ToolStripDropDownButtonView.ImageTransparentColor = Color.Magenta;
      this.ToolStripDropDownButtonView.Name = "ToolStripDropDownButtonView";
      this.ToolStripDropDownButtonView.Size = new Size(60, 22);
      this.ToolStripDropDownButtonView.Text = "Ansicht";
      // 
      // ToolStripMenuItemViewLog
      // 
      this.ToolStripMenuItemViewLog.CheckOnClick = true;
      this.ToolStripMenuItemViewLog.Name = "ToolStripMenuItemViewLog";
      this.ToolStripMenuItemViewLog.ShortcutKeys = Keys.Control | Keys.L;
      this.ToolStripMenuItemViewLog.Size = new Size(136, 22);
      this.ToolStripMenuItemViewLog.Text = "Log";
      this.ToolStripMenuItemViewLog.Click += this.ToolStripMenuItemViewLog_Click;
      // 
      // ToolStripDropDownButtonHelp
      // 
      this.ToolStripDropDownButtonHelp.DisplayStyle = ToolStripItemDisplayStyle.Text;
      this.ToolStripDropDownButtonHelp.DropDownItems.AddRange(new ToolStripItem[] { this.ToolStripMenuItemAbout });
      this.ToolStripDropDownButtonHelp.Image = (Image)resources.GetObject("ToolStripDropDownButtonHelp.Image");
      this.ToolStripDropDownButtonHelp.ImageTransparentColor = Color.Magenta;
      this.ToolStripDropDownButtonHelp.Name = "ToolStripDropDownButtonHelp";
      this.ToolStripDropDownButtonHelp.Size = new Size(45, 22);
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
      // RichTextBoxLog
      // 
      this.RichTextBoxLog.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
      this.RichTextBoxLog.Font = new Font("Segoe UI", 9F);
      this.RichTextBoxLog.Location = new Point(10, 221);
      this.RichTextBoxLog.Name = "RichTextBoxLog";
      this.RichTextBoxLog.ReadOnly = true;
      this.RichTextBoxLog.Size = new Size(159, 198);
      this.RichTextBoxLog.TabIndex = 22;
      this.RichTextBoxLog.TabStop = false;
      this.RichTextBoxLog.Text = "";
      this.RichTextBoxLog.Visible = false;
      // 
      // userControlOverviews
      // 
      this.userControlOverviews.Dock = DockStyle.Fill;
      this.userControlOverviews.Location = new Point(0, 0);
      this.userControlOverviews.Name = "userControlOverviews";
      this.userControlOverviews.Size = new Size(547, 438);
      this.userControlOverviews.TabIndex = 0;
      // 
      // panel1
      // 
      this.panel1.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
      this.panel1.Controls.Add(this.userControlOverviews);
      this.panel1.Location = new Point(175, 61);
      this.panel1.Name = "panel1";
      this.panel1.Size = new Size(547, 438);
      this.panel1.TabIndex = 23;
      // 
      // frmMain
      // 
      this.AutoScaleDimensions = new SizeF(7F, 15F);
      this.AutoScaleMode = AutoScaleMode.Font;
      this.ClientSize = new Size(734, 511);
      this.Controls.Add(this.panel1);
      this.Controls.Add(this.RichTextBoxLog);
      this.Controls.Add(this.ToolStrip);
      this.Controls.Add(this.label4);
      this.Controls.Add(this.TextBoxDataPath);
      this.Controls.Add(this.ButtonSelectPath);
      this.Controls.Add(this.GroupBoxSummary);
      this.Controls.Add(this.GroupBoxSettings);
      this.Controls.Add(this.ButtonCreateOverview);
      this.MinimumSize = new Size(450, 350);
      this.Name = "frmMain";
      this.Text = "Arbeitszeit Bericht";
      this.GroupBoxSettings.ResumeLayout(false);
      this.GroupBoxSettings.PerformLayout();
      this.GroupBoxSummary.ResumeLayout(false);
      this.ToolStrip.ResumeLayout(false);
      this.ToolStrip.PerformLayout();
      this.panel1.ResumeLayout(false);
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
  }
}
