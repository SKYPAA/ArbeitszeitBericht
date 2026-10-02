using System.Windows;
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
        public static readonly DependencyProperty IsDailySummaryVisibleProperty =
            DependencyProperty.Register(
                nameof(IsDailySummaryVisible),
                typeof(bool),
                typeof(OverviewsControl),
                new PropertyMetadata(true));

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
            this.UpdateDailySelectionSummary();
            this.UpdateStatusColumnVisibility();
        }

        public void BindProjectSummaries(IEnumerable<SummaryObject> projectSummaries)
        {
            this.ProjectSummaries.Clear();
            foreach (var summary in projectSummaries)
            {
                this.ProjectSummaries.Add(summary);
            }
            this.UpdateProjectSelectionSummary();
            this.UpdateTfsIdColumnVisibility();
        }

        public void ClearDataGrids()
        {
            this.DailySummaries.Clear();
            this.ProjectSummaries.Clear();
            this.UpdateDailySelectionSummary();
            this.UpdateProjectSelectionSummary();
            this.UpdateTfsIdColumnVisibility();
            this.UpdateStatusColumnVisibility();
        }

        private void UpdateStatusColumnVisibility()
        {
            bool anyHasStatus = this.DailySummaries.Any(x => x.HasWarning);
            this.ColumnDailyStatus.Visibility = anyHasStatus ? Visibility.Visible : Visibility.Collapsed;
        }

        private void UpdateTfsIdColumnVisibility()
        {
            bool anyHasTfsId = this.ProjectSummaries.Any(x => x.TfsId.HasValue);
            this.ColumnProjectTfsId.Visibility = anyHasTfsId ? Visibility.Visible : Visibility.Collapsed;
        }

        private void DataGridProject_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            this.UpdateProjectSelectionSummary();
        }

        private void DataGridDaily_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            this.UpdateDailySelectionSummary();
        }

        private void UpdateProjectSelectionSummary()
        {
            var selectedObjects = this.DataGridProject.SelectedItems.OfType<SummaryObject>().Where(x => x.Name != "Gesamt").ToList();
            if (selectedObjects.Count > 0)
            {
                TimeSpan totalTime = TimeSpan.Zero;
                foreach (var obj in selectedObjects)
                {
                    totalTime += obj.Duration;
                }

                string countText = selectedObjects.Count == 1 ? "1 Projekt" : $"{selectedObjects.Count} Projekte";
                string durationText = $"{(int)totalTime.TotalHours}:{totalTime.Minutes:D2} Std.";

                this.TextProjectSelectionCount.Text = $"Ausgewählt: {countText}";
                this.TextProjectSelectionTotal.Text = $"Gesamtdauer: {durationText}";
                this.BorderProjectSelectionSummary.Visibility = Visibility.Visible;
            }
            else
            {
                this.BorderProjectSelectionSummary.Visibility = Visibility.Collapsed;
            }
        }

        private void UpdateDailySelectionSummary()
        {
            var selectedObjects = this.DataGridDaily.SelectedItems.OfType<SummaryObject>().Where(x => x.Name != "Gesamt").ToList();
            if (selectedObjects.Count > 0)
            {
                TimeSpan totalTime = TimeSpan.Zero;
                foreach (var obj in selectedObjects)
                {
                    totalTime += obj.Duration;
                }

                string countText = selectedObjects.Count == 1 ? "1 Tag" : $"{selectedObjects.Count} Tage";
                string durationText = $"{(int)totalTime.TotalHours}:{totalTime.Minutes:D2} Std.";

                this.TextDailySelectionCount.Text = $"Ausgewählt: {countText}";
                this.TextDailySelectionTotal.Text = $"Gesamtdauer: {durationText}";
                this.BorderDailySelectionSummary.Visibility = Visibility.Visible;
            }
            else
            {
                this.BorderDailySelectionSummary.Visibility = Visibility.Collapsed;
            }
        }

        private void TfsIdLink_Click(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Documents.Hyperlink hyperlink && hyperlink.DataContext is SummaryObject summary && summary.TfsId.HasValue)
            {
                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
                {
                    Helpers.TfsLinkHelper.OpenTfsUrl(summary.TfsId.Value);
                }
                else
                {
                    Clipboard.SetText(summary.TfsId.Value.ToString());
                    Services.ToastService.Success($"TFS-ID {summary.TfsId.Value} in Zwischenablage kopiert");
                }
                e.Handled = true;
            }
        }

        private void MenuItemCopyTfsId_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem && menuItem.DataContext is SummaryObject summary && summary.TfsId.HasValue)
            {
                Clipboard.SetText(summary.TfsId.Value.ToString());
                Services.ToastService.Success($"TFS-ID {summary.TfsId.Value} in Zwischenablage kopiert");
            }
        }

        private void MenuItemOpenTfsId_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem && menuItem.DataContext is SummaryObject summary && summary.TfsId.HasValue)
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

                (Window.GetWindow(this) as MainWindow)?.OpenProjectEditorAndSelect(selectedProject.Name);
            }
        }

        private void MenuItemOpenInProjectEditor_Click(object sender, RoutedEventArgs e)
        {
            if (this.DataGridProject.SelectedItem is SummaryObject selectedProject)
            {
                if (selectedProject.Name == "Gesamt" || string.IsNullOrWhiteSpace(selectedProject.Name))
                {
                    return;
                }

                (Window.GetWindow(this) as MainWindow)?.OpenProjectEditorAndSelect(selectedProject.Name);
            }
        }

        private void DataGridDaily_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            var dep = e.OriginalSource as DependencyObject;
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

                Window parentWindow = Window.GetWindow(this);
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
