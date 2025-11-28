namespace ArbeitszeitBericht.Forms
{
  partial class frmTextEditor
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
      var resources = new System.ComponentModel.ComponentResourceManager(typeof(frmTextEditor));
      this.ToolStrip = new ToolStrip();
      this.ToolStripDropDownButtonFile = new ToolStripDropDownButton();
      this.ToolStripMenuItemNew = new ToolStripMenuItem();
      this.ToolStripMenuItemOpen = new ToolStripMenuItem();
      this.ToolStripMenuItemSave = new ToolStripMenuItem();
      this.ToolStripMenuItemSaveAs = new ToolStripMenuItem();
      this.ToolStripMenuItemRename = new ToolStripMenuItem();
      this.toolStripSeparator1 = new ToolStripSeparator();
      this.ToolStripMenuItemClose = new ToolStripMenuItem();
      this.SaveFileDialog = new SaveFileDialog();
      this.tableLayoutPanel1 = new TableLayoutPanel();
      this.richTextBox1 = new RichTextBox();
      this.userControlOverviews = new UserControlOverviews();
      this.OpenFileDialog = new OpenFileDialog();
      this.ToolStrip.SuspendLayout();
      this.tableLayoutPanel1.SuspendLayout();
      this.SuspendLayout();
      // 
      // ToolStrip
      // 
      this.ToolStrip.Items.AddRange(new ToolStripItem[] { this.ToolStripDropDownButtonFile });
      this.ToolStrip.Location = new Point(0, 0);
      this.ToolStrip.Name = "ToolStrip";
      this.ToolStrip.Size = new Size(800, 25);
      this.ToolStrip.TabIndex = 0;
      this.ToolStrip.Text = "toolStrip1";
      // 
      // ToolStripDropDownButtonFile
      // 
      this.ToolStripDropDownButtonFile.DisplayStyle = ToolStripItemDisplayStyle.Text;
      this.ToolStripDropDownButtonFile.DropDownItems.AddRange(new ToolStripItem[] { this.ToolStripMenuItemNew, this.ToolStripMenuItemOpen, this.ToolStripMenuItemSave, this.ToolStripMenuItemSaveAs, this.ToolStripMenuItemRename, this.toolStripSeparator1, this.ToolStripMenuItemClose });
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
      // ToolStripMenuItemRename
      // 
      this.ToolStripMenuItemRename.Name = "ToolStripMenuItemRename";
      this.ToolStripMenuItemRename.ShortcutKeys = Keys.F2;
      this.ToolStripMenuItemRename.Size = new Size(291, 22);
      this.ToolStripMenuItemRename.Text = "Umbenennen";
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
      // SaveFileDialog
      // 
      this.SaveFileDialog.DefaultExt = "txt";
      // 
      // tableLayoutPanel1
      // 
      this.tableLayoutPanel1.ColumnCount = 2;
      this.tableLayoutPanel1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
      this.tableLayoutPanel1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
      this.tableLayoutPanel1.Controls.Add(this.richTextBox1, 0, 0);
      this.tableLayoutPanel1.Controls.Add(this.userControlOverviews, 1, 0);
      this.tableLayoutPanel1.Dock = DockStyle.Fill;
      this.tableLayoutPanel1.Location = new Point(0, 25);
      this.tableLayoutPanel1.Name = "tableLayoutPanel1";
      this.tableLayoutPanel1.RowCount = 1;
      this.tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
      this.tableLayoutPanel1.Size = new Size(800, 425);
      this.tableLayoutPanel1.TabIndex = 1;
      // 
      // richTextBox1
      // 
      this.richTextBox1.Dock = DockStyle.Fill;
      this.richTextBox1.Location = new Point(3, 3);
      this.richTextBox1.Name = "richTextBox1";
      this.richTextBox1.Size = new Size(394, 419);
      this.richTextBox1.TabIndex = 0;
      this.richTextBox1.Text = "";
      this.richTextBox1.TextChanged += this.RichTextBox1_TextChanged;
      // 
      // userControlOverviews
      // 
      this.userControlOverviews.Dock = DockStyle.Fill;
      this.userControlOverviews.Location = new Point(403, 3);
      this.userControlOverviews.Name = "userControlOverviews";
      this.userControlOverviews.Size = new Size(394, 419);
      this.userControlOverviews.TabIndex = 1;
      // 
      // frmTextEditor
      // 
      this.AutoScaleDimensions = new SizeF(7F, 15F);
      this.AutoScaleMode = AutoScaleMode.Font;
      this.ClientSize = new Size(800, 450);
      this.Controls.Add(this.tableLayoutPanel1);
      this.Controls.Add(this.ToolStrip);
      this.Name = "frmTextEditor";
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
    private ToolStripMenuItem ToolStripMenuItemRename;
    private ToolStripSeparator toolStripSeparator1;
    private SaveFileDialog SaveFileDialog;
    private TableLayoutPanel tableLayoutPanel1;
    private RichTextBox richTextBox1;
    private UserControlOverviews userControlOverviews;
    private OpenFileDialog OpenFileDialog;
  }
}