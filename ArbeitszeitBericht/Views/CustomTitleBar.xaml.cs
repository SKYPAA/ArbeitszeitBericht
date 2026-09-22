using System.Windows;
using System.Windows.Controls;

namespace ArbeitszeitBericht.Views
{
    public partial class CustomTitleBar : UserControl
    {
        public static readonly DependencyProperty ShowPinButtonProperty =
            DependencyProperty.Register(nameof(ShowPinButton), typeof(bool), typeof(CustomTitleBar), new PropertyMetadata(true));

        public static readonly DependencyProperty ShowMinimizeButtonProperty =
            DependencyProperty.Register(nameof(ShowMinimizeButton), typeof(bool), typeof(CustomTitleBar), new PropertyMetadata(true));

        public static readonly DependencyProperty ShowMaximizeButtonProperty =
            DependencyProperty.Register(nameof(ShowMaximizeButton), typeof(bool), typeof(CustomTitleBar), new PropertyMetadata(true));

        // Performance mode: bindable mirror of App.AnimationLevel, used by the dirty-dot
        // pulsing Storyboard's MultiDataTrigger below. A DynamicResource Duration inside a
        // Storyboard's EnterActions is not valid WPF (that object graph is built eagerly at
        // parse time and throws a XamlParseException on load), so this DP gates whether the
        // whole Storyboard runs instead of varying its Duration. The pulse is a CONTINUOUS,
        // forever-repeating animation, so it only runs at the Full level - AnimationLevel.
        // Reduced specifically exists to keep quick one-shot transitions (sidebar slide,
        // analytics hover) while killing exactly this kind of ongoing cost (see
        // PERFORMANCE_SETTINGS_PLAN.md).
        public static readonly DependencyProperty ShowPulseProperty =
            DependencyProperty.Register(nameof(ShowPulse), typeof(bool), typeof(CustomTitleBar), new PropertyMetadata(true));

        public bool ShowPulse
        {
            get => (bool)GetValue(ShowPulseProperty);
            set => SetValue(ShowPulseProperty, value);
        }

        public bool ShowPinButton
        {
            get => (bool)GetValue(ShowPinButtonProperty);
            set => SetValue(ShowPinButtonProperty, value);
        }

        public bool ShowMinimizeButton
        {
            get => (bool)GetValue(ShowMinimizeButtonProperty);
            set => SetValue(ShowMinimizeButtonProperty, value);
        }

        public bool ShowMaximizeButton
        {
            get => (bool)GetValue(ShowMaximizeButtonProperty);
            set => SetValue(ShowMaximizeButtonProperty, value);
        }

        public CustomTitleBar()
        {
          this.InitializeComponent();

          // Performance mode: read once at construction, then keep live if the user changes
          // the setting while this title bar stays visible (same reasoning as
          // TextEditorControl/MainWindow). This title bar exists once per window (not per
          // day-tab), so "applies everywhere" for the pulse just means this one live binding.
          ShowPulse = App.AnimationLevel >= (int)PerformanceLevel.Full;
          App.PerformanceSettingsChanged += (s, e) => Dispatcher.Invoke(() => ShowPulse = App.AnimationLevel >= (int)PerformanceLevel.Full);
        }

        private void ButtonPin_Click(object sender, RoutedEventArgs e)
        {
            var window = Window.GetWindow(this);
            if (window != null)
            {
                window.Topmost = !window.Topmost;
            }
        }

        private void ButtonMinimize_Click(object sender, RoutedEventArgs e)
        {
            var window = Window.GetWindow(this);
            if (window != null)
            {
                window.WindowState = WindowState.Minimized;
            }
        }

        private void ButtonMaximize_Click(object sender, RoutedEventArgs e)
        {
            var window = Window.GetWindow(this);
            if (window != null)
            {
                window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            }
        }

        private void ButtonClose_Click(object sender, RoutedEventArgs e)
        {
            var window = Window.GetWindow(this);
            if (window != null)
            {
                window.Close();
            }
        }
    }
}
