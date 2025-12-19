namespace ArbeitszeitBericht.Forms
{
  partial class UserControlOverviews
  {
    /// <summary> 
    /// Erforderliche Designervariable.
    /// </summary>
    private System.ComponentModel.IContainer components = null;

    /// <summary> 
    /// Verwendete Ressourcen bereinigen.
    /// </summary>
    /// <param name="disposing">True, wenn verwaltete Ressourcen gelöscht werden sollen; andernfalls False.</param>
    protected override void Dispose(bool disposing)
    {
      if (disposing && (components != null))
      {
        components.Dispose();
      }
      base.Dispose(disposing);
    }

    #region Vom Komponenten-Designer generierter Code

    /// <summary> 
    /// Erforderliche Methode für die Designerunterstützung. 
    /// Der Inhalt der Methode darf nicht mit dem Code-Editor geändert werden.
    /// </summary>
    private void InitializeComponent()
    {
      this.tableLayoutPanel1 = new TableLayoutPanel();
      this.GroupBoxDailyOverview = new GroupBox();
      this.DataGridViewDaily = new DataGridView();
      this.GroupBoxProjectOverview = new GroupBox();
      this.DataGridViewProjects = new DataGridView();
      this.tableLayoutPanel1.SuspendLayout();
      this.GroupBoxDailyOverview.SuspendLayout();
      ((System.ComponentModel.ISupportInitialize)this.DataGridViewDaily).BeginInit();
      this.GroupBoxProjectOverview.SuspendLayout();
      ((System.ComponentModel.ISupportInitialize)this.DataGridViewProjects).BeginInit();
      this.SuspendLayout();
      // 
      // tableLayoutPanel1
      // 
      this.tableLayoutPanel1.ColumnCount = 1;
      this.tableLayoutPanel1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
      this.tableLayoutPanel1.Controls.Add(this.GroupBoxDailyOverview, 0, 0);
      this.tableLayoutPanel1.Controls.Add(this.GroupBoxProjectOverview, 0, 1);
      this.tableLayoutPanel1.Dock = DockStyle.Fill;
      this.tableLayoutPanel1.Location = new Point(0, 0);
      this.tableLayoutPanel1.Name = "tableLayoutPanel1";
      this.tableLayoutPanel1.RowCount = 2;
      this.tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
      this.tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
      this.tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Absolute, 20F));
      this.tableLayoutPanel1.Size = new Size(200, 200);
      this.tableLayoutPanel1.TabIndex = 0;
      // 
      // GroupBoxDailyOverview
      // 
      this.GroupBoxDailyOverview.Controls.Add(this.DataGridViewDaily);
      this.GroupBoxDailyOverview.Dock = DockStyle.Fill;
      this.GroupBoxDailyOverview.Location = new Point(3, 2);
      this.GroupBoxDailyOverview.Margin = new Padding(3, 2, 3, 2);
      this.GroupBoxDailyOverview.Name = "GroupBoxDailyOverview";
      this.GroupBoxDailyOverview.Padding = new Padding(3, 2, 3, 2);
      this.GroupBoxDailyOverview.Size = new Size(194, 96);
      this.GroupBoxDailyOverview.TabIndex = 0;
      this.GroupBoxDailyOverview.TabStop = false;
      this.GroupBoxDailyOverview.Text = "Tagesübersicht";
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
      this.DataGridViewDaily.Location = new Point(3, 18);
      this.DataGridViewDaily.Name = "DataGridViewDaily";
      this.DataGridViewDaily.ReadOnly = true;
      this.DataGridViewDaily.RowHeadersVisible = false;
      this.DataGridViewDaily.RowHeadersWidth = 51;
      this.DataGridViewDaily.Size = new Size(188, 76);
      this.DataGridViewDaily.TabIndex = 0;
      this.DataGridViewDaily.CellDoubleClick += this.DataGridViewDaily_CellDoubleClick;
      // 
      // GroupBoxProjectOverview
      // 
      this.GroupBoxProjectOverview.Controls.Add(this.DataGridViewProjects);
      this.GroupBoxProjectOverview.Dock = DockStyle.Fill;
      this.GroupBoxProjectOverview.Location = new Point(3, 102);
      this.GroupBoxProjectOverview.Margin = new Padding(3, 2, 3, 2);
      this.GroupBoxProjectOverview.Name = "GroupBoxProjectOverview";
      this.GroupBoxProjectOverview.Padding = new Padding(3, 2, 3, 2);
      this.GroupBoxProjectOverview.Size = new Size(194, 96);
      this.GroupBoxProjectOverview.TabIndex = 1;
      this.GroupBoxProjectOverview.TabStop = false;
      this.GroupBoxProjectOverview.Text = "Projektübersicht";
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
      this.DataGridViewProjects.Location = new Point(3, 18);
      this.DataGridViewProjects.Name = "DataGridViewProjects";
      this.DataGridViewProjects.ReadOnly = true;
      this.DataGridViewProjects.RowHeadersVisible = false;
      this.DataGridViewProjects.RowHeadersWidth = 51;
      this.DataGridViewProjects.Size = new Size(188, 76);
      this.DataGridViewProjects.TabIndex = 0;
      this.DataGridViewProjects.CellDoubleClick += this.DataGridViewProjects_CellDoubleClick;
      // 
      // UserControlOverviews
      // 
      this.AutoScaleDimensions = new SizeF(7F, 15F);
      this.AutoScaleMode = AutoScaleMode.Font;
      this.Controls.Add(this.tableLayoutPanel1);
      this.Name = "UserControlOverviews";
      this.Size = new Size(200, 200);
      this.tableLayoutPanel1.ResumeLayout(false);
      this.GroupBoxDailyOverview.ResumeLayout(false);
      ((System.ComponentModel.ISupportInitialize)this.DataGridViewDaily).EndInit();
      this.GroupBoxProjectOverview.ResumeLayout(false);
      ((System.ComponentModel.ISupportInitialize)this.DataGridViewProjects).EndInit();
      this.ResumeLayout(false);
    }

    #endregion

    private TableLayoutPanel tableLayoutPanel1;
    private GroupBox GroupBoxDailyOverview;
    private DataGridView DataGridViewDaily;
    private GroupBox GroupBoxProjectOverview;
    private DataGridView DataGridViewProjects;
  }
}
