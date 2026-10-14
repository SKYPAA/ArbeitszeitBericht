using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;
using Serilog;

namespace ArbeitszeitBericht.Views
{
    // Distinct from OverviewsControl's own (currently unraised) ProjectRenamedEventArgs:
    // this one also carries WasDeleted, since a delete needs a different tab-side reaction
    // (a warning toast) than a plain rename or merge (an informational one).
    public class ProjectMappingChangedEventArgs : EventArgs
    {
        public string OldName { get; }
        public string NewName { get; }
        public bool WasDeleted { get; }

        public ProjectMappingChangedEventArgs(string oldName, string newName, bool wasDeleted)
        {
            OldName = oldName;
            NewName = newName;
            WasDeleted = wasDeleted;
        }
    }

    public partial class ProjectManagementView : UserControl
    {
        private string _folderPath = string.Empty;
        private string? _lastLoadedPath;
        private ProjectInfo? _selectedProject;
        private CancellationTokenSource? _loadCts;
        private bool _isDataLoaded = false;

        // The full, unfiltered project list from the last load. TextBoxSearch never filters
        // this synchronously on the UI thread: typing only restarts a short debounce timer,
        // so keystrokes are never blocked by (re-)computing or re-rendering the grid. The
        // actual filtering runs on a background thread once typing pauses, with the loading
        // overlay shown for as long as a filter is pending or in flight.
        private List<ProjectInfo> _allProjects = new();
        private DispatcherTimer? _searchDebounceTimer;
        private CancellationTokenSource? _filterCts;
        private const int SearchDebounceMs = 200;

        public event EventHandler? ProjectsChanged;

        // Raised whenever a project's entries end up under a different name in the database
        // (deleted -> "Gelöscht", renamed, or merged into another project), so that any
        // currently open day-editor tabs can relabel their already-loaded rows in place
        // instead of silently going stale until the tab is closed and reopened.
        public event EventHandler<ProjectMappingChangedEventArgs>? ProjectMappingChanged;

        public bool HasChanges { get; private set; } = false;

        public ProjectManagementView() : this(Properties.Settings.Default.FolderPath)
        {
        }

        public ProjectManagementView(string folderPath)
        {
            InitializeComponent();
            // Only remember the path: the project list is loaded when the view is first shown
            // (MainWindow calls InitializeData/LoadProjects then), not at app startup for a
            // hidden view, where it competed with the first dashboard load.
            _folderPath = string.IsNullOrEmpty(folderPath) ? Properties.Settings.Default.FolderPath : folderPath;
            LoadColumnVisibilities();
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
                if (TextBlockLoadingOverlay != null) TextBlockLoadingOverlay.Text = "Projekte werden geladen...";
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

                _allProjects = manageableProjects;
                ApplyFilter(debounce: false);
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
            // Never filter synchronously here - that would re-run the predicate and force the
            // DataGrid to re-layout on every single keystroke, which is what made typing feel
            // clunky. Instead just (re)start a short debounce timer; the actual filtering
            // happens once typing pauses, see ApplyFilter/RunFilterAsync.
            ApplyFilter(debounce: true);
        }

        private void ButtonClearSearch_Click(object sender, RoutedEventArgs e)
        {
            TextBoxSearch.Clear();
            TextBoxSearch.Focus();

            // A deliberate clear click should show the full list right away rather than
            // waiting out the debounce meant for incidental typing.
            ApplyFilter(debounce: false);
        }

        private void ApplyFilter(bool debounce)
        {
            if (!debounce)
            {
                _searchDebounceTimer?.Stop();
                _ = RunFilterAsync();
                return;
            }

            // Typing itself is never touched by any of this - no overlay, no work - only once
            // typing actually pauses for SearchDebounceMs does filtering (and, if that turns
            // out to take a moment, the overlay) kick in.
            if (_searchDebounceTimer == null)
            {
                _searchDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(SearchDebounceMs) };
                _searchDebounceTimer.Tick += (s, e) =>
                {
                    _searchDebounceTimer!.Stop();
                    _ = RunFilterAsync();
                };
            }

            _searchDebounceTimer.Stop();
            _searchDebounceTimer.Start();
        }

        // How long a filter pass is allowed to run before the loading overlay appears for it.
        // Filtering the in-memory list is normally fast enough that this never fires, so the
        // overlay stays reserved for the rare case the user actually has to wait, instead of
        // flashing on and off after every pause in typing.
        private const int FilterOverlayDelayMs = 80;

        private async Task RunFilterAsync()
        {
            _filterCts?.Cancel();
            var cts = new CancellationTokenSource();
            _filterCts = cts;

            var overlayTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(FilterOverlayDelayMs) };
            overlayTimer.Tick += (s, e) =>
            {
                overlayTimer.Stop();
                if (_filterCts == cts && LoadingOverlay != null)
                {
                    if (TextBlockLoadingOverlay != null) TextBlockLoadingOverlay.Text = "Filtere...";
                    LoadingOverlay.Visibility = Visibility.Visible;
                }
            };
            overlayTimer.Start();

