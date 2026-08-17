using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Serilog;

namespace ArbeitszeitBericht.Views
{
    public partial class SettingsView : UserControl
    {
        public event EventHandler<bool>? LogVisibilityChanged;
        public event EventHandler<string>? DatabasePathChanged;
        public event EventHandler<bool>? BreakWarningsSettingChanged;

        public SettingsView()
        {
            InitializeComponent();
            Loaded += SettingsView_Loaded;
        }

        private void SettingsView_Loaded(object sender, RoutedEventArgs e)
        {
            UpdateSettingsUI();
        }

        private bool _isUpdatingThemeUI = false;

        public void UpdateSettingsUI()
        {
            // Sync database path & status
            string dbPath = Properties.Settings.Default.FolderPath;
            TextDbPath.Text = string.IsNullOrWhiteSpace(dbPath) ? "Keine Datenbank ausgewählt" : dbPath;

            if (!string.IsNullOrWhiteSpace(dbPath) && File.Exists(dbPath))
            {
                TextDbStatus.Text = $"Verbunden: {Path.GetFileName(dbPath)}";
                EllipseStatusDot.Fill = (System.Windows.Media.Brush)FindResource("SuccessBrush");
            }
            else if (!string.IsNullOrWhiteSpace(dbPath))
            {
                TextDbStatus.Text = "Datei nicht gefunden!";
                EllipseStatusDot.Fill = (System.Windows.Media.Brush)FindResource("ErrorBrush");
            }
            else
            {
                TextDbStatus.Text = "Keine Datenbank ausgewählt";
                EllipseStatusDot.Fill = (System.Windows.Media.Brush)FindResource("WarningBrush");
            }

            // Sync theme selection ComboBox
            _isUpdatingThemeUI = true;
            try
            {
                var currentMode = App.CurrentThemeMode;
                foreach (ComboBoxItem item in ComboBoxTheme.Items)
                {
                    if (item.Tag is string tag && Enum.TryParse<AppThemeMode>(tag, true, out var mode) && mode == currentMode)
                    {
                        ComboBoxTheme.SelectedItem = item;
                        break;
                    }
                }
            }
            finally
            {
                _isUpdatingThemeUI = false;
            }

            // Sync log visibility checkbox
            CheckBoxShowLog.IsChecked = Properties.Settings.Default.IsLogVisible;

            // Sync AutoBackup
            CheckBoxAutoBackup.IsChecked = Properties.Settings.Default.AutoBackup;

            // Sync Break Warnings
            CheckBoxEnableBreakWarnings.IsChecked = Properties.Settings.Default.EnableBreakWarnings;

            // Sync TFS URL Pattern
            TextTfsUrlPattern.Text = string.IsNullOrWhiteSpace(Properties.Settings.Default.TfsUrlPattern)
                ? "https://support.ngroup.info/Root/Teams/_workitems?id={id}"
                : Properties.Settings.Default.TfsUrlPattern;

            // Sync Startup View ComboBox
            string currentStartupView = Properties.Settings.Default.StartupView ?? "Dashboard";
            foreach (ComboBoxItem item in ComboBoxStartupView.Items)
            {
                if (item.Tag is string tag && tag.Equals(currentStartupView, StringComparison.OrdinalIgnoreCase))
                {
                    ComboBoxStartupView.SelectedItem = item;
                    break;
                }
            }

            // Sync Calendar Weeks CheckBox
            CheckBoxShowCalendarWeeks.IsChecked = Properties.Settings.Default.ShowCalendarWeeks;

            // System & App Info
            try
            {
                var assembly = System.Reflection.Assembly.GetExecutingAssembly();
                var version = assembly.GetName().Version;
                TextAppVersion.Text = version != null ? $"v{version}" : "v1.0.0.0";
                var assemblyLocation = assembly.Location;
                if (!string.IsNullOrEmpty(assemblyLocation) && File.Exists(assemblyLocation))
                {
                    TextBuildDate.Text = File.GetLastWriteTime(assemblyLocation).ToString("dd.MM.yyyy HH:mm");
                }
                else
                {
                    TextBuildDate.Text = DateTime.Now.ToString("dd.MM.yyyy");
                }
                TextFramework.Text = RuntimeInformation.FrameworkDescription;
                TextOSVersion.Text = RuntimeInformation.OSDescription;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Fehler beim Laden der Systeminformationen in SettingsView.");
            }
        }

