using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;
using ArbeitszeitBericht.ViewModels;
using Serilog;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace ArbeitszeitBericht.Views
{
    public partial class TextEditorControl : UserControl
    {
        private TextEditorViewModel _viewModel;
        private DispatcherTimer _previewTimer;
        private bool _isLoading = false;
        private bool _isDirty = false;
        private DispatcherTimer? _statusTimer;
        private DispatcherTimer? _activityRefreshTimer;

        public event EventHandler? Saved;
        public event EventHandler<DateTime>? DateChanged;

        public ObservableCollection<string> AvailableProjects { get; } = new ObservableCollection<string>();
        public ObservableCollection<TimeEntryItem> TimelineItems { get; } = new ObservableCollection<TimeEntryItem>();

        public DateTime CurrentDate => _viewModel.CurrentDate;
        public bool IsDirty => _isDirty;

        private static readonly RoutedUICommand NowCommand = new("Jetzt", "Now", typeof(TextEditorControl));

        // Performance mode: independent DependencyProperties so the timeline node's inline
        // shadow (ShowNodeShadow) and the track-segment gradient (ShowTimelineGradient) can
        // each be gated by their own setting from XAML DataTriggers. Neither is a shared
        // theme resource - the node's shadow is a literal DropShadowEffect inside a
        // Setter.Value, and the gradient is a MultiBinding - so a ResourceDictionary override
        // can't reach them the way it reaches InputShadowEffect/GroupBoxShadowEffect.
        // ShowNodeShadow specifically only turns on at the top ShadowLevel stage
        // (App.MaxShadowLevel): it's the per-row, per-layout-pass shadow the "Reduced" level
        // exists to remove, while the shared Input/GroupBox/WarningShadowEffect resources
        // stay on at Reduced (see ApplyTheme() in App.xaml.cs). Set from App.ShadowLevel /
        // App.TimelineGradientEnabled in the constructor below, and kept independent of each
        // other (see PERFORMANCE_SETTINGS_PLAN.md and Helpers/PerformanceStages.cs).
        public static readonly DependencyProperty ShowNodeShadowProperty =
            DependencyProperty.Register(nameof(ShowNodeShadow), typeof(bool), typeof(TextEditorControl), new PropertyMetadata(true));

        public bool ShowNodeShadow
        {
            get => (bool)GetValue(ShowNodeShadowProperty);
            set => SetValue(ShowNodeShadowProperty, value);
        }

        public static readonly DependencyProperty ShowTimelineGradientProperty =
            DependencyProperty.Register(nameof(ShowTimelineGradient), typeof(bool), typeof(TextEditorControl), new PropertyMetadata(true));

        public bool ShowTimelineGradient
        {
            get => (bool)GetValue(ShowTimelineGradientProperty);
            set => SetValue(ShowTimelineGradientProperty, value);
        }

        // Optional "Aktivitäts-Zeitleiste" (see KeystrokeActivityService, TimeEntryItem,
        // App.ActivityTimelineEnabled). Same shape as ShowNodeShadow/ShowTimelineGradient
        // above - a plain DP so the DataTemplate's ShowActivityAnchor/DataTriggers can react
        // to it live, kept in sync with App.ActivityTimelineEnabled from
        // ApplyPerformanceSettings() below (reusing that method/its PerformanceSettingsChanged
        // subscription rather than adding a second one, even though this isn't strictly a
        // performance setting - see App.SetActivityTimelineEnabled).
        public static readonly DependencyProperty ShowActivityTimelineProperty =
            DependencyProperty.Register(nameof(ShowActivityTimeline), typeof(bool), typeof(TextEditorControl), new PropertyMetadata(false));

        public bool ShowActivityTimeline
        {
            get => (bool)GetValue(ShowActivityTimelineProperty);
            set => SetValue(ShowActivityTimelineProperty, value);
        }

        public TextEditorControl() : this(Properties.Settings.Default.FolderPath, DateTime.Today)
        {
        }

        public TextEditorControl(string directoryPath, DateTime? date = null)
        {
            _isLoading = true;
            InitializeComponent();
            DataContext = this;

            if (string.IsNullOrEmpty(directoryPath))
            {
                directoryPath = Properties.Settings.Default.FolderPath;
            }

            _viewModel = new TextEditorViewModel(directoryPath, date ?? DateTime.Today);

            int delay = Properties.Settings.Default.PreviewDelay > 0 ? Properties.Settings.Default.PreviewDelay : 500;
            _previewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(delay) };
            _previewTimer.Tick += PreviewTimer_Tick;

            TimelineItemsControl.ItemsSource = TimelineItems;

            // The timeline's per-row track segment (see TextEditorControl.xaml /
            // TimelineSegmentConverter) draws a gradient from this row's node color to the
            // NEXT row's node color, so it needs to repaint whenever a neighboring row is
            // added or removed - not just when its own Time/Project changes. Each row binds to
            // its PreviousEntry/NextEntry, which are re-linked on every structural change. (This
            // used to be TimelineItemsControl.Items.Refresh(), which re-created every visible
            // row - its ComboBox template, effects, bindings - on each add, insert or delete.)
            TimelineItems.CollectionChanged += (s, e) =>
            {
                UpdateNeighborLinks();
                UpdateActivitySuggestion();
            };

            // Command bindings for Ctrl+S inside editor
            CommandBindings.Add(new CommandBinding(ApplicationCommands.Save, (s, e) => SaveCurrentFile()));
            InputBindings.Add(new KeyBinding(ApplicationCommands.Save, Key.S, ModifierKeys.Control));

            // Ctrl+Z / Ctrl+Y (Ctrl+Shift+Z) undo and redo the rows. Handled on PreviewKeyDown: a KeyBinding
            // would never fire, because TextBox has its own class-level Undo binding for Ctrl+Z.
            PreviewKeyDown += OnEditorPreviewKeyDown;

            // Ctrl+J = "Jetzt" (enter the current time), same as the button.
            CommandBindings.Add(new CommandBinding(NowCommand, (s, e) => InsertNow()));
            InputBindings.Add(new KeyBinding(NowCommand, Key.J, ModifierKeys.Control));

            // An editor can stay open past midnight: re-check whether it still shows today whenever it
            // becomes visible again (LoadDate and the click re-check as well).
            IsVisibleChanged += (s, e) =>
            {
                if (IsVisible) UpdateNowButtonVisibility();
            };

            // Performance mode: read the current settings once at construction (matches how
            // PreviewDelay is already read once here), then keep this control's own toggle
            // state in sync live if the user changes a performance setting while this editor
            // tab stays open - otherwise it would only pick up the change the next time this
            // day is reopened. ShowNodeShadow/ShowTimelineGradient are plain DependencyProperties
            // (not DynamicResource-backed), so they need this explicit nudge; theme colors
            // don't, which is why only these two are wired up here. Set before LoadDate, which
            // then loads the project list, the preview and the activity data exactly once.
            ShowNodeShadow = App.ShadowLevel >= App.MaxShadowLevel;
            ShowTimelineGradient = App.TimelineGradientEnabled;
            ShowActivityTimeline = App.ActivityTimelineEnabled;

            LoadDate(directoryPath, _viewModel.CurrentDate);

            App.PerformanceSettingsChanged += OnPerformanceSettingsChanged;
        }

        /// <summary>
        /// Releases everything that would keep this editor alive (and working) after its tab or
        /// window is closed: the static App.PerformanceSettingsChanged subscription and the
        /// DispatcherTimers (a running DispatcherTimer is rooted by the Dispatcher, so it alone
        /// keeps the control alive and polling). Called explicitly on close rather than from
        /// Unloaded, because MainWindow re-parents the control on every tab switch (SelectTab),
        /// which raises Unloaded/Loaded each time.
        /// </summary>
        public void Detach()
        {
            App.PerformanceSettingsChanged -= OnPerformanceSettingsChanged;
            _previewTimer.Stop();
            _statusTimer?.Stop();
            _activityRefreshTimer?.Stop();
        }

        private void OnPerformanceSettingsChanged(object? sender, EventArgs e)
        {
            Dispatcher.Invoke(ApplyPerformanceSettings);
        }

        private void ApplyPerformanceSettings()
        {
            ShowNodeShadow = App.ShadowLevel >= App.MaxShadowLevel;
            ShowTimelineGradient = App.TimelineGradientEnabled;
            // Track-segment gradient bindings don't react to a plain DP change on their own
            // (same reason CollectionChanged forces this above), so force a re-evaluation.
            TimelineItemsControl.Items.Refresh();

            // The other performance settings don't affect the activity data, so only a switch
            // of the feature itself reloads it (a database query per open tab).
            if (ShowActivityTimeline != App.ActivityTimelineEnabled)
            {
                ShowActivityTimeline = App.ActivityTimelineEnabled;
                LoadActivityData();
                UpdateActivityRefreshTimer();
            }

            // The suggestions switch (a sub-option of the timeline) needs no new data.
            UpdateActivitySuggestion();
        }

        /// <summary>
        /// Loads (or clears) each row's ActivityFraction - see TimeEntryItem.ActivityFraction
        /// for what it means. Called whenever a new date is opened, whenever the feature is
        /// toggled in Settings (via ApplyPerformanceSettings/OnPerformanceSettingsChanged) and
        /// periodically while viewing today (see UpdateActivityRefreshTimer), so an editor
        /// left open while the user keeps typing shows up-to-date bars without reopening the
        /// tab.
        /// </summary>
        private void LoadActivityData()
        {
            if (!ShowActivityTimeline)
            {
                ClearActivityData();
                return;
            }

            try
            {
                var minuteCounts = DatabaseService.GetKeystrokeMinuteCounts(_viewModel.DirectoryPath, _viewModel.CurrentDate);
                if (minuteCounts.Count == 0)
                {
                    ClearActivityData();
                    return;
                }

                // Kept for the suggestions (evaluated again whenever the rows change) instead of
                // reading the counts a second time.
                _minuteCounts = minuteCounts;

                // Each entry's rate covers its own interval [this.Time, next.Time) - keystrokes
                // in that window, divided by the interval's length in minutes, so a short and a
                // long entry are compared fairly (see TimeEntryItem.ActivityFraction).
                var rates = new List<(TimeEntryItem Item, double Rate, long KeyCount)>();
                for (int i = 0; i < TimelineItems.Count - 1; i++)
                {
                    var current = TimelineItems[i];
                    var next = TimelineItems[i + 1];

                    if (!TimeEntryItem.TryParseTime(current.Time, out var currentTime) ||
                        !TimeEntryItem.TryParseTime(next.Time, out var nextTime))
                    {
                        continue;
                    }

                    double durationMinutes = (nextTime - currentTime).TotalMinutes;
                    if (durationMinutes <= 0)
                    {
                        continue;
                    }

                    int startMinute = (int)currentTime.TotalMinutes;
                    int endMinute = (int)nextTime.TotalMinutes;

                    long keyCount = 0;
                    for (int minute = startMinute; minute < endMinute; minute++)
                    {
                        if (minuteCounts.TryGetValue(minute, out var minuteCount))
                        {
                            keyCount += minuteCount;
                        }
                    }

                    rates.Add((current, keyCount / durationMinutes, keyCount));
                }

                // The trailing "Aktiv"/"Ende" row (see UpdateDurationsAndValidation) has no
                // following entry to diff against, so the loop above never covers it. Give it
                // an interval anyway: when viewing today, its open end is "now" (mirroring the
                // "Aktiv" label itself); for any other day "now" is meaningless, so fall back to
                // a fixed 15-minute window instead.
                if (TimelineItems.Count > 0)
                {
                    var lastItem = TimelineItems[^1];
                    if (TimeEntryItem.TryParseTime(lastItem.Time, out var lastTime))
                    {
                        double lastDurationMinutes = _viewModel.CurrentDate.Date == DateTime.Today
                            ? (DateTime.Now.TimeOfDay - lastTime).TotalMinutes
                            : 15.0;

                        if (lastDurationMinutes > 0)
                        {
                            int startMinute = (int)lastTime.TotalMinutes;
                            int endMinute = startMinute + (int)Math.Ceiling(lastDurationMinutes);

                            long keyCount = 0;
                            for (int minute = startMinute; minute < endMinute; minute++)
                            {
                                if (minuteCounts.TryGetValue(minute, out var minuteCount))
                                {
                                    keyCount += minuteCount;
                                }
                            }

                            rates.Add((lastItem, keyCount / lastDurationMinutes, keyCount));
                        }
                    }
                }

                double maxRate = rates.Count > 0 ? rates.Max(r => r.Rate) : 0.0;
                var itemsWithRate = new HashSet<TimeEntryItem>(rates.Select(r => r.Item));

                foreach (var item in TimelineItems)
                {
                    if (!itemsWithRate.Contains(item))
                    {
                        item.ActivityFraction = 0.0;
                        item.ActivityKeyCount = 0;
                        item.ActivityRatePerMinute = 0.0;
                    }
                }
                foreach (var (item, rate, keyCount) in rates)
                {
                    item.ActivityFraction = maxRate > 0.0 ? rate / maxRate : 0.0;
                    item.ActivityKeyCount = keyCount;
                    item.ActivityRatePerMinute = rate;
                }

                UpdateActivitySuggestion();
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Aktivitäts-Zeitleiste konnte nicht geladen werden.");
                ClearActivityData();
            }
        }

        private void ClearActivityData()
        {
            foreach (var item in TimelineItems)
            {
                item.ActivityFraction = 0.0;
                item.ActivityKeyCount = 0;
                item.ActivityRatePerMinute = 0.0;
            }

            // No counts, no suggestion.
            _minuteCounts = new Dictionary<int, long>();
            UpdateActivitySuggestion();
        }

        // -- Suggestions from the activity data ---------------------------------------------------

        private enum SuggestionKind { None, Start, End }

        // The minute counts of the open day, as LoadActivityData read them (empty = none / feature off).
        private IReadOnlyDictionary<int, long> _minuteCounts = new Dictionary<int, long>();
        private SuggestionKind _suggestionKind = SuggestionKind.None;
        private TimeSpan _suggestionTime;

        // Days whose suggestion the user dismissed with the X - for the rest of the session, also when
        // the tab of that day is closed and opened again.
        private static readonly HashSet<DateTime> DismissedSuggestionDates = new();

        // The "Jetzt" settings also decide how a suggested time is rounded.
        private static TimeSpan RoundForSuggestion(TimeSpan time) =>
            TimeRounding.Round(time, Properties.Settings.Default.NowRoundingMinutes, TimeRounding.ParseMode(Properties.Settings.Default.NowRoundingMode));

        /// <summary>
        /// Start of the day: the date is today or earlier, no row has a time yet and there was activity.
        /// Forgotten Feierabend: the date is before today, there are rows, none is "Feierabend" and the last
        /// activity (rounded) is later than the last row's time. Re-evaluated after LoadDate, after
        /// LoadActivityData (its refresh timer included) and when the rows change.
        /// </summary>
        private void UpdateActivitySuggestion()
        {
            _suggestionKind = SuggestionKind.None;
            string text = string.Empty;

            DateTime date = _viewModel.CurrentDate.Date;
            bool enabled = App.ActivityTimelineEnabled && App.ActivitySuggestionsEnabled;

            if (enabled && !_isLoading && _minuteCounts.Count > 0 && date <= DateTime.Today && !DismissedSuggestionDates.Contains(date))
            {
                if (TimelineItems.All(i => string.IsNullOrWhiteSpace(i.Time)))
                {
                    if (ActivitySuggestions.FindFirstActivity(_minuteCounts) is TimeSpan first)
                    {
                        _suggestionKind = SuggestionKind.Start;
                        _suggestionTime = RoundForSuggestion(first);
                        text = $"Erste Aktivität um {first.ToString(@"hh\:mm")} – als Arbeitsbeginn eintragen?";
                    }
                }
                else if (date < DateTime.Today && !TimelineItems.Any(i => i.IsFeierabend)
                         && TimeEntryItem.TryParseTime(TimelineItems[^1].Time, out var lastRowTime)
                         && ActivitySuggestions.FindLastActivity(_minuteCounts) is TimeSpan last)
                {
                    TimeSpan rounded = RoundForSuggestion(last);
                    if (rounded > lastRowTime)
                    {
                        _suggestionKind = SuggestionKind.End;
                        _suggestionTime = rounded;
                        text = $"Letzte Aktivität um {last.ToString(@"hh\:mm")} – als Feierabend eintragen?";
                    }
                }
            }

            if (_suggestionKind == SuggestionKind.None)
            {
                BorderActivitySuggestion.Visibility = Visibility.Collapsed;
                return;
            }

            TextActivitySuggestion.Text = text;
            ButtonApplySuggestion.ToolTip = $"Trägt {_suggestionTime.ToString(@"hh\:mm")} ein";
            BorderActivitySuggestion.Visibility = Visibility.Visible;
        }

        private void ActivitySuggestionApply_Click(object sender, RoutedEventArgs e)
        {
            if (_suggestionKind == SuggestionKind.None) return;

            string timeText = _suggestionTime.ToString(@"hh\:mm");

            if (_suggestionKind == SuggestionKind.Start)
            {
                if (TimelineItems.Count > 0)
                {
                    // Rows exist but none has a time (a blank row the user added): fill the first
                    // instead of adding a second blank one.
                    var first = TimelineItems[0];
                    first.Time = timeText;
                    if (string.IsNullOrWhiteSpace(first.Project))
                    {
                        first.Project = GetDefaultProjectForNewRow(null);
                    }
                    CommitUndoPoint();
                    FocusRowProject(first);
                }
                else
                {
                    FocusRowProject(AppendRow(timeText, GetDefaultProjectForNewRow(null)));
                }
            }
            else
            {
                AppendRow(timeText, "Feierabend");
            }

            // The rows changed, so the suggestion is stale now (and the applied one is gone).
            UpdateActivitySuggestion();
        }

        private void ActivitySuggestionDismiss_Click(object sender, RoutedEventArgs e)
        {
            DismissedSuggestionDates.Add(_viewModel.CurrentDate.Date);
            UpdateActivitySuggestion();
        }

        /// <summary>Adds a row at the end and marks the day as changed (nothing is saved).</summary>
        private TimeEntryItem AppendRow(string time, string project)
        {
            var newItem = new TimeEntryItem { Time = time, Project = project };
            newItem.PropertyChanged += TimelineItem_PropertyChanged;
            TimelineItems.Add(newItem);

            UpdateDurationsAndValidation();
            MarkAsDirty();
            UpdatePreview();
            CommitUndoPoint();
            return newItem;
        }

        /// <summary>
        /// Hover popup for the activity bar (see PopupActivityHover in the XAML) - replaces the
        /// old plain ToolTip, which had a bug worth noting: ToolTip="{Binding Converter=...}"
        /// bound to the WHOLE DataContext with no Path, and a path-less binding only refreshes
        /// on an "everything changed" notification, not on a specific property's PropertyChanged
        /// (which is what ActivityFraction/ActivityKeyCount actually raise) - so once a row's
        /// tooltip had been shown once, it never picked up later updates from LoadActivityData
        /// until the whole control (and its TimeEntryItems) got recreated by reopening the tab.
        /// Reading the values directly here at hover time, instead of via a XAML binding,
        /// sidesteps that whole class of staleness: whatever LoadActivityData last wrote onto
        /// the item is what gets shown, every time the mouse enters.
        /// </summary>
        private void ActivityBar_MouseEnter(object sender, MouseEventArgs e)
        {
            if (sender is not FrameworkElement bar || bar.DataContext is not TimeEntryItem item)
            {
                return;
            }

            if (!item.HasActivityData)
            {
                return;
            }

            TextActivityPopupKeyCount.Text = $"{item.ActivityKeyCount} Tastenanschläge";
            TextActivityPopupRate.Text = $"{item.ActivityRatePerMinute:0.0} / Min";

            PopupActivityHover.PlacementTarget = bar;
            PopupActivityHover.CustomPopupPlacementCallback = (popupSize, targetSize, offset) =>
            {
                // Opens to the right of the bar, vertically centered on it. The popup's own
                // root Grid has Margin="5" (for the drop shadow), which pushes the visible
                // arrow tip 5px further right than a raw offset would suggest - trimmed here
                // so the arrow sits snug against the bar instead of floating.
                double x = targetSize.Width + 1;
                double y = (targetSize.Height - popupSize.Height) / 2.0;
                return new CustomPopupPlacement[] { new CustomPopupPlacement(new Point(x, y), PopupPrimaryAxis.Vertical) };
            };
            PopupActivityHover.IsOpen = true;
        }

        private void ActivityBar_MouseLeave(object sender, MouseEventArgs e)
        {
            PopupActivityHover.IsOpen = false;
        }

        /// <summary>
        /// Only bothers re-querying keystroke activity on a timer while it could possibly
        /// still be changing: the feature is on AND the open day is today. A past day's
        /// activity data is immutable (nobody is typing in the past), so there's no reason to
        /// keep polling it.
        /// </summary>
        private void UpdateActivityRefreshTimer()
        {
            bool shouldRun = ShowActivityTimeline && _viewModel.CurrentDate.Date == DateTime.Today;

            if (shouldRun)
            {
                if (_activityRefreshTimer == null)
                {
                    _activityRefreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
                    _activityRefreshTimer.Tick += (s, e) => LoadActivityData();
                }
                if (!_activityRefreshTimer.IsEnabled)
                {
                    _activityRefreshTimer.Start();
                }
            }
            else
            {
                _activityRefreshTimer?.Stop();
            }
        }

        /// <summary>Reloads the project list of the autocomplete (a project was archived or restored meanwhile).</summary>
        public void RefreshAvailableProjects() => LoadAvailableProjects();

        private void LoadAvailableProjects()
        {
            string directory = _viewModel.DirectoryPath;
            var projects = DatabaseService.GetUniqueProjects(directory);
            var newSet = new HashSet<string>(projects);

            for (int i = AvailableProjects.Count - 1; i >= 0; i--)
            {
                if (!newSet.Contains(AvailableProjects[i]))
                {
                    AvailableProjects.RemoveAt(i);
                }
            }

            var existingSet = new HashSet<string>(AvailableProjects);
            foreach (var project in projects)
            {
                if (!existingSet.Contains(project))
                {
                    AvailableProjects.Add(project);
                }
            }
        }

        // Called by MainWindow whenever a project is deleted, renamed, or merged in Project
        // Management, so this already-open tab reflects the change immediately instead of
        // going stale until the tab is closed and reopened.
        //
        // On delete: the row's project NAME is left as-is (the database has already moved
        // its entries to "Gelöscht" underneath, but showing that here would erase what the
        // user typed from view for no benefit) - instead the row's existing warning badge
        // ("!" icon, otherwise only used for time-validation errors) is turned on to flag
        // that the project no longer exists.
        //
        // On rename/merge: the entries have legitimately moved to a different, still-live
        // project, so the row is relabeled to match.
        public void ReconcileProjectRename(string oldName, string newName, bool wasDeleted)
        {
            if (string.IsNullOrEmpty(oldName) || oldName.Equals(newName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            // Neither branch below is a new edit the user needs to save (the database already
            // reflects it via DeleteProject/UpdateProject/MergeProjects), so suppress the
            // dirty-tracking that TimelineItem_PropertyChanged would otherwise trigger.
            bool wasLoading = _isLoading;
            _isLoading = true;
            bool affectedThisTab = false;
            try
            {
                foreach (var item in TimelineItems)
                {
                    if (string.IsNullOrEmpty(item.Project) || !item.Project.Equals(oldName, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    affectedThisTab = true;

                    if (wasDeleted)
                    {
                        item.IsDeletedProject = true;
                    }
                    else
                    {
                        item.Project = newName;
                    }
                }
            }
            finally
            {
                _isLoading = wasLoading;
            }

            LoadAvailableProjects();

            if (affectedThisTab)
            {
                UpdateDurationsAndValidation();
                UpdatePreview();

                // The names in the history snapshots are stale now (an undo would bring back a name that
                // no longer exists): start the history over.
                ResetUndoHistory(markSaved: !_isDirty);
            }
        }

        /// <summary>Reads the open day from the database again (an absence booking or its undo changed it).</summary>
        public void Reload()
        {
            LoadDate(_viewModel.DirectoryPath, _viewModel.CurrentDate);
        }

        public void LoadDate(string directoryPath, DateTime date)
        {
            if (!PromptToSaveIfDirty())
            {
                return;
            }

            _isLoading = true;
            _viewModel.DirectoryPath = directoryPath;
            _viewModel.CurrentDate = date;
            UpdateHolidayChip();
            UpdateNowButtonVisibility();

            TimelineItems.Clear();
            var entries = _viewModel.GetEntries();

            foreach (var entry in entries)
            {
                entry.PropertyChanged += TimelineItem_PropertyChanged;
                TimelineItems.Add(entry);
            }

            LoadAvailableProjects();
            UpdateDurationsAndValidation();
            _isLoading = false;
            SetDirtyState(false);
            ResetUndoHistory(markSaved: true);
            UpdatePreview();
            LoadActivityData();
            UpdateActivityRefreshTimer();
            ShowStatusMessage($"Einträge für {date:dd.MM.yyyy} geladen.");
            Log.Information($"Datum im Editor geladen: {date:yyyy-MM-dd}");

            DateChanged?.Invoke(this, date);
        }

        // "Feiertag: {Name}" next to the buttons when the day is a public holiday of the region
        // configured in Soll-Zeiten (the config is cached by DatabaseService, so this is cheap).
        private void UpdateHolidayChip()
        {
            string? name = null;
            try
            {
                if (!string.IsNullOrEmpty(_viewModel.DirectoryPath))
                {
                    name = DatabaseService.GetTargetHoursConfig(_viewModel.DirectoryPath).GetHolidayName(_viewModel.CurrentDate);
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"Feiertag konnte nicht ermittelt werden: {ex.Message}");
            }

            TextHolidayChip.Text = name == null ? string.Empty : $"🎉 Feiertag: {name}";
            BorderHolidayChip.Visibility = name == null ? Visibility.Collapsed : Visibility.Visible;
        }

        /// <summary>Re-reads the holiday chip (the holiday settings were saved in Soll-Zeiten while this tab stayed open).</summary>
        public void RefreshHoliday() => UpdateHolidayChip();

        private void UpdateNeighborLinks()
        {
            for (int i = 0; i < TimelineItems.Count; i++)
            {
                TimelineItems[i].PreviousEntry = i > 0 ? TimelineItems[i - 1] : null;
                TimelineItems[i].NextEntry = i < TimelineItems.Count - 1 ? TimelineItems[i + 1] : null;
            }
        }

        private void TimelineItem_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (_isLoading) return;

            if (e.PropertyName == nameof(TimeEntryItem.Time) ||
                e.PropertyName == nameof(TimeEntryItem.Project))
            {
                // A real user edit to the project field supersedes any earlier "this project
                // was deleted" flag from ReconcileProjectRename - whatever they've typed now
                // is what matters going forward.
                if (e.PropertyName == nameof(TimeEntryItem.Project) && sender is TimeEntryItem editedItem)
                {
                    editedItem.IsDeletedProject = false;
                }

                UpdateDurationsAndValidation();
                MarkAsDirty();

                _previewTimer.Stop();
                _previewTimer.Start();
            }
        }

        private void UpdateDurationsAndValidation()
        {
            TimeSpan previousTime = TimeSpan.Zero;
            bool hasPrevious = false;

            for (int i = 0; i < TimelineItems.Count; i++)
            {
                var current = TimelineItems[i];
                current.ValidationError = string.Empty;
                current.IsValid = true;
                current.IsDurationWarning = false;

                if (!TimeEntryItem.TryParseTime(current.Time, out var currentTime))
                {
                    // An empty time is a not-yet-filled-in new row, not a mistake the user
                    // made - only flag the warning badge once there's actually invalid text
                    // in the field (e.g. "abc" or "99:99").
                    current.ValidationError = string.IsNullOrEmpty(current.Time)
                        ? string.Empty
                        : "Ungültige Uhrzeit (z.B. 08:00 oder 830)";
                    current.IsValid = false;
                    current.DurationText = string.Empty;
                    continue;
                }

                if (hasPrevious && currentTime < previousTime)
                {
                    current.ValidationError = "Uhrzeit liegt vor dem vorherigen Eintrag";
                    current.IsValid = false;
                }

                if (hasPrevious)
                {
                    var prev = TimelineItems[i - 1];
                    if (prev.IsValid)
                    {
                        var duration = currentTime - previousTime;
                        if (duration < TimeSpan.Zero)
                        {
                            prev.DurationText = "Error";
                            prev.IsDurationWarning = true;
                        }
                        else
                        {
                            prev.DurationText = TimeHelper.FormatTimeSpan(duration);
                            prev.IsDurationWarning = false;
                        }
                    }
                    else
                    {
                        prev.DurationText = string.Empty;
                    }
                }

                previousTime = currentTime;
                hasPrevious = true;
            }

            if (TimelineItems.Count > 0)
            {
                var last = TimelineItems[^1];
                last.DurationText = last.IsFeierabend ? "Ende" : "Aktiv";
                last.IsDurationWarning = false;
            }
        }

        /// <summary>
        /// Copies a row's duration badge text (e.g. "08:15") to the clipboard when clicked.
        /// The button is IsEnabled="{Binding IsCopyableDuration}" (see TimeEntryItem), so this
        /// only ever fires for rows with a real duration - placeholder states like "Aktiv",
        /// "Ende", "Error" or an empty badge leave the button disabled and unclickable. The
        /// IsCopyableDuration re-check here is just defense in depth.
        /// </summary>
        private void DurationBadge_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement element || element.DataContext is not TimeEntryItem entry)
            {
                return;
            }

            string durationText = entry.DurationText;
            if (!entry.IsCopyableDuration)
            {
                return;
            }

            try
            {
                Clipboard.SetText(durationText);
                ToastService.Success($"Dauer {durationText} in Zwischenablage kopiert");
            }
            catch (Exception ex)
            {
                Log.Warning($"Fehler beim Kopieren der Dauer in die Zwischenablage: {ex.Message}");
            }
        }

        /// <summary>
        /// Called by MainWindow when the user starts dragging a window edge/corner
        /// (WM_ENTERSIZEMOVE). Collapsing TimelineItemsControl means WPF has nothing
        /// expensive to measure/arrange for the many WM_SIZE messages that follow during the
        /// drag - profiling showed the lag wasn't any single element, but the sheer number of
        /// full layout passes WPF runs (one per WM_SIZE) against the timeline's ~12+
        /// elements per row. The Grid it lives in (Grid.Row="2", Height="*") keeps its slot
        /// either way, so nothing else in the editor reflows - the timeline area is just
        /// briefly blank for the duration of the drag, then reappears instantly once it ends.
        /// </summary>
        public void BeginResizeSuspend()
        {
            TimelineItemsControl.Visibility = Visibility.Collapsed;
            TimelineResizePlaceholder.Visibility = Visibility.Visible;
        }

        /// <summary>
        /// Called by MainWindow when the drag ends (WM_EXITSIZEMOVE). Restoring visibility
        /// lets the timeline lay out once, at the final size, instead of on every
        /// intermediate size during the drag.
        /// </summary>
        public void EndResizeSuspend()
        {
            TimelineResizePlaceholder.Visibility = Visibility.Collapsed;
            TimelineItemsControl.Visibility = Visibility.Visible;
        }

        private void ButtonSave_Click(object sender, RoutedEventArgs e)
        {
            SaveCurrentFile();
        }

        // Saving must not miss an edit that is still only in a control. The project ComboBoxes
        // push every keystroke to their row (UpdateSourceTrigger=PropertyChanged), so the only
        // value that can be pending is in the FOCUSED field: the time TextBox commits on
        // LostFocus, and Ctrl+S keeps the focus where it is - so a time typed and saved with
        // Ctrl+S used to be saved as the old value. Commit that one field the same way leaving it
        // would. (This replaced a loop that scrolled every row into view with a forced layout
        // pass per row on every save.)
        private void CommitAllPendingEdits()
        {
            if (Keyboard.FocusedElement is not DependencyObject focused || !IsAncestorOf(focused))
            {
                return;
            }

            // Only the time field: the ComboBox's inner text box is a TextBox with the row as its
            // DataContext too.
            if (focused is TextBox textBox && textBox.DataContext is TimeEntryItem timeItem
                && textBox.GetBindingExpression(TextBox.TextProperty) is { } timeBinding
                && timeBinding.ParentBinding.Path?.Path == nameof(TimeEntryItem.Time))
            {
                timeBinding.UpdateSource();
                // Same normalization as TimeTextBox_LostFocus ("830" -> "08:30", rounded).
                // Rounded only when the text was changed since the box got focus (see IsTimeEditedSinceFocus).
                if (IsTimeEditedSinceFocus(timeItem) && TimeEntryItem.TryParseTime(timeItem.Time, out var ts))
                {
                    timeItem.Time = RoundTimeSpan(ts).ToString(@"hh\:mm");
                }
                return;
            }

            // Focus inside an editable project ComboBox (its inner PART_EditableTextBox): take the
            // typed text, as the old loop did for every row.
            DependencyObject? current = focused;
            while (current != null && current is not ComboBox)
            {
                current = VisualTreeHelper.GetParent(current);
            }
            if (current is ComboBox comboBox && comboBox.DataContext is TimeEntryItem projectItem
                && comboBox.Template.FindName("PART_EditableTextBox", comboBox) is TextBox editableTextBox)
            {
                projectItem.Project = editableTextBox.Text;
            }
        }

        public bool SaveCurrentFile()
        {
            CommitAllPendingEdits();
            CommitUndoPoint();

            string dateFormatted = _viewModel.CurrentDate.ToString("dd.MM.yyyy");

            if (!_isDirty)
            {
                ToastService.Success($"Einträge vom {dateFormatted} bereits gespeichert.");
                return true;
            }

            var entries = TimelineItems.ToList();
            var stateToSave = CaptureState();

            if (_viewModel.SaveEntries(entries))
            {
                SetDirtyState(false);
                _savedState = stateToSave;
                ToastService.Success($"Einträge vom {dateFormatted} gespeichert.");
                LoadAvailableProjects();
                Saved?.Invoke(this, EventArgs.Empty);
                return true;
            }
            else
            {
                CustomMessageBox.Show(Window.GetWindow(this), "Fehler beim Speichern der Einträge.", "Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }

        private void PreviewTimer_Tick(object? sender, EventArgs e)
        {
            _previewTimer.Stop();
            UpdatePreview();
            UpdateUndoButtons();
            // Recomputed on the same debounced timer as the preview, not on every keystroke -
            // an edited Time shifts that row's interval boundaries, so the activity bars
            // (which are computed from ALL rows' Time values, see LoadActivityData) can go
            // stale otherwise. Cheap no-op when the feature is off.
            LoadActivityData();
        }

        private void UpdatePreview()
        {
            try
            {
                var (workTotal, breakTotal) = TextEditorViewModel.CalculateWorkAndBreakDuration(TimelineItems.ToList());
                if (TextBlockTotalTime != null)
                {
                    TextBlockTotalTime.Text = $"Arbeitszeit: {TimeHelper.FormatTimeSpan(workTotal)} h";
                }

                if (BorderArbZgWarning != null && TextArbZgWarningMessage != null)
                {
                    if (Properties.Settings.Default.EnableBreakWarnings && workTotal > TimeSpan.Zero)
                    {
                        var warning = ArbZgHelper.CheckRules(workTotal, breakTotal);
                        if (warning.HasWarning)
                        {
                            BorderArbZgWarning.Visibility = Visibility.Visible;
                            TextArbZgWarningMessage.Text = warning.Message;

                            if (warning.IsSevere)
                            {
                                BorderArbZgWarning.Background = (Brush)FindResource("ErrorBadgeBackgroundBrush");
                                BorderArbZgWarning.BorderBrush = (Brush)FindResource("ErrorBrush");
                                TextArbZgWarningMessage.Foreground = (Brush)FindResource("ErrorBrush");
                            }
                            else
                            {
                                BorderArbZgWarning.Background = (Brush)FindResource("WarningBadgeBackgroundBrush");
                                BorderArbZgWarning.BorderBrush = (Brush)FindResource("WarningBrush");
                                TextArbZgWarningMessage.Foreground = (Brush)FindResource("WarningBrush");
                            }
                        }
                        else
                        {
                            BorderArbZgWarning.Visibility = Visibility.Collapsed;
                        }
                    }
                    else
                    {
                        BorderArbZgWarning.Visibility = Visibility.Collapsed;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"Vorschau konnte nicht erstellt werden: {ex.Message}");
            }
        }

        private void MarkAsDirty()
        {
            if (!_isDirty)
            {
                SetDirtyState(true);
            }
        }

        private void SetDirtyState(bool isDirty)
        {
            _isDirty = isDirty;
            if (SavedBadge != null && UnsavedBadge != null)
            {
                SavedBadge.Visibility = isDirty ? Visibility.Collapsed : Visibility.Visible;
                UnsavedBadge.Visibility = isDirty ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void ShowStatusMessage(string message)
        {
            TextBlockStatus.Text = message;

            if (_statusTimer == null)
            {
                _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
                _statusTimer.Tick += (s, ev) =>
                {
                    _statusTimer.Stop();
                    TextBlockStatus.Text = string.Empty;
                };
            }

            _statusTimer.Stop();
            _statusTimer.Start();
        }

        public bool PromptToSaveIfDirty()
        {
            if (!_isDirty) return true;

            var window = Window.GetWindow(this);
            var result = CustomMessageBox.Show(
                window,
                $"Möchten Sie die Änderungen für {_viewModel.CurrentDate:dd.MM.yyyy} speichern?",
                "Ungespeicherte Änderungen",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                return SaveCurrentFile();
            }
            else if (result == MessageBoxResult.No)
            {
                return true;
            }
            return false;
        }

        // The editor's automatic rounding of a typed time (Einstellungen > Automatische Zeitrundung):
        // to the nearest step, never past 23:59.
        private static TimeSpan RoundTimeSpan(TimeSpan ts) =>
            TimeRounding.Round(ts, Properties.Settings.Default.TimeRoundingMinutes, RoundingMode.Nearest);

        // -- Undo / redo ------------------------------------------------------------------------------
        // The history works on commit points, not keystrokes (the project box pushes every keystroke to
        // its row): a field losing focus, a row added/inserted/deleted, "Jetzt", a suggestion applied.
        // _lastCommittedState is the state at the last commit point; at the next one, if the rows differ,
        // it is pushed as an undo step. _savedState is what is stored in the database, so undoing back to it
        // makes the day clean again.

        private readonly EditorUndoStack _undoStack = new();
        private IReadOnlyList<(string Time, string Project)> _lastCommittedState = Array.Empty<(string, string)>();
        private IReadOnlyList<(string Time, string Project)> _savedState = Array.Empty<(string, string)>();

        private IReadOnlyList<(string Time, string Project)> CaptureState() =>
            TimelineItems.Select(i => (i.Time ?? string.Empty, i.Project ?? string.Empty)).ToList();

        private void CommitUndoPoint()
        {
            if (_isLoading) return;

            var current = CaptureState();
            if (!EditorUndoStack.AreEqual(current, _lastCommittedState))
            {
                _undoStack.Commit(_lastCommittedState);
                _lastCommittedState = current;
            }
            UpdateUndoButtons();
        }

        // markSaved: the rows as they are now are what the database holds (a freshly loaded day).
        private void ResetUndoHistory(bool markSaved)
        {
            _undoStack.Clear();
            _lastCommittedState = CaptureState();
            if (markSaved) _savedState = _lastCommittedState;
            UpdateUndoButtons();
        }

        private void UpdateUndoButtons()
        {
            if (ButtonUndo == null || ButtonRedo == null) return;

            // Typing that is not at a commit point yet can already be undone (it becomes a step first).
            ButtonUndo.IsEnabled = _undoStack.CanUndo || !EditorUndoStack.AreEqual(CaptureState(), _lastCommittedState);
            ButtonRedo.IsEnabled = _undoStack.CanRedo;
        }

        private void OnEditorPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Z && e.Key != Key.Y) return;

            ModifierKeys modifiers = Keyboard.Modifiers;
            bool undo = e.Key == Key.Z && modifiers == ModifierKeys.Control;
            bool redo = (e.Key == Key.Y && modifiers == ModifierKeys.Control)
                        || (e.Key == Key.Z && modifiers == (ModifierKeys.Control | ModifierKeys.Shift));
            if (!undo && !redo) return;

            if (undo) UndoEditor(); else RedoEditor();
            e.Handled = true;
        }

        private void UndoButton_Click(object sender, RoutedEventArgs e) => UndoEditor();

        private void RedoButton_Click(object sender, RoutedEventArgs e) => RedoEditor();

        public void UndoEditor()
        {
            // Typing in the focused field counts: it is committed first, so Strg+Z while typing reverts that field.
            CommitAllPendingEdits();
            CommitUndoPoint();

            var restored = _undoStack.Undo(CaptureState());
            if (restored != null) RestoreState(restored);
        }

        public void RedoEditor()
        {
            CommitAllPendingEdits();
            CommitUndoPoint();

            var restored = _undoStack.Redo(CaptureState());
            if (restored != null) RestoreState(restored);
        }

        // Puts the rows back IN PLACE: the existing items get the old time/project and rows are only
        // removed or added at the end - no Items.Refresh() (performance rule 13: it re-creates every
        // visible row). The PropertyChanged reactions (dirty, preview timer, "deleted project" flag) are
        // suppressed like during LoadDate.
        private void RestoreState(IReadOnlyList<(string Time, string Project)> state)
        {
            bool wasLoading = _isLoading;
            _isLoading = true;
            try
            {
                while (TimelineItems.Count > state.Count)
                {
                    TimelineItems.RemoveAt(TimelineItems.Count - 1);
                }

                for (int i = 0; i < TimelineItems.Count; i++)
                {
                    var item = TimelineItems[i];
                    if (!string.Equals(item.Time, state[i].Time, StringComparison.Ordinal)) item.Time = state[i].Time;
                    if (!string.Equals(item.Project, state[i].Project, StringComparison.Ordinal))
                    {
                        item.Project = state[i].Project;
                        item.IsDeletedProject = false;
                    }
                }

                while (TimelineItems.Count < state.Count)
                {
                    var added = new TimeEntryItem { Time = state[TimelineItems.Count].Time, Project = state[TimelineItems.Count].Project };
                    added.PropertyChanged += TimelineItem_PropertyChanged;
                    TimelineItems.Add(added);
                }
            }
            finally
            {
                _isLoading = wasLoading;
            }

            // The time box that has the focus must not take the restored value for something the user typed
            // (the rounding of an edited box, see IsTimeEditedSinceFocus).
            if (_timeFocusItem != null)
            {
                _timeFocusText = _timeFocusItem.Time;
            }

            _lastCommittedState = state;
            UpdateDurationsAndValidation();
            UpdatePreview();
            LoadActivityData();   // the activity bars are computed from the rows' times
            SetDirtyState(!EditorUndoStack.AreEqual(state, _savedState));
            UpdateUndoButtons();
        }

        // -- "Jetzt" ------------------------------------------------------------------------------

        private void UpdateNowButtonVisibility()
        {
            ButtonNow.Visibility = _viewModel.CurrentDate.Date == DateTime.Today ? Visibility.Visible : Visibility.Collapsed;
        }

        private void NowButton_Click(object sender, RoutedEventArgs e)
        {
            InsertNow();
        }

        /// <summary>
        /// Enters the current time, rounded per the "Jetzt" settings: into the last row when that has no
        /// time yet, otherwise as a new row when the time is later than the last row's; if it is not
        /// later (e.g. rounded down right after an entry) nothing is added and the last row is focused.
        /// </summary>
        private void InsertNow()
        {
            // The editor may have stayed open past midnight: it no longer shows today.
            UpdateNowButtonVisibility();
            if (_viewModel.CurrentDate.Date != DateTime.Today) return;

            CommitAllPendingEdits();

            var mode = TimeRounding.ParseMode(Properties.Settings.Default.NowRoundingMode);
            TimeSpan now = TimeRounding.Round(DateTime.Now.TimeOfDay, Properties.Settings.Default.NowRoundingMinutes, mode);
            string nowText = now.ToString(@"hh\:mm");

            var last = TimelineItems.Count > 0 ? TimelineItems[^1] : null;

            if (last != null && string.IsNullOrWhiteSpace(last.Time))
            {
                last.Time = nowText;
                CommitUndoPoint();
                FocusRowProject(last);
                return;
            }

            if (last != null)
            {
                if (!TimeEntryItem.TryParseTime(last.Time, out var lastTime))
                {
                    ShowStatusMessage("Der letzte Eintrag hat keine gültige Uhrzeit.");
                    FocusRowTime(last);
                    return;
                }

                if (now <= lastTime)
                {
                    ShowStatusMessage($"Letzter Eintrag ist bereits {lastTime.ToString(@"hh\:mm")}");
                    FocusRowProject(last);
                    return;
                }
            }

            FocusRowProject(AppendRow(nowText, GetDefaultProjectForNewRow(last)));
        }

        /// <summary>The rows as the editor holds them right now (saved or not), for the edge tracker.</summary>
        public IReadOnlyList<(string Time, string Project)> GetRowsSnapshot() => CaptureState();

        /// <summary>
        /// The edge tracker's "switch to <paramref name="project"/> at <paramref name="time"/>" on this editor's
        /// rows (used while the day has unsaved changes here, so the tracker never writes behind them). Same rules
        /// as on the database (<see cref="LiveTracker.Plan"/>); the day becomes dirty, nothing is saved, and the
        /// change is one undo step. Focus is not touched: the user is working in another window.
        /// </summary>
        public TrackerEdit ApplyTrackerEntry(TimeSpan time, string project)
        {
            CommitAllPendingEdits();
            CommitUndoPoint();

            var edit = LiveTracker.Plan(CaptureState(), time, project);
            string timeText = LiveTracker.Format(edit.Time);
            var last = TimelineItems.Count > 0 ? TimelineItems[^1] : null;

            switch (edit.Kind)
            {
                case TrackerEditKind.Appended:
                    AppendRow(timeText, project.Trim());
                    break;
                case TrackerEditKind.FilledLast when last != null:
                    last.Time = timeText;
                    last.Project = project.Trim();
                    break;
                case TrackerEditKind.ChangedLastProject when last != null:
                    last.Project = project.Trim();
                    break;
                case TrackerEditKind.MovedFeierabend when last != null:
                    last.Time = timeText;
                    break;
            }

            if (edit.Kind != TrackerEditKind.Unchanged)
            {
                MarkAsDirty();
                CommitUndoPoint();
            }
            return edit;
        }

        // The time boxes round what the user TYPED when they lose focus. Without a check they would
        // also round an untouched value just by tabbing through it - a "Jetzt" value of 08:07 (rounding
        // "Nicht runden") would become 08:05 with an editor rounding of 5 minutes. So the text is
        // remembered when a box gets focus and rounding happens only if it changed since.
        private TimeEntryItem? _timeFocusItem;
        private string? _timeFocusText;

        private void TimeTextBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (sender is TextBox textBox && textBox.DataContext is TimeEntryItem item)
            {
                _timeFocusItem = item;
                _timeFocusText = item.Time;
            }
        }

        private bool IsTimeEditedSinceFocus(TimeEntryItem item) =>
            !ReferenceEquals(item, _timeFocusItem) || !string.Equals(item.Time, _timeFocusText, StringComparison.Ordinal);

        private string GetDefaultProjectForNewRow(TimeEntryItem? precedingItem = null)
        {
            string mode = Properties.Settings.Default.DefaultProjectMode ?? "None";
            if (string.Equals(mode, "LastUsed", StringComparison.OrdinalIgnoreCase))
            {
                if (precedingItem != null && !string.IsNullOrWhiteSpace(precedingItem.Project))
                {
                    return precedingItem.Project;
                }
                var lastWithProject = TimelineItems.LastOrDefault(i => !string.IsNullOrWhiteSpace(i.Project));
                if (lastWithProject != null) return lastWithProject.Project;
            }
            else if (string.Equals(mode, "Custom", StringComparison.OrdinalIgnoreCase))
            {
                return Properties.Settings.Default.DefaultCustomProject ?? "Allgemein";
            }
            return string.Empty;
        }

        private void TimeTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (sender is TextBox textBox && textBox.DataContext is TimeEntryItem item)
            {
                // Make sure the typed text is in the row before comparing it with the text at focus.
                textBox.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();

                if (IsTimeEditedSinceFocus(item) && TimeEntryItem.TryParseTime(item.Time, out var ts))
                {
                    ts = RoundTimeSpan(ts);
                    item.Time = ts.ToString(@"hh\:mm");
                }

                CommitUndoPoint();
            }
        }

        private void TimeTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                HandleTimeInputConfirm(sender, e);
            }
        }

        private void TimeTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                HandleTimeInputConfirm(sender, e);
            }
        }

        private void HandleTimeInputConfirm(object sender, KeyEventArgs e)
        {
            if (sender is TextBox textBox && textBox.DataContext is TimeEntryItem item)
            {
                var expression = textBox.GetBindingExpression(TextBox.TextProperty);
                expression?.UpdateSource();

                if (TimeEntryItem.TryParseTime(item.Time, out var ts))
                {
                    item.Time = ts.ToString(@"hh\:mm");
                }

                FocusRowProject(item);
                e.Handled = true;
            }
        }

        private void ProjectComboBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                HandleProjectInputConfirm(sender, e);
            }
        }

        private void ProjectComboBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Tab || e.Key == Key.Enter)
            {
                HandleProjectInputConfirm(sender, e);
            }
        }

        private void HandleProjectInputConfirm(object sender, KeyEventArgs e)
        {
            if (sender is ComboBox comboBox && comboBox.DataContext is TimeEntryItem item)
            {
                TextBox? editableTextBox = comboBox.Template.FindName("PART_EditableTextBox", comboBox) as TextBox;

                string confirmedText = string.Empty;
                if (comboBox.SelectedItem != null)
                {
                    confirmedText = comboBox.SelectedItem.ToString() ?? string.Empty;
                }
                else if (editableTextBox != null)
                {
                    confirmedText = editableTextBox.Text;
                }
                else
                {
                    confirmedText = comboBox.Text;
                }

                if (string.IsNullOrEmpty(confirmedText) && editableTextBox != null)
                {
                    confirmedText = editableTextBox.Text;
                }

                item.Project = confirmedText;
                comboBox.Text = confirmedText;
                CommitUndoPoint();

                if (editableTextBox != null)
                {
                    editableTextBox.Text = confirmedText;
                    // Clear autocomplete selection highlight and position caret at end of text
                    editableTextBox.Select(confirmedText.Length, 0);
                    editableTextBox.CaretIndex = confirmedText.Length;
                }

                comboBox.IsDropDownOpen = false;

                int index = TimelineItems.IndexOf(item);

                if (e.Key == Key.Tab)
                {
                    if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
                    {
                        FocusRowTime(item);
                    }
                    else if (index >= 0 && index < TimelineItems.Count - 1)
                    {
                        // Tab accepts autocomplete and moves to next existing row
                        FocusRowTime(TimelineItems[index + 1]);
                    }
                    else if (editableTextBox != null)
                    {
                        // On last row, clear selection explicitly so text is visibly committed and unhighlighted
                        editableTextBox.Select(confirmedText.Length, 0);
                    }
                }
                else if (e.Key == Key.Enter)
                {
                    if (index == TimelineItems.Count - 1)
                    {
                        // Enter accepts autocomplete AND creates a new entry on the last row
                        AddNewEntryAndFocus();
                    }
                    else if (index >= 0 && index < TimelineItems.Count - 1)
                    {
                        FocusRowTime(TimelineItems[index + 1]);
                    }
                }

                e.Handled = true;
            }
        }

        private void ProjectComboBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (sender is ComboBox comboBox && comboBox.DataContext is TimeEntryItem item)
            {
                var expression = comboBox.GetBindingExpression(ComboBox.TextProperty);
                expression?.UpdateSource();
                CommitUndoPoint();
            }
        }

        private void InsertEntryButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.DataContext is TimeEntryItem item)
            {
                int index = TimelineItems.IndexOf(item);
                if (index >= 0)
                {
                    var newItem = new TimeEntryItem { Time = string.Empty, Project = GetDefaultProjectForNewRow(item) };
                    newItem.PropertyChanged += TimelineItem_PropertyChanged;
                    TimelineItems.Insert(index + 1, newItem);

                    UpdateDurationsAndValidation();
                    MarkAsDirty();
                    UpdatePreview();
                    CommitUndoPoint();

                    FocusRowTime(newItem);
                }
            }
        }

        private void DeleteEntryButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.DataContext is TimeEntryItem item)
            {
                int index = TimelineItems.IndexOf(item);
                TimelineItems.Remove(item);
                UpdateDurationsAndValidation();
                MarkAsDirty();
                UpdatePreview();
                CommitUndoPoint();

                if (TimelineItems.Count > 0)
                {
                    int targetIndex = Math.Clamp(index, 0, TimelineItems.Count - 1);
                    FocusRowTime(TimelineItems[targetIndex]);
                }
                else
                {
                    Focus();
                }
            }
        }

        private void AddEntryButton_Click(object sender, RoutedEventArgs e)
        {
            AddNewEntryAndFocus();
        }

        private void AddNewEntryAndFocus()
        {
            string initialTime = string.Empty;
            TimeEntryItem? lastItem = null;

            if (TimelineItems.Count > 0)
            {
                lastItem = TimelineItems[^1];
                if (TimeEntryItem.TryParseTime(lastItem.Time, out var ts))
                {
                    initialTime = ts.ToString(@"hh\:mm");
                }
            }

            var newItem = new TimeEntryItem { Time = initialTime, Project = GetDefaultProjectForNewRow(lastItem) };
            newItem.PropertyChanged += TimelineItem_PropertyChanged;
            TimelineItems.Add(newItem);

            UpdateDurationsAndValidation();
            MarkAsDirty();
            UpdatePreview();
            CommitUndoPoint();

            FocusRowTime(newItem);
        }

        private void FocusRowTime(TimeEntryItem item)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                // With virtualization, a newly inserted row may not have a realized
                // container yet (e.g. it landed below the current viewport) - scroll it
                // into view first so the panel creates its container before we look it up.
                ScrollTimelineItemIntoView(item);

                var container = FindVisualChildByDataContext(TimelineItemsControl, item);
                if (container != null)
                {
                    var textBox = FindVisualChild<TextBox>(container);
                    if (textBox != null)
                    {
                        textBox.Focus();
                        textBox.SelectAll();
                    }
                }
            }));
        }

        private void FocusRowProject(TimeEntryItem item)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                // Same virtualization consideration as FocusRowTime above.
                ScrollTimelineItemIntoView(item);

                var container = FindVisualChildByDataContext(TimelineItemsControl, item);
                if (container != null)
                {
                    var comboBox = FindVisualChild<ComboBox>(container);
                    if (comboBox != null)
                    {
                        comboBox.Focus();
                        var editableTextBox = comboBox.Template.FindName("PART_EditableTextBox", comboBox) as TextBox;
                        editableTextBox?.Focus();
                        editableTextBox?.SelectAll();
                    }
                }
            }));
        }

        /// <summary>
        /// TimelineItemsControl is a plain ItemsControl (not a Selector), so it has no
        /// built-in ScrollIntoView. With virtualization enabled, a row that isn't currently
        /// realized has no container at all, so callers that need to find a row's container
        /// (CommitAllPendingEdits, FocusRowTime, FocusRowProject) must force it into view
        /// first via the BringIntoViewStackPanel item panel, then let layout catch up.
        /// </summary>
        private void ScrollTimelineItemIntoView(TimeEntryItem item)
        {
            int index = TimelineItems.IndexOf(item);
            if (index < 0) return;

            if (FindVisualChild<BringIntoViewStackPanel>(TimelineItemsControl) is BringIntoViewStackPanel panel)
            {
                panel.BringIndexIntoViewPublic(index);
                TimelineItemsControl.UpdateLayout();
            }
        }

        private DependencyObject? FindVisualChildByDataContext(DependencyObject parent, object dataContext)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is FrameworkElement fe && fe.DataContext == dataContext)
                {
                    return child;
                }

                var descendant = FindVisualChildByDataContext(child, dataContext);
                if (descendant != null) return descendant;
            }
            return null;
        }

        private T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T typedChild)
                {
                    return typedChild;
                }
                var descendant = FindVisualChild<T>(child);
                if (descendant != null) return descendant;
            }
            return null;
        }
    }
}
