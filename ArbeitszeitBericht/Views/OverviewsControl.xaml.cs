using System;
using System.Collections.Generic;
using System.Windows.Controls;
using ArbeitszeitBericht.Models;
using System.Collections.ObjectModel;
using System.Windows.Input;
using Serilog;

namespace ArbeitszeitBericht.Views
{
    public class ProjectRenamedEventArgs : EventArgs
    {
        public string OldName { get; }
        public string NewName { get; }
        public ProjectRenamedEventArgs(string oldName, string newName)
        {
            OldName = oldName;
            NewName = newName;
        }
    }

    public partial class OverviewsControl : UserControl
    {
        public static readonly System.Windows.DependencyProperty IsDailySummaryVisibleProperty =
            System.Windows.DependencyProperty.Register(
                nameof(IsDailySummaryVisible),
                typeof(bool),
                typeof(OverviewsControl),
                new System.Windows.PropertyMetadata(true));

        public bool IsDailySummaryVisible
        {
            get => (bool)this.GetValue(IsDailySummaryVisibleProperty);
            set => this.SetValue(IsDailySummaryVisibleProperty, value);
        }

        public ObservableCollection<SummaryObject> DailySummaries { get; } = new ObservableCollection<SummaryObject>();
        public ObservableCollection<SummaryObject> ProjectSummaries { get; } = new ObservableCollection<SummaryObject>();

        public string DirectoryPath { get; set; } = string.Empty;

        public event EventHandler<ProjectRenamedEventArgs>? ProjectRenamed;

        public OverviewsControl()
        {
          this.InitializeComponent();
          this.DataGridDaily.ItemsSource = this.DailySummaries;
          this.DataGridProject.ItemsSource = this.ProjectSummaries;
        }

        public void BindDailySummaries(IEnumerable<SummaryObject> dailySummaries)
        {
          this.DailySummaries.Clear();
            foreach (var summary in dailySummaries)
            {
              this.DailySummaries.Add(summary);
            }
        }

        public void BindProjectSummaries(IEnumerable<SummaryObject> projectSummaries)
        {
          this.ProjectSummaries.Clear();
            foreach (var summary in projectSummaries)
            {
              this.ProjectSummaries.Add(summary);
            }
        }

        public void ClearDataGrids()
        {
          this.DailySummaries.Clear();
          this.ProjectSummaries.Clear();
        }

        private void TfsIdLink_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            if (sender is System.Windows.Documents.Hyperlink hyperlink && hyperlink.DataContext is SummaryObject summary && summary.TfsId.HasValue)
            {
                Helpers.TfsLinkHelper.OpenTfsUrl(summary.TfsId.Value);
                e.Handled = true;
            }
        }

        private void MenuItemCopyTfsId_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.MenuItem menuItem && menuItem.DataContext is SummaryObject summary && summary.TfsId.HasValue)
            {
                System.Windows.Clipboard.SetText(summary.TfsId.Value.ToString());
            }
        }

        private void MenuItemOpenTfsId_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.MenuItem menuItem && menuItem.DataContext is SummaryObject summary && summary.TfsId.HasValue)
            {
                Helpers.TfsLinkHelper.OpenTfsUrl(summary.TfsId.Value);
            }
        }

        private void DataGridProject_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (this.DataGridProject.SelectedItem is SummaryObject selectedProject)
            {
                if (selectedProject.Name == "Gesamt" || string.IsNullOrWhiteSpace(selectedProject.Name))
                {
                    return;
                }

                string folderPath = this.DirectoryPath;
                if (string.IsNullOrEmpty(folderPath))
                {
                    folderPath = Properties.Settings.Default.FolderPath;
                }

                var detailWindow = new ProjectDetailWindow(folderPath, selectedProject.Name)
                {
                    Owner = System.Windows.Window.GetWindow(this)
                };

                if (detailWindow.ShowDialog() == true)
                {
                    string newName = detailWindow.NewProjectName;
                    this.ProjectRenamed?.Invoke(this, new ProjectRenamedEventArgs(selectedProject.Name, newName));
                }
            }
        }

        private void DataGridDaily_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            var dep = e.OriginalSource as System.Windows.DependencyObject;
            while (dep != null && !(dep is DataGridRow))
            {
                dep = System.Windows.Media.VisualTreeHelper.GetParent(dep);
            }
            if (dep == null)
            {
                return;
            }

            if (this.DataGridDaily.SelectedItem is SummaryObject selectedDay)
            {
                if (string.IsNullOrEmpty(selectedDay.FilePath))
                {
                    return;
                }

                DateTime date;
                if (!DateTime.TryParseExact(selectedDay.FilePath, "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out date))
                {
                    return;
                }

                System.Windows.Window parentWindow = System.Windows.Window.GetWindow(this);
                if (parentWindow is MainWindow mainWindow)
                {
                    Log.Information($"Datum über das Hauptfenster (Tageszusammenfassung) als Tab geöffnet: '{selectedDay.FilePath}'");
                    mainWindow.OpenOrSelectEditorTab(date);
                }
                else if (parentWindow is TextEditorWindow editorWindow)
                {
                    editorWindow.LoadDate(this.DirectoryPath, date);
                }
                else
                {
                    Log.Information($"Datum über ein externes Fenster geöffnet: '{selectedDay.FilePath}'");
                    var newEditor = new TextEditorWindow(this.DirectoryPath, date);
                    newEditor.Show();
                }
            }
        }
    }
}
