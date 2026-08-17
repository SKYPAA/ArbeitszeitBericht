using System;
using System.Linq;
using System.Windows;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;
using ArbeitszeitBericht.Helpers;
using Serilog;

namespace ArbeitszeitBericht.Views
{
    public partial class ProjectDetailWindow : Window
    {
        private readonly string _folderPath;
        private readonly string _projectName;

        public string NewProjectName { get; private set; } = string.Empty;

        public ProjectDetailWindow(string folderPath, string projectName)
        {
            this.InitializeComponent();

            this._folderPath = folderPath;
            this._projectName = projectName;

            this.Title = $"Projekt-Details: {projectName}";
            this.TextBoxProjectName.Text = projectName;
            this.TextBoxProjectName.Focus();
            this.TextBoxProjectName.SelectAll();

            this.LoadProjectData();
        }

        private void LoadProjectData()
        {
            try
            {
                var days = DatabaseService.GetProjectDays(this._folderPath, this._projectName);
                this.DataGridDays.ItemsSource = days;

                var total = days.Aggregate(TimeSpan.Zero, (sum, day) => sum + day.Duration);
                this.TextBlockTotal.Text = $"Gesamtzeit: {TimeHelper.FormatTimeSpan(total)} h";

                this.GroupBoxDetails.Header = $"Verlauf ({days.Count} Tage)";

                var tfsId = DatabaseService.GetProjectTfsId(this._folderPath, this._projectName);
                this.TextBoxTfsId.Text = tfsId?.ToString() ?? string.Empty;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Fehler beim Laden der Projektdaten:\n{ex.Message}", "Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ButtonSave_Click(object sender, RoutedEventArgs e)
        {
            string newName = this.TextBoxProjectName.Text.Trim();
            string tfsIdText = this.TextBoxTfsId.Text.Trim();

            if (string.IsNullOrWhiteSpace(newName))
            {
                MessageBox.Show(this, "Bitte geben Sie einen gültigen Projektnamen ein.", "Fehler", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            int? newTfsId = null;
            if (!string.IsNullOrEmpty(tfsIdText))
            {
                if (int.TryParse(tfsIdText, out int id))
                {
                    newTfsId = id;
                }
                else
                {
                    MessageBox.Show(this, "Bitte geben Sie eine gültige TFS-ID (Zahl) ein.", "Fehler", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }

            bool nameChanged = !string.Equals(newName, this._projectName, StringComparison.OrdinalIgnoreCase);
            var currentTfsId = DatabaseService.GetProjectTfsId(this._folderPath, this._projectName);
            bool tfsIdChanged = currentTfsId != newTfsId;

            if (!nameChanged && !tfsIdChanged)
            {
                this.Close();
                return;
            }

            if (nameChanged)
            {
                var confirmResult = MessageBox.Show(this,
                    $"Möchten Sie das Projekt wirklich umbenennen?\n" +
                    $"'{this._projectName}' -> '{newName}'\n\n" +
                    "Dies ändert den Namen in allen Arbeitszeit-Einträgen.",
                    "Projekt umbenennen/speichern",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (confirmResult != MessageBoxResult.Yes)
                {
                    return;
                }
            }

            try
            {
                if (nameChanged)
                {
                    DatabaseService.RenameProjectInAllFiles(this._folderPath, this._projectName, newName);
                    this.NewProjectName = newName;
                }
                else
                {
                    this.NewProjectName = this._projectName;
                }

                DatabaseService.UpdateProjectTfsId(this._folderPath, this.NewProjectName, newTfsId);
                this.DialogResult = true;
                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Fehler beim Speichern des Projekts:\n{ex.Message}", "Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void DataGridDays_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            var dep = e.OriginalSource as DependencyObject;
            while (dep != null && !(dep is System.Windows.Controls.DataGridRow))
            {
                dep = System.Windows.Media.VisualTreeHelper.GetParent(dep);
            }
            if (dep == null)
            {
                return;
            }

            if (this.DataGridDays.SelectedItem is SummaryObject selectedDay)
            {
                if (string.IsNullOrEmpty(selectedDay.FilePath))
                {
                    return;
                }

                // FilePath now contains the Date string (yyyyMMdd)
                DateTime date = DateTime.ParseExact(selectedDay.FilePath, "yyyyMMdd", null);

                var owner = this.Owner;
                if (owner is MainWindow mainWindow)
                {
                    Log.Information($"Datum über das Projektdetailfenster als Tab geöffnet: '{selectedDay.FilePath}'");
                    mainWindow.OpenOrSelectEditorTab(date);
                }
                else if (owner is TextEditorWindow editorWindow)
                {
                    editorWindow.LoadDate(this._folderPath, date);
                }
                else
                {
                    Log.Information($"Datum über das Projektdetailfenster geöffnet: '{selectedDay.FilePath}'");
                    var newEditor = new TextEditorWindow(this._folderPath, date);
                    newEditor.Show();
                }
                this.Close();
            }
        }
    }
}