            try
            {
                string searchText = TextBoxSearch.Text.Trim();
                // Archived projects are only listed while "Archivierte anzeigen" is on.
                bool showArchived = CheckBoxShowArchived.IsChecked == true;
                var source = showArchived ? _allProjects : _allProjects.Where(p => !p.IsArchived).ToList();

                List<ProjectInfo> filtered = await Task.Run(() =>
                {
                    if (string.IsNullOrEmpty(searchText))
                    {
                        return source;
                    }

                    return source.Where(project =>
                    {
                        bool matchName = project.Name.Contains(searchText, StringComparison.OrdinalIgnoreCase);
                        bool matchTfsId = project.TfsId?.ToString().Contains(searchText, StringComparison.OrdinalIgnoreCase) ?? false;
                        return matchName || matchTfsId;
                    }).ToList();
                }, cts.Token);

                if (cts.Token.IsCancellationRequested) return;

                // Swapping ItemsSource always drops the DataGrid's own selection, which would
                // otherwise blank out the edit form under the user's hands while they're still
                // typing in the search box. Restore it by reference when the selected project
                // is still part of the filtered results.
                var previousSelection = _selectedProject;

                DataGridProjects.ItemsSource = filtered;

                if (previousSelection != null && filtered.Contains(previousSelection))
                {
                    DataGridProjects.SelectedItem = previousSelection;
                }
            }
            catch (OperationCanceledException)
            {
                // A newer keystroke superseded this filter pass; its own RunFilterAsync call
                // will apply the up-to-date result.
            }
            finally
            {
                overlayTimer.Stop();
                if (_filterCts == cts && LoadingOverlay != null)
                {
                    LoadingOverlay.Visibility = Visibility.Collapsed;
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
                UpdateArchiveButton();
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
            UpdateArchiveButton();
            TextBoxProjectName.Focus();
        }

        // "Archivieren" / "Wiederherstellen" for the selected project; hidden for a new project and for the
        // ones that cannot be archived (Pause, Feierabend, absence names, "Gelöscht").
        private void UpdateArchiveButton()
        {
            var project = _selectedProject;
            bool visible = project != null && (project.IsArchived || project.CanBeArchived);
            ButtonArchive.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            ButtonArchive.Content = project?.IsArchived == true ? "Wiederherstellen" : "Archivieren";
        }

        private void CheckBoxShowArchived_Click(object sender, RoutedEventArgs e)
        {
            ApplyFilter(debounce: false);
        }

        private async void ButtonArchive_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedProject != null)
            {
                await ToggleArchiveAsync(_selectedProject);
            }
        }

        private async void MenuItemToggleArchiveProject_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem && menuItem.DataContext is ProjectInfo project)
            {
                await ToggleArchiveAsync(project);
            }
        }

        // Archives a project, or restores an archived one. The project list reloads through the same
        // path as every other change (so the in-memory cache is refreshed) and ProjectsChanged lets the
        // shell refresh what depends on the project list (the autocomplete of open editor tabs).
        private async Task ToggleArchiveAsync(ProjectInfo project)
        {
            bool archive = !project.IsArchived;
            try
            {
                if (!DatabaseService.SetProjectArchived(_folderPath, project.Id, archive))
                {
                    ToastService.Warning($"Das Projekt '{project.Name}' kann nicht archiviert werden.");
                    return;
                }

                Log.Information($"Projekt '{project.Name}' (ID: {project.Id}) {(archive ? "archiviert" : "wiederhergestellt")}.");
                HasChanges = true;
                string name = project.Name;
                if (_selectedProject?.Id == project.Id)
                {
                    ClearForm();
                }
                await LoadProjectsAsync(forceReload: true);
                ToastService.Success($"Projekt '{name}' {(archive ? "archiviert" : "wiederhergestellt")}.");
                ProjectsChanged?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                CustomMessageBox.Show(Window.GetWindow(this), $"Fehler beim Archivieren des Projekts:\n{ex.Message}", "Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
            }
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
                    ProjectMappingChanged?.Invoke(this, new ProjectMappingChangedEventArgs(deletedName, "Gelöscht", wasDeleted: true));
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

                string? previousName = _selectedProject?.Name;
                bool wasMerged = false;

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
                            wasMerged = true;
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

                if (previousName != null && !previousName.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    ProjectMappingChanged?.Invoke(this, new ProjectMappingChangedEventArgs(previousName, name, wasDeleted: wasMerged));
                }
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

            return await SelectAndFocusLoadedProjectAsync(projectName);
        }

        // Forces a fresh reload from the database before selecting, so a project that was
        // just created elsewhere (e.g. by saving a day's entries) is guaranteed to be
        // present, instead of racing an in-flight or stale load.
        public async Task<bool> RefreshAndSelectProjectAsync(string projectName)
        {
            if (string.IsNullOrWhiteSpace(projectName)) return false;

            await LoadProjectsAsync(forceReload: true);

            return await SelectAndFocusLoadedProjectAsync(projectName);
        }

        private async Task<bool> SelectAndFocusLoadedProjectAsync(string projectName)
        {
            if (!string.IsNullOrEmpty(TextBoxSearch.Text))
            {
                // Clearing this no longer synchronously repopulates DataGridProjects.ItemsSource
                // (filtering is now debounced), so look the target project up directly in the
                // full list instead of whatever the grid happens to be showing right now, and
                // await an immediate (non-debounced) refresh so the grid has genuinely caught
                // up before we try to select into it.
                TextBoxSearch.Text = string.Empty;
                _searchDebounceTimer?.Stop();
                await RunFilterAsync();
            }

            var targetProject = _allProjects.FirstOrDefault(p => string.Equals(p.Name, projectName, StringComparison.OrdinalIgnoreCase));
            if (targetProject != null)
            {
                // The dashboard still lists archived projects; to select one here it has to be shown.
                if (targetProject.IsArchived && CheckBoxShowArchived.IsChecked != true)
                {
                    CheckBoxShowArchived.IsChecked = true;
                    await RunFilterAsync();
                }

                DataGridProjects.SelectedItem = targetProject;
                DataGridProjects.ScrollIntoView(targetProject);
                TextBoxProjectName.Focus();
                TextBoxProjectName.SelectAll();
                return true;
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

        // Selects the row under the cursor before its ContextMenu opens (PreviewMouseRightButtonDown
        // fires before the ContextMenu's own opening logic), so right-clicking a row that is NOT
        // already selected still shows/acts on the correct project - without this, the menu's
        // MenuItem.DataContext would still resolve to the right-clicked row's project (WPF binds
        // that from the row itself, independent of selection), but the edit form and the rest of
        // the view would still show whatever was previously selected instead of following the
        // right-click. Mirrors the same "select first" behavior DataGridProjects_MouseDoubleClick
        // already has for double-click. Wired via EventSetter on the DataGridRow style in XAML
        // rather than the DataGrid's own PreviewMouseRightButtonDown, so it only applies to actual
        // rows (a right-click on empty space below the last row never reaches a DataGridRow at all).
        private void ProjectRow_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is DataGridRow row && row.Item is ProjectInfo project)
            {
                DataGridProjects.SelectedItem = project;
            }
        }

        // "Alle Vorkommen suchen" on a project's row context menu - opens (or switches to) a
        // dedicated search tab for this project in the main window's middle tab group, listing
        // every day it was logged. See MainWindow.OpenOrSelectProjectSearchTab / ProjectSearchView.
        private void MenuItemSearchProjectOccurrences_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not MenuItem menuItem || menuItem.DataContext is not ProjectInfo project)
            {
                return;
            }

            if (Window.GetWindow(this) is MainWindow mainWindow)
            {
                mainWindow.OpenOrSelectProjectSearchTab(project.Name);
            }
        }

        // "Löschen" on a project's row context menu - reuses the exact same confirm/delete flow as
        // the form's own Delete button (ButtonDelete_Click), just resolving the target project from
        // the menu item that was clicked (its DataContext, same pattern as MenuItemCopyTfsId_Click/
        // MenuItemOpenTfsId_Click above) rather than assuming _selectedProject, since a future
        // change to how selection timing works shouldn't be able to make this delete the wrong row.
        private async void MenuItemDeleteProject_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not MenuItem menuItem || menuItem.DataContext is not ProjectInfo project)
            {
                return;
            }

            string confirmMsg = $"Möchten Sie das Projekt '{project.Name}' wirklich löschen?";
            if (project.UsageCount > 0)
            {
                confirmMsg += $"\n\nDieses Projekt wird von {project.UsageCount} Arbeitszeit-Einträgen verwendet. " +
                              "Wenn Sie fortfahren, werden alle diese Einträge dem Projekt 'Gelöscht' zugewiesen.";
            }

            var confirm = CustomMessageBox.Show(Window.GetWindow(this), confirmMsg, "Projekt löschen", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                string deletedName = project.Name;
                DatabaseService.DeleteProject(_folderPath, project.Id);
                Log.Information($"Projekt '{deletedName}' (ID: {project.Id}) erfolgreich gelöscht.");
                HasChanges = true;
                if (_selectedProject?.Id == project.Id)
                {
                    ClearForm();
                }
                await LoadProjectsAsync(forceReload: true);
                ToastService.Success($"Projekt '{deletedName}' gelöscht.");
                ProjectsChanged?.Invoke(this, EventArgs.Empty);
                ProjectMappingChanged?.Invoke(this, new ProjectMappingChangedEventArgs(deletedName, "Gelöscht", wasDeleted: true));
            }
            catch (Exception ex)
            {
                CustomMessageBox.Show(Window.GetWindow(this), $"Fehler beim Löschen des Projekts:\n{ex.Message}", "Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
