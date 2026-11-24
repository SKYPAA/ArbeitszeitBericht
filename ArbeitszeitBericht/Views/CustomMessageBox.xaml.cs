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
                // Frutiger Aero: the set's own status icons are the glossy Vista orbs / the yellow triangle already.
                msgBox.PathIcon.Kind = icon switch
                {
                    MessageBoxImage.Error => IconKind.Error,
                    MessageBoxImage.Warning => IconKind.Warning,
                    MessageBoxImage.Question => IconKind.Help,
                    _ => IconKind.Info
                };
                msgBox.IconContainer.Background = Brushes.Transparent;
                msgBox.PathIcon.Width = msgBox.PathIcon.Height = 36;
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
