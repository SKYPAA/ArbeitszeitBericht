using System.Windows;
using System.Windows.Controls;

namespace ArbeitszeitBericht.Views
{
    /// <summary>
    /// Unified bottom action bar for views with a primary Save action (and an
    /// optional adjacent Delete action). Edit SaveActionBar.xaml to change how
    /// every Save/Delete button in the application looks and behaves.
    /// </summary>
    public partial class SaveActionBar : UserControl
    {
        public static readonly DependencyProperty SaveButtonTextProperty =
            DependencyProperty.Register(nameof(SaveButtonText), typeof(string), typeof(SaveActionBar), new PropertyMetadata("Speichern"));

        public static readonly DependencyProperty IsSaveEnabledProperty =
            DependencyProperty.Register(nameof(IsSaveEnabled), typeof(bool), typeof(SaveActionBar), new PropertyMetadata(true));

        public static readonly DependencyProperty SaveButtonMinWidthProperty =
            DependencyProperty.Register(nameof(SaveButtonMinWidth), typeof(double), typeof(SaveActionBar), new PropertyMetadata(90.0));

        public static readonly DependencyProperty SaveButtonPaddingProperty =
            DependencyProperty.Register(nameof(SaveButtonPadding), typeof(Thickness), typeof(SaveActionBar), new PropertyMetadata(new Thickness(12, 6, 12, 6)));

        public static readonly DependencyProperty DeleteButtonTextProperty =
            DependencyProperty.Register(nameof(DeleteButtonText), typeof(string), typeof(SaveActionBar), new PropertyMetadata("Löschen"));

        public static readonly DependencyProperty IsDeleteVisibleProperty =
            DependencyProperty.Register(nameof(IsDeleteVisible), typeof(bool), typeof(SaveActionBar), new PropertyMetadata(false));

        public static readonly DependencyProperty IsDeleteEnabledProperty =
            DependencyProperty.Register(nameof(IsDeleteEnabled), typeof(bool), typeof(SaveActionBar), new PropertyMetadata(true));

        public static readonly DependencyProperty ExtraContentProperty =
            DependencyProperty.Register(nameof(ExtraContent), typeof(object), typeof(SaveActionBar), new PropertyMetadata(null));

        public static readonly DependencyProperty CenterContentProperty =
            DependencyProperty.Register(nameof(CenterContent), typeof(object), typeof(SaveActionBar), new PropertyMetadata(null));

        public static readonly DependencyProperty BlurSourceProperty =
            DependencyProperty.Register(nameof(BlurSource), typeof(UIElement), typeof(SaveActionBar), new PropertyMetadata(null));

        public static readonly DependencyProperty IsEmbeddedProperty =
            DependencyProperty.Register(nameof(IsEmbedded), typeof(bool), typeof(SaveActionBar), new PropertyMetadata(false));

        public static readonly RoutedEvent SaveClickEvent =
            EventManager.RegisterRoutedEvent(nameof(SaveClick), RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(SaveActionBar));

        public event RoutedEventHandler SaveClick
        {
            add => AddHandler(SaveClickEvent, value);
            remove => RemoveHandler(SaveClickEvent, value);
        }

        public static readonly RoutedEvent DeleteClickEvent =
            EventManager.RegisterRoutedEvent(nameof(DeleteClick), RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(SaveActionBar));

        public event RoutedEventHandler DeleteClick
        {
            add => AddHandler(DeleteClickEvent, value);
            remove => RemoveHandler(DeleteClickEvent, value);
        }

        /// <summary>Text shown on the Save button (e.g. "Speichern", "Abwesenheit eintragen").</summary>
        public string SaveButtonText
        {
            get => (string)GetValue(SaveButtonTextProperty);
            set => SetValue(SaveButtonTextProperty, value);
        }

        /// <summary>Whether the Save button is enabled.</summary>
        public bool IsSaveEnabled
        {
            get => (bool)GetValue(IsSaveEnabledProperty);
            set => SetValue(IsSaveEnabledProperty, value);
        }

        public double SaveButtonMinWidth
        {
            get => (double)GetValue(SaveButtonMinWidthProperty);
            set => SetValue(SaveButtonMinWidthProperty, value);
        }

        public Thickness SaveButtonPadding
        {
            get => (Thickness)GetValue(SaveButtonPaddingProperty);
            set => SetValue(SaveButtonPaddingProperty, value);
        }

        /// <summary>Text shown on the optional Delete button.</summary>
        public string DeleteButtonText
        {
            get => (string)GetValue(DeleteButtonTextProperty);
            set => SetValue(DeleteButtonTextProperty, value);
        }

        /// <summary>Whether the Delete button (directly left of Save) is shown at all, e.g. only while editing an existing item.</summary>
        public bool IsDeleteVisible
        {
            get => (bool)GetValue(IsDeleteVisibleProperty);
            set => SetValue(IsDeleteVisibleProperty, value);
        }

        /// <summary>Whether the Delete button is enabled.</summary>
        public bool IsDeleteEnabled
        {
            get => (bool)GetValue(IsDeleteEnabledProperty);
            set => SetValue(IsDeleteEnabledProperty, value);
        }

        /// <summary>Optional content docked to the far left of the bar (status badges, etc. - not for named/code-behind-referenced elements).</summary>
        public object ExtraContent
        {
            get => GetValue(ExtraContentProperty);
            set => SetValue(ExtraContentProperty, value);
        }

        /// <summary>Optional content centered in the bar (e.g. a totals readout).</summary>
        public object CenterContent
        {
            get => GetValue(CenterContentProperty);
            set => SetValue(CenterContentProperty, value);
        }

        /// <summary>The element whose content scrolls under this bar when it overlays it (live blur source, see LiveBlurLayer). Leave unset for bars that never overlay content.</summary>
        public UIElement? BlurSource
        {
            get => (UIElement?)GetValue(BlurSourceProperty);
            set => SetValue(BlurSourceProperty, value);
        }

        /// <summary>True when the bar sits inside another island (e.g. the project form area): it is then drawn flat and transparent with a hairline above instead of as its own footer capsule.</summary>
        public bool IsEmbedded
        {
            get => (bool)GetValue(IsEmbeddedProperty);
            set => SetValue(IsEmbeddedProperty, value);
        }

        public SaveActionBar()
        {
            InitializeComponent();
        }

        private void ButtonSave_Click(object sender, RoutedEventArgs e)
        {
            RaiseEvent(new RoutedEventArgs(SaveClickEvent, this));
        }

        private void ButtonDelete_Click(object sender, RoutedEventArgs e)
        {
            RaiseEvent(new RoutedEventArgs(DeleteClickEvent, this));
        }
    }
}
