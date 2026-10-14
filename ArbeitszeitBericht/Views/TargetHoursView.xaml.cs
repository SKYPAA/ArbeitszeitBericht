using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;
using Serilog;

namespace ArbeitszeitBericht.Views
{
    public partial class TargetHoursView : UserControl
    {
        private string _directoryPath = string.Empty;
        private bool _isUpdating = false;

        public event EventHandler? TargetHoursSaved;

        public TargetHoursConfig Config { get; private set; } = new TargetHoursConfig();

        // The XAML constructor does no database work: every host calls InitializeData before
        // the view is shown (MainWindow on each switch to Soll-Zeiten, TargetHoursSettingsWindow).
        public TargetHoursView()
        {
            InitializeComponent();
            ComboBoxHolidayRegion.ItemsSource = HolidayCalculator.Regions;
            ItemsVacationOverrides.ItemsSource = _vacationOverrides;
            Loaded += TargetHoursView_Loaded;
            SizeChanged += TargetHoursView_SizeChanged;
        }

        public TargetHoursView(string directoryPath) : this()
        {
            InitializeData(directoryPath);
        }

        private void TargetHoursView_Loaded(object sender, RoutedEventArgs e)
        {
            Window window = Window.GetWindow(this);
            if (window != null)
            {
                window.SizeChanged -= Window_SizeChanged;
                window.SizeChanged += Window_SizeChanged;
            }
            UpdateDayHeaderNames();
        }

        private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateDayHeaderNames();
        }

