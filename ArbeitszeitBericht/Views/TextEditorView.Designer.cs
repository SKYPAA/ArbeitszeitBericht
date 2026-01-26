namespace ArbeitszeitBericht.Forms
{
  partial class TextEditorView
  {
    /// <summary>
    /// Required designer variable.
    /// </summary>
    private System.ComponentModel.IContainer components = null;

    /// <summary>
    /// Clean up any resources being used.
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
    /// Required method for Designer support - do not modify
    /// the contents of this method with the code editor.
    /// </summary>
    private void InitializeComponent()
    {
      var resources = new System.ComponentModel.ComponentResourceManager(typeof(TextEditorView));
      this.ToolStrip = new ToolStrip();
      this.ToolStripDropDownButtonFile = new ToolStripDropDownButton();
      this.ToolStripMenuItemNew = new ToolStripMenuItem();
      this.ToolStripMenuItemOpen = new ToolStripMenuItem();
      this.ToolStripMenuItemSave = new ToolStripMenuItem();
      this.ToolStripMenuItemSaveAs = new ToolStripMenuItem();
      this.toolStripSeparator1 = new ToolStripSeparator();
      this.ToolStripMenuItemClose = new ToolStripMenuItem();
      this.ToolStripButtonPin = new ToolStripButton();
      this.ToolStripDropDownButtonView = new ToolStripDropDownButton();
      this.ToolStripMenuItemPreview = new ToolStripMenuItem();
      this.ToolStripComboBoxPreviewDelay = new ToolStripComboBox();
      this.SaveFileDialog = new SaveFileDialog();
      this.tableLayoutPanel1 = new TableLayoutPanel();
      this.RichTextBox = new RichTextBox();
      this.userControlOverviews = new UserControlOverviews();
      this.OpenFileDialog = new OpenFileDialog();
      this.ToolStrip.SuspendLayout();
      this.tableLayoutPanel1.SuspendLayout();
      this.SuspendLayout();
      // 
      // ToolStrip
      // 
      this.ToolStrip.Items.AddRange(new ToolStripItem[] { this.ToolStripDropDownButtonFile, this.ToolStripButtonPin, this.ToolStripDropDownButtonView });
      this.ToolStrip.Location = new Point(0, 0);
      this.ToolStrip.Name = "ToolStrip";
      this.ToolStrip.Size = new Size(444, 25);
      this.ToolStrip.TabIndex = 0;
      this.ToolStrip.Text = "toolStrip1";
      // 
      // ToolStripDropDownButtonFile
      // 
      this.ToolStripDropDownButtonFile.AutoToolTip = false;
      this.ToolStripDropDownButtonFile.DisplayStyle = ToolStripItemDisplayStyle.Text;
      this.ToolStripDropDownButtonFile.DropDownItems.AddRange(new ToolStripItem[] { this.ToolStripMenuItemNew, this.ToolStripMenuItemOpen, this.ToolStripMenuItemSave, this.ToolStripMenuItemSaveAs, this.toolStripSeparator1, this.ToolStripMenuItemClose });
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
      this.ToolStripMenuItemNew.Size = new Size(291, 22);
      this.ToolStripMenuItemNew.Text = "Neu";
      this.ToolStripMenuItemNew.Click += this.ToolStripMenuItemNew_Click;
      // 
      // ToolStripMenuItemOpen
      // 
      this.ToolStripMenuItemOpen.Name = "ToolStripMenuItemOpen";
      this.ToolStripMenuItemOpen.ShortcutKeys = Keys.Control | Keys.O;
      this.ToolStripMenuItemOpen.Size = new Size(291, 22);
      this.ToolStripMenuItemOpen.Text = "Öffnen...";
      this.ToolStripMenuItemOpen.Click += this.ToolStripMenuItemOpen_Click;
      // 
      // ToolStripMenuItemSave
      // 
      this.ToolStripMenuItemSave.Name = "ToolStripMenuItemSave";
      this.ToolStripMenuItemSave.ShortcutKeys = Keys.Control | Keys.S;
      this.ToolStripMenuItemSave.Size = new Size(291, 22);
      this.ToolStripMenuItemSave.Text = "Speichern";
      this.ToolStripMenuItemSave.Click += this.ToolStripMenuItemSave_Click;
      // 
      // ToolStripMenuItemSaveAs
      // 
      this.ToolStripMenuItemSaveAs.Name = "ToolStripMenuItemSaveAs";
      this.ToolStripMenuItemSaveAs.ShortcutKeyDisplayString = "";
      this.ToolStripMenuItemSaveAs.ShortcutKeys = Keys.Control | Keys.Shift | Keys.S;
      this.ToolStripMenuItemSaveAs.Size = new Size(291, 22);
      this.ToolStripMenuItemSaveAs.Text = "Speichern unter...";
      this.ToolStripMenuItemSaveAs.Click += this.ToolStripMenuItemSaveAs_Click;
      // 
      // toolStripSeparator1
      // 
      this.toolStripSeparator1.Name = "toolStripSeparator1";
      this.toolStripSeparator1.Size = new Size(288, 6);
      // 
      // ToolStripMenuItemClose
      // 
      this.ToolStripMenuItemClose.Name = "ToolStripMenuItemClose";
      this.ToolStripMenuItemClose.ShortcutKeys = Keys.Alt | Keys.F4;
      this.ToolStripMenuItemClose.Size = new Size(291, 22);
      this.ToolStripMenuItemClose.Text = "Beenden";
      this.ToolStripMenuItemClose.Click += this.ToolStripMenuItemClose_Click;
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
      // ToolStripDropDownButtonView
      // 
      this.ToolStripDropDownButtonView.AutoToolTip = false;
      this.ToolStripDropDownButtonView.DisplayStyle = ToolStripItemDisplayStyle.Text;
      this.ToolStripDropDownButtonView.DropDownItems.AddRange(new ToolStripItem[] { this.ToolStripMenuItemPreview });
      this.ToolStripDropDownButtonView.Image = (Image)resources.GetObject("ToolStripDropDownButtonView.Image");
      this.ToolStripDropDownButtonView.ImageTransparentColor = Color.Magenta;
      this.ToolStripDropDownButtonView.Name = "ToolStripDropDownButtonView";
      this.ToolStripDropDownButtonView.ShowDropDownArrow = false;
      this.ToolStripDropDownButtonView.Size = new Size(51, 22);
      this.ToolStripDropDownButtonView.Text = "Ansicht";
      // 
      // ToolStripMenuItemPreview
      // 
      this.ToolStripMenuItemPreview.Checked = true;
      this.ToolStripMenuItemPreview.CheckOnClick = true;
      this.ToolStripMenuItemPreview.CheckState = CheckState.Checked;
      this.ToolStripMenuItemPreview.DropDownItems.AddRange(new ToolStripItem[] { this.ToolStripComboBoxPreviewDelay });
      this.ToolStripMenuItemPreview.Name = "ToolStripMenuItemPreview";
      this.ToolStripMenuItemPreview.ShortcutKeys = Keys.Control | Keys.P;
      this.ToolStripMenuItemPreview.Size = new Size(165, 22);
      this.ToolStripMenuItemPreview.Text = "Vorschau";
      this.ToolStripMenuItemPreview.CheckedChanged += this.ToolStripMenuItemPreview_CheckedChanged;
      // 
      // ToolStripComboBoxPreviewDelay
      // 
      this.ToolStripComboBoxPreviewDelay.DropDownStyle = ComboBoxStyle.DropDownList;
      this.ToolStripComboBoxPreviewDelay.Name = "ToolStripComboBoxPreviewDelay";
      this.ToolStripComboBoxPreviewDelay.Size = new Size(121, 23);
      // 
      // SaveFileDialog
      // 
      this.SaveFileDialog.DefaultExt = "txt";
      // 
      // tableLayoutPanel1
      // 
      this.tableLayoutPanel1.ColumnCount = 2;
      this.tableLayoutPanel1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
      this.tableLayoutPanel1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
      this.tableLayoutPanel1.Controls.Add(this.RichTextBox, 0, 0);
      this.tableLayoutPanel1.Controls.Add(this.userControlOverviews, 1, 0);
      this.tableLayoutPanel1.Dock = DockStyle.Fill;
      this.tableLayoutPanel1.Location = new Point(0, 25);
      this.tableLayoutPanel1.Name = "tableLayoutPanel1";
      this.tableLayoutPanel1.RowCount = 1;
      this.tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
      this.tableLayoutPanel1.Size = new Size(444, 336);
      this.tableLayoutPanel1.TabIndex = 1;
      // 
      // RichTextBox
      // 
      this.RichTextBox.Dock = DockStyle.Fill;
      this.RichTextBox.Location = new Point(3, 3);
      this.RichTextBox.Name = "RichTextBox";
      this.RichTextBox.Size = new Size(216, 330);
      this.RichTextBox.TabIndex = 0;
      this.RichTextBox.Text = "";
      this.RichTextBox.TextChanged += this.RichTextBox1_TextChanged;
      // 
      // userControlOverviews
      // 
      this.userControlOverviews.Dock = DockStyle.Fill;
      this.userControlOverviews.Location = new Point(225, 3);
      this.userControlOverviews.Name = "userControlOverviews";
      this.userControlOverviews.Size = new Size(216, 330);
      this.userControlOverviews.TabIndex = 1;
      // 
      // TextEditorView
      // 
      this.AutoScaleDimensions = new SizeF(7F, 15F);
      this.AutoScaleMode = AutoScaleMode.Font;
      this.ClientSize = new Size(444, 361);
      this.Controls.Add(this.tableLayoutPanel1);
      this.Controls.Add(this.ToolStrip);
      this.Icon = (Icon)resources.GetObject("$this.Icon");
      this.MinimumSize = new Size(320, 218);
      this.Name = "TextEditorView";
      this.StartPosition = FormStartPosition.CenterParent;
      this.Text = "Text Editor";
      this.ToolStrip.ResumeLayout(false);
      this.ToolStrip.PerformLayout();
      this.tableLayoutPanel1.ResumeLayout(false);
      this.ResumeLayout(false);
      this.PerformLayout();
    }

    #endregion

    private ToolStrip ToolStrip;
    private ToolStripDropDownButton ToolStripDropDownButtonFile;
    private ToolStripMenuItem ToolStripMenuItemNew;
    private ToolStripMenuItem ToolStripMenuItemOpen;
    private ToolStripMenuItem ToolStripMenuItemClose;
    private ToolStripMenuItem ToolStripMenuItemSave;
    private ToolStripMenuItem ToolStripMenuItemSaveAs;
    private ToolStripSeparator toolStripSeparator1;
    private SaveFileDialog SaveFileDialog;
    private TableLayoutPanel tableLayoutPanel1;
    private RichTextBox RichTextBox;
    private UserControlOverviews userControlOverviews;
    private OpenFileDialog OpenFileDialog;
    private ToolStripButton ToolStripButtonPin;
    private ToolStripDropDownButton ToolStripDropDownButtonView;
    private ToolStripMenuItem ToolStripMenuItemPreview;
    private ToolStripComboBox ToolStripComboBoxPreviewDelay;
  }
}