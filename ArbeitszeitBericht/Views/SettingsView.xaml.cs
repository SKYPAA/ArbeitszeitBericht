using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Input;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;
using Serilog;

namespace ArbeitszeitBericht.Views
{
    public partial class SettingsView : UserControl
    {
        public event EventHandler<bool>? LogVisibilityChanged;
        public event EventHandler<bool>? DeveloperOptionsChanged;
        public event EventHandler<string>? DatabasePathChanged;
        public event EventHandler<bool>? BreakWarningsSettingChanged;
        public event EventHandler? HeatMapConfigChanged;
        /// <summary>Leistung > "Projekt-Verteilung (Visuell)" changed (Helpers.DistributionLimit.Current is already saved).</summary>
        public event EventHandler? DistributionLimitChanged;

        private bool _isViewLoaded = false;

        public SettingsView()
        {
            InitializeComponent();
            Loaded += SettingsView_Loaded;
            Unloaded += (s, e) => Services.UpdateService.LatestChanged -= UpdateService_LatestChanged;

            // The Grabbing cursor swap on ModernHorizontalSliderStyle only lives in the
            // Thumb's ControlTemplate.Triggers (IsDragging -> CustomCursors.Grabbing), but
            // WPF keeps showing whatever cursor was resolved at the moment the Thumb captured
            // the mouse and doesn't repaint it from a template trigger while that capture is
            // active - so without this, the cursor stays "Grab" for the whole drag. The fix
            // (same pattern already used for the dynamically-built sliderHours in the heat map
            // editor below, and TargetHoursView's EqualizerSliderStyle via EventSetters) is to
            // set Mouse.OverrideCursor explicitly on drag start/end, which WPF does repaint
            // immediately. PreviewMouseUp is a safety net in case DragCompleted doesn't fire
            // (e.g. the mouse is released after leaving the thumb's hit-test bounds).
            AttachGrabbingCursor(SliderShadowLevel);
            AttachGrabbingCursor(SliderAnimationLevel);
            AttachGrabbingCursor(SliderGlassLevel);

            InitializePerformanceSliders();
        }

        // Sets each performance slider's Maximum and builds the tick-label row underneath it
        // from Helpers.PerformanceStages.Shadow/.Animation - the single source of truth for
        // how many stages each slider has (see that file's comments). Adding, removing or
        // reordering a stage there is the only change needed; this method (and the sliders'
        // XAML, which no longer hardcodes a stage count) picks it up automatically.
        private void InitializePerformanceSliders()
        {
            BuildStageLabelRow(SliderShadowLevel, GridShadowLevelLabels, PerformanceStages.Shadow);
            BuildStageLabelRow(SliderAnimationLevel, GridAnimationLevelLabels, PerformanceStages.Animation);
            BuildStageLabelRow(SliderGlassLevel, GridGlassLevelLabels, PerformanceStages.Glass);
        }

        // Configures one slider's Minimum/Maximum from the given stage list's range, and
        // (re)builds the row of short labels ("Aus", "Reduziert", "Voll", ...) underneath it -
        // one per stage, evenly spaced via UniformGrid, first label left-aligned, last one
        // right-aligned, and anything in between centered, matching the look the three fixed
        // labels previously had when there were always exactly three.
        private static void BuildStageLabelRow(Slider slider, UniformGrid labelGrid, IReadOnlyList<PerformanceStage> stages)
        {
            slider.Minimum = 0;
            slider.Maximum = PerformanceStages.MaxValue(stages);

            labelGrid.Columns = stages.Count;
            labelGrid.Children.Clear();

            for (int i = 0; i < stages.Count; i++)
            {
                var alignment = i == 0 ? HorizontalAlignment.Left
                    : i == stages.Count - 1 ? HorizontalAlignment.Right
                    : HorizontalAlignment.Center;

                var label = new TextBlock
                {
                    Text = stages[i].Label,
                    FontSize = 11,
                    HorizontalAlignment = alignment
                };
                // SetResourceReference (not a plain Resources[...] lookup) so this behaves
                // like the XAML "{DynamicResource SecondaryTextBrush}" it replaces: it keeps
                // tracking the live theme resource and repaints if the user switches themes,
                // instead of freezing whatever brush happened to be active when this label was
                // built.
                label.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
                labelGrid.Children.Add(label);
            }
        }

        private static void AttachGrabbingCursor(Slider slider)
        {
            slider.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler((s, e) =>
            {
                Mouse.OverrideCursor = CustomCursors.Grabbing;
            }));

            slider.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((s, e) =>
            {
                Mouse.OverrideCursor = null;
            }));

