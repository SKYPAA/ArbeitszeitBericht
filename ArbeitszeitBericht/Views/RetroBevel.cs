using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ArbeitszeitBericht.Views
{
    /// <summary>The classic Windows 3D edges a <see cref="RetroBevel"/> can draw.</summary>
    public enum BevelKind
    {
        /// <summary>No edge (the decorator only paints its Background).</summary>
        None,
        /// <summary>Push button / raised panel: white and light grey top-left, black and dark grey bottom-right.</summary>
        Raised,
        /// <summary>A pressed button (the raised edge inverted).</summary>
        Pressed,
        /// <summary>Text box, list, well: dark grey and black top-left, white and light grey bottom-right.</summary>
        Sunken,
        /// <summary>The thick window frame (light grey/white top-left, black/dark grey bottom-right).</summary>
        Window,
        /// <summary>Group box frame: a dark grey line with a white line beside it.</summary>
        Etched,
        /// <summary>One-pixel raised edge (toolbar button hover, status panels).</summary>
        ThinRaised,
        /// <summary>One-pixel sunken edge (status bar fields, a pressed toolbar button).</summary>
        ThinSunken,
        /// <summary>The default (or focused) push button: a black frame around the raised edge.</summary>
        DefaultRaised,
        /// <summary>The default push button while pressed: a black frame and a dark grey line.</summary>
        DefaultPressed,
        /// <summary>A pressed scroll bar arrow, drop-down button or list header: a single dark grey line on all four sides.</summary>
        Flat
    }

    /// <summary>
    /// Draws a Windows 98 bevel around its child (Windows 98 theme, see Themes/Win98/Win98Styles.xaml). Every
    /// line is a whole number of DEVICE pixels (one pixel per 96 DPI step, at least one), so the edges stay
    /// crisp on scaled displays instead of blurring into grey; the child is inset by the edge width.
    /// </summary>
    public class RetroBevel : Decorator
    {
        // The "Windows Standard" 3D colours.
        public static readonly Color Highlight = Color.FromRgb(0xFF, 0xFF, 0xFF);
        public static readonly Color Light = Color.FromRgb(0xDF, 0xDF, 0xDF);
        public static readonly Color Shadow = Color.FromRgb(0x80, 0x80, 0x80);
        public static readonly Color DarkShadow = Color.FromRgb(0x00, 0x00, 0x00);

        private static readonly Brush HighlightBrush = Freeze(new SolidColorBrush(Highlight));
        private static readonly Brush LightBrush = Freeze(new SolidColorBrush(Light));
        private static readonly Brush ShadowBrush = Freeze(new SolidColorBrush(Shadow));
        private static readonly Brush DarkShadowBrush = Freeze(new SolidColorBrush(DarkShadow));

        public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
            nameof(Kind), typeof(BevelKind), typeof(RetroBevel),
            new FrameworkPropertyMetadata(BevelKind.Raised, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty BackgroundProperty = Panel.BackgroundProperty.AddOwner(
            typeof(RetroBevel), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>Extra space between the edge and the child, in DIP.</summary>
        public static readonly DependencyProperty PaddingProperty = DependencyProperty.Register(
            nameof(Padding), typeof(Thickness), typeof(RetroBevel),
            new FrameworkPropertyMetadata(new Thickness(0), FrameworkPropertyMetadataOptions.AffectsMeasure));

        /// <summary>No bottom edge and the side edges run to the bottom (a tab that joins its page).</summary>
        public static readonly DependencyProperty OpenBottomProperty = DependencyProperty.Register(
            nameof(OpenBottom), typeof(bool), typeof(RetroBevel),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

        public bool OpenBottom
        {
            get => (bool)GetValue(OpenBottomProperty);
            set => SetValue(OpenBottomProperty, value);
        }

        public BevelKind Kind
        {
            get => (BevelKind)GetValue(KindProperty);
            set => SetValue(KindProperty, value);
        }

        public Brush? Background
        {
            get => (Brush?)GetValue(BackgroundProperty);
            set => SetValue(BackgroundProperty, value);
        }

        public Thickness Padding
        {
            get => (Thickness)GetValue(PaddingProperty);
            set => SetValue(PaddingProperty, value);
        }

        static RetroBevel()
        {
            SnapsToDevicePixelsProperty.OverrideMetadata(typeof(RetroBevel), new FrameworkPropertyMetadata(true));
        }

        /// <summary>The (top-left, bottom-right) brush of each ring, outermost first.</summary>
        private static (Brush TopLeft, Brush BottomRight)[] Rings(BevelKind kind) => kind switch
        {
            BevelKind.Raised => new[] { (HighlightBrush, DarkShadowBrush), (LightBrush, ShadowBrush) },
            BevelKind.Pressed => new[] { (DarkShadowBrush, HighlightBrush), (ShadowBrush, LightBrush) },
            BevelKind.Sunken => new[] { (ShadowBrush, HighlightBrush), (DarkShadowBrush, LightBrush) },
            BevelKind.Window => new[] { (LightBrush, DarkShadowBrush), (HighlightBrush, ShadowBrush) },
            BevelKind.Etched => new[] { (ShadowBrush, HighlightBrush), (HighlightBrush, ShadowBrush) },
            BevelKind.ThinRaised => new[] { (HighlightBrush, ShadowBrush) },
            BevelKind.ThinSunken => new[] { (ShadowBrush, HighlightBrush) },
            BevelKind.DefaultRaised => new[] { (DarkShadowBrush, DarkShadowBrush), (HighlightBrush, DarkShadowBrush), (LightBrush, ShadowBrush) },
            BevelKind.DefaultPressed => new[] { (DarkShadowBrush, DarkShadowBrush), (ShadowBrush, ShadowBrush) },
            BevelKind.Flat => new[] { (ShadowBrush, ShadowBrush) },
            _ => Array.Empty<(Brush, Brush)>()
        };

        /// <summary>One device pixel (rounded to a whole number of pixels per 96 DPI step) in DIP.</summary>
        private double PixelSize()
        {
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            return Math.Max(1, Math.Round(scale)) / scale;
        }

        private Thickness Inset()
        {
            double edge = Rings(Kind).Length * PixelSize();
            var p = Padding;
            return new Thickness(edge + p.Left, edge + p.Top, edge + p.Right, (OpenBottom ? 0 : edge) + p.Bottom);
        }

        protected override Size MeasureOverride(Size constraint)
        {
            var inset = Inset();
            double w = inset.Left + inset.Right, h = inset.Top + inset.Bottom;
            if (Child == null) return new Size(w, h);
            Child.Measure(new Size(Math.Max(0, constraint.Width - w), Math.Max(0, constraint.Height - h)));
            return new Size(Child.DesiredSize.Width + w, Child.DesiredSize.Height + h);
        }

        protected override Size ArrangeOverride(Size arrangeSize)
        {
            var inset = Inset();
            Child?.Arrange(new Rect(inset.Left, inset.Top,
                Math.Max(0, arrangeSize.Width - inset.Left - inset.Right),
                Math.Max(0, arrangeSize.Height - inset.Top - inset.Bottom)));
            return arrangeSize;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w <= 0 || h <= 0) return;

            if (Background != null) dc.DrawRectangle(Background, null, new Rect(0, 0, w, h));

            double p = PixelSize();
            var rings = Rings(Kind);
            for (int i = 0; i < rings.Length; i++)
            {
                double o = i * p;
                double rw = w - 2 * o, rh = OpenBottom ? h - o : h - 2 * o;
                if (rw < 2 * p || rh < 2 * p) break;
                var (tl, br) = rings[i];
                // Bottom and right first and full length, so the two odd corners (top-right, bottom-left)
                // belong to the bottom-right colour like in Windows.
                if (!OpenBottom) dc.DrawRectangle(br, null, new Rect(o, o + rh - p, rw, p));
                dc.DrawRectangle(br, null, new Rect(o + rw - p, o, p, rh));
                dc.DrawRectangle(tl, null, new Rect(o, o, rw - p, p));
                dc.DrawRectangle(tl, null, new Rect(o, o, p, OpenBottom ? rh : rh - p));
            }
        }

        protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
        {
            base.OnDpiChanged(oldDpi, newDpi);
            InvalidateMeasure();
            InvalidateVisual();
        }

        private static Brush Freeze(Brush b)
        {
            b.Freeze();
            return b;
        }
    }
}
