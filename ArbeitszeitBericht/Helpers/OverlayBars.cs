using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ArbeitszeitBericht.Helpers
{
    // Lets a view's header/footer bars either sit in their own Grid rows (the default, and the
    // only mode for the Klassisch layout, Solid material and "Glas-Effekte: Aus") or lie OVER
    // the view's scrolling content so the content scrolls underneath them and the bars show it
    // blurred (Views/LiveBlurLayer). Which of the two is decided by
    // PerformanceState.UseOverlayBars (Schwebend layout + Liquid Glass + live blur on); the
    // behavior follows it live.
    //
    // The view keeps its normal three-row structure (header row, content row, footer row). Wrap
    // the view's ScrollViewer in a plain Border, attach the behavior to that Border and name the
    // bar elements (the host elements in the Auto rows):
    //
    //   <Grid>  rows: Auto, *, Auto
    //     <Grid x:Name="HeaderHost" Grid.Row="0">...LiveBlurLayer + bar...</Grid>
    //     <Border x:Name="ContentHost" Grid.Row="1"
    //             helpers:OverlayBars.HeaderName="HeaderHost" helpers:OverlayBars.FooterName="FooterHost">
    //       <ScrollViewer x:Name="MainScroll">...</ScrollViewer>
    //     </Border>
    //     <local:SaveActionBar x:Name="FooterHost" Grid.Row="2" BlurSource="{Binding ElementName=MainScroll}"/>
    //   </Grid>
    //
    // Overlay mode does three things, and docked mode restores every one of them exactly:
    //  1. the wrapper is moved to row 0 and made to span every row, and the bars get a higher
    //     Panel.ZIndex, so the bars lie over the content;
    //  2. the bars' heights (bar + its margins) are added to the Margin of the ScrollViewer's
    //     CONTENT element, so at scroll position 0 nothing is hidden. The inset has to go there:
    //     ScrollViewer.Padding does not pad the scrolled content - the default template applies
    //     it as a margin around the VIEWPORT, so content would never scroll into it. The
    //     ScrollViewer's own Padding is therefore moved into that margin and set to 0;
    //  3. the wrapper gets an OpacityMask with a rounded hole exactly where each bar's capsule
    //     is. Without it the sharp content would still show through the bar's translucent tint
    //     and the blurred copy would only smear over it. The mask has to sit on the WRAPPER, not
    //     on the ScrollViewer: a VisualBrush mirror honors its source's own mask/clip/opacity, so
    //     a hole in the ScrollViewer itself would punch the same hole into the blurred copy.
    //
    // The bars' own Margin/CornerRadius come from the layout resources (ViewHeaderBar /
    // ViewFooterBar styles), so they float in the overlay just as they do docked.
    //
    // Views with a second scroller inside the content (AbsenceView in wide mode) listen to the
    // InsetsChanged event and read IsActive; they have to stretch that scroller under the bars
    // themselves, see AbsenceView.UpdateRightPanelOverlay.
    public static class OverlayBars
    {
        public static readonly DependencyProperty HeaderNameProperty =
            DependencyProperty.RegisterAttached("HeaderName", typeof(string), typeof(OverlayBars),
                new PropertyMetadata(null, OnConfigChanged));

        public static readonly DependencyProperty FooterNameProperty =
            DependencyProperty.RegisterAttached("FooterName", typeof(string), typeof(OverlayBars),
                new PropertyMetadata(null, OnConfigChanged));

        private static readonly DependencyProperty ControllerProperty =
            DependencyProperty.RegisterAttached("Controller", typeof(Controller), typeof(OverlayBars));

        private static readonly DependencyPropertyKey IsActivePropertyKey =
            DependencyProperty.RegisterAttachedReadOnly("IsActive", typeof(bool), typeof(OverlayBars),
                new PropertyMetadata(false));

        // True while the bars actually lie over the content (not merely while the setting asks for it).
        public static readonly DependencyProperty IsActiveProperty = IsActivePropertyKey.DependencyProperty;

        // Raised on the wrapper whenever the overlay turns on or off or the inset it puts on the
        // ScrollViewer's content changes. Views with a SECOND scroller inside the content (the wide
        // AbsenceView: calendar fixed, summary panel scrolling) react to it, since they have to
        // stretch that scroller under the bars themselves. The wrapper's content margin is already
        // up to date when the event is raised. A property-changed event on the margin would not do:
        // toggling the overlay moves the content but need not change its size.
        public static readonly RoutedEvent InsetsChangedEvent =
            EventManager.RegisterRoutedEvent("InsetsChanged", RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(OverlayBars));

        public static void AddInsetsChangedHandler(DependencyObject d, RoutedEventHandler handler) =>
            (d as UIElement)?.AddHandler(InsetsChangedEvent, handler);
        public static void RemoveInsetsChangedHandler(DependencyObject d, RoutedEventHandler handler) =>
            (d as UIElement)?.RemoveHandler(InsetsChangedEvent, handler);

        public static bool GetIsActive(DependencyObject d) => (bool)d.GetValue(IsActiveProperty);

        // A view can veto the overlay (default true): the dashboard overlays only while its scrolling
        // page (Visuell) is shown, the other page (Listen) stays docked.
        public static readonly DependencyProperty EnabledProperty =
            DependencyProperty.RegisterAttached("Enabled", typeof(bool), typeof(OverlayBars),
                new PropertyMetadata(true, (d, e) => { if (d.GetValue(ControllerProperty) is Controller c) c.Reevaluate(); }));

        public static bool GetEnabled(DependencyObject d) => (bool)d.GetValue(EnabledProperty);
        public static void SetEnabled(DependencyObject d, bool value) => d.SetValue(EnabledProperty, value);

        // The space the bars take (the header host's height / the footer host's height) while the
        // overlay is on, 0 otherwise. For a wrapper whose child is NOT a ScrollViewer (the dashboard:
        // a TabControl whose page scrolls itself) the view applies the inset to its content.
        private static readonly DependencyPropertyKey TopInsetPropertyKey =
            DependencyProperty.RegisterAttachedReadOnly("TopInset", typeof(double), typeof(OverlayBars), new PropertyMetadata(0.0));
        public static readonly DependencyProperty TopInsetProperty = TopInsetPropertyKey.DependencyProperty;
        public static double GetTopInset(DependencyObject d) => (double)d.GetValue(TopInsetProperty);

        public static string? GetHeaderName(DependencyObject d) => (string?)d.GetValue(HeaderNameProperty);
        public static void SetHeaderName(DependencyObject d, string? value) => d.SetValue(HeaderNameProperty, value);
        public static string? GetFooterName(DependencyObject d) => (string?)d.GetValue(FooterNameProperty);
        public static void SetFooterName(DependencyObject d, string? value) => d.SetValue(FooterNameProperty, value);

        private static void OnConfigChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not Border wrapper) return;

            if (wrapper.GetValue(ControllerProperty) is Controller existing)
            {
                existing.Reconfigure();
                return;
            }
            wrapper.SetValue(ControllerProperty, new Controller(wrapper));
        }

        private sealed class Controller
        {
            // How far past the wrapper's bounds the mask extends, so that content which
            // overflows the wrapper (card shadows) is not cut off by the mask.
            private const double MaskExtent = 80;

            private readonly Border _wrapper;
            private ScrollViewer? _scroll;
            private FrameworkElement? _target;       // the ScrollViewer's content element
            private FrameworkElement? _header;
            private FrameworkElement? _footer;
            private Grid? _grid;

            private bool _active;
            private int _origRow;
            private int _origRowSpan;
            private Thickness _origPadding;
            private Thickness _origTargetMargin;
            private string? _lastMaskKey;

            public Controller(Border wrapper)
            {
                _wrapper = wrapper;
                wrapper.Loaded += OnLoaded;
                wrapper.Unloaded += OnUnloaded;
                if (wrapper.IsLoaded) OnLoaded(wrapper, new RoutedEventArgs());
            }

            public void Reevaluate() { if (_wrapper.IsLoaded && _grid != null) Apply(); }

            public void Reconfigure()
            {
                if (!_wrapper.IsLoaded) return;
                Detach();
                Attach();
            }

            private void OnLoaded(object sender, RoutedEventArgs e) => Attach();
            private void OnUnloaded(object sender, RoutedEventArgs e) => Detach();

            private void Attach()
            {
                _grid = _wrapper.Parent as Grid;
                _scroll = _wrapper.Child as ScrollViewer;
                _header = Find(GetHeaderName(_wrapper));
                _footer = Find(GetFooterName(_wrapper));
                if (_grid == null) return;      // a child that is not a ScrollViewer is allowed (see TopInset)

                PerformanceState.Instance.PropertyChanged += OnStateChanged;
                _wrapper.SizeChanged += OnLayoutChanged;
                if (_header != null) _header.SizeChanged += OnLayoutChanged;
                if (_footer != null) _footer.SizeChanged += OnLayoutChanged;
                Apply();
            }

            private void Detach()
            {
                PerformanceState.Instance.PropertyChanged -= OnStateChanged;
                _wrapper.SizeChanged -= OnLayoutChanged;
                if (_header != null) _header.SizeChanged -= OnLayoutChanged;
                if (_footer != null) _footer.SizeChanged -= OnLayoutChanged;
                // The view may be re-parented (editor tabs) or closed while in overlay mode;
                // leave it docked so nothing stale is carried over.
                if (_active) Deactivate();
            }

            private FrameworkElement? Find(string? name) =>
                string.IsNullOrEmpty(name) ? null : _wrapper.FindName(name) as FrameworkElement;

            private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
            {
                if (e.PropertyName == nameof(PerformanceState.UseOverlayBars)) Apply();
            }

            private void OnLayoutChanged(object sender, SizeChangedEventArgs e)
            {
                if (_active) UpdateOverlay();
            }

            private void Apply()
            {
                bool want = PerformanceState.Instance.UseOverlayBars && GetEnabled(_wrapper) && _grid != null;
                if (want && !_active) Activate();
                else if (!want && _active) Deactivate();
            }

            private void Activate()
            {
                if (_grid == null) return;

                if (_scroll != null)
                {
                    _target = _scroll.Content as FrameworkElement;
                    if (_target == null) return;      // only a ScrollViewer with an element as content is supported
                    _origPadding = _scroll.Padding;
                    _origTargetMargin = _target.Margin;
                }

                _origRow = Grid.GetRow(_wrapper);
                _origRowSpan = Grid.GetRowSpan(_wrapper);

                Grid.SetRow(_wrapper, 0);
                Grid.SetRowSpan(_wrapper, Math.Max(1, _grid.RowDefinitions.Count));
                if (_header != null) Panel.SetZIndex(_header, 1);
                if (_footer != null) Panel.SetZIndex(_footer, 1);
                _active = true;
                _wrapper.SetValue(IsActivePropertyKey, true);
                UpdateOverlay();
                RaiseInsetsChanged();
            }

            private void Deactivate()
            {
                if (_scroll != null) _scroll.Padding = _origPadding;
                if (_target != null) _target.Margin = _origTargetMargin;
                Grid.SetRow(_wrapper, _origRow);
                Grid.SetRowSpan(_wrapper, _origRowSpan);
                _wrapper.OpacityMask = null;
                _lastMaskKey = null;
                if (_header != null) Panel.SetZIndex(_header, 0);
                if (_footer != null) Panel.SetZIndex(_footer, 0);
                _active = false;
                _wrapper.SetValue(IsActivePropertyKey, false);
                _wrapper.SetValue(TopInsetPropertyKey, 0.0);
                RaiseInsetsChanged();
            }

            private void RaiseInsetsChanged() =>
                _wrapper.RaiseEvent(new RoutedEventArgs(InsetsChangedEvent, _wrapper));

            private void UpdateOverlay()
            {
                UpdateInsets();
                UpdateMask();
            }

            // The space the bars take (the hosts' ActualHeight already includes the bars'
            // margins, since the hosts sit in Auto rows) is added to the content element's
            // margin, on top of the ScrollViewer's own padding (see the class comment).
            private void UpdateInsets()
            {
                double top = _header?.ActualHeight ?? 0;
                double bottom = _footer?.ActualHeight ?? 0;
                if (_scroll == null || _target == null)
                {
                    // No ScrollViewer to inset: just publish the inset for the view to apply.
                    if (GetTopInset(_wrapper) != top)
                    {
                        _wrapper.SetValue(TopInsetPropertyKey, top);
                        RaiseInsetsChanged();
                    }
                    return;
                }
                _wrapper.SetValue(TopInsetPropertyKey, top);
                _scroll.Padding = new Thickness(0);
                var margin = new Thickness(
                    _origTargetMargin.Left + _origPadding.Left,
                    _origTargetMargin.Top + _origPadding.Top + top,
                    _origTargetMargin.Right + _origPadding.Right,
                    _origTargetMargin.Bottom + _origPadding.Bottom + bottom);
                if (_target.Margin == margin) return;

                _target.Margin = margin;
                RaiseInsetsChanged();
            }

            // Punches a rounded hole into the wrapper exactly where each bar's capsule is. The
            // capsule is the bar host's rectangle minus the bar's layout margin (the same
            // margin the bar itself and its LiveBlurLayer take from the layout resources).
            private void UpdateMask()
            {
                double w = _wrapper.ActualWidth, h = _wrapper.ActualHeight;
                if (w <= 0 || h <= 0) return;

                var holes = new List<Rect>(2);
                AddHole(holes, _header, "HeaderBarMargin");
                AddHole(holes, _footer, "FooterBarMargin");

                double radius = _wrapper.TryFindResource("IslandCornerRadius") is CornerRadius cr ? cr.TopLeft : 0;
                string key = $"{w:0.#}x{h:0.#}|{radius:0.#}|" + string.Join("|", holes.Select(r => $"{r.X:0.#},{r.Y:0.#},{r.Width:0.#},{r.Height:0.#}"));
                if (key == _lastMaskKey) return;
                _lastMaskKey = key;

                var area = new Rect(-MaskExtent, -MaskExtent, w + 2 * MaskExtent, h + 2 * MaskExtent);
                Geometry geometry = new RectangleGeometry(area);
                foreach (var hole in holes)
                {
                    geometry = new CombinedGeometry(GeometryCombineMode.Exclude, geometry, new RectangleGeometry(hole, radius, radius));
                }
                geometry.Freeze();

                var drawing = new GeometryDrawing(Brushes.Black, null, geometry);
                drawing.Freeze();
                var mask = new DrawingBrush(drawing)
                {
                    ViewboxUnits = BrushMappingMode.Absolute,
                    Viewbox = area,
                    ViewportUnits = BrushMappingMode.Absolute,
                    Viewport = area,
                    Stretch = Stretch.Fill,
                    TileMode = TileMode.None
                };
                // The mask covers the whole view and is applied on every frame the content
                // scrolls; cached, its rounded holes are rasterized once per mask instead of per
                // frame. (A new mask is built whenever the size or the holes change, so the cache
                // always has the current size.)
                RenderOptions.SetCachingHint(mask, CachingHint.Cache);
                mask.Freeze();
                _wrapper.OpacityMask = mask;
            }

            private void AddHole(List<Rect> holes, FrameworkElement? bar, string marginKey)
            {
                if (bar == null || bar.ActualWidth <= 0 || bar.ActualHeight <= 0) return;

                Rect host;
                try
                {
                    host = bar.TransformToVisual(_wrapper).TransformBounds(new Rect(0, 0, bar.ActualWidth, bar.ActualHeight));
                }
                catch (InvalidOperationException)
                {
                    return;
                }

                var m = _wrapper.TryFindResource(marginKey) is Thickness t ? t : new Thickness(0);
                double width = host.Width - m.Left - m.Right;
                double height = host.Height - m.Top - m.Bottom;
                if (width <= 0 || height <= 0) return;
                holes.Add(new Rect(host.X + m.Left, host.Y + m.Top, width, height));
            }
        }
    }
}
