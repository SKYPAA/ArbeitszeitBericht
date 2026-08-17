using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;
using Serilog;

namespace ArbeitszeitBericht.Views
{
    public partial class TargetHoursView : UserControl
    {
        private string _directoryPath = string.Empty;
        private DispatcherTimer? _statusTimer;
        private bool _isUpdating = false;

        public event EventHandler? TargetHoursSaved;

        public TargetHoursConfig Config { get; private set; } = new TargetHoursConfig();

        public TargetHoursView() : this(Properties.Settings.Default.FolderPath)
        {
        }

        public TargetHoursView(string directoryPath)
        {
            InitializeComponent();
            Loaded += TargetHoursView_Loaded;
            SizeChanged += TargetHoursView_SizeChanged;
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
            }
            finally
            {
                _isUpdating = false;
            }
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
                MessageBox.Show(Window.GetWindow(this), "Bitte geben Sie gültige Zahlenwerte ein.", "Ungültige Eingabe", MessageBoxButton.OK, MessageBoxImage.Warning);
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

            try
            {
                DatabaseService.SaveTargetHoursConfig(_directoryPath, Config);
                Log.Information($"Sollzeiten-Konfiguration für '{_directoryPath}' erfolgreich gespeichert.");
                ShowStatusMessage("✓ Sollzeiten erfolgreich gespeichert.");
                TargetHoursSaved?.Invoke(this, EventArgs.Empty);
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(Window.GetWindow(this), $"Fehler beim Speichern der Sollzeiten:\n{ex.Message}", "Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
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
