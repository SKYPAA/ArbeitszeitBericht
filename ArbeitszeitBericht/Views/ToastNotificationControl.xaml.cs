using ArbeitszeitBericht.Helpers;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Views
{
    public partial class ToastNotificationControl : UserControl
    {
        // The element whose content shows (blurred) behind the toast when live blur is on - the
        // main shell. Must not be an ancestor of the toast (see LiveBlurLayer).
        public static readonly DependencyProperty BlurSourceProperty =
            DependencyProperty.Register(nameof(BlurSource), typeof(UIElement), typeof(ToastNotificationControl), new PropertyMetadata(null));

        public UIElement? BlurSource
        {
            get => (UIElement?)GetValue(BlurSourceProperty);
            set => SetValue(BlurSourceProperty, value);
        }

        private readonly DispatcherTimer _dismissTimer;
        private bool _isShowing = false;

        public ToastNotificationControl()
        {
            InitializeComponent();
            Visibility = Visibility.Collapsed;
            Opacity = 0;

            _dismissTimer = new DispatcherTimer();
            _dismissTimer.Tick += DismissTimer_Tick;
        }

        // The action of the toast on screen. Dropped when the toast closes or is replaced, so a
        // late click can never run the action of a toast that is gone.
        private Action? _action;

        public void ShowToast(string message, ToastType type, int durationMs = 2800)
        {
            ShowToast(new ToastRequest(message, type, durationMs));
        }

        public void ShowToast(ToastRequest request)
        {
            _dismissTimer.Stop();

            string message = request.Message;
            ToastType type = request.Type;
            int durationMs = request.DurationMs;

            TextMessage.Text = message;
            ConfigureTypeAppearance(type);

            _action = request.Action;
            ButtonAction.Content = request.ActionText;
            ButtonAction.Visibility = request.Action != null && !string.IsNullOrEmpty(request.ActionText) ? Visibility.Visible : Visibility.Collapsed;

            Visibility = Visibility.Visible;
            _isShowing = true;

            // Animate Slide In from top (Y: -60 -> 12) and Fade In (Opacity: 0 -> 1)
            var storyboard = new Storyboard();

            var slideAnim = new DoubleAnimation
            {
                From = ToastTransform.Y < 0 ? -60 : ToastTransform.Y,
                To = 12,
                Duration = TimeSpan.FromMilliseconds(280),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            Storyboard.SetTarget(slideAnim, this);
            Storyboard.SetTargetProperty(slideAnim, new PropertyPath("(UIElement.RenderTransform).(TranslateTransform.Y)"));
            storyboard.Children.Add(slideAnim);

            var fadeAnim = new DoubleAnimation
            {
                From = Opacity,
                To = 1.0,
                Duration = TimeSpan.FromMilliseconds(220),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            Storyboard.SetTarget(fadeAnim, this);
            Storyboard.SetTargetProperty(fadeAnim, new PropertyPath(OpacityProperty));
            storyboard.Children.Add(fadeAnim);

            storyboard.Begin();
            // The blurred copy under the card follows it frame by frame only while it slides.
            ToastBlurLayer.FollowFor(slideAnim.Duration.TimeSpan);

            if (durationMs > 0)
            {
                _dismissTimer.Interval = TimeSpan.FromMilliseconds(durationMs);
                _dismissTimer.Start();
            }
        }

        public void Dismiss()
        {
            if (!_isShowing && Visibility == Visibility.Collapsed) return;
            _dismissTimer.Stop();
            _isShowing = false;
            _action = null;

            // Animate Slide Out back upwards (Y: 12 -> -60) and Fade Out (Opacity: 1 -> 0)
            var storyboard = new Storyboard();

            var slideAnim = new DoubleAnimation
            {
                To = -60,
                Duration = TimeSpan.FromMilliseconds(240),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
            };
            Storyboard.SetTarget(slideAnim, this);
            Storyboard.SetTargetProperty(slideAnim, new PropertyPath("(UIElement.RenderTransform).(TranslateTransform.Y)"));
            storyboard.Children.Add(slideAnim);

            var fadeAnim = new DoubleAnimation
            {
                To = 0.0,
                Duration = TimeSpan.FromMilliseconds(200),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
            };
            Storyboard.SetTarget(fadeAnim, this);
            Storyboard.SetTargetProperty(fadeAnim, new PropertyPath(OpacityProperty));
            storyboard.Children.Add(fadeAnim);

            storyboard.Completed += (s, e) =>
            {
                if (!_isShowing)
                {
                    Visibility = Visibility.Collapsed;
                }
            };

            storyboard.Begin();
            ToastBlurLayer.FollowFor(slideAnim.Duration.TimeSpan);
        }

        private void DismissTimer_Tick(object? sender, EventArgs e)
        {
            Dismiss();
        }

        private void ButtonClose_Click(object sender, RoutedEventArgs e)
        {
            Dismiss();
            e.Handled = true;
        }

        private void Toast_MouseDown(object sender, MouseButtonEventArgs e)
        {
            // The action button needs the card to stay while the mouse button is down (a slow click
            // would otherwise find it already fading out); its own Click closes the toast.
            if (IsInsideActionButton(e.OriginalSource as DependencyObject))
            {
                return;
            }

            Dismiss();
            e.Handled = true;
        }

        private bool IsInsideActionButton(DependencyObject? source)
        {
            while (source != null)
            {
                if (ReferenceEquals(source, ButtonAction)) return true;
                source = source is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
            }
            return false;
        }

        private void ButtonAction_Click(object sender, RoutedEventArgs e)
        {
            var action = _action;
            _action = null;
            Dismiss();
            e.Handled = true;

            try
            {
                action?.Invoke();
            }
            catch (Exception ex)
            {
                Serilog.Log.Error(ex, "Aktion eines Hinweises ist fehlgeschlagen");
            }
        }

        private void ConfigureTypeAppearance(ToastType type)
        {
                        switch (type)
            {
                case ToastType.Success:
                    // Checkmark
                    PathIcon.Kind = IconKind.Check;
                    IconBadgeBorder.Background = new SolidColorBrush(Color.FromArgb(38, 16, 185, 129));
                    PathIcon.Fill = (Brush)FindResource("SuccessBrush");
                    ToastCardBorder.BorderBrush = (Brush)FindResource("SuccessBrush");
                    break;

                case ToastType.Warning:
                    // Alert triangle
                    PathIcon.Kind = IconKind.Warning;
                    IconBadgeBorder.Background = new SolidColorBrush(Color.FromArgb(38, 245, 158, 11));
                    PathIcon.Fill = (Brush)FindResource("WarningBrush");
                    ToastCardBorder.BorderBrush = (Brush)FindResource("WarningBrush");
                    break;

                case ToastType.Error:
                    // Cross circle
                    PathIcon.Kind = IconKind.Error;
                    IconBadgeBorder.Background = new SolidColorBrush(Color.FromArgb(38, 220, 38, 38));
                    PathIcon.Fill = (Brush)FindResource("ErrorBrush");
                    ToastCardBorder.BorderBrush = (Brush)FindResource("ErrorBrush");
                    break;

                case ToastType.Info:
                default:
                    // Information circle
                    PathIcon.Kind = IconKind.Info;
                    IconBadgeBorder.Background = new SolidColorBrush(Color.FromArgb(38, 59, 130, 246));
                    PathIcon.Fill = (Brush)FindResource("PrimaryBrush");
                    ToastCardBorder.BorderBrush = (Brush)FindResource("PrimaryBrush");
                    break;
            }

            // Frutiger Aero: the set's status icons are full-colour orbs already - no tinted badge behind them.
            if (App.IsAeroTheme)
            {
                IconBadgeBorder.Background = Brushes.Transparent;
                PathIcon.Width = PathIcon.Height = 22;
            }
            else
            {
                PathIcon.Width = PathIcon.Height = 14;
            }

            // Windows 98: a tooltip-yellow note with a black frame instead of the coloured card (the icon keeps
            // the type colour). A local value beats the card's style, so it is cleared again in other themes.
            if (App.IsRetroTheme)
            {
                ToastCardBorder.Background = (Brush)FindResource("Win98InfoBrush");
                ToastCardBorder.BorderBrush = Brushes.Black;
                IconBadgeBorder.Background = Brushes.Transparent;
            }
            else
            {
                ToastCardBorder.ClearValue(Border.BackgroundProperty);
            }
        }
    }
}
