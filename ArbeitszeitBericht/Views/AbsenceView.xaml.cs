using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;
using Serilog;

namespace ArbeitszeitBericht.Views
{
    /// <summary>The days (inclusive) whose stored entries an AbsenceView action changed.</summary>
    public sealed class AbsenceSavedEventArgs : EventArgs
    {
        public AbsenceSavedEventArgs(DateTime from, DateTime to)
        {
            From = from.Date;
            To = to.Date;
        }

        public DateTime From { get; }
        public DateTime To { get; }
    }

    public partial class AbsenceView : UserControl
    {
        private string _directoryPath = string.Empty;
        private bool _isViewLoaded = false;
        private bool _isNarrow = false;

        public event EventHandler<AbsenceSavedEventArgs>? AbsenceSaved;

        private void RaiseAbsenceSaved(DateTime from, DateTime to) =>
            AbsenceSaved?.Invoke(this, new AbsenceSavedEventArgs(from, to));

        // The toast after a destructive action carries "Rückgängig": it puts the days back the way the
        // snapshot (taken before the action) recorded them, then reloads the calendar and tells the host
        // (dashboard and open editor tabs reload) like any other change.
        private void ShowUndoToast(string message, List<DaySnapshot> snapshot, DateTime from, DateTime to)
        {
            string path = _directoryPath;
            ToastService.ShowWithAction(message, ToastType.Success, "Rückgängig", () => UndoDays(path, snapshot, from, to));
        }

        private void UndoDays(string path, List<DaySnapshot> snapshot, DateTime from, DateTime to)
        {
            try
            {
                DatabaseService.RestoreDays(path, snapshot);
                Log.Information($"Abwesenheits-Änderung rückgängig gemacht ({from:yyyy-MM-dd} bis {to:yyyy-MM-dd}).");
                HasChanges = true;

                if (string.Equals(path, _directoryPath, StringComparison.OrdinalIgnoreCase))
                {
                    LoadMonthData();
                    UpdatePreview();
                }

                ToastService.Info("Änderung rückgängig gemacht.");
                RaiseAbsenceSaved(from, to);
            }
            catch (Exception ex)
            {
                CustomMessageBox.Show(Window.GetWindow(this), $"Fehler beim Rückgängigmachen: {ex.Message}", "Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public bool HasChanges { get; private set; } = false;

        public static readonly DependencyProperty DayDurationsProperty =
            DependencyProperty.Register(nameof(DayDurations), typeof(Dictionary<DateTime, DayDetails>), typeof(AbsenceView), new PropertyMetadata(null));

        public Dictionary<DateTime, DayDetails> DayDurations
        {
            get => (Dictionary<DateTime, DayDetails>)GetValue(DayDurationsProperty);
            set => SetValue(DayDurationsProperty, value);
        }

        public class AbsencePreviewItem
        {
            public string DateText { get; set; } = string.Empty;
            public string DayOfWeekText { get; set; } = string.Empty;
            public string ProjectName { get; set; } = string.Empty;
            public string HoursText { get; set; } = string.Empty;
            public string StatusText { get; set; } = string.Empty;
        }

        // The XAML constructor does no database work: every host calls InitializeData before
        // the view is shown (MainWindow on each switch to Abwesenheiten, AbsenceBookingWindow),
        // so loading here only cost startup time for a view that is still hidden.
        public AbsenceView()
        {
            InitializeComponent();
            Loaded += AbsenceView_Loaded;
            SizeChanged += AbsenceView_SizeChanged;
        }

        public AbsenceView(string directoryPath, DateTime? initialDate = null) : this()
        {
            InitializeData(directoryPath, initialDate);
        }

        private void AbsenceView_Loaded(object sender, RoutedEventArgs e)
        {
            Window window = Window.GetWindow(this);
            if (window != null)
            {
                window.SizeChanged -= Window_SizeChanged;
                window.SizeChanged += Window_SizeChanged;
            }
            UpdateResponsiveLayout();

            _isViewLoaded = true;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                var checkedCategory = GetCheckedCategoryRadio();
                if (checkedCategory != null)
                {
                    UpdateSlidingIndicator(checkedCategory, animate: false);
                }

                var checkedHours = GetCheckedHoursRadio();
                if (checkedHours != null)
                {
                    UpdateHoursSlidingIndicator(checkedHours, animate: false);
                }
            }), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateResponsiveLayout();
        }

        private void AbsenceView_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateResponsiveLayout();
        }

