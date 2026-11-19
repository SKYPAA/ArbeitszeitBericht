using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using ArbeitszeitBericht.Effects;
using ArbeitszeitBericht.Helpers;

namespace ArbeitszeitBericht.Views
{
    // Which runtime switch (see PerformanceState) turns a LiveBlurLayer on.
    public enum LiveBlurGate
    {
        // Floating layout + live blur: the layer sits under a header/footer bar that overlays
        // scrolling content (Helpers/OverlayBars).
        OverlayBars,
        // Live blur is on, in any layout: e.g. the toast, which slides over whatever is showing.
        GlassLive,
        // The "Glas-Effekte" top stage (PerformanceState.UseLiquidLens): the layer is not a
        // frosted patch but a LENS - the copy is not blurred but refracted at its rim by
        // Effects/LiquidGlass.fx. Used inside the sliding selection pills, which then sit above
        // the labels they select so the labels are what the lens bends.
        Lens
    }

    // A rounded patch of live, blurred copy of another element ("frosted glass over app
    // content"). WPF has no backdrop-filter, so this is a VisualBrush of the Source element
    // - which keeps repainting with it, including while it scrolls - drawn through a
    // BlurEffect and clipped to the bar it sits under. Place it as the first child of the
    // grid that hosts the bar (same Margin/CornerRadius as the bar, see the HeaderBlurLayer /
    // FooterBlurLayer styles), below the bar's own translucent tint.
    //
    // Rules:
    //  - Source must NOT be an ancestor of the layer (it would paint itself, recursively); a
    //    layer whose Source is an ancestor simply stays off. A sibling of the bar is right.
    //  - The layer is off (Collapsed, no brush, no effect, no subscriptions) unless its Gate
    //    switch is on, so a view can contain layers without paying for them in Solid mode, in
    //    the docked layout or with the "Glas-Effekte" slider at "Aus". It also steps aside
    //    while the window frame is being dragged (PerformanceState.IsResizing) and while its
    //    host is not visible (every view stays loaded and is only Collapsed when another one
    //    is shown - without this, the layers of all hidden views kept mirroring their source
    //    and ran a TransformToVisual after every layout pass anywhere in the window).
    //  - The blurred patch is drawn BlurRadius beyond the bar on every side and clipped
    //    afterwards by a wrapper, so the blur has real content to sample at the edges instead
    //    of fading out there.
    public sealed class LiveBlurLayer : Decorator
    {
        public static readonly DependencyProperty SourceProperty =
            DependencyProperty.Register(nameof(Source), typeof(UIElement), typeof(LiveBlurLayer),
                new PropertyMetadata(null, (d, e) => ((LiveBlurLayer)d).Refresh()));

        public static readonly DependencyProperty CornerRadiusProperty =
            DependencyProperty.Register(nameof(CornerRadius), typeof(CornerRadius), typeof(LiveBlurLayer),
                new PropertyMetadata(new CornerRadius(0), (d, e) => { ((LiveBlurLayer)d).UpdateClip(); ((LiveBlurLayer)d).UpdateLens(); }));

        public static readonly DependencyProperty BlurRadiusProperty =
            DependencyProperty.Register(nameof(BlurRadius), typeof(double), typeof(LiveBlurLayer),
                new PropertyMetadata(24.0, (d, e) => ((LiveBlurLayer)d).Refresh()));

        // An opaque (or nearly opaque) fill drawn UNDER the blurred copy, inside the blur. For a
        // layer that cannot have the sharp content beneath it cut away (the toast, which moves
        // over the whole shell): the base hides that content, the blurred copy is drawn over it.
        // Leave null for layers where the sharp content is masked out instead (overlay bars).
        public static readonly DependencyProperty BaseFillProperty =
            DependencyProperty.Register(nameof(BaseFill), typeof(Brush), typeof(LiveBlurLayer),
                new PropertyMetadata(null, (d, e) => ((LiveBlurLayer)d)._surface.BaseFill = (Brush?)e.NewValue));

        // Lens gate only: width of the refracting band along the edge, and how far (px) the copy
        // is pulled at the very rim.
        public static readonly DependencyProperty LensBezelProperty =
            DependencyProperty.Register(nameof(LensBezel), typeof(double), typeof(LiveBlurLayer),
                new PropertyMetadata(10.0, (d, e) => ((LiveBlurLayer)d).UpdateLens()));

        public static readonly DependencyProperty LensRefractionProperty =
            DependencyProperty.Register(nameof(LensRefraction), typeof(double), typeof(LiveBlurLayer),
                new PropertyMetadata(8.0, (d, e) => ((LiveBlurLayer)d).UpdateLens()));

