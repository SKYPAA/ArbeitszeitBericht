using ArbeitszeitBericht.Helpers;
using System.Windows;
using System.Windows.Media;

namespace ArbeitszeitBericht.Views
{
    public partial class CustomMessageBox : Window
    {
        public MessageBoxResult Result { get; private set; } = MessageBoxResult.None;

        public CustomMessageBox()
        {
            InitializeComponent();
        }

        public static MessageBoxResult Show(string messageBoxText, string caption = "", MessageBoxButton button = MessageBoxButton.OK, MessageBoxImage icon = MessageBoxImage.None)
        {
            Window? activeWindow = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w.IsVisible) 
                                   ?? Application.Current?.MainWindow;
            return Show(activeWindow, messageBoxText, caption, button, icon);
        }

        public static MessageBoxResult Show(Window? owner, string messageBoxText, string caption = "", MessageBoxButton button = MessageBoxButton.OK, MessageBoxImage icon = MessageBoxImage.None)
        {
            var msgBox = new CustomMessageBox();
            if (owner != null && owner.IsVisible)
            {
                msgBox.Owner = owner;
                msgBox.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                msgBox.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }

            msgBox.Title = string.IsNullOrWhiteSpace(caption) ? "Hinweis" : caption;
            msgBox.TextMessage.Text = messageBoxText;

            ConfigureIcon(msgBox, icon);
            ConfigureButtons(msgBox, button);

            msgBox.ShowDialog();
            return msgBox.Result;
        }

        private static void ConfigureIcon(CustomMessageBox msgBox, MessageBoxImage icon)
        {
            if (App.IsRetroTheme)
            {
                // Windows 98: no tinted circle, the glyph in the classic message box colours.
                msgBox.IconContainer.Background = Brushes.Transparent;
                msgBox.PathIcon.Width = msgBox.PathIcon.Height = 32;
                (msgBox.PathIcon.Kind, msgBox.PathIcon.Fill) = icon switch
                {
                    MessageBoxImage.Error => (IconKind.Error, (Brush)new SolidColorBrush(Color.FromRgb(0xFF, 0x00, 0x00))),
                    MessageBoxImage.Warning => (IconKind.Warning, new SolidColorBrush(Color.FromRgb(0x80, 0x80, 0x00))),
                    MessageBoxImage.Question => (IconKind.Help, new SolidColorBrush(Color.FromRgb(0x00, 0x00, 0x80))),
                    _ => (IconKind.Info, new SolidColorBrush(Color.FromRgb(0x00, 0x00, 0x80)))
                };
                return;
            }

            if (App.IsAeroTheme)
            {
                // Frutiger Aero: the glossy Vista orbs, a lit sphere in the type colour with the white glyph on it.
                (msgBox.PathIcon.Kind, Color orb) = icon switch
                {
                    // The Error glyph is a filled disc, which would cover the orb: the Vista error orb carried a white cross.
                    MessageBoxImage.Error => (IconKind.Close, Color.FromRgb(0xD9, 0x37, 0x2A)),
                    MessageBoxImage.Warning => (IconKind.Warning, Color.FromRgb(0xE3, 0x9B, 0x12)),
                    MessageBoxImage.Question => (IconKind.Help, Color.FromRgb(0x1F, 0x7F, 0xD6)),
                    _ => (IconKind.Info, Color.FromRgb(0x1F, 0x7F, 0xD6))
                };
                msgBox.IconContainer.Background = AeroOrb(orb);
                msgBox.PathIcon.Width = msgBox.PathIcon.Height = 28;
                msgBox.PathIcon.Fill = Brushes.White;
                return;
            }

                        switch (icon)
            {
                case MessageBoxImage.Error:
                    msgBox.PathIcon.Kind = IconKind.Error;
                    msgBox.IconContainer.Background = new SolidColorBrush(Color.FromArgb(40, 239, 68, 68));
                    msgBox.PathIcon.Fill = new SolidColorBrush(Color.FromRgb(239, 68, 68));
                    break;

                case MessageBoxImage.Warning:
                    msgBox.PathIcon.Kind = IconKind.Warning;
                    msgBox.IconContainer.Background = new SolidColorBrush(Color.FromArgb(40, 245, 158, 11));
                    msgBox.PathIcon.Fill = new SolidColorBrush(Color.FromRgb(245, 158, 11));
                    break;

                case MessageBoxImage.Question:
                    msgBox.PathIcon.Kind = IconKind.Help;
                    msgBox.IconContainer.Background = new SolidColorBrush(Color.FromArgb(40, 139, 92, 246));
                    msgBox.PathIcon.Fill = new SolidColorBrush(Color.FromRgb(139, 92, 246));
                    break;

                case MessageBoxImage.Information:
                default:
                    msgBox.PathIcon.Kind = IconKind.Info;
                    msgBox.IconContainer.Background = new SolidColorBrush(Color.FromArgb(40, 59, 130, 246));
                    msgBox.PathIcon.Fill = new SolidColorBrush(Color.FromRgb(59, 130, 246));
                    break;
            }
        }