        private void ButtonSelectDb_Click(object sender, RoutedEventArgs e)
        {
            var fileDialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "SQLite Datenbank (*.db;*.sqlite;*.sqlite3)|*.db;*.sqlite;*.sqlite3|Legacy TXT (*.txt)|*.txt|Alle Dateien (*.*)|*.*",
                Title = "SQLite-Datenbank für Arbeitszeiten auswählen",
                CheckFileExists = true
            };

            if (fileDialog.ShowDialog() == true)
            {
                string path = fileDialog.FileName;
                Properties.Settings.Default.FolderPath = path;
                Properties.Settings.Default.Save();
                UpdateSettingsUI();
                DatabasePathChanged?.Invoke(this, path);
            }
        }

        private void ButtonClearDb_Click(object sender, RoutedEventArgs e)
        {
            Properties.Settings.Default.FolderPath = string.Empty;
            Properties.Settings.Default.Save();
            UpdateSettingsUI();
            DatabasePathChanged?.Invoke(this, string.Empty);
        }

        private void CheckBoxAutoBackup_Click(object sender, RoutedEventArgs e)
        {
            Properties.Settings.Default.AutoBackup = CheckBoxAutoBackup.IsChecked == true;
            Properties.Settings.Default.Save();
        }

        private void ButtonCreateBackup_Click(object sender, RoutedEventArgs e)
        {
            string dbFolder = Properties.Settings.Default.FolderPath;
            if (string.IsNullOrWhiteSpace(dbFolder))
            {
                MessageBox.Show("Bitte wählen Sie zuerst eine Datenbankdatei aus.", "Datensicherung", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string? backupPath = Services.DatabaseService.CreateBackup(dbFolder);
            if (!string.IsNullOrEmpty(backupPath))
            {
                MessageBox.Show($"Datensicherung erfolgreich erstellt unter:\n\n{backupPath}", "Datensicherung", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show("Fehler beim Erstellen der Datensicherung. Bitte prüfen Sie das Anwendungs-Log.", "Datensicherung", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CheckBoxEnableBreakWarnings_Click(object sender, RoutedEventArgs e)
        {
            bool isEnabled = CheckBoxEnableBreakWarnings.IsChecked == true;
            Properties.Settings.Default.EnableBreakWarnings = isEnabled;
            Properties.Settings.Default.Save();
            BreakWarningsSettingChanged?.Invoke(this, isEnabled);
        }

        private void TextTfsUrlPattern_LostFocus(object sender, RoutedEventArgs e)
        {
            string pattern = TextTfsUrlPattern.Text.Trim();
            if (string.IsNullOrWhiteSpace(pattern))
            {
                pattern = "https://support.ngroup.info/Root/Teams/_workitems?id={id}";
                TextTfsUrlPattern.Text = pattern;
            }
            Properties.Settings.Default.TfsUrlPattern = pattern;
            Properties.Settings.Default.Save();
        }

        private void ButtonResetTfsUrl_Click(object sender, RoutedEventArgs e)
        {
            string defaultPattern = "https://support.ngroup.info/Root/Teams/_workitems?id={id}";
            TextTfsUrlPattern.Text = defaultPattern;
            Properties.Settings.Default.TfsUrlPattern = defaultPattern;
            Properties.Settings.Default.Save();
        }

        private void ComboBoxStartupView_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingThemeUI) return;
            if (ComboBoxStartupView.SelectedItem is ComboBoxItem item && item.Tag is string tag)
            {
                Properties.Settings.Default.StartupView = tag;
                Properties.Settings.Default.Save();
            }
        }

        private void CheckBoxShowCalendarWeeks_Click(object sender, RoutedEventArgs e)
        {
            Properties.Settings.Default.ShowCalendarWeeks = CheckBoxShowCalendarWeeks.IsChecked == true;
            Properties.Settings.Default.Save();
        }

        private void ComboBoxTheme_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingThemeUI) return;

            if (ComboBoxTheme.SelectedItem is ComboBoxItem selectedItem &&
                selectedItem.Tag is string themeTag &&
                Enum.TryParse<AppThemeMode>(themeTag, true, out var mode))
            {
                App.SetThemeMode(mode);
                UpdateSettingsUI();
            }
        }

        private void CheckBoxShowLog_Click(object sender, RoutedEventArgs e)
        {
            bool isChecked = CheckBoxShowLog.IsChecked == true;
            Properties.Settings.Default.IsLogVisible = isChecked;
            Properties.Settings.Default.Save();
            LogVisibilityChanged?.Invoke(this, isChecked);
        }
    }
}