        public static readonly DependencyProperty GateProperty =
            DependencyProperty.Register(nameof(Gate), typeof(LiveBlurGate), typeof(LiveBlurLayer),
                new PropertyMetadata(LiveBlurGate.OverlayBars, (d, e) => ((LiveBlurLayer)d).Refresh()));

        // Track the Source-relative position on every rendered frame, not only after layout
        // passes - but only while a motion is announced: a lens follows a pill for the length of a
        // slide (IndicatorMotion.SlideStarted), any other layer for the time its owner announced with
        // FollowFor (the toast while it slides in or out; it moves by RenderTransform, which raises no
        // layout event). A permanent per-frame callback would wake the UI thread 60 times a second.
        public static readonly DependencyProperty TrackEveryFrameProperty =
            DependencyProperty.Register(nameof(TrackEveryFrame), typeof(bool), typeof(LiveBlurLayer),
                new PropertyMetadata(false, (d, e) => ((LiveBlurLayer)d).UpdateHooks()));

        public UIElement? Source
        {
            get => (UIElement?)GetValue(SourceProperty);
            set => SetValue(SourceProperty, value);
        }

        public CornerRadius CornerRadius
        {
            get => (CornerRadius)GetValue(CornerRadiusProperty);
            set => SetValue(CornerRadiusProperty, value);
        }

        public double BlurRadius
        {
            get => (double)GetValue(BlurRadiusProperty);
            set => SetValue(BlurRadiusProperty, value);
        }

        public double LensBezel
        {
            get => (double)GetValue(LensBezelProperty);
            set => SetValue(LensBezelProperty, value);
        }

        public double LensRefraction
        {
            get => (double)GetValue(LensRefractionProperty);
            set => SetValue(LensRefractionProperty, value);
        }

        public Brush? BaseFill
        {
            get => (Brush?)GetValue(BaseFillProperty);
            set => SetValue(BaseFillProperty, value);
        }

        public LiveBlurGate Gate
        {
            get => (LiveBlurGate)GetValue(GateProperty);
            set => SetValue(GateProperty, value);
        }

        public bool TrackEveryFrame
        {
            get => (bool)GetValue(TrackEveryFrameProperty);
            set => SetValue(TrackEveryFrameProperty, value);
        }

        private readonly Surface _surface = new Surface();
        private readonly VisualBrush _brush = new VisualBrush
        {
            ViewboxUnits = BrushMappingMode.Absolute,
            ViewportUnits = BrushMappingMode.RelativeToBoundingBox,
            Viewport = new Rect(0, 0, 1, 1),
            Stretch = Stretch.Fill,
            TileMode = TileMode.None,
            AlignmentX = AlignmentX.Left,
            AlignmentY = AlignmentY.Top
        };

        private bool _wanted;
        private bool _layoutHooked;
        private bool _frameHooked;
        private Rect _lastViewbox = Rect.Empty;

        // Lens gate: per-frame tracking only while a pill slides (see IndicatorMotion.SlideStarted).
        private long _frameUntil;
        private bool _slideHooked;

        // The element this layer sits in. The layer's own IsVisible cannot be used for the gate:
        // the layer collapses itself while it is off, so it would never turn on again.
        private UIElement? _host;

        public LiveBlurLayer()
        {
            IsHitTestVisible = false;
            Visibility = Visibility.Collapsed;
            Child = _surface;
            _surface.Brush = _brush;

            Loaded += (s, e) =>
            {
                PerformanceState.Instance.PropertyChanged += OnStateChanged;
                _host = VisualTreeHelper.GetParent(this) as UIElement;
                if (_host != null) _host.IsVisibleChanged += OnHostIsVisibleChanged;
                Refresh();
            };
            Unloaded += (s, e) =>
            {
                PerformanceState.Instance.PropertyChanged -= OnStateChanged;
                if (_host != null) _host.IsVisibleChanged -= OnHostIsVisibleChanged;
                _host = null;
                Refresh();
            };
            IsVisibleChanged += (s, e) => UpdateHooks();
        }