        private void UpdateResponsiveLayout()
        {
            Window window = Window.GetWindow(this);
            double width = window != null ? window.ActualWidth : ActualWidth;
            bool isNarrow = width < 850;

            if (isNarrow)
            {
                // Stacked Vertical Layout: Calendar above, Summary below
                ColCalendar.Width = new GridLength(1, GridUnitType.Star);
                ColSummary.Width = new GridLength(0);

                RowCalendar.Height = new GridLength(1, GridUnitType.Auto);
                RowSummary.Height = new GridLength(1, GridUnitType.Auto);

                Grid.SetColumn(CalendarContainer, 0);
                Grid.SetRow(CalendarContainer, 0);

                Grid.SetColumn(RightPanelScrollViewer, 0);
                Grid.SetRow(RightPanelScrollViewer, 1);

                RightPanelScrollViewer.Margin = new Thickness(0);

                MainScrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                RightPanelScrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
            }
            else
            {
                // Side-by-Side Horizontal Layout: Calendar left (fixed), Summary right (scrollable)
                ColCalendar.Width = new GridLength(1, GridUnitType.Star);
                ColSummary.Width = new GridLength(340);

                RowCalendar.Height = new GridLength(1, GridUnitType.Star);
                RowSummary.Height = new GridLength(0);

                Grid.SetColumn(CalendarContainer, 0);
                Grid.SetRow(CalendarContainer, 0);

                Grid.SetColumn(RightPanelScrollViewer, 1);
                Grid.SetRow(RightPanelScrollViewer, 0);

                RightPanelScrollViewer.Margin = new Thickness(0);

                MainScrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
                RightPanelScrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            }

            _isNarrow = isNarrow;
            UpdateRightPanelOverlay();
        }

        // Wide mode has two scrollers: the (disabled) MainScrollViewer only hosts the layout, the
        // summary panel scrolls in RightPanelScrollViewer. When the header/footer bars overlay the
        // content (Helpers/OverlayBars), Helpers/OverlayBars only insets the MainScrollViewer's
        // content, so the right panel would stop at the bars instead of scrolling beneath them. Here
        // its viewport is stretched over the inset (negative margin = the inset OverlayBars put on
        // GridMainLayout, announced by its InsetsChanged event) and its content is pushed back by the
        // same amount, so at scroll position 0
        // everything sits where it did and while scrolling it slides under the translucent bars. The
        // calendar on the left stays where it is. Docked (no overlay) or in the stacked narrow mode
        // there is nothing to stretch.
        private void UpdateRightPanelOverlay()
        {
            if (RightPanelScrollViewer == null || SummaryPanelContainer == null || GridMainLayout == null || ContentHost == null) return;

            bool stretch = !_isNarrow && OverlayBars.GetIsActive(ContentHost);
            double top = stretch ? GridMainLayout.Margin.Top : 0;
            double bottom = stretch ? GridMainLayout.Margin.Bottom : 0;

            var scrollerMargin = new Thickness(0, -top, 0, -bottom);
            if (RightPanelScrollViewer.Margin != scrollerMargin) RightPanelScrollViewer.Margin = scrollerMargin;

            var contentMargin = new Thickness(0, top, 15, bottom);
            if (SummaryPanelContainer.Margin != contentMargin) SummaryPanelContainer.Margin = contentMargin;
        }

        private void ContentHost_InsetsChanged(object sender, RoutedEventArgs e)
        {
            UpdateRightPanelOverlay();
        }

        private void RightPanelScrollViewer_PreviewMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
        {
            if (MainScrollViewer != null && MainScrollViewer.VerticalScrollBarVisibility == ScrollBarVisibility.Auto)
            {
                e.Handled = true;
                MainScrollViewer.ScrollToVerticalOffset(MainScrollViewer.VerticalOffset - e.Delta);
            }
        }

        private void DataGridPreview_PreviewMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
        {
            if (MainScrollViewer != null && MainScrollViewer.VerticalScrollBarVisibility == ScrollBarVisibility.Auto)
            {
                e.Handled = true;
                MainScrollViewer.ScrollToVerticalOffset(MainScrollViewer.VerticalOffset - e.Delta);
            }
            else if (RightPanelScrollViewer != null && RightPanelScrollViewer.VerticalScrollBarVisibility == ScrollBarVisibility.Auto)
            {
                e.Handled = true;
                RightPanelScrollViewer.ScrollToVerticalOffset(RightPanelScrollViewer.VerticalOffset - e.Delta);
            }
        }

        public void InitializeData(string directoryPath, DateTime? initialDate = null)
        {
            _directoryPath = string.IsNullOrEmpty(directoryPath) ? Properties.Settings.Default.FolderPath : directoryPath;

            // Setting DisplayDate raises DisplayDateChanged (-> LoadMonthData) and SetRange raises
            // SelectedRangeChanged (-> UpdatePreview), so neither is called again here.
            DateTime startDate = initialDate ?? DateTime.Today;
            CustomCalendar.DisplayDate = startDate;
            CustomCalendar.SetRange(startDate, startDate);
        }

