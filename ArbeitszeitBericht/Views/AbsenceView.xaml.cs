using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;
using Serilog;

namespace ArbeitszeitBericht.Views
{
    public partial class AbsenceView : UserControl
    {
        private string _directoryPath = string.Empty;
        private bool _isViewLoaded = false;

        public event EventHandler? AbsenceSaved;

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

        public AbsenceView() : this(Properties.Settings.Default.FolderPath)
        {
        }

        public AbsenceView(string directoryPath, DateTime? initialDate = null)
        {
            InitializeComponent();
            Loaded += AbsenceView_Loaded;
            SizeChanged += AbsenceView_SizeChanged;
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
            bool isNarrow = width < 800;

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

                CalendarContainer.Margin = new Thickness(0, 0, 0, 15);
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

                CalendarContainer.Margin = new Thickness(0, 0, 15, 0);
                RightPanelScrollViewer.Margin = new Thickness(0);

                MainScrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
                RightPanelScrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            }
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

            DateTime startDate = initialDate ?? DateTime.Today;
            CustomCalendar.DisplayDate = startDate;
            LoadMonthData();

            CustomCalendar.SetRange(startDate, startDate);
            UpdatePreview();
        }

        private void LoadMonthData()
        {
            if (string.IsNullOrEmpty(_directoryPath)) return;
            DayDurations = DatabaseService.LoadMonthDayDetails(_directoryPath, CustomCalendar.DisplayDate);
        }

        private void CustomCalendar_DisplayDateChanged(object? sender, EventArgs e)
        {
            LoadMonthData();
        }

        private void CustomCalendar_SelectedRangeChanged(object? sender, EventArgs e)
        {
            UpdatePreview();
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
                ButtonSave.IsEnabled = false;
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

            ButtonSave.IsEnabled = true;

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
                    double hours = useTargetHours ? targetConfig.GetTargetHoursForDay(dt.DayOfWeek) : customHours;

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

            if (ButtonSave != null)
            {
                if (RadioRemove?.IsChecked == true)
                {
                    ButtonSave.Content = "Abwesenheit entfernen";
                }
                else if (RadioFreizeit?.IsChecked == true)
                {
                    ButtonSave.Content = "Freizeitausgleich eintragen";
                }
                else
                {
                    ButtonSave.Content = "Abwesenheit eintragen";
                }
            }

            DataGridPreview.ItemsSource = previewItems;
            TextWorkDays.Text = $"{workDays} Tag{(workDays == 1 ? "" : "e")}";
            TextWeekendDays.Text = $"{weekendDays} Tag{(weekendDays == 1 ? "" : "e")}";
            TextTotalHours.Text = totalHours.ToString("F1", culture) + " h";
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

                    var animX = new DoubleAnimation(IndicatorTransform.X, pos.X, duration) { EasingFunction = easing };
                    var animY = new DoubleAnimation(IndicatorTransform.Y, pos.Y, duration) { EasingFunction = easing };
                    var animWidth = new DoubleAnimation(SlidingIndicator.Width, width, duration) { EasingFunction = easing };
                    var animHeight = new DoubleAnimation(SlidingIndicator.Height, height, duration) { EasingFunction = easing };

                    IndicatorTransform.BeginAnimation(TranslateTransform.XProperty, animX);
                    IndicatorTransform.BeginAnimation(TranslateTransform.YProperty, animY);
                    SlidingIndicator.BeginAnimation(FrameworkElement.WidthProperty, animWidth);
                    SlidingIndicator.BeginAnimation(FrameworkElement.HeightProperty, animHeight);
                }
                else
                {
                    IndicatorTransform.BeginAnimation(TranslateTransform.XProperty, null);
                    IndicatorTransform.BeginAnimation(TranslateTransform.YProperty, null);
                    SlidingIndicator.BeginAnimation(FrameworkElement.WidthProperty, null);
                    SlidingIndicator.BeginAnimation(FrameworkElement.HeightProperty, null);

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
                    MessageBox.Show(Window.GetWindow(this), "Bitte geben Sie eine gültige positive Stundenzahl an.", "Fehler", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }

            try
            {
                if (RadioRemove?.IsChecked == true)
                {
                    int deletedCount = DatabaseService.DeleteAbsenceRange(_directoryPath, fromDate, toDate, skipWeekends);
                    Log.Information($"Abwesenheits-Zeitraum gelöscht ({deletedCount} Tage).");
                    HasChanges = true;

                    LoadMonthData();
                    CustomCalendar.BuildCalendarGrid();
                    UpdatePreview();

                    if (BorderSuccessBadge != null && TextSuccessMessage != null)
                    {
                        TextSuccessMessage.Text = $"✓ Abwesenheit für {deletedCount} Tag{(deletedCount == 1 ? "" : "e")} entfernt!";
                        BorderSuccessBadge.Visibility = Visibility.Visible;
                    }

                    AbsenceSaved?.Invoke(this, EventArgs.Empty);
                }
                else
                {
                    int savedCount = DatabaseService.SaveAbsenceRange(_directoryPath, fromDate, toDate, selectedProject, skipWeekends, useTargetHours, customHours);
                    Log.Information($"Mehrtägige Abwesenheit '{selectedProject}' ({savedCount} Tage) gespeichert.");
                    HasChanges = true;

                    LoadMonthData();
                    CustomCalendar.BuildCalendarGrid();
                    UpdatePreview();

                    if (BorderSuccessBadge != null && TextSuccessMessage != null)
                    {
                        TextSuccessMessage.Text = $"✓ '{selectedProject}' ({savedCount} Tag{(savedCount == 1 ? "" : "e")}) gespeichert!";
                        BorderSuccessBadge.Visibility = Visibility.Visible;
                    }

                    AbsenceSaved?.Invoke(this, EventArgs.Empty);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(Window.GetWindow(this), $"Fehler beim Speichern der Abwesenheit: {ex.Message}", "Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
