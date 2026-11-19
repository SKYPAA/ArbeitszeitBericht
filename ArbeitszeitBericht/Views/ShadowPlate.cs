using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace ArbeitszeitBericht.Views
{
    // The drop shadow of an island (sidebar, log panel) drawn by a separate, content-free element
    // instead of an Effect on the island itself.
    //
    // Why: an Effect is re-run over the element's whole subtree whenever anything inside it changes.
    // On the sidebar that is every hover, every sliding selection pill and every editor tab opened;
    // on the log panel every appended line - each time WPF re-rendered the island and blurred it again
    // just to draw a shadow that had not changed. The plate only changes when the island moves or
    // resizes. As a side effect the island's text keeps ClearType (an Effect renders text grayscale).
    //
    // How: place the plate in the SAME panel cell as the island, BEFORE it (so it is drawn beneath),
    // with Target bound to the island. The plate takes no layout space; it finds the island's bounds
    // relative to itself after each layout pass (only acting when they changed), draws a rounded body
    // there with the island's background and puts ShadowEffect on that body. The plate's own Clip
    // then cuts the body's interior away (a clip on a parent applies to the child's finished, shadowed
    // output), so only the shadow around the island remains: a translucent (Glass) island does not show
    // a dark shadow plate through itself.
    //
    // It is off (Collapsed, no layout hook) while ShadowEffect is null (Klassisch layout, Schatten: Aus)
    // or the island is not visible.
    public sealed class ShadowPlate : FrameworkElement
    {
        public static readonly DependencyProperty TargetProperty =
            DependencyProperty.Register(nameof(Target), typeof(FrameworkElement), typeof(ShadowPlate),
                new PropertyMetadata(null, (d, e) => ((ShadowPlate)d).OnTargetChanged((FrameworkElement?)e.OldValue)));

        public static readonly DependencyProperty ShadowEffectProperty =
            DependencyProperty.Register(nameof(ShadowEffect), typeof(Effect), typeof(ShadowPlate),
                new PropertyMetadata(null, (d, e) => ((ShadowPlate)d).Refresh()));

        // The body's fill. The shadow's strength follows its alpha, so bind it to the island's own
        // Background: the shadow then looks as it did when the island cast it itself.
        public static readonly DependencyProperty FillProperty =
            DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(ShadowPlate),
                new PropertyMetadata(null, (d, e) => ((ShadowPlate)d)._body.InvalidateVisual()));

        public FrameworkElement? Target
        {
            get => (FrameworkElement?)GetValue(TargetProperty);
            set => SetValue(TargetProperty, value);
        }

        public Effect? ShadowEffect
        {
            get => (Effect?)GetValue(ShadowEffectProperty);
            set => SetValue(ShadowEffectProperty, value);
        }

        public Brush? Fill
        {
            get => (Brush?)GetValue(FillProperty);
            set => SetValue(FillProperty, value);
        }

        // How far beyond the island the shadow may reach (the clip's outer edge).
        private const double ShadowReach = 80;

        private readonly Body _body;
        private bool _layoutHooked;
        private Rect _targetRect = Rect.Empty;
        private CornerRadius _targetRadius;

        public ShadowPlate()
        {
            IsHitTestVisible = false;
            Focusable = false;
            Visibility = Visibility.Collapsed;
            _body = new Body(this);
            AddVisualChild(_body);

            Loaded += (s, e) => Refresh();
            Unloaded += (s, e) => Refresh();
        }

        protected override int VisualChildrenCount => 1;
        protected override Visual GetVisualChild(int index) => _body;

        // No layout space of its own: the island next to it decides the size of the cell.
        protected override Size MeasureOverride(Size availableSize)
        {
            _body.Measure(new Size(0, 0));
            return new Size(0, 0);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            _body.Arrange(_targetRect.IsEmpty ? new Rect(0, 0, 0, 0) : _targetRect);
            return finalSize;
        }

        private void OnTargetChanged(FrameworkElement? oldTarget)
        {
            if (oldTarget != null) oldTarget.IsVisibleChanged -= OnTargetIsVisibleChanged;
            if (Target != null) Target.IsVisibleChanged += OnTargetIsVisibleChanged;
            Refresh();
        }

        private void OnTargetIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e) => Refresh();

        private void Refresh()
        {
            bool on = IsLoaded && ShadowEffect != null && Target != null && Target.IsVisible;
            Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            _body.Effect = on ? ShadowEffect : null;

            if (on && !_layoutHooked) { LayoutUpdated += OnLayoutUpdated; _layoutHooked = true; }
            else if (!on && _layoutHooked) { LayoutUpdated -= OnLayoutUpdated; _layoutHooked = false; }

            if (on)
            {
                _targetRect = Rect.Empty;   // force a fresh placement
                UpdatePlacement();
            }
        }

        private void OnLayoutUpdated(object? sender, EventArgs e) => UpdatePlacement();

        // Where the island is, relative to the plate. Touches arrange/clip/body only when the island
        // really moved, resized or changed its corner radius (the same on almost every call).
        private void UpdatePlacement()
        {
            var target = Target;
            if (target == null || target.ActualWidth <= 0 || target.ActualHeight <= 0) return;

            Rect rect;
            try
            {
                rect = target.TransformToVisual(this).TransformBounds(new Rect(0, 0, target.ActualWidth, target.ActualHeight));
            }
            catch (InvalidOperationException)
            {
                return;   // not (yet) in the same visual tree
            }

            CornerRadius radius = target is Border border ? border.CornerRadius : new CornerRadius(0);
            if (rect == _targetRect && radius == _targetRadius) return;

            bool sizeOrRadiusChanged = rect.Size != _targetRect.Size || radius != _targetRadius;
            _targetRect = rect;
            _targetRadius = radius;

            InvalidateArrange();
            UpdateClip();
            if (sizeOrRadiusChanged) _body.InvalidateVisual();
        }

        // Everything up to ShadowReach around the island, minus the island itself.
        private void UpdateClip()
        {
            if (_targetRect.IsEmpty)
            {
                Clip = null;
                return;
            }
            var outer = new RectangleGeometry(Rect.Inflate(_targetRect, ShadowReach, ShadowReach));
            var hole = RoundedRect(_targetRect, _targetRadius);
            var clip = new CombinedGeometry(GeometryCombineMode.Exclude, outer, hole);
            clip.Freeze();
            Clip = clip;
        }

        private static Geometry RoundedRect(Rect rc, CornerRadius cr)
        {
            double max = Math.Min(rc.Width, rc.Height) / 2;
            double tl = Math.Min(cr.TopLeft, max), tr = Math.Min(cr.TopRight, max);
            double br = Math.Min(cr.BottomRight, max), bl = Math.Min(cr.BottomLeft, max);

            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(rc.Left + tl, rc.Top), true, true);
                c.LineTo(new Point(rc.Right - tr, rc.Top), true, false);
                if (tr > 0) c.ArcTo(new Point(rc.Right, rc.Top + tr), new Size(tr, tr), 0, false, SweepDirection.Clockwise, true, false);
                c.LineTo(new Point(rc.Right, rc.Bottom - br), true, false);
                if (br > 0) c.ArcTo(new Point(rc.Right - br, rc.Bottom), new Size(br, br), 0, false, SweepDirection.Clockwise, true, false);
                c.LineTo(new Point(rc.Left + bl, rc.Bottom), true, false);
                if (bl > 0) c.ArcTo(new Point(rc.Left, rc.Bottom - bl), new Size(bl, bl), 0, false, SweepDirection.Clockwise, true, false);
                c.LineTo(new Point(rc.Left, rc.Top + tl), true, false);
                if (tl > 0) c.ArcTo(new Point(rc.Left + tl, rc.Top), new Size(tl, tl), 0, false, SweepDirection.Clockwise, true, false);
            }
            g.Freeze();
            return g;
        }

        // The element that carries the shadow effect: a rounded rectangle at the island's place.
        private sealed class Body : FrameworkElement
        {
            private readonly ShadowPlate _owner;

            public Body(ShadowPlate owner)
            {
                _owner = owner;
                IsHitTestVisible = false;
            }

            protected override void OnRender(DrawingContext dc)
            {
                if (ActualWidth <= 0 || ActualHeight <= 0) return;
                Brush fill = _owner.Fill ?? Brushes.Black;
                dc.DrawGeometry(fill, null, RoundedRect(new Rect(0, 0, ActualWidth, ActualHeight), _owner._targetRadius));
            }
        }
    }
}
