namespace ArbeitszeitBericht.Forms
{
  partial class MiniSummaryView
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
      var resources = new System.ComponentModel.ComponentResourceManager(typeof(MiniSummaryView));
      this.DataGridViewMatches = new DataGridView();
      this.tableLayoutPanel1 = new TableLayoutPanel();
      this.GroupBoxProperties = new GroupBox();
      this.ButtonSaveChanges = new Button();
      this.label1 = new Label();
      this.TextBoxName = new TextBox();
      ((System.ComponentModel.ISupportInitialize)this.DataGridViewMatches).BeginInit();
      this.tableLayoutPanel1.SuspendLayout();
      this.GroupBoxProperties.SuspendLayout();
      this.SuspendLayout();
      // 
      // DataGridViewMatches
      // 
      this.DataGridViewMatches.AllowUserToAddRows = false;
      this.DataGridViewMatches.AllowUserToDeleteRows = false;
      this.DataGridViewMatches.AllowUserToResizeColumns = false;
      this.DataGridViewMatches.AllowUserToResizeRows = false;
      this.DataGridViewMatches.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
      this.DataGridViewMatches.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
      this.DataGridViewMatches.Dock = DockStyle.Fill;
      this.DataGridViewMatches.Location = new Point(3, 3);
      this.DataGridViewMatches.Name = "DataGridViewMatches";
      this.DataGridViewMatches.ReadOnly = true;
      this.DataGridViewMatches.RowHeadersVisible = false;
      this.DataGridViewMatches.RowHeadersWidth = 51;
      this.DataGridViewMatches.Size = new Size(228, 189);
      this.DataGridViewMatches.TabIndex = 8;
      // 
      // tableLayoutPanel1
      // 
      this.tableLayoutPanel1.ColumnCount = 1;
      this.tableLayoutPanel1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
      this.tableLayoutPanel1.Controls.Add(this.DataGridViewMatches, 0, 0);
      this.tableLayoutPanel1.Controls.Add(this.GroupBoxProperties, 0, 1);
      this.tableLayoutPanel1.Dock = DockStyle.Fill;
      this.tableLayoutPanel1.Location = new Point(0, 0);
      this.tableLayoutPanel1.Name = "tableLayoutPanel1";
      this.tableLayoutPanel1.RowCount = 2;
      this.tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
      this.tableLayoutPanel1.RowStyles.Add(new RowStyle());
      this.tableLayoutPanel1.Size = new Size(234, 291);
      this.tableLayoutPanel1.TabIndex = 9;
      // 
      // GroupBoxProperties
      // 
      this.GroupBoxProperties.Controls.Add(this.ButtonSaveChanges);
      this.GroupBoxProperties.Controls.Add(this.label1);
      this.GroupBoxProperties.Controls.Add(this.TextBoxName);
      this.GroupBoxProperties.Dock = DockStyle.Fill;
      this.GroupBoxProperties.Location = new Point(3, 198);
      this.GroupBoxProperties.Name = "GroupBoxProperties";
      this.GroupBoxProperties.Size = new Size(228, 90);
      this.GroupBoxProperties.TabIndex = 9;
      this.GroupBoxProperties.TabStop = false;
      this.GroupBoxProperties.Text = "Eigenschaften";
      this.GroupBoxProperties.Visible = false;
      // 
      // ButtonSaveChanges
      // 
      this.ButtonSaveChanges.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
      this.ButtonSaveChanges.Location = new Point(119, 58);
      this.ButtonSaveChanges.Name = "ButtonSaveChanges";
      this.ButtonSaveChanges.Size = new Size(100, 23);
      this.ButtonSaveChanges.TabIndex = 2;
      this.ButtonSaveChanges.Text = "Speichern";
      this.ButtonSaveChanges.UseVisualStyleBackColor = true;
      this.ButtonSaveChanges.Click += this.ButtonSaveChanges_Click;
      // 
      // label1
      // 
      this.label1.Location = new Point(9, 25);
      this.label1.Name = "label1";
      this.label1.Size = new Size(50, 23);
      this.label1.TabIndex = 1;
      this.label1.Text = "Name:";
      // 
      // TextBoxName
      // 
      this.TextBoxName.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
      this.TextBoxName.Location = new Point(65, 22);
      this.TextBoxName.Name = "TextBoxName";
      this.TextBoxName.Size = new Size(150, 23);
      this.TextBoxName.TabIndex = 0;
      this.TextBoxName.TextChanged += this.TextBoxName_TextChanged;
      // 
      // MiniSummaryView
      // 
      this.AutoScaleDimensions = new SizeF(7F, 15F);
      this.AutoScaleMode = AutoScaleMode.Font;
      this.ClientSize = new Size(234, 291);
      this.Controls.Add(this.tableLayoutPanel1);
      this.FormBorderStyle = FormBorderStyle.SizableToolWindow;
      this.Icon = (Icon)resources.GetObject("$this.Icon");
      this.MaximumSize = new Size(400, 1080);
      this.MinimumSize = new Size(200, 120);
      this.Name = "MiniSummaryView";
      this.StartPosition = FormStartPosition.CenterParent;
      this.Text = "Mini-Übersicht";
      this.TopMost = true;
      ((System.ComponentModel.ISupportInitialize)this.DataGridViewMatches).EndInit();
      this.tableLayoutPanel1.ResumeLayout(false);
      this.GroupBoxProperties.ResumeLayout(false);
      this.GroupBoxProperties.PerformLayout();
      this.ResumeLayout(false);
    }

    #endregion

    private DataGridView DataGridViewMatches;
    private TableLayoutPanel tableLayoutPanel1;
    private GroupBox GroupBoxProperties;
    private Label label1;
    private TextBox TextBoxName;
    private Button ButtonSaveChanges;
  }
}