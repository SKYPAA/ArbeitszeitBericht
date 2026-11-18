using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ArbeitszeitBericht.Helpers;

namespace ArbeitszeitBericht.Views
{
    public partial class StatCard : UserControl
    {
        public static readonly DependencyProperty TitleProperty =
            DependencyProperty.Register(nameof(Title), typeof(string), typeof(StatCard), new PropertyMetadata(string.Empty));

        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(nameof(Value), typeof(string), typeof(StatCard), new PropertyMetadata("0:00 h"));

        public static readonly DependencyProperty SubtitleProperty =
            DependencyProperty.Register(nameof(Subtitle), typeof(string), typeof(StatCard), new PropertyMetadata(string.Empty));

        public static readonly DependencyProperty IconProperty =
            DependencyProperty.Register(nameof(Icon), typeof(IconKind?), typeof(StatCard), new PropertyMetadata(null));

        public static readonly DependencyProperty SubtitleIconProperty =
            DependencyProperty.Register(nameof(SubtitleIcon), typeof(IconKind?), typeof(StatCard), new PropertyMetadata(null));

        public static readonly DependencyProperty AccentBrushProperty =
            DependencyProperty.Register(nameof(AccentBrush), typeof(Brush), typeof(StatCard), new PropertyMetadata(Brushes.Transparent));

        public static readonly DependencyProperty IsEditModeProperty =
            DependencyProperty.Register(nameof(IsEditMode), typeof(bool), typeof(StatCard), new PropertyMetadata(false));

        public static readonly DependencyProperty IsCardSelectedProperty =
            DependencyProperty.Register(nameof(IsCardSelected), typeof(bool), typeof(StatCard), new PropertyMetadata(true));

        public static readonly RoutedEvent CardToggledEvent =
            EventManager.RegisterRoutedEvent(nameof(CardToggled), RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(StatCard));

        public event RoutedEventHandler CardToggled
        {
            add => AddHandler(CardToggledEvent, value);
            remove => RemoveHandler(CardToggledEvent, value);
        }

        public string Title
        {
            get => (string)GetValue(TitleProperty);
            set => SetValue(TitleProperty, value);
        }

        public string Value
        {
            get => (string)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        public string Subtitle
        {
            get => (string)GetValue(SubtitleProperty);
            set => SetValue(SubtitleProperty, value);
        }

        public IconKind? Icon
        {
            get => (IconKind?)GetValue(IconProperty);
            set => SetValue(IconProperty, value);
        }

        public IconKind? SubtitleIcon
        {
            get => (IconKind?)GetValue(SubtitleIconProperty);
            set => SetValue(SubtitleIconProperty, value);
        }

        public Brush AccentBrush
        {
            get => (Brush)GetValue(AccentBrushProperty);
            set => SetValue(AccentBrushProperty, value);
        }

        public bool IsEditMode
        {
            get => (bool)GetValue(IsEditModeProperty);
            set => SetValue(IsEditModeProperty, value);
        }

        public bool IsCardSelected
        {
            get => (bool)GetValue(IsCardSelectedProperty);
            set => SetValue(IsCardSelectedProperty, value);
        }

        public StatCard()
        {
            InitializeComponent();
        }

        private void UserControl_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (IsEditMode)
            {
                IsCardSelected = !IsCardSelected;
                RaiseEvent(new RoutedEventArgs(CardToggledEvent, this));
                e.Handled = true;
            }
        }
    }
}
