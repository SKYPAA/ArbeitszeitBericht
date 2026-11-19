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

        // Liquid Glass is active (see App.IsGlassActive) AND the "Glas-Effekte" slider is at
        // or above PerformanceStages.GlassLiveStage: things that blur app content live (toast
        // backdrop, overlay bars) may do so. Set by App.ApplyTheme.
        private bool _useGlassLive;
        public bool UseGlassLive
        {
            get => _useGlassLive;
            set
            {
                if (_useGlassLive == value) return;
                _useGlassLive = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UseGlassLive)));
            }
        }

        // UseGlassLive AND the "Glas-Effekte" slider at its top stage (Voll): the live blur uses its
        // full radius. Below it (Reduziert) LiveBlurLayer blurs with ReducedBlurFactor of the radius -
        // a smaller kernel and a smaller bleed, so each scroll frame costs the graphics card less, at
        // the price of a less frosted look. Set by App.UpdatePerformanceFlags.
        public const double ReducedBlurFactor = 0.55;

        private bool _useStrongBlur;
        public bool UseStrongBlur
        {
            get => _useStrongBlur;
            set
            {
                if (_useStrongBlur == value) return;
                _useStrongBlur = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UseStrongBlur)));
            }
        }

        // UseGlassLive AND the Schwebend layout: the header/footer bars of views with a page
        // scroller lie over the content (Helpers/OverlayBars) and blur what scrolls beneath
        // them (Views/LiveBlurLayer). Otherwise the bars stay in their own row. Set by
        // App.ApplyTheme.
        private bool _useOverlayBars;
        public bool UseOverlayBars
        {
            get => _useOverlayBars;
            set
            {
                if (_useOverlayBars == value) return;
                _useOverlayBars = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UseOverlayBars)));
            }
        }

        // Liquid Glass is the material actually in use (App.IsGlassActive), regardless of the
        // "Glas-Effekte" level. Control templates in App.xaml use it to switch the few things a
        // token cannot express (press squish, glass-only extra layers). Set by App.ApplyTheme.
        private bool _useGlassControls;
        public bool UseGlassControls
        {
            get => _useGlassControls;
            set
            {
                if (_useGlassControls == value) return;
                _useGlassControls = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UseGlassControls)));
            }
        }

        // UseGlassControls AND animations are on (any stage above Aus): short one-shot press
        // feedback on buttons (a small squish that springs back).
        private bool _useGlassPress;
        public bool UseGlassPress
        {
            get => _useGlassPress;
            set
            {
                if (_useGlassPress == value) return;
                _useGlassPress = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UseGlassPress)));
            }
        }

        // UseGlassControls AND the top animation stage: the sliding selection pills stretch like a
        // droplet while they glide (Helpers/IndicatorMotion). Read from code, not bound.
        private bool _useLiquidMotion;
        public bool UseLiquidMotion
        {
            get => _useLiquidMotion;
            set
            {
                if (_useLiquidMotion == value) return;
                _useLiquidMotion = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UseLiquidMotion)));
            }
        }

        // UseGlassControls AND the "Glas-Effekte" slider at its top stage AND a GPU that can run the
        // ps_3_0 shader: the selection pills show the content under them refracted like a lens
        // (Effects/LiquidGlass.fx, Views/LiveBlurLayer's Lens gate). Set by App.ApplyTheme.
        private bool _useLiquidLens;
        public bool UseLiquidLens
        {
            get => _useLiquidLens;
            set
            {
                if (_useLiquidLens == value) return;
                _useLiquidLens = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UseLiquidLens)));
            }
        }

        // True while the user drags the window frame (WM_ENTERSIZEMOVE .. WM_EXITSIZEMOVE).
        // Live blur re-renders its source on every layout pass, which a resize triggers dozens
        // of times per second, so LiveBlurLayer steps aside for the duration of the drag.
        private bool _isResizing;
        public bool IsResizing
        {
            get => _isResizing;
            set
            {
                if (_isResizing == value) return;
                _isResizing = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsResizing)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