        // Assigning DayDurations (always a new dictionary) rebuilds the calendar grid through the
        // DayDetails binding, so callers do not call BuildCalendarGrid() afterwards.
        private void LoadMonthData()
        {
            if (string.IsNullOrEmpty(_directoryPath)) return;

            // The holiday names go to the calendar first (a plain property, no rebuild of its own),
            // so the single rebuild triggered by assigning DayDurations already shows them. They are
            // kept apart from DayDetails on purpose: DayDetails feeds the heatmaps, and a day
            // without entries must not appear there as a 0 h day.
            DateTime display = CustomCalendar.DisplayDate;
            var firstOfMonth = new DateTime(display.Year, display.Month, 1);
            CustomCalendar.HolidayNames = DatabaseService.GetTargetHoursConfig(_directoryPath)
                .GetHolidayNames(firstOfMonth.AddDays(-10), firstOfMonth.AddMonths(1).AddDays(10));

            DayDurations = DatabaseService.LoadMonthDayDetails(_directoryPath, display);

            RefreshVacationCard();
        }

        private static readonly CultureInfo VacationCulture = CultureInfo.GetCultureInfo("de-DE");

        private static string FormatDays(double days) =>
            $"{days.ToString("0.##", VacationCulture)} {(Math.Abs(days - 1.0) < 0.0001 ? "Tag" : "Tage")}";

        // The vacation account of the year the calendar shows ("Urlaubskonto {Jahr}"). It reads the
        // database, so it runs when the month changes or data was saved (LoadMonthData), not on every
        // selection change.
        private void RefreshVacationCard()
        {
            if (CardVacation == null || string.IsNullOrEmpty(_directoryPath)) return;

            int year = CustomCalendar.DisplayDate.Year;
            TextVacationTitle.Text = $"Urlaubskonto {year}";

            TargetHoursConfig config = DatabaseService.GetTargetHoursConfig(_directoryPath);
            VacationBalance balance = DatabaseService.GetVacationBalance(_directoryPath, config, year, DateTime.Today);

            if (!balance.IsConfigured || !balance.IsTracked)
            {
                TextVacationHint.Text = balance.IsConfigured
                    ? $"Das Urlaubskonto wird erst ab {config.VacationStartYear} geführt (einstellbar unter „Soll-Zeiten“ > „Urlaubsanspruch“)."
                    : "Der Urlaubsanspruch ist noch nicht eingerichtet. Tragen Sie ihn unter „Soll-Zeiten“ > „Urlaubsanspruch“ ein.";
                TextVacationHint.Visibility = Visibility.Visible;
                GridVacation.Visibility = Visibility.Collapsed;
                return;
            }

            TextVacationHint.Visibility = Visibility.Collapsed;
            GridVacation.Visibility = Visibility.Visible;
            TextVacationEntitlement.Text = FormatDays(balance.Entitlement);
            TextVacationCarryOver.Text = FormatDays(balance.CarryOver);
            TextVacationTaken.Text = FormatDays(balance.Taken);
            TextVacationPlanned.Text = FormatDays(balance.Planned);
            TextVacationRemaining.Text = FormatDays(balance.Remaining);
            TextVacationRemaining.Foreground = (Brush)FindResource(balance.Remaining < 0 ? "ErrorBrush" : "TextBrush");
        }

