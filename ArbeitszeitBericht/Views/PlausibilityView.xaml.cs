using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Services;
using Serilog;

namespace ArbeitszeitBericht.Views
{
    /// <summary>One line of the findings list.</summary>
    public sealed class PlausibilityRowItem
    {
        private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

        public PlausibilityRowItem(PlausibilityFinding finding)
        {
            this.Finding = finding;
        }

        public PlausibilityFinding Finding { get; }
        public DateTime Date => this.Finding.Date;
        public string DateText => this.Finding.Date.ToString("ddd dd.MM.yyyy", German);
        public PlausibilitySeverity Severity => this.Finding.Severity;
        public int SeverityOrder => (int)this.Finding.Severity;
        public string SeverityText => PlausibilityCheck.SeverityTitle(this.Finding.Severity);
        public string RuleTitle => PlausibilityCheck.Title(this.Finding.Rule);
        public string Message => this.Finding.Message;

        public IconKind IconKind => this.Finding.Severity switch
        {
            PlausibilitySeverity.Error => IconKind.Error,
            PlausibilitySeverity.Warning => IconKind.Warning,
            _ => IconKind.Info
        };
    }

    /// <summary>
    /// "Datenprüfung": lists the findings of <see cref="PlausibilityCheck"/> for a period. The check runs on a
    /// background thread (<see cref="PlausibilityService.Check"/>, one range read, cancelled by a newer run).
    /// It is stale after any save in the app (<see cref="MarkStale"/>, called from MainWindow.RefreshDashboardIfValid):
    /// the next <see cref="InitializeData"/> (every time the view is shown) re-checks, and a stale mark while the view
    /// is on screen re-checks at once. A change of the rule settings or of the database also re-checks.
    /// The XAML constructor does no database work.
    /// </summary>
    public partial class PlausibilityView : UserControl
    {
        private string _path = string.Empty;
        private bool _initialized;
        private bool _suppress;

        private bool _stale = true;
        private int _dataVersion;
        private string _checkedKey = string.Empty;
        private CancellationTokenSource? _cts;

        private List<PlausibilityFinding> _all = [];
        private string _periodText = string.Empty;

        // The preset period follows today (a new week/month/year when the app runs past its end) until the user
        // navigates to another period with the ‹ › buttons; navigating back to the current one makes it follow again.
        private bool _followToday = true;

        // The rule filter: the rules whose findings are NOT shown. Display only (every rule always runs), so a change
        // needs no re-check. Set by a right-click on the "Regel" column; remembered across sessions.
        private readonly HashSet<PlausibilityRule> _hiddenRules = [];

        /// <summary>Raised to open a day in the editor (double click, Enter, "Im Editor öffnen").</summary>
        public event EventHandler<DateTime>? OpenEditorRequested;

        public PlausibilityView()
        {
            InitializeComponent();
            SetPeriodToPreset("Monat");
            _hiddenRules.UnionWith(PlausibilityService.HiddenRulesFromSettings());
            UpdateRuleHeader();
        }

        // ------------------------------------------------------------------ host API

        /// <summary>Called by the host every time the view is shown.</summary>
        public void InitializeData(string databasePath)
        {
            bool pathChanged = !string.Equals(_path, databasePath, StringComparison.OrdinalIgnoreCase);
            _path = databasePath;
            _initialized = true;

            // The app can run past midnight / into a new month: a selected preset follows today.
            bool periodChanged = RefreshPresetPeriod();

            if (_stale || pathChanged || periodChanged || OptionsKey() != _checkedKey)
            {
                _ = RunCheckAsync();
            }
        }

        private bool RefreshPresetPeriod()
        {
            if (!_followToday) return false;

            foreach (var radio in new[] { RadioPresetWoche, RadioPresetMonat, RadioPresetJahr })
            {
                if (radio.IsChecked != true || radio.Tag is not string preset) continue;

                var (from, to) = PeriodOf(preset, DateTime.Today);
                if (DatePickerFrom.SelectedDate == from && DatePickerTo.SelectedDate == to) return false;
                SetPickers(from, to);
                return true;
            }
            return false;
        }

        /// <summary>The stored data changed (a save anywhere in the app): re-check at the next show, or now when on screen.</summary>
        public void MarkStale()
        {
            _dataVersion++;
            _stale = true;
            if (_initialized && IsVisible)
            {
                _ = RunCheckAsync();
            }
        }

        // ------------------------------------------------------------------ period

