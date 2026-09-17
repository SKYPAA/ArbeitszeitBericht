using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;
using Serilog;

namespace ArbeitszeitBericht.Views
{
    public partial class ProjectManagementView : UserControl
    {
        private string _folderPath = string.Empty;
        private string? _lastLoadedPath;
        private ProjectInfo? _selectedProject;
        private CancellationTokenSource? _loadCts;
        private bool _isDataLoaded = false;

        public event EventHandler? ProjectsChanged;

        public bool HasChanges { get; private set; } = false;

        public ProjectManagementView() : this(Properties.Settings.Default.FolderPath)
        {
        }

        public ProjectManagementView(string folderPath)
        {
            InitializeComponent();
            InitializeData(folderPath);
        }

        public void InitializeData(string folderPath)
        {
            string newPath = string.IsNullOrEmpty(folderPath) ? Properties.Settings.Default.FolderPath : folderPath;
            bool pathChanged = !string.Equals(_folderPath, newPath, StringComparison.OrdinalIgnoreCase);
            _folderPath = newPath;
            LoadColumnVisibilities();
            
            // Only reload if data hasn't been loaded yet or the database path changed
            if (!_isDataLoaded || pathChanged)
            {
                _ = LoadProjectsAsync(forceReload: pathChanged);
            }
        }

        public void LoadProjects()
        {
            _ = LoadProjectsAsync(forceReload: true);
        }