        // "Diese Buchung: X Tage -> danach verbleibend Y" while "Urlaub" and a range are selected.
        // Days of the range that are already booked as Urlaub are not counted twice (the booking
        // replaces everything on the day), and the same rules as the booking apply: weekends,
        // holidays and days without target are no vacation days.
        private void UpdateVacationBookingLine(TargetHoursConfig config, DateTime from, DateTime to, bool skipWeekends, bool useTargetHours, double customHours)
        {
            if (TextVacationBooking == null) return;
            if (RadioUrlaub?.IsChecked != true || !config.VacationConfigured || string.IsNullOrEmpty(_directoryPath))
            {
                TextVacationBooking.Visibility = Visibility.Collapsed;
                return;
            }

            var existing = DatabaseService.GetVacationDurations(_directoryPath, from, to);
            var deltaByYear = new SortedDictionary<int, double>();
            double total = 0;
            for (DateTime dt = from; dt <= to; dt = dt.AddDays(1))
            {
                if (skipWeekends && (dt.DayOfWeek == DayOfWeek.Saturday || dt.DayOfWeek == DayOfWeek.Sunday)) continue;
                if (config.IsHoliday(dt)) continue;

                double target = config.GetTargetHoursForDate(dt);
                double hours = useTargetHours ? target : customHours;
                if (hours <= 0) continue;

                double delta = VacationCalculator.DayShare(TimeSpan.FromHours(hours), target)
                             - VacationCalculator.DayShare(existing.GetValueOrDefault(dt), target);
                total += delta;
                deltaByYear[dt.Year] = deltaByYear.GetValueOrDefault(dt.Year) + delta;
            }

            var after = new List<string>();
            bool negative = false;
            foreach (var (year, delta) in deltaByYear)
            {
                VacationBalance balance = DatabaseService.GetVacationBalance(_directoryPath, config, year, DateTime.Today);
                if (!balance.IsTracked) continue;

                double remaining = balance.Remaining - delta;
                negative |= remaining < 0;
                after.Add(deltaByYear.Count > 1 ? $"{FormatDays(remaining)} ({year})" : FormatDays(remaining));
            }

            string text = $"Diese Buchung: {FormatDays(total)}";
            if (after.Count > 0)
            {
                text += " → danach verbleibend " + string.Join(", ", after);
            }
            TextVacationBooking.Text = text;
            TextVacationBooking.Foreground = (Brush)FindResource(negative ? "ErrorBrush" : "PrimaryBrush");
            TextVacationBooking.Visibility = Visibility.Visible;
        }

        private void CustomCalendar_DisplayDateChanged(object? sender, EventArgs e)
        {
            LoadMonthData();
        }

        private void CustomCalendar_SelectedRangeChanged(object? sender, EventArgs e)
        {
            UpdatePreview();
        }

        private void CustomCalendar_DayOpenInEditorRequested(object? sender, DateTime date)
        {
            Window window = Window.GetWindow(this);
            if (window is MainWindow mainWin)
            {
                mainWin.OpenOrSelectEditorTab(date, selectTab: true);
            }
            else
            {
                var editorWin = new TextEditorWindow(_directoryPath, date);
                editorWin.Owner = window;
                if (editorWin.ShowDialog() == true)
                {
                    LoadMonthData();
                    UpdatePreview();
                    RaiseAbsenceSaved(date, date);
                }
            }
        }

