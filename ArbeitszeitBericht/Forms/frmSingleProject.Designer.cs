namespace ArbeitszeitBericht.Forms
{
  partial class frmSingleProject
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
      this.DataGridViewMatches = new DataGridView();
      ((System.ComponentModel.ISupportInitialize)this.DataGridViewMatches).BeginInit();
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
      this.DataGridViewMatches.Location = new Point(0, 0);
      this.DataGridViewMatches.Name = "DataGridViewMatches";
      this.DataGridViewMatches.ReadOnly = true;
      this.DataGridViewMatches.RowHeadersVisible = false;
      this.DataGridViewMatches.RowHeadersWidth = 51;
      this.DataGridViewMatches.Size = new Size(234, 261);
      this.DataGridViewMatches.TabIndex = 8;
      // 
      // frmSingleProject
      // 
      this.AutoScaleDimensions = new SizeF(7F, 15F);
      this.AutoScaleMode = AutoScaleMode.Font;
      this.ClientSize = new Size(234, 261);
      this.Controls.Add(this.DataGridViewMatches);
      this.FormBorderStyle = FormBorderStyle.SizableToolWindow;
      this.MaximumSize = new Size(400, 1080);
      this.MinimumSize = new Size(250, 120);
      this.Name = "frmSingleProject";
      this.Text = "frmSingleProject";
      this.TopMost = true;
      ((System.ComponentModel.ISupportInitialize)this.DataGridViewMatches).EndInit();
      this.ResumeLayout(false);
    }

    #endregion

    private DataGridView DataGridViewMatches;
  }
}