        public async Task LoadProjectsAsync(bool forceReload = false)
        {
            if (string.IsNullOrEmpty(_folderPath)) return;
            if (_isDataLoaded && !forceReload && string.Equals(_lastLoadedPath, _folderPath, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _loadCts?.Cancel();
            var cts = new CancellationTokenSource();
            _loadCts = cts;

            if (LoadingOverlay != null)
            {
                LoadingOverlay.Visibility = Visibility.Visible;
            }

            try
            {
                string path = _folderPath;
                var projects = await Task.Run(() => DatabaseService.GetAllProjects(path), cts.Token);

                if (cts.Token.IsCancellationRequested) return;

                var manageableProjects = projects.Where(p => 
                    !p.Name.Equals("Pause", StringComparison.OrdinalIgnoreCase) && 
                    !p.Name.Equals("Feierabend", StringComparison.OrdinalIgnoreCase) &&
                    !p.Name.Equals("Gelöscht", StringComparison.OrdinalIgnoreCase)).ToList();

                DataGridProjects.ItemsSource = manageableProjects;
                ApplyFilter();
                _isDataLoaded = true;
                _lastLoadedPath = path;
            }
            catch (OperationCanceledException)
            {
                // Task was canceled because a newer load was triggered
            }
            catch (Exception ex)
            {
                if (!cts.Token.IsCancellationRequested)
                {
                    CustomMessageBox.Show(Window.GetWindow(this), $"Fehler beim Laden der Projekte:\n{ex.Message}", "Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            finally
            {
                if (_loadCts == cts && LoadingOverlay != null)
                {
                    LoadingOverlay.Visibility = Visibility.Collapsed;
                }
            }
        }

        private void TextBoxSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            var view = System.Windows.Data.CollectionViewSource.GetDefaultView(DataGridProjects.ItemsSource);
            if (view != null)
            {
                string searchText = TextBoxSearch.Text.Trim();
                if (string.IsNullOrEmpty(searchText))
                {
                    view.Filter = null;
                }
                else
                {
                    view.Filter = obj =>
                    {
                        if (obj is ProjectInfo project)
                        {
                            bool matchName = project.Name.Contains(searchText, StringComparison.OrdinalIgnoreCase);
                            bool matchTfsId = project.TfsId?.ToString().Contains(searchText, StringComparison.OrdinalIgnoreCase) ?? false;
                            return matchName || matchTfsId;
                        }
                        return false;
                    };
                }
            }
        }

        private void DataGridProjects_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            _selectedProject = DataGridProjects.SelectedItem as ProjectInfo;
            if (_selectedProject != null)
            {
                TextBoxProjectName.Text = _selectedProject.Name;
                TextBoxTfsId.Text = _selectedProject.TfsId?.ToString() ?? string.Empty;
                ProjectSaveBar.IsDeleteVisible = true;
                TextBlockProjectFormHeader.Text = "Projekt bearbeiten";
                IconAddProject.Visibility = Visibility.Collapsed;
                IconEditProject.Visibility = Visibility.Visible;
            }
            else
            {
                ClearForm();
            }
        }

        private void ButtonNew_Click(object sender, RoutedEventArgs e)
        {
            DataGridProjects.SelectedItem = null;
            ClearForm();
        }

        private void ClearForm()
        {
            _selectedProject = null;
            TextBoxProjectName.Text = string.Empty;
            TextBoxTfsId.Text = string.Empty;
            ProjectSaveBar.IsDeleteVisible = false;
            TextBlockProjectFormHeader.Text = "Projekt hinzufügen";
            IconAddProject.Visibility = Visibility.Visible;
            IconEditProject.Visibility = Visibility.Collapsed;
            TextBoxProjectName.Focus();
        }

        private async void ButtonDelete_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedProject == null) return;

            string confirmMsg = $"Möchten Sie das Projekt '{_selectedProject.Name}' wirklich löschen?";
            if (_selectedProject.UsageCount > 0)
            {
                confirmMsg += $"\n\nDieses Projekt wird von {_selectedProject.UsageCount} Arbeitszeit-Einträgen verwendet. " +
                              "Wenn Sie fortfahren, werden alle diese Einträge dem Projekt 'Gelöscht' zugewiesen.";
            }

            var confirm = CustomMessageBox.Show(Window.GetWindow(this), confirmMsg, "Projekt löschen", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (confirm == MessageBoxResult.Yes)
            {
                try
                {
                    string deletedName = _selectedProject.Name;
                    DatabaseService.DeleteProject(_folderPath, _selectedProject.Id);
                    Log.Information($"Projekt '{deletedName}' (ID: {_selectedProject.Id}) erfolgreich gelöscht.");
                    HasChanges = true;
                    ClearForm();
                    await LoadProjectsAsync(forceReload: true);
                    ToastService.Success($"Projekt '{deletedName}' gelöscht.");
                    ProjectsChanged?.Invoke(this, EventArgs.Empty);
                }
                catch (Exception ex)
                {
                    CustomMessageBox.Show(Window.GetWindow(this), $"Fehler beim Löschen des Projekts:\n{ex.Message}", "Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async void ButtonSave_Click(object sender, RoutedEventArgs e)
        {
            string name = TextBoxProjectName.Text.Trim();
            string tfsIdText = TextBoxTfsId.Text.Trim();

            if (string.IsNullOrWhiteSpace(name))
            {
                CustomMessageBox.Show(Window.GetWindow(this), "Bitte geben Sie einen Projekt-Namen ein.", "Eingabefehler", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (name.Equals("Pause", StringComparison.OrdinalIgnoreCase) || 
                name.Equals("Feierabend", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("Gelöscht", StringComparison.OrdinalIgnoreCase))
            {
                CustomMessageBox.Show(Window.GetWindow(this), "Die Schlüsselwörter 'Pause', 'Feierabend' und 'Gelöscht' können nicht als Projektname verwendet werden.", "Eingabefehler", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            int? tfsId = null;
            if (!string.IsNullOrEmpty(tfsIdText))
            {
                if (int.TryParse(tfsIdText, out int id))
                {
                    tfsId = id;
                }
                else
                {
                    CustomMessageBox.Show(Window.GetWindow(this), "Bitte geben Sie eine gültige TFS-ID (Zahl) ein.", "Eingabefehler", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }

            try
            {
                string path = _folderPath;
                var allProjects = await Task.Run(() => DatabaseService.GetAllProjects(path));
                var existingWithName = allProjects.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

                if (_selectedProject == null)
                {
                    if (existingWithName != null)
                    {
                        CustomMessageBox.Show(Window.GetWindow(this), $"Ein Projekt mit dem Namen '{name}' existiert bereits.", "Fehler", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    DatabaseService.AddProject(_folderPath, name, tfsId);
                    Log.Information($"Neues Projekt '{name}' hinzugefügt. TFS-ID: {tfsId}.");
                }
                else
                {
                    if (existingWithName != null && existingWithName.Id != _selectedProject.Id)
                    {
                        var mergeConfirm = CustomMessageBox.Show(Window.GetWindow(this),
                            $"Ein Projekt mit dem Namen '{name}' existiert bereits.\n\n" +
                            $"Möchten Sie das Projekt '{_selectedProject.Name}' in '{name}' zusammenführen? " +
                            $"Dadurch werden alle {_selectedProject.UsageCount} Einträge des aktuellen Projekts auf '{name}' übertragen " +
                            "und das aktuelle Projekt gelöscht.",
                            "Projekte zusammenführen",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Question);

                        if (mergeConfirm == MessageBoxResult.Yes)
                        {
                            DatabaseService.MergeProjects(_folderPath, _selectedProject.Id, existingWithName.Id, tfsId);
                            Log.Information($"Projekt '{_selectedProject.Name}' (ID: {_selectedProject.Id}) in '{name}' (ID: {existingWithName.Id}) zusammengeführt.");
                        }
                        else
                        {
                            return;
                        }
                    }
                    else
                    {
                        DatabaseService.UpdateProject(_folderPath, _selectedProject.Id, name, tfsId);
                        Log.Information($"Projekt '{_selectedProject.Name}' (ID: {_selectedProject.Id}) zu '{name}' (TFS-ID: {tfsId}) aktualisiert.");
                    }
                }

                HasChanges = true;
                ClearForm();
                await LoadProjectsAsync(forceReload: true);
                ToastService.Success($"Projekt '{name}' gespeichert.");
                ProjectsChanged?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                CustomMessageBox.Show(Window.GetWindow(this), $"Fehler beim Speichern des Projekts:\n{ex.Message}", "Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ColumnToggle_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem && menuItem.Tag is string colName)
            {
                DataGridColumn? column = colName switch
                {
                    "colTfsId" => colTfsId,
                    "colUsageCount" => colUsageCount,
                    "colTotalTime" => colTotalTime,
                    "colFirstUsed" => colFirstUsed,
                    "colLastUsed" => colLastUsed,
                    _ => null
                };

                if (column != null)
                {
                    column.Visibility = menuItem.IsChecked ? Visibility.Visible : Visibility.Collapsed;
                    SaveColumnVisibilities();
                }
            }
        }

        private void LoadColumnVisibilities()
        {
            try
            {
                var settingsStr = Properties.Settings.Default.VisibleProjectColumns;
                if (string.IsNullOrEmpty(settingsStr))
                {
                    settingsStr = "colTfsId,colUsageCount,colTotalTime";
                }

                var visibleCols = settingsStr.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);

                colTfsId.Visibility = visibleCols.Contains("colTfsId") ? Visibility.Visible : Visibility.Collapsed;
                colUsageCount.Visibility = visibleCols.Contains("colUsageCount") ? Visibility.Visible : Visibility.Collapsed;
                colTotalTime.Visibility = visibleCols.Contains("colTotalTime") ? Visibility.Visible : Visibility.Collapsed;
                colFirstUsed.Visibility = visibleCols.Contains("colFirstUsed") ? Visibility.Visible : Visibility.Collapsed;
                colLastUsed.Visibility = visibleCols.Contains("colLastUsed") ? Visibility.Visible : Visibility.Collapsed;

                if (DataGridProjects.ContextMenu != null)
                {
                    foreach (var item in DataGridProjects.ContextMenu.Items)
                    {
                        if (item is MenuItem menuItem && menuItem.Tag is string colName)
                        {
                            menuItem.IsChecked = visibleCols.Contains(colName);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"Fehler beim Laden der Spaltensichtbarkeiten: {ex.Message}");
            }
        }

        private void SaveColumnVisibilities()
        {
            try
            {
                var visibleCols = new List<string>();
                if (colTfsId.Visibility == Visibility.Visible) visibleCols.Add("colTfsId");
                if (colUsageCount.Visibility == Visibility.Visible) visibleCols.Add("colUsageCount");
                if (colTotalTime.Visibility == Visibility.Visible) visibleCols.Add("colTotalTime");
                if (colFirstUsed.Visibility == Visibility.Visible) visibleCols.Add("colFirstUsed");
                if (colLastUsed.Visibility == Visibility.Visible) visibleCols.Add("colLastUsed");

                Properties.Settings.Default.VisibleProjectColumns = string.Join(",", visibleCols);
                Properties.Settings.Default.Save();
            }
            catch (Exception ex)
            {
                Log.Warning($"Fehler beim Speichern der Spaltensichtbarkeiten: {ex.Message}");
            }
        }

        private void TfsIdLink_Click(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Documents.Hyperlink hyperlink && hyperlink.DataContext is ProjectInfo project && project.TfsId.HasValue)
            {
                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
                {
                    Helpers.TfsLinkHelper.OpenTfsUrl(project.TfsId.Value);
                }
                else
                {
                    Clipboard.SetText(project.TfsId.Value.ToString());
                    ToastService.Success($"TFS-ID {project.TfsId.Value} in Zwischenablage kopiert");
                }
                e.Handled = true;
            }
        }

        private void MenuItemCopyTfsId_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem && menuItem.DataContext is ProjectInfo project && project.TfsId.HasValue)
            {
                Clipboard.SetText(project.TfsId.Value.ToString());
                ToastService.Success($"TFS-ID {project.TfsId.Value} in Zwischenablage kopiert");
            }
        }

        private void MenuItemOpenTfsId_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem && menuItem.DataContext is ProjectInfo project && project.TfsId.HasValue)
            {
                Helpers.TfsLinkHelper.OpenTfsUrl(project.TfsId.Value);
            }
        }

        public bool SelectAndFocusProject(string projectName)
        {
            if (string.IsNullOrWhiteSpace(projectName)) return false;

            _ = SelectAndFocusProjectAsync(projectName);
            return true;
        }

        public async Task<bool> SelectAndFocusProjectAsync(string projectName)
        {
            if (string.IsNullOrWhiteSpace(projectName)) return false;

            if (!_isDataLoaded)
            {
                await LoadProjectsAsync();
            }

            if (!string.IsNullOrEmpty(TextBoxSearch.Text))
            {
                TextBoxSearch.Text = string.Empty;
            }

            if (DataGridProjects.ItemsSource is IEnumerable<ProjectInfo> projectList)
            {
                var targetProject = projectList.FirstOrDefault(p => string.Equals(p.Name, projectName, StringComparison.OrdinalIgnoreCase));
                if (targetProject != null)
                {
                    DataGridProjects.SelectedItem = targetProject;
                    DataGridProjects.ScrollIntoView(targetProject);
                    TextBoxProjectName.Focus();
                    TextBoxProjectName.SelectAll();
                    return true;
                }
            }
            return false;
        }

        private void DataGridProjects_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            var dep = e.OriginalSource as DependencyObject;
            while (dep != null && !(dep is DataGridRow))
            {
                dep = System.Windows.Media.VisualTreeHelper.GetParent(dep);
            }

            if (dep is DataGridRow row && row.Item is ProjectInfo selectedProject)
            {
                DataGridProjects.SelectedItem = selectedProject;
                TextBoxProjectName.Focus();
                TextBoxProjectName.SelectAll();
            }
        }
    }
}