        private void CustomCalendar_DayRemoveAbsenceRequested(object? sender, DateTime date)
        {
            if (string.IsNullOrEmpty(_directoryPath)) return;

            DateTime fromDate = date.Date;
            DateTime toDate = date.Date;

            // If the requested date is within the currently selected range and multiple days are selected, apply to range
            if (CustomCalendar.SelectedStartDate.HasValue && CustomCalendar.SelectedEndDate.HasValue)
            {
                DateTime minSel = CustomCalendar.SelectedStartDate.Value < CustomCalendar.SelectedEndDate.Value ? CustomCalendar.SelectedStartDate.Value.Date : CustomCalendar.SelectedEndDate.Value.Date;
                DateTime maxSel = CustomCalendar.SelectedStartDate.Value > CustomCalendar.SelectedEndDate.Value ? CustomCalendar.SelectedStartDate.Value.Date : CustomCalendar.SelectedEndDate.Value.Date;

                if (date.Date >= minSel && date.Date <= maxSel)
                {
                    fromDate = minSel;
                    toDate = maxSel;
                }
            }

            try
            {
                bool skipWeekends = CheckBoxSkipWeekends.IsChecked == true;

                // This removes EVERYTHING stored on the day(s), work entries included, and asks nothing -
                // so the toast offers "Rückgängig".
                var snapshot = DatabaseService.SnapshotDays(_directoryPath, fromDate, toDate);
                int deletedCount = DatabaseService.DeleteAbsenceRange(_directoryPath, fromDate, toDate, skipWeekends);
                Log.Information($"Abwesenheit per Kontextmenü gelöscht ({deletedCount} Tage).");
                HasChanges = true;

                LoadMonthData();
                UpdatePreview();

                string message = $"Abwesenheit für {deletedCount} Tag{(deletedCount == 1 ? "" : "e")} entfernt.";
                if (deletedCount > 0) ShowUndoToast(message, snapshot, fromDate, toDate);
                else ToastService.Success(message);

                RaiseAbsenceSaved(fromDate, toDate);
            }
            catch (Exception ex)
            {
                CustomMessageBox.Show(Window.GetWindow(this), $"Fehler beim Entfernen der Abwesenheit: {ex.Message}", "Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static string FormatDateListForWarning(List<DateTime> dates)
        {
            var culture = new CultureInfo("de-DE");
            const int maxShown = 10;

            if (dates.Count <= maxShown)
            {
                return string.Join(", ", dates.Select(d => d.ToString("dd.MM.yyyy", culture)));
            }

            int remaining = dates.Count - maxShown;
            return string.Join(", ", dates.Take(maxShown).Select(d => d.ToString("dd.MM.yyyy", culture)))
                + $" und {remaining} weitere{(remaining == 1 ? "n Tag" : " Tage")}";
        }

        private string GetSelectedProjectName()
        {
            if (RadioUrlaub.IsChecked == true) return "Urlaub";
            if (RadioSchule.IsChecked == true) return "Berufsschule";
            if (RadioKrankheit.IsChecked == true) return "Krankheit";
            if (RadioFreizeit.IsChecked == true) return "Freizeitausgleich";
            if (RadioFeiertag.IsChecked == true) return "Feiertag";
            if (RadioRemove?.IsChecked == true) return "Entfernen";
            if (RadioCustom.IsChecked == true)
            {
                string custom = TextBoxCustomProject?.Text?.Trim() ?? string.Empty;
                return string.IsNullOrWhiteSpace(custom) ? "Abwesenheit" : custom;
            }
            return "Urlaub";
        }

        private void UpdatePreview()
        {
            if (CustomCalendar == null || DataGridPreview == null) return;

            DateTime? startNullable = CustomCalendar.SelectedStartDate;
            DateTime? endNullable = CustomCalendar.SelectedEndDate;

            if (!startNullable.HasValue || !endNullable.HasValue)
            {
                DataGridPreview.ItemsSource = null;
                TextSelectedRangeDisplay.Text = "Kein Datum im Kalender ausgewählt";
                TextWorkDays.Text = "0 Tage";
                TextWeekendDays.Text = "0 Tage";
                TextTotalHours.Text = "0,0 h";
                SaveBar.IsSaveEnabled = false;
                if (TextVacationBooking != null) TextVacationBooking.Visibility = Visibility.Collapsed;
                return;
            }

            DateTime fromDate = startNullable.Value < endNullable.Value ? startNullable.Value.Date : endNullable.Value.Date;
            DateTime toDate = startNullable.Value > endNullable.Value ? startNullable.Value.Date : endNullable.Value.Date;

            if (fromDate == toDate)
            {
                TextSelectedRangeDisplay.Text = $"{fromDate:dd.MM.yyyy} (1 Tag)";
            }
            else
            {
                TextSelectedRangeDisplay.Text = $"{fromDate:dd.MM.yyyy} – {toDate:dd.MM.yyyy}";
            }

            SaveBar.IsSaveEnabled = true;

            string selectedProject = GetSelectedProjectName();
            bool skipWeekends = CheckBoxSkipWeekends.IsChecked == true;
            bool useTargetHours = RadioUseTargetHours.IsChecked == true;

            double customHours = 8.0;
            if (!useTargetHours)
            {
                double.TryParse(TextBoxCustomHours.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out customHours);
            }

            TargetHoursConfig targetConfig = DatabaseService.GetTargetHoursConfig(_directoryPath);

            var previewItems = new List<AbsencePreviewItem>();
            int workDays = 0;
            int weekendDays = 0;
            double totalHours = 0.0;

            var culture = new CultureInfo("de-DE");

            for (DateTime dt = fromDate; dt <= toDate; dt = dt.AddDays(1))
            {
                bool isWeekend = dt.DayOfWeek == DayOfWeek.Saturday || dt.DayOfWeek == DayOfWeek.Sunday;

                if (isWeekend)
                {
                    weekendDays++;
                }

                if (skipWeekends && isWeekend)
                {
                    previewItems.Add(new AbsencePreviewItem
                    {
                        DateText = dt.ToString("dd.MM.yyyy"),
                        DayOfWeekText = culture.DateTimeFormat.GetDayName(dt.DayOfWeek),
                        ProjectName = "-",
                        HoursText = "0,0 h",
                        StatusText = "Wochenende"
                    });
                    continue;
                }

                bool isRemoveMode = RadioRemove?.IsChecked == true;

                if (isRemoveMode)
                {
                    workDays++;
                    previewItems.Add(new AbsencePreviewItem
                    {
                        DateText = dt.ToString("dd.MM.yyyy"),
                        DayOfWeekText = culture.DateTimeFormat.GetDayName(dt.DayOfWeek),
                        ProjectName = "Entfernen",
                        HoursText = "0,0 h",
                        StatusText = "Wird gelöscht"
                    });
                }
                else
                {
                    // Computed public holidays are never booked (see DatabaseService.SaveAbsenceRange).
                    string? holidayName = targetConfig.GetHolidayName(dt);
                    if (holidayName != null)
                    {
                        previewItems.Add(new AbsencePreviewItem
                        {
                            DateText = dt.ToString("dd.MM.yyyy"),
                            DayOfWeekText = culture.DateTimeFormat.GetDayName(dt.DayOfWeek),
                            ProjectName = "-",
                            HoursText = "0,0 h",
                            StatusText = $"Feiertag: {holidayName} (übersprungen)"
                        });
                        continue;
                    }

                    double hours = useTargetHours ? targetConfig.GetTargetHoursForDate(dt) : customHours;

                    if (hours <= 0)
                    {
                        previewItems.Add(new AbsencePreviewItem
                        {
                            DateText = dt.ToString("dd.MM.yyyy"),
                            DayOfWeekText = culture.DateTimeFormat.GetDayName(dt.DayOfWeek),
                            ProjectName = "-",
                            HoursText = "0,0 h",
                            StatusText = "0h Soll (übersprungen)"
                        });
                        continue;
                    }

                    bool isOvertimeReduction = RadioFreizeit?.IsChecked == true;
                    string statusStr = isOvertimeReduction
                        ? $"Freizeitausgleich (-{hours.ToString("F1", culture)} h)"
                        : "Neutral (0h Überstunden-Delta)";

                    workDays++;
                    totalHours += hours;

                    previewItems.Add(new AbsencePreviewItem
                    {
                        DateText = dt.ToString("dd.MM.yyyy"),
                        DayOfWeekText = culture.DateTimeFormat.GetDayName(dt.DayOfWeek),
                        ProjectName = selectedProject,
                        HoursText = hours.ToString("F1", culture) + " h",
                        StatusText = statusStr
                    });
                }
            }

            if (SaveBar != null)
            {
                if (RadioRemove?.IsChecked == true)
                {
                    SaveBar.SaveButtonText = "Abwesenheit entfernen";
                }
                else if (RadioFreizeit?.IsChecked == true)
                {
                    SaveBar.SaveButtonText = "Freizeitausgleich eintragen";
                }
                else
                {
                    SaveBar.SaveButtonText = "Abwesenheit eintragen";
                }
            }

            DataGridPreview.ItemsSource = previewItems;
            TextWorkDays.Text = $"{workDays} Tag{(workDays == 1 ? "" : "e")}";
            TextWeekendDays.Text = $"{weekendDays} Tag{(weekendDays == 1 ? "" : "e")}";
            TextTotalHours.Text = totalHours.ToString("F1", culture) + " h";

            UpdateVacationBookingLine(targetConfig, fromDate, toDate, skipWeekends, useTargetHours, customHours);
        }

        private RadioButton? GetCheckedCategoryRadio()
        {
            if (RadioUrlaub?.IsChecked == true) return RadioUrlaub;
            if (RadioSchule?.IsChecked == true) return RadioSchule;
            if (RadioKrankheit?.IsChecked == true) return RadioKrankheit;
            if (RadioFreizeit?.IsChecked == true) return RadioFreizeit;
            if (RadioFeiertag?.IsChecked == true) return RadioFeiertag;
            if (RadioCustom?.IsChecked == true) return RadioCustom;
            if (RadioRemove?.IsChecked == true) return RadioRemove;
            return RadioUrlaub;
        }

        private void GridCategoryPalette_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            var checkedRadio = GetCheckedCategoryRadio();
            if (checkedRadio != null)
            {
                UpdateSlidingIndicator(checkedRadio, animate: false);
            }
        }

        private void UpdateSlidingIndicator(RadioButton? selectedRadio, bool animate = true)
        {
            if (selectedRadio == null || SlidingIndicator == null || GridCategoryContainer == null) return;

            GridCategoryContainer.UpdateLayout();

            try
            {
                GeneralTransform transform = selectedRadio.TransformToAncestor(GridCategoryContainer);
                Point pos = transform.Transform(new Point(0, 0));
                double width = selectedRadio.ActualWidth;
                double height = selectedRadio.ActualHeight;

                if (width <= 0 || height <= 0) return;

                Brush accentBrush = (Brush)FindResource("PrimaryBrush");
                if (selectedRadio == RadioUrlaub) accentBrush = (Brush)FindResource("AbsenceUrlaubBrush");
                else if (selectedRadio == RadioSchule) accentBrush = (Brush)FindResource("AbsenceSchuleBrush");
                else if (selectedRadio == RadioKrankheit) accentBrush = (Brush)FindResource("AbsenceKrankheitBrush");
                else if (selectedRadio == RadioFreizeit) accentBrush = (Brush)FindResource("AbsenceFreizeitBrush");
                else if (selectedRadio == RadioFeiertag) accentBrush = (Brush)FindResource("AbsenceFeiertagBrush");
                else if (selectedRadio == RadioRemove) accentBrush = (Brush)FindResource("ErrorBrush");

                SlidingIndicator.BorderBrush = accentBrush;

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
                Log.Warning($"Fehler beim Animieren des Indikators: {ex.Message}");
            }
        }

        private void AbsenceType_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton radio && radio.IsChecked == true)
            {
                UpdateSlidingIndicator(radio, animate: true);
            }
            if (PanelCustomProject != null)
            {
                PanelCustomProject.Visibility = RadioCustom.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            }
            UpdatePreview();
        }