        /// <summary>A lit sphere: light near the upper left, the colour in the middle, deeper at the rim.</summary>
        private static Brush AeroOrb(Color color)
        {
            static Color Mix(Color a, Color b, double t) => Color.FromRgb(
                (byte)Math.Round(a.R + (b.R - a.R) * t), (byte)Math.Round(a.G + (b.G - a.G) * t), (byte)Math.Round(a.B + (b.B - a.B) * t));
            var brush = new RadialGradientBrush(new GradientStopCollection
            {
                new GradientStop(Mix(color, Colors.White, 0.65), 0),
                new GradientStop(color, 0.5),
                new GradientStop(Mix(color, Colors.Black, 0.3), 1)
            })
            {
                GradientOrigin = new Point(0.35, 0.28),
                RadiusX = 0.62,
                RadiusY = 0.62
            };
            brush.Freeze();
            return brush;
        }

        private static void ConfigureButtons(CustomMessageBox msgBox, MessageBoxButton button)
        {
            msgBox.ButtonOk.Visibility = Visibility.Collapsed;
            msgBox.ButtonCancel.Visibility = Visibility.Collapsed;
            msgBox.ButtonYes.Visibility = Visibility.Collapsed;
            msgBox.ButtonNo.Visibility = Visibility.Collapsed;

            switch (button)
            {
                case MessageBoxButton.OK:
                    msgBox.ButtonOk.Visibility = Visibility.Visible;
                    break;
                case MessageBoxButton.OKCancel:
                    msgBox.ButtonOk.Visibility = Visibility.Visible;
                    msgBox.ButtonCancel.Visibility = Visibility.Visible;
                    break;
                case MessageBoxButton.YesNo:
                    msgBox.ButtonYes.Visibility = Visibility.Visible;
                    msgBox.ButtonNo.Visibility = Visibility.Visible;
                    break;
                case MessageBoxButton.YesNoCancel:
                    msgBox.ButtonYes.Visibility = Visibility.Visible;
                    msgBox.ButtonNo.Visibility = Visibility.Visible;
                    msgBox.ButtonCancel.Visibility = Visibility.Visible;
                    break;
            }
        }

        private void ButtonOk_Click(object sender, RoutedEventArgs e)
        {
            Result = MessageBoxResult.OK;
            Close();
        }

        private void ButtonCancel_Click(object sender, RoutedEventArgs e)
        {
            Result = MessageBoxResult.Cancel;
            Close();
        }

        private void ButtonYes_Click(object sender, RoutedEventArgs e)
        {
            Result = MessageBoxResult.Yes;
            Close();
        }

        private void ButtonNo_Click(object sender, RoutedEventArgs e)
        {
            Result = MessageBoxResult.No;
            Close();
        }
    }
}