        // Only the switches ComputeWanted reads (the shadow and motion flags change the layer not
        // at all, and every Refresh used to create a new effect object).
        private void OnStateChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case nameof(PerformanceState.IsResizing):
                case nameof(PerformanceState.UseOverlayBars):
                case nameof(PerformanceState.UseGlassLive):
                case nameof(PerformanceState.UseLiquidLens):
                case nameof(PerformanceState.UseStrongBlur):
                case null:
                case "":
                    Refresh();
                    break;
            }
        }

        private void OnHostIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e) => Refresh();


        // The blur actually used: the full BlurRadius at the "Glas-Effekte" top stage, a smaller one at
        // Reduziert (PerformanceState.UseStrongBlur / ReducedBlurFactor). A lens does not blur.
        private double EffectiveBlurRadius =>
            Gate == LiveBlurGate.Lens ? 0
            : Math.Max(0, PerformanceState.Instance.UseStrongBlur ? BlurRadius : BlurRadius * PerformanceState.ReducedBlurFactor);

        // A lens covers exactly its own bounds; a blur needs real content beyond the edge to sample.
        private double Bleed => EffectiveBlurRadius;

        private bool ComputeWanted()
        {
            if (!IsLoaded || Source == null) return false;
            if (_host != null && !_host.IsVisible) return false;

            var state = PerformanceState.Instance;
            if (state.IsResizing) return false;
            bool gateOn = Gate switch
            {
                LiveBlurGate.OverlayBars => state.UseOverlayBars,
                LiveBlurGate.Lens => state.UseLiquidLens,
                _ => state.UseGlassLive
            };
            if (!gateOn) return false;

            if (Source.IsAncestorOf(this))
            {
                Debug.WriteLine("LiveBlurLayer: Source is an ancestor of the layer - staying off (it would paint itself).");
                return false;
            }
            return true;
        }

        // Re-evaluates everything that depends on the gate/source/blur settings.
        private void Refresh()
        {
            _wanted = ComputeWanted();
            Visibility = _wanted ? Visibility.Visible : Visibility.Collapsed;

            if (_wanted)
            {
                _brush.Visual = Source;
                // A layer that is already on keeps its effect (a new one means a new render surface).
                if (Gate == LiveBlurGate.Lens)
                {
                    if (_surface.Effect is not LiquidGlassEffect)
                    {
                        _surface.Effect = new LiquidGlassEffect();
                    }
                    UpdateLens();
                }
                else if (_surface.Effect is not BlurEffect blur || blur.Radius != EffectiveBlurRadius)
                {
                    _surface.Effect = new BlurEffect
                    {
                        Radius = EffectiveBlurRadius,
                        KernelType = KernelType.Gaussian,
                        RenderingBias = RenderingBias.Performance
                    };
                }
                _surface.Bleed = Bleed;
                _lastViewbox = Rect.Empty;
                UpdateViewbox();
            }
            else
            {
                // Releasing the brush's Visual stops it from mirroring (and re-rendering) the
                // source; dropping the effect frees its render surface.
                _brush.Visual = null;
                _surface.Effect = null;
            }

            UpdateHooks();
            UpdateClip();
        }

        private void UpdateHooks()
        {
            bool needLayout = _wanted;
            if (needLayout && !_layoutHooked) { LayoutUpdated += OnLayoutUpdated; _layoutHooked = true; }
            else if (!needLayout && _layoutHooked) { LayoutUpdated -= OnLayoutUpdated; _layoutHooked = false; }

            // A lens (which sits in a moving pill) listens for slides; every other layer with
            // TrackEveryFrame (the toast) is told by its owner (FollowFor). Either way it follows frame
            // by frame only for the length of the announced motion.
            bool lens = Gate == LiveBlurGate.Lens;
            bool needSlides = _wanted && lens && TrackEveryFrame;
            if (needSlides && !_slideHooked) { IndicatorMotion.SlideStarted += OnSlideStarted; _slideHooked = true; }
            else if (!needSlides && _slideHooked) { IndicatorMotion.SlideStarted -= OnSlideStarted; _slideHooked = false; }

            bool needFrames = _wanted && TrackEveryFrame && IsVisible && Environment.TickCount64 < _frameUntil;
            if (needFrames && !_frameHooked) { CompositionTarget.Rendering += OnRendering; _frameHooked = true; }
            else if (!needFrames && _frameHooked) { CompositionTarget.Rendering -= OnRendering; _frameHooked = false; }
        }

        private void OnLayoutUpdated(object? sender, EventArgs e) => UpdateViewbox();
        private void OnRendering(object? sender, EventArgs e)
        {
            UpdateViewbox();
            if (Environment.TickCount64 >= _frameUntil) UpdateHooks();   // motion is over: stop the per-frame callback
        }

        private void OnSlideStarted(TimeSpan duration) => FollowFor(duration);

        /// <summary>
        /// Follows the layer's position frame by frame for <paramref name="duration"/> (plus a small
        /// margin) - for an owner that moves the layer by a RenderTransform animation (the toast). Kept
        /// even while the layer is still off: it is honored once the layer turns on within that time.
        /// </summary>
        public void FollowFor(TimeSpan duration)
        {
            _frameUntil = Math.Max(_frameUntil, Environment.TickCount64 + (long)duration.TotalMilliseconds + 200);
            UpdateHooks();
        }

        // Maps the (bleed-extended) rectangle this layer paints onto the matching rectangle of
        // the source, so the brush shows exactly what lies beneath the layer. Only touches the
        // brush when the rectangle really changed (it is the same on almost every call).
        private void UpdateViewbox()
        {
            if (!_wanted || Source == null || ActualWidth <= 0 || ActualHeight <= 0) return;

            Rect r;
            try
            {
                double b = Bleed;
                r = TransformToVisual(Source).TransformBounds(new Rect(-b, -b, ActualWidth + 2 * b, ActualHeight + 2 * b));
            }
            catch (InvalidOperationException)
            {
                // Not (yet) connected to the same visual tree as the source.
                return;
            }

            if (r.IsEmpty || double.IsNaN(r.Width) || double.IsInfinity(r.Width) || r.Width <= 0 || r.Height <= 0) return;
            if (r == _lastViewbox) return;

            _lastViewbox = r;
            _brush.Viewbox = r;
        }

        // Keeps the shader's idea of the patch (size, corner radius, lens strength) in step with the layer.
        private void UpdateLens()
        {
            if (_surface.Effect is not LiquidGlassEffect lens || ActualWidth <= 0 || ActualHeight <= 0) return;
            lens.Size = new Point(ActualWidth, ActualHeight);
            double shortSide = Math.Min(ActualWidth, ActualHeight);
            lens.CornerRadius = Math.Min(CornerRadius.TopLeft, shortSide / 2);
            // The lens has to stay in proportion to the patch: the same strength that suits a 34 px
            // nav pill smears the letters of a 26 px preset pill.
            lens.BezelWidth = Math.Min(LensBezel, shortSide * 0.3);
            lens.Refraction = Math.Min(LensRefraction, shortSide * 0.13);
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);
            UpdateLens();
            UpdateClip();
            UpdateViewbox();
        }

        // The clip lives on this wrapper, not on the surface that carries the blur effect:
        // a clip on an ancestor is applied to the finished (blurred) output, so the blur is not
        // cut into before it is computed.
        private void UpdateClip()
        {
            if (ActualWidth <= 0 || ActualHeight <= 0)
            {
                Clip = null;
                return;
            }
            Clip = RoundedRect(new Rect(0, 0, ActualWidth, ActualHeight), CornerRadius);
        }

        private static Geometry RoundedRect(Rect rc, CornerRadius cr)
        {
            double max = Math.Min(rc.Width, rc.Height) / 2;
            double tl = Math.Min(cr.TopLeft, max), tr = Math.Min(cr.TopRight, max);
            double br = Math.Min(cr.BottomRight, max), bl = Math.Min(cr.BottomLeft, max);

            if (tl <= 0 && tr <= 0 && br <= 0 && bl <= 0)
            {
                var plain = new RectangleGeometry(rc);
                plain.Freeze();
                return plain;
            }

            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(rc.Left + tl, rc.Top), true, true);
                c.LineTo(new Point(rc.Right - tr, rc.Top), true, false);
                c.ArcTo(new Point(rc.Right, rc.Top + tr), new Size(tr, tr), 0, false, SweepDirection.Clockwise, true, false);
                c.LineTo(new Point(rc.Right, rc.Bottom - br), true, false);
                c.ArcTo(new Point(rc.Right - br, rc.Bottom), new Size(br, br), 0, false, SweepDirection.Clockwise, true, false);
                c.LineTo(new Point(rc.Left + bl, rc.Bottom), true, false);
                c.ArcTo(new Point(rc.Left, rc.Bottom - bl), new Size(bl, bl), 0, false, SweepDirection.Clockwise, true, false);
                c.LineTo(new Point(rc.Left, rc.Top + tl), true, false);
                c.ArcTo(new Point(rc.Left + tl, rc.Top), new Size(tl, tl), 0, false, SweepDirection.Clockwise, true, false);
            }
            g.Freeze();
            return g;
        }

        // The element that actually carries the BlurEffect and paints the brush, extended by
        // `Bleed` beyond the layer's bounds on every side.
        private sealed class Surface : FrameworkElement
        {
            public Brush? Brush { get; set; }

            private Brush? _baseFill;
            public Brush? BaseFill
            {
                get => _baseFill;
                set
                {
                    if (ReferenceEquals(_baseFill, value)) return;
                    _baseFill = value;
                    InvalidateVisual();
                }
            }

            private double _bleed;
            public double Bleed
            {
                get => _bleed;
                set
                {
                    if (_bleed == value) return;
                    _bleed = value;
                    InvalidateVisual();
                }
            }

            protected override void OnRender(DrawingContext dc)
            {
                if (Brush == null || ActualWidth <= 0 || ActualHeight <= 0) return;
                var area = new Rect(-_bleed, -_bleed, ActualWidth + 2 * _bleed, ActualHeight + 2 * _bleed);
                if (_baseFill != null) dc.DrawRectangle(_baseFill, null, area);
                dc.DrawRectangle(Brush, null, area);
            }
        }
    }
}