        private void TextBoxCustomProject_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (RadioCustom?.IsChecked == true)
            {
                UpdatePreview();
            }
        }

        private RadioButton? GetCheckedHoursRadio()
        {
            if (RadioUseTargetHours?.IsChecked == true) return RadioUseTargetHours;
            if (RadioUseCustomHours?.IsChecked == true) return RadioUseCustomHours;
            return RadioUseTargetHours;
        }

        private void StackHoursPalette_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            var checkedRadio = GetCheckedHoursRadio();
            if (checkedRadio != null)
            {
                UpdateHoursSlidingIndicator(checkedRadio, animate: false);
            }
        }

        private void UpdateHoursSlidingIndicator(RadioButton? selectedRadio, bool animate = true)
        {
            if (selectedRadio == null || HoursSlidingIndicator == null || GridHoursContainer == null) return;

            GridHoursContainer.UpdateLayout();

            try
            {
                GeneralTransform transform = selectedRadio.TransformToAncestor(GridHoursContainer);
                Point pos = transform.Transform(new Point(0, 0));
                double rawTargetY = pos.Y + (selectedRadio.ActualHeight / 2.0) - (HoursSlidingIndicator.Height / 2.0);

                // Enforce a consistent margin of 3px on all sides (left=3px, right=3px, top=3px, bottom=3px)
                double minY = 3.0;
                double containerHeight = GridHoursContainer.ActualHeight;
                double maxY = containerHeight > 0 ? Math.Max(minY, containerHeight - HoursSlidingIndicator.Height - 3.0) : rawTargetY;
                double targetY = Math.Max(minY, Math.Min(maxY, rawTargetY));

                if (animate && _isViewLoaded)
                {
                    var duration = TimeSpan.FromMilliseconds(220);
                    var easing = new CubicEase { EasingMode = EasingMode.EaseOut };
                    var animY = new DoubleAnimation(HoursIndicatorTransform.Y, targetY, duration) { EasingFunction = easing };
                    HoursIndicatorTransform.BeginAnimation(TranslateTransform.YProperty, animY);
                }
                else
                {
                    HoursIndicatorTransform.BeginAnimation(TranslateTransform.YProperty, null);
                    HoursIndicatorTransform.Y = targetY;
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"Fehler beim Animieren des Stunden-Indikators: {ex.Message}");
            }
        }

        private void Option_Changed(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton radio && (radio == RadioUseTargetHours || radio == RadioUseCustomHours))
            {
                UpdateHoursSlidingIndicator(radio, animate: true);
            }
            UpdatePreview();
        }

        private void TextBoxCustomHours_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (RadioUseCustomHours?.IsChecked == true)
            {
                UpdatePreview();
            }
        }

        private void PresetToday_Click(object sender, RoutedEventArgs e)
        {
            DateTime today = DateTime.Today;
            CustomCalendar.DisplayDate = today;
            CustomCalendar.SetRange(today, today);
        }

        private void PresetThisWeek_Click(object sender, RoutedEventArgs e)
        {
            DateTime today = DateTime.Today;
            int diff = (7 + (today.DayOfWeek - DayOfWeek.Monday)) % 7;
            DateTime monday = today.AddDays(-1 * diff);
            DateTime friday = monday.AddDays(4);

            CustomCalendar.DisplayDate = monday;
            CustomCalendar.SetRange(monday, friday);
        }

        private void PresetNextWeek_Click(object sender, RoutedEventArgs e)
        {
            DateTime today = DateTime.Today;
            int diff = (7 + (today.DayOfWeek - DayOfWeek.Monday)) % 7;
            DateTime monday = today.AddDays(-1 * diff + 7);
            DateTime friday = monday.AddDays(4);

            CustomCalendar.DisplayDate = monday;
            CustomCalendar.SetRange(monday, friday);
        }

        private void PresetNextTwoWeeks_Click(object sender, RoutedEventArgs e)
        {
            DateTime today = DateTime.Today;
            int diff = (7 + (today.DayOfWeek - DayOfWeek.Monday)) % 7;
            DateTime monday = today.AddDays(-1 * diff + 7);
            DateTime friday = monday.AddDays(11);

            CustomCalendar.DisplayDate = monday;
            CustomCalendar.SetRange(monday, friday);
        }

        private void PresetThisMonth_Click(object sender, RoutedEventArgs e)
        {
            DateTime today = DateTime.Today;
            DateTime start = new DateTime(today.Year, today.Month, 1);
            DateTime end = start.AddMonths(1).AddDays(-1);

            CustomCalendar.DisplayDate = start;
            CustomCalendar.SetRange(start, end);
        }

        private void ButtonSave_Click(object sender, RoutedEventArgs e)
        {
            if (!CustomCalendar.SelectedStartDate.HasValue || !CustomCalendar.SelectedEndDate.HasValue) return;

            DateTime fromDate = CustomCalendar.SelectedStartDate.Value < CustomCalendar.SelectedEndDate.Value 
                ? CustomCalendar.SelectedStartDate.Value.Date 
                : CustomCalendar.SelectedEndDate.Value.Date;
            DateTime toDate = CustomCalendar.SelectedStartDate.Value > CustomCalendar.SelectedEndDate.Value 
                ? CustomCalendar.SelectedStartDate.Value.Date 
                : CustomCalendar.SelectedEndDate.Value.Date;

            string selectedProject = GetSelectedProjectName();
            bool skipWeekends = CheckBoxSkipWeekends.IsChecked == true;
            bool useTargetHours = RadioUseTargetHours.IsChecked == true;

            double customHours = 8.0;
            if (!useTargetHours)
            {
                if (!double.TryParse(TextBoxCustomHours.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out customHours) || customHours <= 0)
                {
                    CustomMessageBox.Show(Window.GetWindow(this), "Bitte geben Sie eine gültige positive Stundenzahl an.", "Fehler", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }

            bool isRemoveMode = RadioRemove?.IsChecked == true;

            var existingDates = DatabaseService.GetDatesWithExistingEntries(_directoryPath, fromDate, toDate, skipWeekends);
            if (!isRemoveMode)
            {
                // A booking skips the computed public holidays, so those days are not overwritten.
                var holidayConfig = DatabaseService.GetTargetHoursConfig(_directoryPath);
                existingDates = existingDates.Where(d => !holidayConfig.IsHoliday(d)).ToList();
            }
            if (existingDates.Count > 0)
            {
                string dateList = FormatDateListForWarning(existingDates);

                string warningMessage = isRemoveMode
                    ? $"Sollen wirklich alle Einträge an folgenden Tagen gelöscht werden? \n\n{dateList}"
                    : $"Es existieren bereits Einträge an folgenden Tagen:\n\n{dateList}\n\nSollen diese wirklich überschrieben werden?";
                string caption = isRemoveMode ? "Einträge löschen" : "Bestehende Einträge überschreiben";

                var result = CustomMessageBox.Show(Window.GetWindow(this), warningMessage, caption, MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (result != MessageBoxResult.Yes)
                {
                    return;
                }
            }

            try
            {
                // Recorded before the change so the toast can offer "Rückgängig" (a booking that
                // overwrote days, or a removal).
                var snapshot = isRemoveMode || existingDates.Count > 0
                    ? DatabaseService.SnapshotDays(_directoryPath, fromDate, toDate)
                    : null;

                if (isRemoveMode)
                {
                    int deletedCount = DatabaseService.DeleteAbsenceRange(_directoryPath, fromDate, toDate, skipWeekends);
                    Log.Information($"Abwesenheits-Zeitraum gelöscht ({deletedCount} Tage).");
                    HasChanges = true;

                    LoadMonthData();
                    UpdatePreview();

                    string message = $"Abwesenheit für {deletedCount} Tag{(deletedCount == 1 ? "" : "e")} entfernt.";
                    if (snapshot != null && deletedCount > 0) ShowUndoToast(message, snapshot, fromDate, toDate);
                    else ToastService.Success(message);

                    RaiseAbsenceSaved(fromDate, toDate);
                }
                else
                {
                    int savedCount = DatabaseService.SaveAbsenceRange(_directoryPath, fromDate, toDate, selectedProject, skipWeekends, useTargetHours, customHours);
                    Log.Information($"Mehrtägige Abwesenheit '{selectedProject}' ({savedCount} Tage) gespeichert.");
                    HasChanges = true;

                    LoadMonthData();
                    UpdatePreview();

                    string message = $"'{selectedProject}' ({savedCount} Tag{(savedCount == 1 ? "" : "e")}) gespeichert.";
                    if (snapshot != null && savedCount > 0) ShowUndoToast(message, snapshot, fromDate, toDate);
                    else ToastService.Success(message);

                    RaiseAbsenceSaved(fromDate, toDate);
                }
            }
            catch (Exception ex)
            {
                CustomMessageBox.Show(Window.GetWindow(this), $"Fehler beim Speichern der Abwesenheit: {ex.Message}", "Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
