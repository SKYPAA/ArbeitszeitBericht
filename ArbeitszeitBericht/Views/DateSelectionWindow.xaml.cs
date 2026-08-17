using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Views
{
    public partial class DateSelectionWindow : Window
    {
        private readonly string _directoryPath;

        public DateTime SelectedDate { get; private set; } = DateTime.Today;

        public static readonly DependencyProperty DayDurationsProperty =
            DependencyProperty.Register(nameof(DayDurations), typeof(Dictionary<DateTime, TimeSpan>), typeof(DateSelectionWindow), new PropertyMetadata(null));

        public Dictionary<DateTime, TimeSpan> DayDurations
        {
            get => (Dictionary<DateTime, TimeSpan>)GetValue(DayDurationsProperty);
            set => SetValue(DayDurationsProperty, value);
        }

        public DateSelectionWindow(string directoryPath, DateTime? initialDate = null)
        {
            this._directoryPath = directoryPath;
            this.InitializeComponent();
            
            DateTime defaultDate = initialDate ?? DateTime.Today;
            this.CalendarSelect.SelectedDate = defaultDate;
            this.CalendarSelect.DisplayDate = defaultDate;
            this.LoadMonthData();
        }

        private void LoadMonthData()
        {
            this.DayDurations = DatabaseService.LoadMonthDurations(this._directoryPath, this.CalendarSelect.DisplayDate);
        }

        private void CalendarSelect_DisplayDateChanged(object? sender, CalendarDateChangedEventArgs e)
        {
            this.LoadMonthData();
        }



        private void CalendarSelect_SelectedDatesChanged(object? sender, SelectionChangedEventArgs e)
        {
            // Release mouse capture on selection so that subsequent button clicks register immediately (without needing two clicks).
            Mouse.Capture(null);
        }

        private void ButtonOk_Click(object sender, RoutedEventArgs e)
        {
            if (this.CalendarSelect.SelectedDate.HasValue)
            {
                this.SelectedDate = this.CalendarSelect.SelectedDate.Value;
                this.DialogResult = true;
            }
            else
            {
                MessageBox.Show(this, "Bitte wählen Sie ein Datum aus.", "Hinweis", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            this.Close();
        }

        private void ButtonCancel_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }
    }
}
