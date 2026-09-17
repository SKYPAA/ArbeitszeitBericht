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
            var geometryConverter = new GeometryConverter();
            switch (icon)
            {
                case MessageBoxImage.Error:
                    msgBox.PathIcon.Data = (Geometry)geometryConverter.ConvertFromString("M12,2C6.47,2 2,6.47 2,12C2,17.53 6.47,22 12,22C17.53,22 22,17.53 22,12C22,6.47 17.53,2 12,2M13,17H11V15H13V17M13,13H11V7H13V13Z")!;
                    msgBox.IconContainer.Background = new SolidColorBrush(Color.FromArgb(40, 239, 68, 68));
                    msgBox.PathIcon.Fill = new SolidColorBrush(Color.FromRgb(239, 68, 68));
                    break;

                case MessageBoxImage.Warning:
                    msgBox.PathIcon.Data = (Geometry)geometryConverter.ConvertFromString("M12,2L1,21H23M12,6L19.53,19H4.47M11,10V14H13V10M11,16V18H13V16")!;
                    msgBox.IconContainer.Background = new SolidColorBrush(Color.FromArgb(40, 245, 158, 11));
                    msgBox.PathIcon.Fill = new SolidColorBrush(Color.FromRgb(245, 158, 11));
                    break;

                case MessageBoxImage.Question:
                    msgBox.PathIcon.Data = (Geometry)geometryConverter.ConvertFromString("M12,2A10,10 0 0,0 2,12A10,10 0 0,0 12,22A10,10 0 0,0 22,12A10,10 0 0,0 12,2M12,20A8,8 0 0,1 4,12A8,8 0 0,1 12,4A8,8 0 0,1 20,12A8,8 0 0,1 12,20M12,6A4,4 0 0,0 8,10H10A2,2 0 0,1 12,8A2,2 0 0,1 14,10C14,12 11,11.75 11,15H13C13,12.75 16,12.5 16,10A4,4 0 0,0 12,6M11,16H13V18H11V16Z")!;
                    msgBox.IconContainer.Background = new SolidColorBrush(Color.FromArgb(40, 139, 92, 246));
                    msgBox.PathIcon.Fill = new SolidColorBrush(Color.FromRgb(139, 92, 246));
                    break;

                case MessageBoxImage.Information:
                default:
                    msgBox.PathIcon.Data = (Geometry)geometryConverter.ConvertFromString("M11,9H13V7H11M12,20A8,8 0 0,1 4,12A8,8 0 0,1 12,4A8,8 0 0,1 20,12A8,8 0 0,1 12,20M12,2A10,10 0 0,0 2,12A10,10 0 0,0 12,22A10,10 0 0,0 22,12A10,10 0 0,0 12,2M11,17H13V11H11V17Z")!;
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