            slider.PreviewMouseUp += (s, e) =>
            {
                if (Mouse.OverrideCursor == CustomCursors.Grabbing)
                {
                    Mouse.OverrideCursor = null;
                }
            };
        }

        private void SettingsView_Loaded(object sender, RoutedEventArgs e)
        {
            UpdateSettingsUI();
            HookUpdateEvent();

            _isViewLoaded = true;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                var checkedTab = GetCheckedTabRadio();
                if (checkedTab != null)
                {
                    UpdateSlidingIndicator(checkedTab, animate: false);
                }
            }), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        /// <summary>Switches to the "Daten & Verknüpfungen" tab (database selection), e.g. from the "no database" banner.</summary>
        public void ShowDatabaseTab()
        {
            if (RadioTabDb != null) RadioTabDb.IsChecked = true;
        }

        /// <summary>Switches to the "Info &amp; Diagnose" tab (version, update check), e.g. from the update toast.</summary>
        public void ShowInfoTab()
        {
            if (RadioTabInfo != null) RadioTabInfo.IsChecked = true;
        }

        private RadioButton? GetCheckedTabRadio()
        {
            foreach (var radio in TabRadios)
            {
                if (radio?.IsChecked == true) return radio;
            }
            return RadioTabGeneral;
        }

        /// <summary>
        /// The tab buttons in the order of the pages in <c>TabControlSettings</c>
        /// (index i of this array selects page i).
        /// </summary>
        private RadioButton[] TabRadios => new[]
        {
            RadioTabGeneral,     // Allgemein
            RadioTabTracking,    // Zeiterfassung
            RadioTabAppearance,  // Darstellung
            RadioTabPerformance, // Leistung
            RadioTabDb,          // Daten & Verknüpfungen
            RadioTabInfo,        // Info & Diagnose
        };

        private void PanelSettingsTabs_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            var checkedRadio = GetCheckedTabRadio();
            if (checkedRadio != null)
            {
                UpdateSlidingIndicator(checkedRadio, animate: false);
            }
        }

        private void SettingsTab_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (sender is not RadioButton radio || radio.IsChecked != true) return;

            if (TabControlSettings != null)
            {
                int index = Array.IndexOf(TabRadios, radio);
                if (index >= 0) TabControlSettings.SelectedIndex = index;
            }

            // One ScrollViewer carries every page: a new page starts at the top.
            MainScroll?.ScrollToTop();

            UpdateSlidingIndicator(radio, animate: true);
        }

        private void UpdateSlidingIndicator(RadioButton? selectedRadio, bool animate = true)
        {
            if (selectedRadio == null || SlidingIndicator == null || GridSettingsTabContainer == null) return;

            GridSettingsTabContainer.UpdateLayout();

            try
            {
                GeneralTransform transform = selectedRadio.TransformToAncestor(GridSettingsTabContainer);
                Point pos = transform.Transform(new Point(0, 0));
                double width = selectedRadio.ActualWidth;
                double height = selectedRadio.ActualHeight;

                if (width <= 0 || height <= 0) return;

                // A resource reference (not a fixed brush), so a theme change recolors the pill at once.
                SlidingIndicator.SetResourceReference(Border.BorderBrushProperty, "NavIndicatorBorderBrush");

                if (animate && _isViewLoaded)
                {
                    var duration = TimeSpan.FromMilliseconds(220);
                    var easing = new CubicEase { EasingMode = EasingMode.EaseOut };

                    Helpers.IndicatorMotion.Slide(IndicatorTransform, SlidingIndicator,
                        pos.X, pos.Y, width, height, duration, easing);
                }
                else
                {
                    IndicatorTransform.BeginAnimation(TranslateTransform.XProperty, null);
                    IndicatorTransform.BeginAnimation(TranslateTransform.YProperty, null);
                    SlidingIndicator.BeginAnimation(WidthProperty, null);
                    SlidingIndicator.BeginAnimation(HeightProperty, null);

                    IndicatorTransform.X = pos.X;
                    IndicatorTransform.Y = pos.Y;
                    SlidingIndicator.Width = width;
                    SlidingIndicator.Height = height;
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"Fehler beim Animieren des Einstellungs-Tab-Indikators: {ex.Message}");
            }
        }

        private bool _isUpdatingSettingsUI = false;

        public void UpdateSettingsUI()
        {
            // Sync database path & status
            string dbPath = Properties.Settings.Default.FolderPath;
            TextDbPath.Text = string.IsNullOrWhiteSpace(dbPath) ? "Keine Datenbank ausgewählt" : dbPath;

            if (!string.IsNullOrWhiteSpace(dbPath) && File.Exists(dbPath))
            {
                TextDbStatus.Text = $"Verbunden: {Path.GetFileName(dbPath)}";
                EllipseStatusDot.Fill = (Brush)FindResource("SuccessBrush");
            }
            else if (!string.IsNullOrWhiteSpace(dbPath))
            {
                TextDbStatus.Text = "Datei nicht gefunden!";
                EllipseStatusDot.Fill = (Brush)FindResource("ErrorBrush");
            }
            else
            {
                TextDbStatus.Text = "Keine Datenbank ausgewählt";
                EllipseStatusDot.Fill = (Brush)FindResource("WarningBrush");
            }

            // Sync UI controls with settings without triggering change events
            _isUpdatingSettingsUI = true;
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

                SelectComboItemByTag(ComboBoxMaterial, App.CurrentMaterialMode.ToString());
                SelectComboItemByTag(ComboBoxBackdrop, App.CurrentBackdropKind.ToString());
                SelectComboItemByTag(ComboBoxLayout, App.CurrentLayoutMode.ToString());
                UpdateMaterialControls();

                // Sync log visibility checkbox
                CheckBoxShowLog.IsChecked = Properties.Settings.Default.IsLogVisible;
                CheckBoxDeveloperOptions.IsChecked = Properties.Settings.Default.DeveloperOptions;

                // Sync AutoBackup
                CheckBoxAutoBackup.IsChecked = Properties.Settings.Default.AutoBackup;

                // Sync Break Warnings
                CheckBoxEnableBreakWarnings.IsChecked = Properties.Settings.Default.EnableBreakWarnings;
                RefreshPlausibilitySettingsUI();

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
                SelectComboItemByTag(ComboBoxPeriodSelection, App.PeriodSelectionMode.ToString());

                // Sync Performance settings (independent - read from App's live state, which
                // is what actually drives the app, rather than Settings.Default directly, so
                // the UI reflects reality even if the two were ever to disagree). The sliders'
                // ValueChanged also fires from this assignment, but it's guarded by
                // _isUpdatingSettingsUI below, same as every other control here.
                SliderShadowLevel.Value = App.ShadowLevel;
                CheckBoxEnableTimelineGradient.IsChecked = App.TimelineGradientEnabled;
                SliderAnimationLevel.Value = App.AnimationLevel;
                SliderGlassLevel.Value = App.GlassLevel;
                CheckBoxEnableActivityTimeline.IsChecked = App.ActivityTimelineEnabled;
                CheckBoxEnableActivitySuggestions.IsChecked = App.ActivitySuggestionsEnabled;
                CheckBoxEnableActivitySuggestions.IsEnabled = App.ActivityTimelineEnabled;
                UpdateDistributionLimitUI();

                // Sync Backup Retention ComboBox
                int retention = Properties.Settings.Default.BackupRetentionDays;
                foreach (ComboBoxItem item in ComboBoxBackupRetention.Items)
                {
                    if (item.Tag is string tag && int.TryParse(tag, out var r) && r == retention)
                    {
                        ComboBoxBackupRetention.SelectedItem = item;
                        break;
                    }
                }

                // Autostart: the registry decides (Task-Manager / Windows Settings can change it too)
                RefreshLaunchAtStartupCheckBox();

                // Live tracker at the screen edge
                CheckBoxEdgeTracker.IsChecked = App.EdgeTrackerEnabled;
                SelectComboItemByTag(ComboBoxEdgeTrackerStyle, App.EdgeTrackerStyle.ToString());

                // Sync Time Rounding ComboBox
                int rounding = Properties.Settings.Default.TimeRoundingMinutes;
                foreach (ComboBoxItem item in ComboBoxTimeRounding.Items)
                {
                    if (item.Tag is string tag && int.TryParse(tag, out var r) && r == rounding)
                    {
                        ComboBoxTimeRounding.SelectedItem = item;
                        break;
                    }
                }

                // Sync "Jetzt" rounding
                string nowMode = Helpers.TimeRounding.ParseMode(Properties.Settings.Default.NowRoundingMode).ToString();
                foreach (ComboBoxItem item in ComboBoxNowRoundingMode.Items)
                {
                    if (item.Tag is string tag && tag == nowMode)
                    {
                        ComboBoxNowRoundingMode.SelectedItem = item;
                        break;
                    }
                }
                int nowMinutes = Properties.Settings.Default.NowRoundingMinutes;
                ComboBoxNowRoundingMinutes.SelectedItem = ComboBoxNowRoundingMinutes.Items.Cast<ComboBoxItem>()
                    .FirstOrDefault(i => i.Tag is string tag && int.TryParse(tag, out var m) && m == nowMinutes)
                    ?? ComboBoxNowRoundingMinutes.Items[0];
                ComboBoxNowRoundingMinutes.IsEnabled = nowMode != nameof(Helpers.RoundingMode.None);

                // Sync Default Project Mode & Custom Name
                string projMode = Properties.Settings.Default.DefaultProjectMode ?? "None";
                foreach (ComboBoxItem item in ComboBoxDefaultProjectMode.Items)
                {
                    if (item.Tag is string tag && tag.Equals(projMode, StringComparison.OrdinalIgnoreCase))
                    {
                        ComboBoxDefaultProjectMode.SelectedItem = item;
                        break;
                    }
                }
                TextCustomProject.Text = Properties.Settings.Default.DefaultCustomProject ?? "Allgemein";
                TextCustomProject.Visibility = string.Equals(projMode, "Custom", StringComparison.OrdinalIgnoreCase) ? Visibility.Visible : Visibility.Collapsed;

                // Sync Default Timeframe ComboBox
                string timeframe = Properties.Settings.Default.DefaultTimeframePreset ?? "Tag";
                foreach (ComboBoxItem item in ComboBoxDefaultTimeframe.Items)
                {
                    if (item.Tag is string tag && tag.Equals(timeframe, StringComparison.OrdinalIgnoreCase))
                    {
                        ComboBoxDefaultTimeframe.SelectedItem = item;
                        break;
                    }
                }

                // Sync Heatmap Gradient & Thresholds (rebuilt only if the stops or the theme
                // resources changed since the last build - not on every visit of the view)
                UpdateHeatMapEditorUI(force: false);
            }
            finally
            {
                _isUpdatingSettingsUI = false;
            }

            // Sync Overtime Warning Threshold Controls
            CheckBoxEnableOvertimeWarning.IsChecked = Properties.Settings.Default.EnableOvertimeWarning;
            TextOvertimeWarningHours.Text = Properties.Settings.Default.OvertimeWarningHours.ToString("0");
            TextOvertimeWarningHours.IsEnabled = CheckBoxEnableOvertimeWarning.IsChecked == true;

            // System & App Info (computed once per run - it cannot change while the app runs)
            var info = SystemInfo.Value;
            TextAppVersion.Text = info.Version;
            TextBuildDate.Text = info.BuildDate;
            TextFramework.Text = info.Framework;
            TextOSVersion.Text = info.OS;

            CheckBoxCheckUpdatesOnStartup.IsChecked = Properties.Settings.Default.CheckForUpdatesOnStartup;
            RefreshUpdateUI();
        }

        #region Update check (Info & Diagnose > Version)

        private bool _updateBusy;
        private string? _updateMessage;
        private bool _updateMessageIsError;

        private void HookUpdateEvent()
        {
            // -= first: Loaded fires again whenever the view is re-attached, and a double += would refresh twice.
            Services.UpdateService.LatestChanged -= UpdateService_LatestChanged;
            Services.UpdateService.LatestChanged += UpdateService_LatestChanged;
        }

        // The startup check ends on a background thread, possibly while this view is already shown.
        private void UpdateService_LatestChanged()
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!_updateBusy) RefreshUpdateUI();
            }));
        }

        private void SetUpdateMessage(string? message, bool isError = false)
        {
            _updateMessage = message;
            _updateMessageIsError = isError;
            RefreshUpdateUI();
        }

        /// <summary>
        /// Shows the state in the version box: the button checks for an update ("Nach Updates suchen") until one is
        /// known, then it becomes the primary "Auf vX aktualisieren" button.
        /// </summary>
        private void RefreshUpdateUI()
        {
            if (ButtonCheckUpdate == null) return;

            var latest = Services.UpdateService.Latest;
            string? message = _updateMessage;
            bool error = _updateMessageIsError;

            ButtonCheckUpdate.IsEnabled = ButtonUpdateMenu.IsEnabled = !_updateBusy;
            if (_updateBusy)
            {
                // keep the current look while working
            }
            else if (latest != null)
            {
                ButtonCheckUpdate.Content = CanInstallHere(latest)
                    ? $"Auf {latest.DisplayVersion} aktualisieren"
                    : $"Release {latest.DisplayVersion} öffnen";
                ApplyUpdateSplitLook(primary: true);
                message ??= $"Neue Version {latest.DisplayVersion} verfügbar";
            }
            else
            {
                ButtonCheckUpdate.Content = "Nach Updates suchen";
                ApplyUpdateSplitLook(primary: false);
            }

            TextUpdateStatus.Text = message ?? string.Empty;
            TextUpdateStatus.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
            TextUpdateStatus.SetResourceReference(TextBlock.ForegroundProperty,
                error ? "ErrorBrush" : latest != null && !_updateBusy ? "SuccessBrush" : "SecondaryTextBrush");

            RefreshReleaseNotesUI(latest);
        }

        private string? _shownLatestNotes;
        private string? _shownCurrentNotes;
        private bool _currentNotesRead;

        /// <summary>
        /// The "Versionshinweise" card: the notes of the newer version the update check found, and the notes of the
        /// running version (embedded at build time, read once). The panels are only rebuilt when their text changed -
        /// this runs for every progress message of an update too.
        /// </summary>
        private void RefreshReleaseNotesUI(Services.UpdateInfo? latest)
        {
            if (CardReleaseNotes == null) return;

            if (!_currentNotesRead)
            {
                _currentNotesRead = true;
                _shownCurrentNotes = null;
                string? embedded = Helpers.ReleaseNotesText.ReadEmbedded();
                if (CurrentNotesBody.SetNotes(embedded)) _shownCurrentNotes = embedded;
                TextCurrentNotesTitle.Text = $"Neu in dieser Version (v{Services.UpdateService.CurrentVersion})";
            }
            PanelCurrentNotes.Visibility = _shownCurrentNotes != null ? Visibility.Visible : Visibility.Collapsed;

            string? latestNotes = latest?.Notes;
            if (!string.Equals(latestNotes, _shownLatestNotes, StringComparison.Ordinal))
            {
                bool any = LatestNotesBody.SetNotes(latestNotes);
                _shownLatestNotes = any ? latestNotes : null;
            }
            PanelLatestNotes.Visibility = _shownLatestNotes != null ? Visibility.Visible : Visibility.Collapsed;
            if (latest != null) TextLatestNotesTitle.Text = $"Neu in {latest.DisplayVersion} (Update verfügbar)";

            CardReleaseNotes.Visibility = _shownCurrentNotes != null || _shownLatestNotes != null ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>
        /// The split button's face: the secondary look ("Nach Updates suchen") or, while an update is known, the primary
        /// look of PrimaryButton (accent tint, accent border and text). Everything by resource reference, so it follows
        /// the theme.
        /// </summary>
        private void ApplyUpdateSplitLook(bool primary)
        {
            UpdateSplitHost.SetResourceReference(Border.BackgroundProperty, primary ? "GlassSurfaceBrush" : "ButtonFaceBrush");
            UpdateSplitHost.SetResourceReference(Border.BorderBrushProperty, primary ? "PrimaryButtonBorderBrush" : "GlassRimBrush");
            UpdateSplitDivider.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, primary ? "PrimaryButtonBorderBrush" : "BorderBrush");
            UpdateSplitTint.Visibility = UpdateSplitSheen.Visibility = primary ? Visibility.Visible : Visibility.Collapsed;
            foreach (var segment in new[] { ButtonCheckUpdate, ButtonUpdateMenu })
            {
                segment.SetResourceReference(Control.ForegroundProperty, primary ? "PrimaryButtonForegroundBrush" : "TextBrush");
                segment.SetResourceReference(FrameworkElement.TagProperty, primary ? "PrimaryButtonTintHoverBrush" : "ControlHoverBrush");
            }
            ButtonCheckUpdate.FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal;
        }

        private static string AppDirectory => Path.GetDirectoryName(Services.StartupRegistrationService.GetCurrentExecutablePath() ?? string.Empty) ?? string.Empty;

        // Installing needs a zip in the release and an app folder that is not a build output / read-only.
        private static bool CanInstallHere(Services.UpdateInfo update) =>
            update.AssetUrl != null && AppDirectory.Length > 0 && Services.UpdateService.CanSelfUpdate(AppDirectory, out _);

        private async void ButtonCheckUpdate_Click(object sender, RoutedEventArgs e)
        {
            if (_updateBusy) return;
            try
            {
                var latest = Services.UpdateService.Latest;
                if (latest == null)
                {
                    await RunUpdateCheckAsync();
                }
                else
                {
                    await RunUpdateInstallAsync(latest);
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Update fehlgeschlagen");
                _updateBusy = false;
                SetUpdateMessage("Das Update ist fehlgeschlagen: " + ex.Message, isError: true);
            }
        }

        private async Task RunUpdateCheckAsync()
        {
            _updateBusy = true;
            SetUpdateMessage("Suche nach Updates …");
            var result = await Services.UpdateService.Default.CheckAsync();
            _updateBusy = false;

            switch (result.Status)
            {
                case Services.UpdateCheckStatus.UpdateAvailable:
                    SetUpdateMessage(null);
                    break;
                case Services.UpdateCheckStatus.UpToDate:
                    SetUpdateMessage("Die App ist auf dem neuesten Stand.");
                    break;
                case Services.UpdateCheckStatus.NoRelease:
                    SetUpdateMessage(result.Message);
                    break;
                default:
                    SetUpdateMessage(result.Message, isError: true);
                    break;
            }
        }

        private async Task RunUpdateInstallAsync(Services.UpdateInfo latest)
        {
            if (!CanInstallHere(latest))
            {
                // No zip in the release, or a build started from Visual Studio: the release page is all we can offer.
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(latest.PageUrl) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Release-Seite konnte nicht geöffnet werden");
                    Services.ToastService.Error("Die Release-Seite konnte nicht geöffnet werden.");
                }
                return;
            }

            var answer = CustomMessageBox.Show(
                $"Version {latest.DisplayVersion} installieren?" + Environment.NewLine + Environment.NewLine
                + "Die App wird dafür beendet und danach automatisch neu gestartet. Ungespeicherte Einträge im Editor werden vorher abgefragt.",
                "Update installieren", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;

            await InstallReleaseAsync(latest);
        }

        /// <summary>Downloads <paramref name="target"/> and hands it to the install script (the app closes and restarts).</summary>
        private async Task InstallReleaseAsync(Services.UpdateInfo target)
        {
            string exeName = Path.GetFileName(Services.StartupRegistrationService.GetCurrentExecutablePath() ?? "ArbeitszeitBericht.exe");
            Services.StagedUpdate staged;
            _updateBusy = true;
            try
            {
                SetUpdateMessage("Lade herunter … 0 %");
                var progress = new Progress<double>(p => SetUpdateMessage($"Lade herunter … {(int)Math.Round(p * 100)} %"));
                staged = await Services.UpdateService.Default.DownloadAndStageAsync(target, exeName, progress, CancellationToken.None);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Version {Version} konnte nicht heruntergeladen werden", target.DisplayVersion);
                _updateBusy = false;
                SetUpdateMessage("Die Version konnte nicht heruntergeladen werden: " + ex.Message, isError: true);
                return;
            }

            SetUpdateMessage("Installiere …");
            if (!App.InstallUpdateAndExit(staged))
            {
                // The user cancelled closing the app (unsaved editor changes) or the script could not be prepared.
                Services.UpdateService.DiscardStaged(staged.Directory);
                _updateBusy = false;
                SetUpdateMessage("Installation abgebrochen.");
            }
        }

        private DateTime _updateMenuClosedAt = DateTime.MinValue;

        // The arrow opens the menu below the whole split button. A click on the arrow while the menu is open first
        // closes it (the click outside) and would then reopen it: the closing time tells the two apart.
        private void ButtonUpdateMenu_Click(object sender, RoutedEventArgs e)
        {
            if ((DateTime.UtcNow - _updateMenuClosedAt).TotalMilliseconds < 300) return;

            MenuUpdateOptions.PlacementTarget = UpdateSplitHost;
            MenuUpdateOptions.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            MenuUpdateOptions.Closed -= MenuUpdateOptions_Closed;
            MenuUpdateOptions.Closed += MenuUpdateOptions_Closed;
            MenuUpdateOptions.IsOpen = true;
        }

        private void MenuUpdateOptions_Closed(object sender, RoutedEventArgs e) => _updateMenuClosedAt = DateTime.UtcNow;

        private async void MenuItemOtherVersion_Click(object sender, RoutedEventArgs e)
        {
            if (_updateBusy) return;
            try
            {
                await RunInstallOtherVersionAsync();
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Installation einer anderen Version fehlgeschlagen");
                _updateBusy = false;
                SetUpdateMessage("Die Installation einer anderen Version ist fehlgeschlagen: " + ex.Message, isError: true);
            }
        }

        // Lists the releases that have an installable zip (newer and older ones), shows the notes of the selected one,
        // lets the user pick one and installs it like an update.
        private async Task RunInstallOtherVersionAsync()
        {
            // A copy that cannot replace itself (build folder, read-only folder) still opens the picker, so the versions
            // and their notes can be looked at; the dialog shows the reason and keeps "Installieren" disabled.
            string? blockedReason = null;
            string reason = "Die Programmdatei wurde nicht gefunden.";
            if (AppDirectory.Length == 0 || !Services.UpdateService.CanSelfUpdate(AppDirectory, out reason))
            {
                blockedReason = reason;
            }

            _updateBusy = true;
            SetUpdateMessage("Suche verfügbare Versionen …");
            var (releases, error) = await Services.UpdateService.Default.GetInstallableReleasesAsync();
            _updateBusy = false;

            if (error != null)
            {
                SetUpdateMessage(error, isError: true);
                return;
            }
            if (releases.Count == 0)
            {
                SetUpdateMessage("Es gibt keine andere Version mit Installationspaket.");
                return;
            }

            SetUpdateMessage(null);
            var chosen = VersionPickerDialog.Pick(Window.GetWindow(this), releases, Services.UpdateService.CurrentVersion, blockedReason);
            if (chosen != null && blockedReason == null)
            {
                await InstallReleaseAsync(chosen);
            }
        }

        private void CheckBoxCheckUpdatesOnStartup_Click(object sender, RoutedEventArgs e)
        {
            if (_isUpdatingSettingsUI) return;
            Properties.Settings.Default.CheckForUpdatesOnStartup = CheckBoxCheckUpdatesOnStartup.IsChecked == true;
            Properties.Settings.Default.Save();
        }

        #endregion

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
            bool isAuto = CheckBoxAutoBackup.IsChecked == true;
            Properties.Settings.Default.AutoBackup = isAuto;
            Properties.Settings.Default.Save();
            Log.Information("Automatisches Backup {Status}.", isAuto ? "aktiviert" : "deaktiviert");
        }

        private void ButtonCreateBackup_Click(object sender, RoutedEventArgs e)
        {
            string dbFolder = Properties.Settings.Default.FolderPath;
            if (string.IsNullOrWhiteSpace(dbFolder))
            {
                CustomMessageBox.Show("Bitte wählen Sie zuerst eine Datenbankdatei aus.", "Datensicherung", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string? backupPath = Services.DatabaseService.CreateBackup(dbFolder);
            if (!string.IsNullOrEmpty(backupPath))
            {
                Services.ToastService.Success($"Datensicherung erfolgreich erstellt:\n{Path.GetFileName(backupPath)}");
            }
            else
            {
                CustomMessageBox.Show("Fehler beim Erstellen der Datensicherung. Bitte prüfen Sie das Anwendungs-Log.", "Datensicherung", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ButtonRestoreBackup_Click(object sender, RoutedEventArgs e)
        {
            string dbFolder = Properties.Settings.Default.FolderPath;
            if (string.IsNullOrWhiteSpace(dbFolder))
            {
                CustomMessageBox.Show("Bitte wählen Sie zuerst eine Datenbankdatei aus.", "Backup wiederherstellen", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string initialDir = Directory.Exists(dbFolder)
                ? Path.Combine(dbFolder, "Backups")
                : (File.Exists(dbFolder) ? Path.Combine(Path.GetDirectoryName(dbFolder)!, "Backups") : dbFolder);

            if (!Directory.Exists(initialDir) && File.Exists(dbFolder))
            {
                initialDir = Path.GetDirectoryName(dbFolder)!;
            }

            var fileDialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Backup-Dateien (*.db.bak;*.db)|*.db.bak;*.db|Alle Dateien (*.*)|*.*",
                Title = "Backup-Datei zur Wiederherstellung auswählen",
                CheckFileExists = true
            };

            if (Directory.Exists(initialDir))
            {
                fileDialog.InitialDirectory = initialDir;
            }

            if (fileDialog.ShowDialog() == true)
            {
                string selectedBackup = fileDialog.FileName;

                var confirm = CustomMessageBox.Show(
                    $"Möchten Sie das ausgewählte Backup wirklich wiederherstellen?\n\nDatei: {Path.GetFileName(selectedBackup)}\n\n(Ein Sicherheits-Backup Ihres aktuellen Standes wird vorab automatisch erstellt.)",
                    "Backup wiederherstellen",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (confirm == MessageBoxResult.Yes)
                {
                    var result = Services.DatabaseService.RestoreBackup(dbFolder, selectedBackup);
                    if (result.Success)
                    {
                        Services.ToastService.Success("Backup wurde erfolgreich wiederhergestellt.");
                        UpdateSettingsUI();
                        DatabasePathChanged?.Invoke(this, dbFolder);
                    }
                    else
                    {
                        CustomMessageBox.Show(result.Message, "Backup wiederherstellen", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }

        private void CheckBoxEnableBreakWarnings_Click(object sender, RoutedEventArgs e)
        {
            bool isEnabled = CheckBoxEnableBreakWarnings.IsChecked == true;
            Properties.Settings.Default.EnableBreakWarnings = isEnabled;
            Properties.Settings.Default.Save();
            BreakWarningsSettingChanged?.Invoke(this, isEnabled);
        }

        // ---- Datenprüfung: the limit of the rule "Sehr langer Block" (the view re-reads it each time it is shown).
        // Which rules are shown is the view's own rule filter, not a setting here.

        private void RefreshPlausibilitySettingsUI()
        {
            var options = Services.PlausibilityService.OptionsFromSettings();
            TextPlausibilityLongBlockHours.Text = options.LongBlockHours.ToString("0.##", System.Globalization.CultureInfo.CurrentCulture);
        }

        private void TextPlausibilityLongBlockHours_LostFocus(object sender, RoutedEventArgs e)
        {
            string text = TextPlausibilityLongBlockHours.Text.Trim();
            if (!double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.CurrentCulture, out double hours)
                && !double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out hours))
            {
                hours = Helpers.PlausibilityOptions.DefaultLongBlockHours;
            }

            hours = Math.Clamp(hours, 0.5, 24.0);
            TextPlausibilityLongBlockHours.Text = hours.ToString("0.##", System.Globalization.CultureInfo.CurrentCulture);
            Properties.Settings.Default.PlausibilityLongBlockHours = hours;
            Properties.Settings.Default.Save();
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
            if (_isUpdatingSettingsUI) return;
            if (ComboBoxStartupView.SelectedItem is ComboBoxItem item && item.Tag is string tag)
            {
                Properties.Settings.Default.StartupView = tag;
                Properties.Settings.Default.Save();
            }
        }

        private void ComboBoxEdgeTrackerStyle_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingSettingsUI || !IsLoaded) return;
            if (ComboBoxEdgeTrackerStyle.SelectedItem is ComboBoxItem { Tag: string tag })
            {
                App.SetEdgeTrackerStyle(Helpers.TrackerTimeline.ParseStyle(tag));
            }
        }

        private void CheckBoxEdgeTracker_Click(object sender, RoutedEventArgs e)
        {
            if (_isUpdatingSettingsUI) return;
            App.SetEdgeTrackerEnabled(CheckBoxEdgeTracker.IsChecked == true);
        }

        private void ComboBoxPeriodSelection_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingSettingsUI || !IsLoaded) return;
            if (ComboBoxPeriodSelection.SelectedItem is ComboBoxItem { Tag: string tag })
            {
                App.SetPeriodSelectionMode(Helpers.PeriodSelection.ParseMode(tag));
            }
        }

        private void CheckBoxShowCalendarWeeks_Click(object sender, RoutedEventArgs e)
        {
            Properties.Settings.Default.ShowCalendarWeeks = CheckBoxShowCalendarWeeks.IsChecked == true;
            Properties.Settings.Default.Save();
        }

        // Performance mode handlers. Each goes through its own App.Set* call (mirroring how
        // the theme picker calls App.SetThemeMode), which persists just that one setting and
        // re-applies live everywhere in the app (no restart) - independent settings, not a
        // shared master flag (see PERFORMANCE_SETTINGS_PLAN.md). The sliders snap to whole
        // steps (IsSnapToTickEnabled+TickFrequency=1 in XAML), so the double Value always
        // lands on 0/1/2 - rounding here is just defensive.
        private void SliderShadowLevel_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            // Guards against both the normal "syncing the UI from settings" case (same as
            // every other control here) AND a WPF Slider's ValueChanged firing once during
            // initial template application, before UpdateSettingsUI() has run for the first
            // time - IsLoaded is false in that narrow window, so this never persists a
            // premature 0 on a fresh view.
            if (_isUpdatingSettingsUI || !IsLoaded) return;
            // The slider snaps to 0.5 steps, so two steps round to the same level: only a real
            // change is saved and announced to every open view.
            int level = (int)Math.Round(e.NewValue);
            if (level == App.ShadowLevel) return;
            App.SetShadowLevel(level);
        }

        private void CheckBoxEnableTimelineGradient_Click(object sender, RoutedEventArgs e)
        {
            if (_isUpdatingSettingsUI) return;
            App.SetTimelineGradientEnabled(CheckBoxEnableTimelineGradient.IsChecked == true);
        }

        private void CheckBoxEnableActivityTimeline_Click(object sender, RoutedEventArgs e)
        {
            if (_isUpdatingSettingsUI) return;
            App.SetActivityTimelineEnabled(CheckBoxEnableActivityTimeline.IsChecked == true);
            // The suggestions need the recorded counts: only selectable while the timeline is on.
            CheckBoxEnableActivitySuggestions.IsEnabled = CheckBoxEnableActivityTimeline.IsChecked == true;
        }

        private void CheckBoxEnableActivitySuggestions_Click(object sender, RoutedEventArgs e)
        {
            if (_isUpdatingSettingsUI) return;
            App.SetActivitySuggestionsEnabled(CheckBoxEnableActivitySuggestions.IsChecked == true);
        }

        private void SliderAnimationLevel_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isUpdatingSettingsUI || !IsLoaded) return;
            int level = (int)Math.Round(e.NewValue);
            if (level == App.AnimationLevel) return;
            App.SetAnimationLevel(level);
        }

        private void SliderGlassLevel_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isUpdatingSettingsUI || !IsLoaded) return;
            int level = (int)Math.Round(e.NewValue);
            if (level == App.GlassLevel) return;
            App.SetGlassLevel(level);
        }

        private void ButtonGlassLevelHelp_Click(object sender, RoutedEventArgs e)
        {
            PerformanceInfoDialog.ShowForGlassLevel(Window.GetWindow(this));
        }

        // Opens the "what does this stage do" popup for the Schatteneffekte /
        // Animationen sliders - see PerformanceInfoDialog, which owns the actual
        // per-stage wording so it stays in one place for both help buttons.
        private void ButtonShadowLevelHelp_Click(object sender, RoutedEventArgs e)
        {
            PerformanceInfoDialog.ShowForShadowLevel(Window.GetWindow(this));
        }

        private void ButtonAnimationLevelHelp_Click(object sender, RoutedEventArgs e)
        {
            PerformanceInfoDialog.ShowForAnimationLevel(Window.GetWindow(this));
        }

        private void ComboBoxTheme_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingSettingsUI) return;

            if (ComboBoxTheme.SelectedItem is ComboBoxItem selectedItem &&
                selectedItem.Tag is string themeTag &&
                Enum.TryParse<AppThemeMode>(themeTag, true, out var mode))
            {
                App.SetThemeMode(mode);
                UpdateSettingsUI();
            }
        }

        private static void SelectComboItemByTag(ComboBox comboBox, string tag)
        {
            foreach (ComboBoxItem item in comboBox.Items)
            {
                if (item.Tag is string t && string.Equals(t, tag, StringComparison.OrdinalIgnoreCase))
                {
                    comboBox.SelectedItem = item;
                    return;
                }
            }
        }

        // Explains why Liquid Glass may not be visible even though it is selected (the saved
        // choice is kept either way; see App.IsGlassActive), and hides the backdrop-type
        // picker while Solid is active since it has no effect there.
        private void UpdateMaterialControls()
        {
            bool glassSelected = App.CurrentMaterialMode == AppMaterialMode.Glass;
            ComboBoxBackdrop.IsEnabled = glassSelected;

            // The "Glas-Effekte" slider (Leistung tab) only does something with Liquid Glass.
            PanelGlassLevel.IsEnabled = glassSelected;
            PanelGlassLevel.Opacity = glassSelected ? 1.0 : 0.5;
            string glassLevelText = "Live-Weichzeichnung hinter Leisten und Benachrichtigungen, auf der Stufe \"Voll\" zusätzlich Lichtbrechung an den Auswahl-Markierungen.";
            if (!glassSelected)
            {
                glassLevelText += " Nur mit dem Material Liquid Glass wirksam (Einstellungen > Darstellung).";
            }
            else if (!Effects.LiquidGlassEffect.IsSupported)
            {
                glassLevelText += " Die Lichtbrechung ist auf diesem Rechner nicht verfügbar (sie braucht Grafikbeschleunigung, z. B. nicht bei Remotedesktop).";
            }
            TextGlassLevelDescription.Text = glassLevelText;
            PanelGlassOpacity.Visibility = glassSelected ? Visibility.Visible : Visibility.Collapsed;

            // The slider shows the opacity that is actually used, and its range starts at the
            // active theme's contrast-guard minimum. That way the thumb position always equals
            // the percentage shown, and there is no dead zone at the left end where moving the
            // thumb would change nothing (a stored value below the minimum is raised to it).
            // The stored setting is the effective value minus the light-theme boost.
            SliderGlassOpacity.Minimum = Helpers.GlassResourceBuilder.MinimumOpacity;
            SliderGlassOpacity.Maximum = Helpers.GlassResourceBuilder.MaxOpacity;
            SliderGlassOpacity.Value = Helpers.GlassResourceBuilder.Resolve(App.GlassTintOpacity, App.IsDarkMode);
            UpdateGlassOpacityLabels();

            string? hint = null;
            if (App.CurrentMaterialMode == AppMaterialMode.Glass)
            {
                if (!Services.WindowBackdropService.IsBackdropSupported)
                {
                    hint = "Liquid Glass benötigt Windows 11 (Version 22H2 oder neuer). Es wird weiterhin das Solid-Material verwendet.";
                }
                else if (SystemParameters.HighContrast)
                {
                    hint = "Bei aktivem Kontrastdesign verwendet die Anwendung das Solid-Material.";
                }
                else if (!Services.WindowBackdropService.AreTransparencyEffectsEnabled())
                {
                    hint = "Windows hat die Transparenzeffekte deaktiviert (Einstellungen > Personalisierung > Farben). Es wird so lange das Solid-Material verwendet.";
                }
            }

            TextMaterialHint.Text = hint ?? string.Empty;
            TextMaterialHint.Visibility = hint == null ? Visibility.Collapsed : Visibility.Visible;
        }

        private System.Windows.Threading.DispatcherTimer? _glassOpacityTimer;

        private void UpdateGlassOpacityLabels()
        {
            double minimum = Helpers.GlassResourceBuilder.MinimumOpacity;

            TextGlassOpacityValue.Text = $"{Math.Round(SliderGlassOpacity.Value * 100):0} %";
            TextGlassOpacityHint.Text = $"Niedriger = mehr Desktop scheint durch. Der Regler beginnt bei {Math.Round(minimum * 100):0} %: darunter wäre Text bei diesem Farbschema auf hellem Hintergrund nicht mehr gut lesbar.";
        }

        private void SliderGlassOpacity_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isUpdatingSettingsUI || !IsLoaded) return;

            UpdateGlassOpacityLabels();

            // Re-applying the theme rebuilds the glass brushes for every window, so apply
            // once the slider has settled instead of on every tick of a drag.
            _glassOpacityTimer ??= new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            _glassOpacityTimer.Stop();
            _glassOpacityTimer.Tick -= GlassOpacityTimer_Tick;
            _glassOpacityTimer.Tick += GlassOpacityTimer_Tick;
            _glassOpacityTimer.Start();
        }

        private void GlassOpacityTimer_Tick(object? sender, EventArgs e)
        {
            _glassOpacityTimer?.Stop();
            // The slider holds the effective opacity; store it without the light-theme boost.
            App.SetGlassTintOpacity(SliderGlassOpacity.Value - Helpers.GlassResourceBuilder.ThemeBoost(App.IsDarkMode));
            UpdateGlassOpacityLabels();
        }

        private void ComboBoxMaterial_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingSettingsUI) return;

            if (ComboBoxMaterial.SelectedItem is ComboBoxItem item &&
                item.Tag is string tag &&
                Enum.TryParse<AppMaterialMode>(tag, true, out var mode))
            {
                App.SetMaterialMode(mode);
                UpdateSettingsUI();
            }
        }

        private void ComboBoxLayout_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingSettingsUI) return;

            if (ComboBoxLayout.SelectedItem is ComboBoxItem item &&
                item.Tag is string tag &&
                Enum.TryParse<AppLayoutMode>(tag, true, out var mode))
            {
                App.SetLayoutMode(mode);
                UpdateSettingsUI();
            }
        }

        private void ComboBoxBackdrop_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingSettingsUI) return;

            if (ComboBoxBackdrop.SelectedItem is ComboBoxItem item &&
                item.Tag is string tag &&
                Enum.TryParse<Services.BackdropKind>(tag, true, out var kind))
            {
                App.SetBackdropKind(kind);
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

        private void CheckBoxDeveloperOptions_Click(object sender, RoutedEventArgs e)
        {
            bool isChecked = CheckBoxDeveloperOptions.IsChecked == true;
            Properties.Settings.Default.DeveloperOptions = isChecked;
            Properties.Settings.Default.Save();
            DeveloperOptionsChanged?.Invoke(this, isChecked);
        }

        private void ButtonOptimizeDb_Click(object sender, RoutedEventArgs e)
        {
            string dbFolder = Properties.Settings.Default.FolderPath;
            if (string.IsNullOrWhiteSpace(dbFolder))
            {
                CustomMessageBox.Show("Bitte wählen Sie zuerst eine Datenbankdatei aus.", "Datenbank-Optimierung", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var result = Services.DatabaseService.OptimizeDatabase(dbFolder);
            if (result.Success)
            {
                Services.ToastService.Success(result.Message);
            }
            else
            {
                CustomMessageBox.Show(result.Message, "Datenbank-Optimierung (VACUUM)", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            UpdateSettingsUI();
        }

        private void ComboBoxBackupRetention_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingSettingsUI) return;
            if (ComboBoxBackupRetention.SelectedItem is ComboBoxItem item && item.Tag is string tag && int.TryParse(tag, out var retention))
            {
                Properties.Settings.Default.BackupRetentionDays = retention;
                Properties.Settings.Default.Save();
                Log.Information("Backup-Aufbewahrung auf {Retention} Tage geändert.", retention == 0 ? "Unbegrenzt" : retention.ToString());

                string dbFolder = Properties.Settings.Default.FolderPath;
                if (!string.IsNullOrWhiteSpace(dbFolder) && retention > 0)
                {
                    int deleted = Services.DatabaseService.CleanOldBackups(dbFolder, retention);
                    if (deleted > 0)
                    {
                        Log.Information("{Deleted} alte Backups gemäß neuer Aufbewahrungsfrist ({Retention} Tage) entfernt.", deleted, retention);
                    }
                }
            }
        }

        private void RefreshLaunchAtStartupCheckBox()
        {
            try
            {
                CheckBoxLaunchAtStartup.IsChecked = Services.StartupRegistrationService.Default.IsEnabled();
                CheckBoxLaunchAtStartup.IsEnabled = true;
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Autostart-Status konnte nicht gelesen werden");
                CheckBoxLaunchAtStartup.IsChecked = false;
                CheckBoxLaunchAtStartup.IsEnabled = false;
            }
        }

        private void CheckBoxLaunchAtStartup_Click(object sender, RoutedEventArgs e)
        {
            if (_isUpdatingSettingsUI) return;

            bool enable = CheckBoxLaunchAtStartup.IsChecked == true;
            try
            {
                Services.StartupRegistrationService.Default.SetEnabled(enable);
                Log.Information("Autostart {Status}.", enable ? "aktiviert" : "deaktiviert");
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Autostart konnte nicht geändert werden");
                Services.ToastService.Error("Der Autostart-Eintrag konnte nicht geändert werden.");
            }

            // Show what the registry says now, whatever happened.
            RefreshLaunchAtStartupCheckBox();
        }

        private void ComboBoxTimeRounding_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingSettingsUI) return;
            if (ComboBoxTimeRounding.SelectedItem is ComboBoxItem item && item.Tag is string tag && int.TryParse(tag, out var minutes))
            {
                Properties.Settings.Default.TimeRoundingMinutes = minutes;
                Properties.Settings.Default.Save();
            }
        }

        private void ComboBoxNowRoundingMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingSettingsUI) return;
            if (ComboBoxNowRoundingMode.SelectedItem is ComboBoxItem item && item.Tag is string tag)
            {
                Properties.Settings.Default.NowRoundingMode = tag;
                Properties.Settings.Default.Save();
                ComboBoxNowRoundingMinutes.IsEnabled = tag != nameof(Helpers.RoundingMode.None);
            }
        }

        private void ComboBoxNowRoundingMinutes_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingSettingsUI) return;
            if (ComboBoxNowRoundingMinutes.SelectedItem is ComboBoxItem item && item.Tag is string tag && int.TryParse(tag, out var minutes))
            {
                Properties.Settings.Default.NowRoundingMinutes = minutes;
                Properties.Settings.Default.Save();
            }
        }

        private void ComboBoxDefaultProjectMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingSettingsUI) return;
            if (ComboBoxDefaultProjectMode.SelectedItem is ComboBoxItem item && item.Tag is string tag)
            {
                Properties.Settings.Default.DefaultProjectMode = tag;
                Properties.Settings.Default.Save();
                TextCustomProject.Visibility = string.Equals(tag, "Custom", StringComparison.OrdinalIgnoreCase) ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void TextCustomProject_LostFocus(object sender, RoutedEventArgs e)
        {
            string customProj = TextCustomProject.Text.Trim();
            if (string.IsNullOrWhiteSpace(customProj)) customProj = "Allgemein";
            TextCustomProject.Text = customProj;
            Properties.Settings.Default.DefaultCustomProject = customProj;
            Properties.Settings.Default.Save();
        }

        private void ComboBoxDefaultTimeframe_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingSettingsUI) return;
            if (ComboBoxDefaultTimeframe.SelectedItem is ComboBoxItem item && item.Tag is string tag)
            {
                Properties.Settings.Default.DefaultTimeframePreset = tag;
                Properties.Settings.Default.Save();
            }
        }

        private void CheckBoxEnableOvertimeWarning_Click(object sender, RoutedEventArgs e)
        {
            bool isChecked = CheckBoxEnableOvertimeWarning.IsChecked == true;
            Properties.Settings.Default.EnableOvertimeWarning = isChecked;
            Properties.Settings.Default.Save();
            TextOvertimeWarningHours.IsEnabled = isChecked;
        }

        private void TextOvertimeWarningHours_LostFocus(object sender, RoutedEventArgs e)
        {
            if (double.TryParse(TextOvertimeWarningHours.Text.Trim(), out var hours) && hours >= 0)
            {
                Properties.Settings.Default.OvertimeWarningHours = hours;
                Properties.Settings.Default.Save();
            }
            else
            {
                TextOvertimeWarningHours.Text = Properties.Settings.Default.OvertimeWarningHours.ToString("0");
            }
        }

        #region Projekt-Verteilung (Visuell)

        // Called inside _isUpdatingSettingsUI (UpdateSettingsUI) and after every change, so the controls always
        // show the stored (clamped) values.
        private void UpdateDistributionLimitUI()
        {
            var limit = Helpers.DistributionLimit.Current;
            bool wasUpdating = _isUpdatingSettingsUI;
            _isUpdatingSettingsUI = true;
            try
            {
                SelectComboItemByTag(ComboBoxDistributionMode, limit.Mode.ToString());
                SelectComboItemByTag(ComboBoxDistributionThresholdUnit, limit.Unit.ToString());
                TextDistributionCount.Text = limit.MaxProjects.ToString(CultureInfo.CurrentCulture);
                TextDistributionThreshold.Text = limit.Threshold.ToString("0.##", CultureInfo.CurrentCulture);
                bool count = limit.Mode == Helpers.DistributionLimitMode.Count;
                PanelDistributionCount.Visibility = count ? Visibility.Visible : Visibility.Collapsed;
                PanelDistributionThreshold.Visibility = count ? Visibility.Collapsed : Visibility.Visible;
            }
            finally
            {
                _isUpdatingSettingsUI = wasUpdating;
            }
        }

        private void SaveDistributionLimit(Action<Properties.Settings> change)
        {
            var before = Helpers.DistributionLimit.Current;
            change(Properties.Settings.Default);
            var after = Helpers.DistributionLimit.Current;
            UpdateDistributionLimitUI();
            if (after == before) return;
            Properties.Settings.Default.Save();
            DistributionLimitChanged?.Invoke(this, EventArgs.Empty);
        }

        private void ComboBoxDistributionMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingSettingsUI) return;
            if (ComboBoxDistributionMode.SelectedItem is ComboBoxItem { Tag: string tag })
            {
                SaveDistributionLimit(s => s.DistributionLimitMode = tag);
            }
        }

        private void ComboBoxDistributionThresholdUnit_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingSettingsUI) return;
            if (ComboBoxDistributionThresholdUnit.SelectedItem is ComboBoxItem { Tag: string tag })
            {
                SaveDistributionLimit(s =>
                {
                    s.DistributionThresholdUnit = tag;
                    // 120 (hours) would mean 120 % - more than every project together.
                    if (tag == nameof(Helpers.DistributionThresholdUnit.Percent)) s.DistributionThreshold = Math.Min(s.DistributionThreshold, 100);
                });
            }
        }

        private void CommitDistributionCount()
        {
            if (int.TryParse(TextDistributionCount.Text.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out var count))
            {
                // Clamped to DistributionLimit.MinProjects..MaxProjectsLimit, the box shows the result.
                SaveDistributionLimit(s => s.DistributionMaxProjects = Math.Clamp(count, Helpers.DistributionLimit.MinProjects, Helpers.DistributionLimit.MaxProjectsLimit));
            }
            else
            {
                UpdateDistributionLimitUI();
            }
        }

        private void CommitDistributionThreshold()
        {
            string text = TextDistributionThreshold.Text.Trim().TrimEnd('%').Trim();
            bool percent = Helpers.DistributionLimit.Current.Unit == Helpers.DistributionThresholdUnit.Percent;
            if (double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out var value) && double.IsFinite(value) && value >= 0)
            {
                SaveDistributionLimit(s => s.DistributionThreshold = percent ? Math.Min(value, 100) : value);
            }
            else
            {
                UpdateDistributionLimitUI();
            }
        }

        private void TextDistributionCount_LostFocus(object sender, RoutedEventArgs e) => CommitDistributionCount();

        private void TextDistributionThreshold_LostFocus(object sender, RoutedEventArgs e) => CommitDistributionThreshold();

        private void DistributionTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;
            if (sender == TextDistributionCount) CommitDistributionCount();
            else CommitDistributionThreshold();
            e.Handled = true;
        }

        #endregion

        #region HeatMap Gradient & Thresholds Editor

        private bool _isUpdatingHeatMapEditor = false;

        private static readonly Lazy<(string Version, string BuildDate, string Framework, string OS)> SystemInfo = new(() =>
        {
            try
            {
                var assembly = System.Reflection.Assembly.GetExecutingAssembly();
                var fileVersionInfo = !string.IsNullOrEmpty(assembly.Location) && File.Exists(assembly.Location)
                    ? System.Diagnostics.FileVersionInfo.GetVersionInfo(assembly.Location)
                    : null;
                string displayVersion = fileVersionInfo?.FileVersion ?? assembly.GetName().Version?.ToString() ?? "1.0.0.0";
                var assemblyLocation = assembly.Location;
                string buildDate = !string.IsNullOrEmpty(assemblyLocation) && File.Exists(assemblyLocation)
                    ? File.GetLastWriteTime(assemblyLocation).ToString("dd.MM.yyyy HH:mm")
                    : DateTime.Now.ToString("dd.MM.yyyy");
                return ($"v{displayVersion}", buildDate, RuntimeInformation.FrameworkDescription, RuntimeInformation.OSDescription);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Fehler beim Laden der Systeminformationen für die Einstellungen.");
                return (string.Empty, string.Empty, string.Empty, string.Empty);
            }
        });

        // What the heatmap editor was last built from: the stops and the theme resources (every
        // ApplyTheme merges new dictionary instances, and the cards take some brushes from them).
        private string? _heatMapEditorStopsKey;
        private object? _heatMapEditorThemeDictionary;

        /// <summary>
        /// The target hours shown in the heatmap editor: the most common non-zero weekday target of
        /// the configured Soll-Zeiten (ties: the larger one); 8 h when none is configured.
        /// </summary>
        private static double GetReferenceTargetHours()
        {
            try
            {
                var config = Services.DatabaseService.GetTargetHoursConfig(Properties.Settings.Default.FolderPath);
                var days = new[] { config.Monday, config.Tuesday, config.Wednesday, config.Thursday, config.Friday, config.Saturday, config.Sunday }
                    .Where(h => h > 0.001).ToList();
                if (days.Count == 0) return 8.0;
                return days.GroupBy(h => h).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).First().Key;
            }
            catch
            {
                return 8.0;
            }
        }

        private void UpdateHeatMapEditorUI(bool force = true)
        {
            var config = HeatMapConfig.Current;
            if (config.Stops == null || config.Stops.Count < 2)
            {
                config = HeatMapConfig.CreateThemeDefault();
            }

            double targetHours = GetReferenceTargetHours();
            string stopsKey = string.Join(";", config.Stops.Select(stop =>
                $"{stop.Hours.ToString(System.Globalization.CultureInfo.InvariantCulture)}|{stop.ColorHex}|{stop.TransitionMode}"))
                + "|T" + targetHours.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var themeDictionaries = Application.Current?.Resources.MergedDictionaries;
            object? themeDictionary = themeDictionaries != null && themeDictionaries.Count > 0 ? themeDictionaries[^1] : null;
            if (!force && stopsKey == _heatMapEditorStopsKey && ReferenceEquals(themeDictionary, _heatMapEditorThemeDictionary)
                && PanelHeatMapStops.Children.Count > 0)
            {
                return;
            }
            _heatMapEditorStopsKey = stopsKey;
            _heatMapEditorThemeDictionary = themeDictionary;

            _isUpdatingHeatMapEditor = true;
            try
            {
                // 1. Render Graphic Gradient Preview Bar
                RectGradientPreview.Fill = config.CreatePreviewBrush(10.0);

                // Target hours marker + legend: the real configured target (Soll-Zeiten), on the
                // same hours axis as the bar (CreatePreviewBrush uses max(10, last stop)).
                double axisMax = Math.Max(10.0, config.Stops.Max(s => s.Hours));
                double markerHours = Math.Clamp(targetHours, 0.0, axisMax);
                ColHeatMapTargetBefore.Width = new GridLength(markerHours, GridUnitType.Star);
                ColHeatMapTargetAfter.Width = new GridLength(axisMax - markerHours, GridUnitType.Star);
                TextHeatMapTargetLegend.Text = $"● Soll-Arbeitszeit: {targetHours:0.0} Std.";

                // 2. Render Mini Calendar Day Mockups (relative to the target, colors are the real ones for these hours)
                double h1 = Math.Max(0.5, Math.Round(targetHours * 0.25 * 2) / 2);
                double h2 = Math.Max(0.5, Math.Round(targetHours * 0.7 * 2) / 2);
                TextPreviewHours1.Text = $"{h1:0.0}h";
                TextPreviewHours2.Text = $"{h2:0.0}h";
                TextPreviewHours3.Text = $"{targetHours:0.0}h";
                TextPreviewHours4.Text = $"{targetHours + 1.0:0.0}h";
                TextPreviewHours5.Text = $"{targetHours + 2.0:0.0}h";
                TextPreviewDelta4.Text = "+1,0h";
                TextPreviewDelta5.Text = "+2,0h";
                PreviewDay2h.Background = new SolidColorBrush(config.EvaluateColor(h1, targetHours));
                PreviewDay5h.Background = new SolidColorBrush(config.EvaluateColor(h2, targetHours));
                PreviewDay8h.Background = new SolidColorBrush(config.EvaluateColor(targetHours, targetHours));
                PreviewDay9h.Background = new SolidColorBrush(config.EvaluateColor(targetHours + 1.0, targetHours));
                PreviewDay10h.Background = new SolidColorBrush(config.EvaluateColor(targetHours + 2.0, targetHours));

                // The tiles take the user's own colors, so the text cannot come from the theme: black or white,
                // whichever reads better on that tile (the small label gets the same color).
                void ReadableOnTile(Border tile, params TextBlock[] texts)
                {
                    var foreground = ContrastText.On(((SolidColorBrush)tile.Background).Color);
                    foreach (var text in texts) text.Foreground = foreground;
                }
                ReadableOnTile(PreviewDay2h, TextPreviewHours1, TextPreviewLabel1);
                ReadableOnTile(PreviewDay5h, TextPreviewHours2, TextPreviewLabel2);
                ReadableOnTile(PreviewDay8h, TextPreviewHours3, TextPreviewLabel3);
                ReadableOnTile(PreviewDay9h, TextPreviewHours4, TextPreviewDelta4);
                ReadableOnTile(PreviewDay10h, TextPreviewHours5, TextPreviewDelta5);

                // 3. Render Stop Configuration Cards
                PanelHeatMapStops.Children.Clear();
                var sortedStops = config.Stops.OrderBy(s => s.Hours).ToList();

                for (int i = 0; i < sortedStops.Count; i++)
                {
                    var stop = sortedStops[i];
                    int stopIndex = i;
                    var card = CreateStopCard(stop, stopIndex, sortedStops.Count);
                    PanelHeatMapStops.Children.Add(card);
                }
            }
            finally
            {
                _isUpdatingHeatMapEditor = false;
            }
        }

        private static readonly (string Name, string Hex)[] HeatMapPalette = new[]
        {
            ("Rot", "#EF4444"),
            ("Dunkelrot", "#991B1B"),
            ("Karmesin", "#DC2626"),
            ("Orange", "#F97316"),
            ("Amber / Ocker", "#F59E0B"),
            ("Gelb", "#EAB308"),
            ("Grün", "#10B981"),
            ("Smaragd", "#059669"),
            ("Teal", "#0D9488"),
            ("Cyan", "#06B6D4"),
            ("Blau", "#3B82F6"),
            ("Indigo", "#6366F1"),
            ("Violett", "#8B5CF6"),
            ("Pink", "#EC4899"),
            ("Grau", "#6B7280"),
            ("Dunkelgrau", "#374151")
        };

        private Border CreateStopCard(HeatMapColorStop stop, int index, int totalStops)
        {
            var cardBorder = new Border
            {
                Margin = new Thickness(0, 0, 0, 8),
                Padding = new Thickness(14, 10, 14, 10),
                Background = (Brush)FindResource("WindowBackgroundBrush"),
                BorderBrush = (Brush)FindResource("BorderBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Index / Drag tag
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Color Picker Button
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) }); // Hours input & slider
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Transition Mode toggle
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Delete button

            // 0. Index Label
            var textIndex = new TextBlock
            {
                Text = $"#{index + 1}",
                FontWeight = FontWeights.Bold,
                FontSize = 12,
                Foreground = (Brush)FindResource("SecondaryTextBrush"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            };
            Grid.SetColumn(textIndex, 0);
            grid.Children.Add(textIndex);

            // 1. Color Picker Button & Popup
            var btnColor = new Button
            {
                Padding = new Thickness(4),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 16, 0),
                ToolTip = "Klicken, um Farbe auszuwählen"
            };

            var swatchContainer = new StackPanel { Orientation = Orientation.Horizontal };
            var swatchRect = new Border
            {
                Width = 24,
                Height = 24,
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(1),
                BorderBrush = (Brush)FindResource("BorderBrush")
            };
            try
            {
                swatchRect.Background = new SolidColorBrush(stop.Color);
            }
            catch
            {
                swatchRect.Background = Brushes.Red;
            }
            swatchContainer.Children.Add(swatchRect);

            var textHex = new TextBlock
            {
                Text = stop.ColorHex,
                FontWeight = FontWeights.SemiBold,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 4, 0),
                Foreground = (Brush)FindResource("TextBrush")
            };
            swatchContainer.Children.Add(textHex);

            btnColor.Content = swatchContainer;

            // Palette Popup
            var popup = new Popup
            {
                PlacementTarget = btnColor,
                Placement = PlacementMode.Bottom,
                StaysOpen = false
            };

            var popupBorder = new Border
            {
                Background = (Brush)FindResource("ControlBackgroundBrush"),
                BorderBrush = (Brush)FindResource("BorderBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10),
                MaxWidth = 260
            };
            popupBorder.Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 12,
                ShadowDepth = 2,
                Opacity = 0.35
            };

            var popupStack = new StackPanel();
            var titlePalette = new TextBlock
            {
                Text = "Farbe wählen:",
                FontWeight = FontWeights.SemiBold,
                FontSize = 11,
                Foreground = (Brush)FindResource("SecondaryTextBrush"),
                Margin = new Thickness(0, 0, 0, 8)
            };
            popupStack.Children.Add(titlePalette);

            var wrapPalette = new WrapPanel { MaxWidth = 240 };
            foreach (var (pName, pHex) in HeatMapPalette)
            {
                var pColor = (Color)ColorConverter.ConvertFromString(pHex);
                var pBtn = new Button
                {
                    Width = 26,
                    Height = 26,
                    Margin = new Thickness(2),
                    Padding = new Thickness(0),
                    ToolTip = $"{pName} ({pHex})",
                    Cursor = Cursors.Hand,
                    Background = new SolidColorBrush(pColor),
                    BorderThickness = new Thickness(1),
                    BorderBrush = (Brush)FindResource("BorderBrush")
                };

                pBtn.Click += (s, e) =>
                {
                    stop.ColorHex = pHex;
                    popup.IsOpen = false;
                    SaveAndRefreshHeatMap();
                };
                wrapPalette.Children.Add(pBtn);
            }
            popupStack.Children.Add(wrapPalette);

            // Custom Hex input row
            var customHexPanel = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            var textCustomHex = new TextBox
            {
                Text = stop.ColorHex,
                FontSize = 11,
                Padding = new Thickness(4, 2, 4, 2),
                VerticalAlignment = VerticalAlignment.Center
            };
            var btnApplyHex = new Button
            {
                Content = "OK",
                FontSize = 11,
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(4, 0, 0, 0),
                Cursor = Cursors.Hand
            };
            DockPanel.SetDock(btnApplyHex, Dock.Right);
            btnApplyHex.Click += (s, e) =>
            {
                string input = textCustomHex.Text.Trim();
                if (!input.StartsWith("#")) input = "#" + input;
                try
                {
                    var c = ColorConverter.ConvertFromString(input);
                    if (c is Color)
                    {
                        stop.ColorHex = input;
                        popup.IsOpen = false;
                        SaveAndRefreshHeatMap();
                    }
                }
                catch
                {
                    textCustomHex.Text = stop.ColorHex;
                }
            };
            customHexPanel.Children.Add(btnApplyHex);
            customHexPanel.Children.Add(textCustomHex);
            popupStack.Children.Add(customHexPanel);

            popupBorder.Child = popupStack;
            popup.Child = popupBorder;

            btnColor.Click += (s, e) => popup.IsOpen = true;

            Grid.SetColumn(btnColor, 1);
            grid.Children.Add(btnColor);

            // 2. Hours Slider & Text
            var hoursStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 16, 0)
            };

            var hoursHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 2) };
            var hoursLabel = new TextBlock
            {
                Text = "Ab Arbeitszeit:",
                FontSize = 10,
                Foreground = (Brush)FindResource("SecondaryTextBrush")
            };
            var hoursValueText = new TextBlock
            {
                Text = $"{stop.Hours:0.0} Std.",
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = (Brush)FindResource("TextBrush"),
                HorizontalAlignment = HorizontalAlignment.Right
            };
            hoursHeader.Children.Add(hoursValueText);
            hoursHeader.Children.Add(hoursLabel);
            hoursStack.Children.Add(hoursHeader);

            var sliderHours = new Slider
            {
                Minimum = 0.0,
                Maximum = 10.0,
                SmallChange = 0.5,
                LargeChange = 1.0,
                TickFrequency = 0.5,
                IsSnapToTickEnabled = true,
                Value = Math.Min(10.0, stop.Hours),
                Style = TryFindResource("ModernHorizontalSliderStyle") as Style,
                Cursor = CustomCursors.Grab
            };

            sliderHours.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler((s, e) =>
            {
                Mouse.OverrideCursor = CustomCursors.Grabbing;
            }));

            sliderHours.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((s, e) =>
            {
                Mouse.OverrideCursor = null;
            }));

            sliderHours.ValueChanged += (s, e) =>
            {
                if (_isUpdatingHeatMapEditor) return;
                stop.Hours = Math.Round(sliderHours.Value * 2) / 2;
                hoursValueText.Text = $"{stop.Hours:0.0} Std.";
            };

            // Save on mouse release or thumb release to prevent excessive writes
            sliderHours.PreviewMouseUp += (s, e) =>
            {
                if (Mouse.OverrideCursor == CustomCursors.Grabbing)
                {
                    Mouse.OverrideCursor = null;
                }
                SaveAndRefreshHeatMap();
            };

            hoursStack.Children.Add(sliderHours);

            Grid.SetColumn(hoursStack, 2);
            grid.Children.Add(hoursStack);

            // 3. Transition Mode Selector (Segmented buttons)
            var modeStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 16, 0)
            };

            var modeLabel = new TextBlock
            {
                Text = index == 0 ? "Modus:" : "Übergang ab dieser Stufe:",
                FontSize = 10,
                Foreground = (Brush)FindResource("SecondaryTextBrush"),
                Margin = new Thickness(0, 0, 0, 2)
            };
            modeStack.Children.Add(modeLabel);

            var modeButtonsPanel = new WrapPanel { Orientation = Orientation.Horizontal };

            var btnGradient = new Button
            {
                Content = IconLabel.Create(IconKind.Smooth, "Weicher Verlauf", 12),
                Padding = new Thickness(8, 3, 8, 3),
                FontSize = 11,
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 4, 0)
            };
            var btnThreshold = new Button
            {
                Content = IconLabel.Create(IconKind.Step, "Feste Schwelle (Stufe)", 12),
                Padding = new Thickness(8, 3, 8, 3),
                FontSize = 11,
                Cursor = Cursors.Hand
            };

            void ApplyModeVisuals()
            {
                if (stop.TransitionMode == HeatMapTransitionMode.Gradient)
                {
                    btnGradient.FontWeight = FontWeights.Bold;
                    btnGradient.Background = (Brush)FindResource("PrimaryBrush");
                    btnGradient.Foreground = Brushes.White;
                    btnThreshold.FontWeight = FontWeights.Normal;
                    btnThreshold.Background = (Brush)FindResource("ControlBackgroundBrush");
                    btnThreshold.Foreground = (Brush)FindResource("TextBrush");
                }
                else
                {
                    btnThreshold.FontWeight = FontWeights.Bold;
                    btnThreshold.Background = (Brush)FindResource("PrimaryBrush");
                    btnThreshold.Foreground = Brushes.White;
                    btnGradient.FontWeight = FontWeights.Normal;
                    btnGradient.Background = (Brush)FindResource("ControlBackgroundBrush");
                    btnGradient.Foreground = (Brush)FindResource("TextBrush");
                }
            }

            ApplyModeVisuals();

            btnGradient.Click += (s, e) =>
            {
                stop.TransitionMode = HeatMapTransitionMode.Gradient;
                ApplyModeVisuals();
                SaveAndRefreshHeatMap();
            };

            btnThreshold.Click += (s, e) =>
            {
                stop.TransitionMode = HeatMapTransitionMode.Threshold;
                ApplyModeVisuals();
                SaveAndRefreshHeatMap();
            };

            modeButtonsPanel.Children.Add(btnGradient);
            modeButtonsPanel.Children.Add(btnThreshold);
            modeStack.Children.Add(modeButtonsPanel);

            Grid.SetColumn(modeStack, 3);
            grid.Children.Add(modeStack);

            // 4. Action Buttons (Add below + Delete)
            var actionsPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            var btnAddAfter = new Button
            {
                Content = "+",
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(0, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                ToolTip = "Neue Farbstufe nach dieser Stufe einfügen"
            };
            btnAddAfter.Click += (s, e) =>
            {
                var config = HeatMapConfig.Current;
                config.Normalize();
                int curIdx = config.Stops.IndexOf(stop);
                double targetH = stop.Hours + 1.0;
                if (curIdx >= 0 && curIdx < config.Stops.Count - 1)
                {
                    double nextH = config.Stops[curIdx + 1].Hours;
                    targetH = Math.Round(((stop.Hours + nextH) / 2.0) * 2) / 2;
                    if (Math.Abs(targetH - stop.Hours) < 0.25)
                    {
                        targetH = stop.Hours + 0.5;
                    }
                }
                targetH = Math.Min(10.0, Math.Max(0.0, targetH));

                var newStop = new HeatMapColorStop
                {
                    Hours = targetH,
                    ColorHex = "#F59E0B",
                    TransitionMode = HeatMapTransitionMode.Gradient
                };
                config.Stops.Add(newStop);
                SaveAndRefreshHeatMap();
            };
            actionsPanel.Children.Add(btnAddAfter);

            var btnDelete = new Button
            {
                Content = new Icon { Kind = IconKind.Delete, Width = 14, Height = 14 },
                Padding = new Thickness(8, 4, 8, 4),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                ToolTip = totalStops <= 2 ? "Mindestens 2 Farbstufen erforderlich" : "Farbstufe entfernen",
                IsEnabled = totalStops > 2
            };

            btnDelete.Click += (s, e) =>
            {
                var config = HeatMapConfig.Current;
                if (config.Stops.Count > 2)
                {
                    config.Stops.Remove(stop);
                    SaveAndRefreshHeatMap();
                }
            };
            actionsPanel.Children.Add(btnDelete);

            Grid.SetColumn(actionsPanel, 4);
            grid.Children.Add(actionsPanel);

            cardBorder.Child = grid;
            return cardBorder;
        }

        private void SaveAndRefreshHeatMap()
        {
            var config = HeatMapConfig.Current;
            config.SaveToSettings();
            UpdateHeatMapEditorUI();
            HeatMapConfigChanged?.Invoke(this, EventArgs.Empty);
        }

        private void ButtonAddHeatMapStop_Click(object sender, RoutedEventArgs e)
        {
            var config = HeatMapConfig.Current;
            config.Normalize();

            // Find an appropriate hour gap or append after highest
            double newHours = 6.0;
            if (config.Stops.Count > 0)
            {
                double maxH = config.Stops.Max(s => s.Hours);
                if (maxH < 9.5)
                {
                    newHours = Math.Min(10.0, maxH + 1.0);
                }
                else
                {
                    // Find largest gap between existing stops
                    double maxGap = 0;
                    double bestMid = 6.0;
                    for (int i = 0; i < config.Stops.Count - 1; i++)
                    {
                        double gap = config.Stops[i + 1].Hours - config.Stops[i].Hours;
                        if (gap > maxGap)
                        {
                            maxGap = gap;
                            bestMid = config.Stops[i].Hours + gap / 2.0;
                        }
                    }
                    newHours = Math.Min(10.0, Math.Round(bestMid * 2) / 2);
                }
            }

            var newStop = new HeatMapColorStop
            {
                Hours = newHours,
                ColorHex = "#F59E0B",
                TransitionMode = HeatMapTransitionMode.Gradient
            };

            config.Stops.Add(newStop);
            SaveAndRefreshHeatMap();
        }

        private void ButtonResetHeatMapGradient_Click(object sender, RoutedEventArgs e)
        {
            var confirm = CustomMessageBox.Show(
                "Möchten Sie das Heatmap-Farbschema wirklich auf die Theme-Standards zurücksetzen?",
                "Heatmap zurücksetzen",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm == MessageBoxResult.Yes)
            {
                HeatMapConfig.ResetToThemeDefault();
                UpdateHeatMapEditorUI();
                HeatMapConfigChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private void BtnPresetAmpel_Click(object sender, RoutedEventArgs e)
        {
            var preset = HeatMapConfig.CreatePresetClassicAmpel();
            preset.SaveToSettings();
            UpdateHeatMapEditorUI();
            HeatMapConfigChanged?.Invoke(this, EventArgs.Empty);
        }

        private void BtnPresetOcean_Click(object sender, RoutedEventArgs e)
        {
            var preset = HeatMapConfig.CreatePresetOcean();
            preset.SaveToSettings();
            UpdateHeatMapEditorUI();
            HeatMapConfigChanged?.Invoke(this, EventArgs.Empty);
        }

        private void BtnPresetSunset_Click(object sender, RoutedEventArgs e)
        {
            var preset = HeatMapConfig.CreatePresetSunset();
            preset.SaveToSettings();
            UpdateHeatMapEditorUI();
            HeatMapConfigChanged?.Invoke(this, EventArgs.Empty);
        }

        private void BtnPresetEmerald_Click(object sender, RoutedEventArgs e)
        {
            var preset = HeatMapConfig.CreatePresetEmerald();
            preset.SaveToSettings();
            UpdateHeatMapEditorUI();
            HeatMapConfigChanged?.Invoke(this, EventArgs.Empty);
        }

        private void BtnPresetDiscrete_Click(object sender, RoutedEventArgs e)
        {
            var preset = HeatMapConfig.CreatePresetDiscreteThresholds();
            preset.SaveToSettings();
            UpdateHeatMapEditorUI();
            HeatMapConfigChanged?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnPreviewMouseUp(MouseButtonEventArgs e)
        {
            base.OnPreviewMouseUp(e);
            if (Mouse.OverrideCursor == CustomCursors.Grabbing)
            {
                Mouse.OverrideCursor = null;
            }
        }

        #endregion
    }
}
