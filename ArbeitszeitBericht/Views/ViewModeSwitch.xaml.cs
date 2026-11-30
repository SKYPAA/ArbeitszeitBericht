using System.Windows;
using System.Windows.Controls;
using ArbeitszeitBericht.Helpers;

namespace ArbeitszeitBericht.Views
{
    /// <summary>
    /// The two-segment switch between the two versions of the Hauptübersicht (classic / calendar), shown in the header of both.
    /// It only shows <see cref="Mode"/> (set by the host) and reports what the user picked through <see cref="ModeRequested"/>;
    /// the host makes the switch (MainWindow -> App.SetPeriodSelectionMode) and sets <see cref="Mode"/> on every instance.
    /// </summary>
    public partial class ViewModeSwitch : UserControl
    {
        /// <summary>The user picked the other segment (by mouse or with the arrow keys).</summary>
        public event EventHandler<PeriodSelectionMode>? ModeRequested;

        private PeriodSelectionMode _mode = PeriodSelectionMode.Buttons;
        private bool _updating;

        public ViewModeSwitch()
        {
            InitializeComponent();
            ApplyMode();
        }

        /// <summary>Which version is shown now (Buttons = classic, Calendar = calendar view). Setting it does not raise <see cref="ModeRequested"/>.</summary>
        public PeriodSelectionMode Mode
        {
            get => _mode;
            set
            {
                if (_mode == value) return;
                _mode = value;
                ApplyMode();
            }
        }

        private void ApplyMode()
        {
            _updating = true;
            try
            {
                RadioClassic.IsChecked = _mode == PeriodSelectionMode.Buttons;
                RadioCalendar.IsChecked = _mode == PeriodSelectionMode.Calendar;
            }
            finally
            {
                _updating = false;
            }
        }

        private void Segment_Checked(object sender, RoutedEventArgs e)
        {
            if (_updating) return;

            var picked = ReferenceEquals(sender, RadioCalendar) ? PeriodSelectionMode.Calendar : PeriodSelectionMode.Buttons;
            if (picked == _mode) return;

            _mode = picked;
            ModeRequested?.Invoke(this, picked);
        }
    }
}
