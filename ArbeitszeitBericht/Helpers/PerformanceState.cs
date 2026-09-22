using System.ComponentModel;

namespace ArbeitszeitBericht.Helpers
{
    // A tiny INotifyPropertyChanged singleton that lets shared Styles/ControlTemplates in
    // App.xaml react live to App.ShadowLevel via ordinary WPF DataTriggers - the same
    // mechanism the rest of the UI already uses for DynamicResource-bound brushes/colors,
    // but for a case DynamicResource itself cannot handle well here.
    //
    // Why this exists instead of the original DynamicResource-to-{x:Null} resource override
    // (see Themes/PerformanceOverrides.Shadows.xaml, no longer used for this): the shadowed
    // elements are shared Styles/ControlTemplates applied to dozens of unrelated controls
    // across the app (buttons, combo boxes, card borders, ...), not a single control's own
    // code-behind - so there's no one DependencyProperty owner to add ShowNodeShadow/ShowPulse
    // style DPs to, the way TextEditorControl/CustomTitleBar/MainWindow do for their own
    // shadow/animation gating. Binding ControlTemplate.Triggers / Style.Triggers DataTriggers
    // to this singleton's ShowShadows property gives every one of those shared templates the
    // same live, no-restart re-evaluation without needing a bespoke DP per consumer.
    //
    // ShowShadows/ShowShadowsFull are only ever set from App.SetShadowLevel/App.OnStartup
    // (always on the UI thread, since Settings changes only happen from Settings UI event
    // handlers), so no Dispatcher marshalling is needed here.
    public sealed class PerformanceState : INotifyPropertyChanged
    {
        public static PerformanceState Instance { get; } = new PerformanceState();

        private PerformanceState() { }

        // True at ShadowLevel Full or Reduced, false only at Off - drives the shared
        // input/card/menu/tooltip shadows (see App.xaml's DataTriggers).
        private bool _showShadows = true;
        public bool ShowShadows
        {
            get => _showShadows;
            set
            {
                if (_showShadows == value) return;
                _showShadows = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowShadows)));
            }
        }

        // True only at ShadowLevel Full - drives the small set of shadows the user chose to
        // keep restricted to the highest quality level only (save/primary buttons, toasts):
        // Speichern/OK/Ja buttons (PrimaryButton style) and the toast notification card.
        private bool _showShadowsFull = true;
        public bool ShowShadowsFull
        {
            get => _showShadowsFull;
            set
            {
                if (_showShadowsFull == value) return;
                _showShadowsFull = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowShadowsFull)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
