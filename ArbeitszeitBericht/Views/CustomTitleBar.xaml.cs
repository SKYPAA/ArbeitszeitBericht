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