        private void TargetHoursView_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateDayHeaderNames();
        }

        private void UpdateDayHeaderNames()
        {
            Window window = Window.GetWindow(this);
            double windowWidth = window != null ? window.ActualWidth : ActualWidth;
            bool isNarrow = windowWidth < 850;
            HeaderMon.Text = isNarrow ? "Mo" : "Montag";
            HeaderTue.Text = isNarrow ? "Di" : "Dienstag";
            HeaderWed.Text = isNarrow ? "Mi" : "Mittwoch";
            HeaderThu.Text = isNarrow ? "Do" : "Donnerstag";
            HeaderFri.Text = isNarrow ? "Fr" : "Freitag";
            HeaderSat.Text = isNarrow ? "Sa" : "Samstag";
            HeaderSun.Text = isNarrow ? "So" : "Sonntag";
        }

        public void InitializeData(string directoryPath)
        {
            _directoryPath = string.IsNullOrEmpty(directoryPath) ? Properties.Settings.Default.FolderPath : directoryPath;
            if (string.IsNullOrEmpty(_directoryPath)) return;

            try
            {
                Config = DatabaseService.GetTargetHoursConfig(_directoryPath);
                LoadValues();
            }
            catch (Exception ex)
            {
                Log.Warning($"Fehler beim Laden der Sollzeiten-Konfiguration: {ex.Message}");
            }
        }

        private void LoadValues()
        {
            _isUpdating = true;
            try
            {
                SetDayValue(SliderMon, TxtMon, LblMon, Config.Monday);
                SetDayValue(SliderTue, TxtTue, LblTue, Config.Tuesday);
                SetDayValue(SliderWed, TxtWed, LblWed, Config.Wednesday);
                SetDayValue(SliderThu, TxtThu, LblThu, Config.Thursday);
                SetDayValue(SliderFri, TxtFri, LblFri, Config.Friday);
                SetDayValue(SliderSat, TxtSat, LblSat, Config.Saturday);
                SetDayValue(SliderSun, TxtSun, LblSun, Config.Sunday);

                TxtInitialOvertime.Text = Config.InitialOvertimeHours.ToString("0.##", CultureInfo.CurrentCulture);

                TxtVacationDays.Text = Config.VacationDaysPerYear > 0 ? Config.VacationDaysPerYear.ToString("0.##", CultureInfo.CurrentCulture) : string.Empty;
                TxtVacationStartYear.Text = Config.VacationStartYear > 0 ? Config.VacationStartYear.ToString(CultureInfo.InvariantCulture) : string.Empty;
                TxtVacationCarryOver.Text = Config.VacationCarryOverDays.ToString("0.##", CultureInfo.CurrentCulture);
                _vacationOverrides.Clear();
                foreach (var entry in Config.VacationDaysByYear.OrderBy(e => e.Key))
                {
                    _vacationOverrides.Add(new VacationOverrideRow
                    {
                        YearText = entry.Key.ToString(CultureInfo.InvariantCulture),
                        DaysText = entry.Value.ToString("0.##", CultureInfo.CurrentCulture)
                    });
                }

                CheckBoxHolidays.IsChecked = Config.HolidaysEnabled;
                ComboBoxHolidayRegion.SelectedValue = Config.HolidaysEnabled ? Config.HolidayRegion : null;
                CheckBoxHolidayBavaria.IsChecked = Config.HolidayAssumptionBavaria;
                UpdateHolidayControls();
            }
            finally
            {
                _isUpdating = false;
            }
        }

        // One "abweichender Anspruch" line; plain text properties, parsed when the view is saved.
        public class VacationOverrideRow
        {
            public string YearText { get; set; } = string.Empty;
            public string DaysText { get; set; } = string.Empty;
        }

        private readonly ObservableCollection<VacationOverrideRow> _vacationOverrides = new();

        private void ButtonAddVacationOverride_Click(object sender, RoutedEventArgs e)
        {
            int lastYear = _vacationOverrides.Select(r => int.TryParse(r.YearText, out int y) ? y : 0).DefaultIfEmpty(0).Max();
            _vacationOverrides.Add(new VacationOverrideRow
            {
                YearText = (lastYear > 0 ? lastYear + 1 : DateTime.Today.Year).ToString(CultureInfo.InvariantCulture),
                DaysText = TxtVacationDays.Text
            });
        }

        private void ButtonRemoveVacationOverride_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button { Tag: VacationOverrideRow row })
            {
                _vacationOverrides.Remove(row);
            }
        }

        // Parses the vacation card. Returns false (after telling the user) when something is invalid.
        private bool TryReadVacationSettings(out double daysPerYear, out int startYear, out double carryOver, out Dictionary<int, double> overrides)
        {
            daysPerYear = 0;
            startYear = 0;
            carryOver = 0;
            overrides = new Dictionary<int, double>();

            string problem = string.Empty;
            string daysText = TxtVacationDays.Text.Trim();
            string yearText = TxtVacationStartYear.Text.Trim();
            string carryText = TxtVacationCarryOver.Text.Trim();

            if (daysText.Length > 0 && (!TryParse(daysText, out daysPerYear) || daysPerYear < 0 || daysPerYear > 366))
                problem = "Die Urlaubstage pro Jahr müssen eine Zahl zwischen 0 und 366 sein.";
            else if (carryText.Length > 0 && !TryParse(carryText, out carryOver))
                problem = "Der Resturlaub zu Beginn muss eine Zahl sein.";
            else if (yearText.Length > 0 && (!int.TryParse(yearText, NumberStyles.None, CultureInfo.InvariantCulture, out startYear) || startYear < 2000 || startYear > 2100))
                problem = "„Erfasst ab Jahr“ muss ein Jahr zwischen 2000 und 2100 sein.";

            if (problem.Length == 0)
            {
                foreach (var row in _vacationOverrides)
                {
                    string rowYear = row.YearText.Trim();
                    string rowDays = row.DaysText.Trim();
                    if (rowYear.Length == 0 && rowDays.Length == 0) continue;

                    if (!int.TryParse(rowYear, NumberStyles.None, CultureInfo.InvariantCulture, out int year) || year < 2000 || year > 2100
                        || !TryParse(rowDays, out double days) || days < 0 || days > 366)
                    {
                        problem = "Jeder abweichende Anspruch braucht ein Jahr (2000-2100) und eine Tageszahl zwischen 0 und 366.";
                        break;
                    }
                    if (!overrides.TryAdd(year, days))
                    {
                        problem = $"Für das Jahr {year} ist der abweichende Anspruch mehrfach angegeben.";
                        break;
                    }
                }
            }

            if (problem.Length > 0)
            {
                CustomMessageBox.Show(Window.GetWindow(this), problem, "Ungültige Eingabe", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            // Entitlement given but no start year: track from the current year on.
            if (daysPerYear > 0 && startYear == 0)
            {
                startYear = DateTime.Today.Year;
            }
            return true;
        }

        public class HolidayRow
        {
            public string DateText { get; init; } = string.Empty;
            public string Name { get; init; } = string.Empty;
        }

        private static readonly CultureInfo GermanCulture = CultureInfo.GetCultureInfo("de-DE");

        // Enables/shows the holiday controls according to the check boxes and lists the holidays
        // of the selected region for the current year, so the user can check them. The list follows
        // the (unsaved) state of the controls; the numbers only change once the view is saved.
        private void UpdateHolidayControls()
        {
            bool enabled = CheckBoxHolidays.IsChecked == true;
            string region = enabled ? ComboBoxHolidayRegion.SelectedValue as string ?? string.Empty : string.Empty;

            ComboBoxHolidayRegion.IsEnabled = enabled;
            CheckBoxHolidayBavaria.Visibility = region == HolidayCalculator.Bavaria ? Visibility.Visible : Visibility.Collapsed;

            if (region.Length == 0)
            {
                ItemsHolidayList.ItemsSource = null;
                TextHolidayListTitle.Text = string.Empty;
                TextHolidayListTitle.Visibility = Visibility.Collapsed;
                TextHolidayListHint.Text = enabled
                    ? "Bitte ein Bundesland bzw. Österreich auswählen."
                    : "Feiertage sind ausgeschaltet: es gelten die Sollzeiten der Wochentage.";
                TextHolidayListHint.Visibility = Visibility.Visible;
                return;
            }

            int year = DateTime.Today.Year;
            var holidays = HolidayCalculator.GetHolidays(region, year, CheckBoxHolidayBavaria.IsChecked == true);
            ItemsHolidayList.ItemsSource = holidays
                .OrderBy(h => h.Key)
                .Select(h => new HolidayRow { DateText = h.Key.ToString("ddd dd.MM.yyyy", GermanCulture), Name = h.Value })
                .ToList();
            TextHolidayListTitle.Text = $"Feiertage {year} – {HolidayCalculator.GetRegionName(region)}";
            TextHolidayListTitle.Visibility = Visibility.Visible;
            TextHolidayListHint.Visibility = Visibility.Collapsed;
        }

        private void CheckBoxHolidays_Click(object sender, RoutedEventArgs e)
        {
            UpdateHolidayControls();
        }

        private void ComboBoxHolidayRegion_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdating) return;
            UpdateHolidayControls();
        }

        private void CheckBoxHolidayBavaria_Click(object sender, RoutedEventArgs e)
        {
            UpdateHolidayControls();
        }

        private void SetDayValue(Slider slider, TextBox textBox, TextBlock label, double hours)
        {
            slider.Value = Math.Clamp(hours, 0.0, 10.0);
            textBox.Text = hours.ToString("0.##", CultureInfo.CurrentCulture);
            label.Text = $"{hours:0.##} h";
        }

        private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isUpdating) return;

            _isUpdating = true;
            try
            {
                double val = Math.Round(e.NewValue * 4.0) / 4.0; // Snap to 0.25h steps for smooth sliders
                if (sender == SliderMon) UpdateDayUI(TxtMon, LblMon, val);
                else if (sender == SliderTue) UpdateDayUI(TxtTue, LblTue, val);
                else if (sender == SliderWed) UpdateDayUI(TxtWed, LblWed, val);
                else if (sender == SliderThu) UpdateDayUI(TxtThu, LblThu, val);
                else if (sender == SliderFri) UpdateDayUI(TxtFri, LblFri, val);
                else if (sender == SliderSat) UpdateDayUI(TxtSat, LblSat, val);
                else if (sender == SliderSun) UpdateDayUI(TxtSun, LblSun, val);
            }
            finally
            {
                _isUpdating = false;
            }
        }

        private void UpdateDayUI(TextBox textBox, TextBlock label, double val)
        {
            textBox.Text = val.ToString("0.##", CultureInfo.CurrentCulture);
            label.Text = $"{val:0.##} h";
        }

        private void TextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isUpdating) return;

            if (sender is TextBox textBox)
            {
                _isUpdating = true;
                try
                {
                    if (TryParse(textBox.Text, out double val))
                    {
                        var slider = GetSliderForTextBox(textBox);
                        var label = GetLabelForTextBox(textBox);

                        if (slider != null) slider.Value = Math.Clamp(val, 0.0, 10.0);
                        if (label != null) label.Text = $"{val:0.##} h";
                    }
                }
                finally
                {
                    _isUpdating = false;
                }
            }
        }

        private void TextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (sender is TextBox textBox && TryParse(textBox.Text, out double val))
            {
                _isUpdating = true;
                try
                {
                    textBox.Text = val.ToString("0.##", CultureInfo.CurrentCulture);
                }
                finally
                {
                    _isUpdating = false;
                }
            }
        }

        private void TextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && sender is TextBox textBox)
            {
                if (TryParse(textBox.Text, out double val))
                {
                    _isUpdating = true;
                    try
                    {
                        textBox.Text = val.ToString("0.##", CultureInfo.CurrentCulture);
                    }
                    finally
                    {
                        _isUpdating = false;
                    }
                }
                e.Handled = true;
            }
        }

        private Slider? GetSliderForTextBox(TextBox textBox)
        {
            if (textBox == TxtMon) return SliderMon;
            if (textBox == TxtTue) return SliderTue;
            if (textBox == TxtWed) return SliderWed;
            if (textBox == TxtThu) return SliderThu;
            if (textBox == TxtFri) return SliderFri;
            if (textBox == TxtSat) return SliderSat;
            if (textBox == TxtSun) return SliderSun;
            return null;
        }

        private TextBlock? GetLabelForTextBox(TextBox textBox)
        {
            if (textBox == TxtMon) return LblMon;
            if (textBox == TxtTue) return LblTue;
            if (textBox == TxtWed) return LblWed;
            if (textBox == TxtThu) return LblThu;
            if (textBox == TxtFri) return LblFri;
            if (textBox == TxtSat) return LblSat;
            if (textBox == TxtSun) return LblSun;
            return null;
        }

        public bool SaveValues()
        {
            if (!TryParse(TxtMon.Text, out double mon) ||
                !TryParse(TxtTue.Text, out double tue) ||
                !TryParse(TxtWed.Text, out double wed) ||
                !TryParse(TxtThu.Text, out double thu) ||
                !TryParse(TxtFri.Text, out double fri) ||
                !TryParse(TxtSat.Text, out double sat) ||
                !TryParse(TxtSun.Text, out double sun) ||
                !TryParse(TxtInitialOvertime.Text, out double initOvertime))
            {
                CustomMessageBox.Show(Window.GetWindow(this), "Bitte geben Sie gültige Zahlenwerte ein.", "Ungültige Eingabe", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            bool holidaysOn = CheckBoxHolidays.IsChecked == true;
            string holidayRegion = ComboBoxHolidayRegion.SelectedValue as string ?? string.Empty;
            if (holidaysOn && holidayRegion.Length == 0)
            {
                CustomMessageBox.Show(Window.GetWindow(this), "Bitte wählen Sie ein Bundesland bzw. Österreich für die gesetzlichen Feiertage aus (oder schalten Sie die Feiertage aus).", "Region fehlt", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            if (!TryReadVacationSettings(out double vacationDays, out int vacationStartYear, out double vacationCarryOver, out var vacationOverrides))
            {
                return false;
            }

            Config.Monday = Math.Max(0, mon);
            Config.Tuesday = Math.Max(0, tue);
            Config.Wednesday = Math.Max(0, wed);
            Config.Thursday = Math.Max(0, thu);
            Config.Friday = Math.Max(0, fri);
            Config.Saturday = Math.Max(0, sat);
            Config.Sunday = Math.Max(0, sun);
            Config.InitialOvertimeHours = initOvertime;
            Config.VacationDaysPerYear = vacationDays;
            Config.VacationStartYear = vacationStartYear;
            Config.VacationCarryOverDays = vacationCarryOver;
            Config.VacationDaysByYear = vacationOverrides;
            if (vacationStartYear > 0 && TxtVacationStartYear.Text.Trim().Length == 0)
            {
                TxtVacationStartYear.Text = vacationStartYear.ToString(CultureInfo.InvariantCulture);
            }
            Config.HolidayRegion = holidaysOn ? holidayRegion : string.Empty;
            Config.HolidayAssumptionBavaria = CheckBoxHolidayBavaria.IsChecked == true;

            try
            {
                DatabaseService.SaveTargetHoursConfig(_directoryPath, Config);
                Log.Information($"Sollzeiten-Konfiguration für '{_directoryPath}' erfolgreich gespeichert.");
                ToastService.Success("Sollzeiten erfolgreich gespeichert.");
                TargetHoursSaved?.Invoke(this, EventArgs.Empty);
                return true;
            }
            catch (Exception ex)
            {
                CustomMessageBox.Show(Window.GetWindow(this), $"Fehler beim Speichern der Sollzeiten:\n{ex.Message}", "Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            SaveValues();
        }

        private static bool TryParse(string input, out double value)
        {
            return double.TryParse(input.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out value);
        }

        private void Slider_DragStarted(object sender, DragStartedEventArgs e)
        {
            Mouse.OverrideCursor = CustomCursors.Grabbing;
        }

        private void Slider_DragCompleted(object sender, DragCompletedEventArgs e)
        {
            Mouse.OverrideCursor = null;
        }

        protected override void OnPreviewMouseUp(MouseButtonEventArgs e)
        {
            base.OnPreviewMouseUp(e);
            if (Mouse.OverrideCursor == CustomCursors.Grabbing)
            {
                Mouse.OverrideCursor = null;
            }
        }
    }
}
