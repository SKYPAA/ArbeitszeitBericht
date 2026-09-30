using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Views
{
    // Hosted inside a dedicated tab in the middle tab group (between the standard nav tabs
    // and the text-editor tabs) - see MainWindow.OpenOrSelectProjectSearchTab. One instance
    // per project searched via "Alle Vorkommen suchen" on a project's row context menu in
    // Project Management. Lists every day the project was logged (via the existing, until
    // now unused, DatabaseService.GetProjectDays), most recent first, and lets the user jump
    // straight to that day's editor tab.
    public partial class ProjectSearchView : UserControl
    {
        public string ProjectName { get; }

        // Raised when the user activates a day row (double-click or Enter). MainWindow
        // subscribes to this to open/select that day's editor tab - the same "subscribe from
        // MainWindow" pattern used for TextEditorControl.Saved, rather than this view reaching
        // into MainWindow itself.
        public event EventHandler<DateTime>? DayActivated;

        public ProjectSearchView(string directoryPath, string projectName)
        {
            InitializeComponent();
            ProjectName = projectName;
            TextHeading.Text = $"Vorkommen von „{projectName}“";
            LoadResults(directoryPath, projectName);
        }

        private void LoadResults(string directoryPath, string projectName)
        {
            List<SummaryObject> days;
            try
            {
                days = DatabaseService.GetProjectDays(directoryPath, projectName);
            }
            catch (Exception ex)
            {
                Serilog.Log.Error(ex, "Fehler beim Laden der Projekt-Vorkommen für {Project}", projectName);
                days = new List<SummaryObject>();
            }

            DataGridResults.ItemsSource = days;
            TextEmptyState.Visibility = days.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            DataGridResults.Visibility = days.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            TextSubtitle.Text = days.Count switch
            {
                0 => "Keine Einträge gefunden.",
                1 => "1 Tag mit Einträgen für dieses Projekt.",
                _ => $"{days.Count} Tage mit Einträgen für dieses Projekt."
            };
        }

        private void DataGridResults_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            ActivateSelectedRow();
        }

        private void DataGridResults_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                ActivateSelectedRow();
            }
        }

        // SummaryObject.FilePath carries the day encoded as "yyyyMMdd" (see
        // DatabaseService.GetProjectDays) specifically so callers like this one don't have to
        // re-parse the localized display date in Name.
        private void ActivateSelectedRow()
        {
            if (DataGridResults.SelectedItem is SummaryObject summary &&
                !string.IsNullOrEmpty(summary.FilePath) &&
                DateTime.TryParseExact(summary.FilePath, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                DayActivated?.Invoke(this, date);
            }
        }
    }
}