        private static (DateTime From, DateTime To) PeriodOf(string preset, DateTime today)
        {
            switch (preset)
            {
                case "Woche":
                    int back = ((int)today.DayOfWeek + 6) % 7; // Monday = 0
                    var monday = today.AddDays(-back);
                    return (monday, monday.AddDays(6));
                case "Jahr":
                    return (new DateTime(today.Year, 1, 1), new DateTime(today.Year, 12, 31));
                default:
                    var first = new DateTime(today.Year, today.Month, 1);
                    return (first, first.AddMonths(1).AddDays(-1));
            }
        }

        private void SetPeriodToPreset(string preset)
        {
            var (from, to) = PeriodOf(preset, DateTime.Today);
            SetPickers(from, to);
        }

        private void SetPickers(DateTime from, DateTime to)
        {
            _suppress = true;
            try
            {
                DatePickerFrom.SelectedDate = from;
                DatePickerTo.SelectedDate = to;
            }
            finally
            {
                _suppress = false;
            }
        }

        private void RadioPreset_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not RadioButton { Tag: string preset }) return;

            _followToday = true;
            if (preset != "Alle") SetPeriodToPreset(preset);
            UpdateNavigatorState();
            _ = RunCheckAsync();
        }

        private void DatePicker_SelectedDateChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (_suppress) return;

            // A date picked by hand is a custom period: no preset is selected any more.
            foreach (var radio in new[] { RadioPresetWoche, RadioPresetMonat, RadioPresetJahr, RadioPresetAlle })
            {
                radio.IsChecked = false;
            }
            UpdateNavigatorState();

            if (DatePickerFrom.SelectedDate.HasValue && DatePickerTo.SelectedDate.HasValue)
            {
                _ = RunCheckAsync();
            }
        }

        // ------------------------------------------------------------------ navigator

        /// <summary>"Alle" spans the whole history: there is no previous or next period to go to.</summary>
        private void UpdateNavigatorState()
        {
            bool enabled = RadioPresetAlle.IsChecked != true;
            ButtonPreviousPeriod.IsEnabled = enabled;
            ButtonNextPeriod.IsEnabled = enabled;
            ButtonTodayPeriod.IsEnabled = enabled;
        }

        private void ButtonPreviousPeriod_Click(object sender, RoutedEventArgs e) => StepPeriod(-1);

        private void ButtonNextPeriod_Click(object sender, RoutedEventArgs e) => StepPeriod(1);

        private void ButtonTodayPeriod_Click(object sender, RoutedEventArgs e)
        {
            if (DatePickerFrom.SelectedDate is not { } from || DatePickerTo.SelectedDate is not { } to) return;

            // The period of the same kind that contains today (a custom range becomes today).
            var (newFrom, newTo) = PeriodSelection.ContainingToday(from, to, DateTime.Today);
            GoToPeriod(newFrom, newTo);
        }

        private void StepPeriod(int direction)
        {
            if (DatePickerFrom.SelectedDate is not { } from || DatePickerTo.SelectedDate is not { } to) return;

            // The same step as the dashboard: a week/month/year by one unit, any other range by its own length.
            var (newFrom, newTo) = PeriodSelection.Step(from, to, direction);
            GoToPeriod(newFrom, newTo);
        }

        private void GoToPeriod(DateTime from, DateTime to)
        {
            if (DatePickerFrom.SelectedDate == from && DatePickerTo.SelectedDate == to) return;

            DateTime today = DateTime.Today;
            _followToday = from <= today && today <= to;
            SetPickers(from, to);
            _ = RunCheckAsync();
        }

        // ------------------------------------------------------------------ the check

        private static string OptionsKey() =>
            Properties.Settings.Default.PlausibilityLongBlockHours.ToString("R", CultureInfo.InvariantCulture);

        private async Task RunCheckAsync()
        {
            _cts?.Cancel();
            var cts = new CancellationTokenSource();
            _cts = cts;
            var token = cts.Token;

            string path = _path;
            if (string.IsNullOrWhiteSpace(path) || !DatabaseService.DatabaseExists(path))
            {
                _all = [];
                ShowState(IconKind.Warning, "WarningBrush", "Keine Datenbank ausgewählt",
                    "Wählen Sie unter Einstellungen > Daten & Verknüpfungen eine Datenbank aus.", showIcon: true);
                DataGridFindings.ItemsSource = null;
                UpdateCounts();
                TextFooter.Text = string.Empty;
                _checkedKey = OptionsKey();
                return;
            }

            var options = PlausibilityService.OptionsFromSettings();
            string key = OptionsKey();
            int version = _dataVersion;
            DateTime today = DateTime.Today;
            bool all = RadioPresetAlle.IsChecked == true;
            DateTime customFrom = DatePickerFrom.SelectedDate ?? today;
            DateTime customTo = DatePickerTo.SelectedDate ?? today;

            DataGridFindings.ItemsSource = null;
            ShowState(IconKind.Refresh, "SecondaryTextBrush", "Daten werden geprüft …", string.Empty, showIcon: false);
            ButtonOpenEditor.IsEnabled = false;

            try
            {
                var result = await Task.Run(() =>
                {
                    DateTime from = customFrom, to = customTo;
                    if (all)
                    {
                        from = DatabaseService.GetEarliestEntryDate(path) ?? today;
                        to = today;
                    }
                    var findings = PlausibilityService.Check(path, from, to, today, options, token);
                    return (from, to, findings);
                }, token);

                // A newer run took over, or the view was told meanwhile that the data changed: this result is outdated.
                if (token.IsCancellationRequested || _cts != cts) return;

                if (all) SetPickers(result.from, result.to);
                _periodText = $"{result.from:dd.MM.yyyy} – {result.to:dd.MM.yyyy}";
                _all = result.findings;
                _checkedKey = key;
                _stale = version != _dataVersion;
                ApplyFilter();
            }
            catch (OperationCanceledException)
            {
                // Superseded by a newer run, which shows its own result.
            }
            catch (Exception ex)
            {
                if (_cts != cts) return;
                Log.Error(ex, "Datenprüfung fehlgeschlagen");
                _all = [];
                _stale = true;
                UpdateCounts();
                ShowState(IconKind.Error, "ErrorBrush", "Die Prüfung ist fehlgeschlagen", ex.Message, showIcon: true);
            }
        }

        // ------------------------------------------------------------------ list, filters, states

        private void SeverityToggle_Click(object sender, RoutedEventArgs e) => ApplyFilter();

        private void ButtonRecheck_Click(object sender, RoutedEventArgs e) => _ = RunCheckAsync();

        // ------------------------------------------------------------------ rule filter (right-click on the "Regel" column)

        private static DataGridColumn? FindColumn(DependencyObject? element)
        {
            while (element != null)
            {
                if (element is System.Windows.Controls.Primitives.DataGridColumnHeader header) return header.Column;
                if (element is DataGridCell cell) return cell.Column;
                element = element is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
            }
            return null;
        }

        private void DataGridFindings_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is DependencyObject source && FindColumn(source) == ColumnRule)
            {
                ShowRuleFilterMenu();
                e.Handled = true;
            }
        }

        /// <summary>
        /// The rule filter menu: one check item per rule with the number of findings it has in the period, so several
        /// rules can be switched on and off (the menu stays open while ticking). Built per opening, so the counts are
        /// current and the theme styles it like every other context menu.
        /// </summary>
        private void ShowRuleFilterMenu()
        {
            var menu = new ContextMenu
            {
                PlacementTarget = DataGridFindings,
                Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint
            };

            var showAll = new MenuItem { Header = "Alle Regeln anzeigen" };
            showAll.Click += (_, _) => SetHiddenRules([]);
            menu.Items.Add(showAll);

            var hideAll = new MenuItem { Header = "Alle Regeln ausblenden" };
            hideAll.Click += (_, _) => SetHiddenRules(Enum.GetValues<PlausibilityRule>());
            menu.Items.Add(hideAll);

            menu.Items.Add(new Separator());

            foreach (var rule in Enum.GetValues<PlausibilityRule>())
            {
                int count = _all.Count(f => f.Rule == rule);
                var item = new MenuItem
                {
                    Header = $"{PlausibilityCheck.Title(rule)} ({count})",
                    ToolTip = PlausibilityCheck.Description(rule),
                    IsCheckable = true,
                    IsChecked = !_hiddenRules.Contains(rule),
                    StaysOpenOnClick = true
                };
                PlausibilityRule captured = rule;
                item.Click += (sender, _) =>
                {
                    bool shown = ((MenuItem)sender).IsChecked;
                    if (shown) _hiddenRules.Remove(captured); else _hiddenRules.Add(captured);
                    RuleFilterChanged();
                };
                menu.Items.Add(item);
            }

            menu.IsOpen = true;
        }

        private void SetHiddenRules(IEnumerable<PlausibilityRule> hidden)
        {
            _hiddenRules.Clear();
            _hiddenRules.UnionWith(hidden);
            RuleFilterChanged();
        }

        private void RuleFilterChanged()
        {
            PlausibilityService.SaveHiddenRules(_hiddenRules);
            ApplyFilter();
        }

        /// <summary>The header of the rule column says when the filter hides rules ("Regel (6 von 9)").</summary>
        private void UpdateRuleHeader()
        {
            int total = Enum.GetValues<PlausibilityRule>().Length;
            int shown = total - _hiddenRules.Count;
            ColumnRule.Header = _hiddenRules.Count == 0 ? "Regel" : $"Regel ({shown} von {total})";
        }

        /// <summary>The findings of the rules the filter lets through.</summary>
        private IEnumerable<PlausibilityFinding> RuleFiltered() => _all.Where(f => !_hiddenRules.Contains(f.Rule));

        private void UpdateCounts()
        {
            var visible = RuleFiltered().ToList();
            int errors = visible.Count(f => f.Severity == PlausibilitySeverity.Error);
            int warnings = visible.Count(f => f.Severity == PlausibilitySeverity.Warning);
            int hints = visible.Count(f => f.Severity == PlausibilitySeverity.Hint);
            TextErrorCount.Text = $"Fehler {errors}";
            TextWarningCount.Text = $"Warnungen {warnings}";
            TextHintCount.Text = $"Hinweise {hints}";
        }

        private void ApplyFilter()
        {
            UpdateRuleHeader();
            UpdateCounts();

            var rows = RuleFiltered()
                .Where(f => f.Severity switch
                {
                    PlausibilitySeverity.Error => ToggleError.IsChecked == true,
                    PlausibilitySeverity.Warning => ToggleWarning.IsChecked == true,
                    _ => ToggleHint.IsChecked == true
                })
                .Select(f => new PlausibilityRowItem(f))
                .ToList();

            DataGridFindings.ItemsSource = rows;
            ButtonOpenEditor.IsEnabled = false;

            if (_all.Count == 0)
            {
                ShowState(IconKind.Check, "SuccessBrush", "Keine Auffälligkeiten im Zeitraum", _periodText, showIcon: true);
            }
            else if (rows.Count == 0)
            {
                ShowState(IconKind.Info, "PrimaryBrush", "Keine Auffälligkeiten mit diesen Filtern", "Schalten Sie oben eine Art wieder ein oder wählen Sie per Rechtsklick auf die Spalte „Regel“ weitere Regeln aus.", showIcon: true);
            }
            else
            {
                StateHost.Visibility = Visibility.Collapsed;
            }

            TextFooter.Text = _all.Count == 0
                ? _periodText
                : $"{rows.Count} von {_all.Count} Auffälligkeiten · {_periodText}";
        }

        private void ShowState(IconKind kind, string brushKey, string title, string detail, bool showIcon)
        {
            StateIcon.Kind = kind;
            StateIcon.SetResourceReference(Views.Icon.FillProperty, brushKey);
            StateIcon.Visibility = showIcon ? Visibility.Visible : Visibility.Collapsed;
            StateTitle.Text = title;
            StateDetail.Text = detail;
            StateDetail.Visibility = string.IsNullOrEmpty(detail) ? Visibility.Collapsed : Visibility.Visible;
            StateHost.Visibility = Visibility.Visible;
        }

        // ------------------------------------------------------------------ opening a day

        private void DataGridFindings_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ButtonOpenEditor.IsEnabled = DataGridFindings.SelectedItem is PlausibilityRowItem;
        }

        private void DataGridFindings_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            // Only a double click on a row (not on a column header or the scroll bar).
            if (e.OriginalSource is DependencyObject source && FindRow(source) != null)
            {
                OpenSelected();
            }
        }

        private void DataGridFindings_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && DataGridFindings.SelectedItem is PlausibilityRowItem)
            {
                OpenSelected();
                e.Handled = true;
            }
        }

        private void ButtonOpenEditor_Click(object sender, RoutedEventArgs e) => OpenSelected();

        private void OpenSelected()
        {
            if (DataGridFindings.SelectedItem is PlausibilityRowItem item)
            {
                OpenEditorRequested?.Invoke(this, item.Date);
            }
        }

        private static DataGridRow? FindRow(DependencyObject? element)
        {
            while (element != null)
            {
                if (element is DataGridRow row) return row;
                element = element is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
            }
            return null;
        }
    }
}
