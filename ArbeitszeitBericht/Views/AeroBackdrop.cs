using System.Windows;
using System.Windows.Media;

namespace ArbeitszeitBericht.Views
{
    /// <summary>
    /// The Frutiger Aero canvas behind a window's content (FRUTIGER_AERO_THEME_PLAN.md): a sky gradient - light blue at
    /// the top, pale aqua, a hint of fresh green at the bottom - with soft white light ribbons and translucent bubbles,
    /// and the thin dark client edge an Aero window had inside its glass frame. <see cref="Decorated"/> = false (dialogs)
    /// draws only a plain pale sky. Shown only by the Frutiger Aero theme (bound to the AeroVisibility token, Collapsed in
    /// every other theme, so it costs nothing there).
    /// <para>Static and cheap: everything is drawn once per size from frozen brushes in <see cref="OnRender"/>, the
    /// result is bitmap-cached (content that scrolls or hovers over it only re-composites the bitmap), no animation, no
    /// Effect. Positions are fractions of the size, so the scene scales with the window.</para>
    /// </summary>
    public sealed class AeroBackdrop : FrameworkElement
    {
        public static readonly DependencyProperty DecoratedProperty =
            DependencyProperty.Register(nameof(Decorated), typeof(bool), typeof(AeroBackdrop),
                new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>True (main window): sky, ribbons and bubbles. False (dialogs): the plain pale sky.</summary>
        public bool Decorated
        {
            get => (bool)GetValue(DecoratedProperty);
            set => SetValue(DecoratedProperty, value);
        }

        /// <summary>
        /// The sky's colours from top to bottom (main window), then the plain sky (dialogs). Text may sit straight on the
        /// canvas (the gaps of the Schwebend layout), so every theme text and accent colour must stay readable on each of
        /// them - FrutigerAeroThemeTests checks that; a deeper blue is not possible without failing it.
        /// </summary>
        public static readonly IReadOnlyList<(Color Color, double Offset)> SkyStops = new[]
        {
            (Rgb(0xCF, 0xEA, 0xFA), 0.0), (Rgb(0xDD, 0xF1, 0xFC), 0.35), (Rgb(0xF0, 0xF9, 0xFE), 0.7), (Rgb(0xE2, 0xF4, 0xDF), 1.0)
        };
        public static readonly IReadOnlyList<Color> PlainSkyColors = new[] { Rgb(0xDD, 0xF0, 0xFB), Rgb(0xF3, 0xFA, 0xFE) };

        private static readonly Brush SkyBrush = Frozen(new LinearGradientBrush(
            new GradientStopCollection(SkyStops.Select(s => new GradientStop(s.Color, s.Offset))), new Point(0, 0), new Point(0, 1)));

        private static readonly Brush PlainSkyBrush = Frozen(new LinearGradientBrush(PlainSkyColors[0], PlainSkyColors[1], 90));

        private static readonly Brush EdgeBrush = Frozen(new SolidColorBrush(Color.FromArgb(0x66, 0x3E, 0x6A, 0x93)));

        // Light ribbons ("aurora swoosh"): white, fading out towards both ends; one fresh green one near the bottom.
        private static readonly Brush WhiteRibbonBrush = Frozen(new LinearGradientBrush(new GradientStopCollection
        {
            new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 0),
            new GradientStop(Color.FromArgb(0x8C, 0xFF, 0xFF, 0xFF), 0.35),
            new GradientStop(Color.FromArgb(0x59, 0xFF, 0xFF, 0xFF), 0.7),
            new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 1)
        }, new Point(0, 0), new Point(1, 0)));

        private static readonly Brush FaintRibbonBrush = Frozen(new LinearGradientBrush(new GradientStopCollection
        {
            new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 0),
            new GradientStop(Color.FromArgb(0x4D, 0xFF, 0xFF, 0xFF), 0.5),
            new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 1)
        }, new Point(0, 0), new Point(1, 0)));

        private static readonly Brush GreenRibbonBrush = Frozen(new LinearGradientBrush(new GradientStopCollection
        {
            new GradientStop(Color.FromArgb(0x00, 0x8F, 0xE0, 0x7A), 0),
            new GradientStop(Color.FromArgb(0x59, 0x8F, 0xE0, 0x7A), 0.45),
            new GradientStop(Color.FromArgb(0x33, 0x6C, 0xC6, 0x44), 0.8),
            new GradientStop(Color.FromArgb(0x00, 0x6C, 0xC6, 0x44), 1)
        }, new Point(0, 0), new Point(1, 0)));

        // A bubble: clear in the middle, a bright rim, and a small highlight in its upper left.
        private static readonly Brush BubbleBrush = Frozen(new RadialGradientBrush(new GradientStopCollection
        {
            new GradientStop(Color.FromArgb(0x08, 0xFF, 0xFF, 0xFF), 0),
            new GradientStop(Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF), 0.7),
            new GradientStop(Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF), 0.94),
            new GradientStop(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF), 1)
        }));

        private static readonly Brush BubbleHighlightBrush = Frozen(new RadialGradientBrush(
            Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF), Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF)));

        private static readonly Pen BubbleRimPen = Frozen(new Pen(new SolidColorBrush(Color.FromArgb(0x59, 0xFF, 0xFF, 0xFF)), 1));

        // (centre x, centre y, radius) as fractions: x of the width, y of the height, radius of the shorter side.
        // Mostly on the right and at the bottom, where the views leave the most canvas free.
        private static readonly (double X, double Y, double R)[] Bubbles =
        {
            (0.90, 0.16, 0.060), (0.95, 0.40, 0.034), (0.80, 0.70, 0.050), (0.95, 0.82, 0.026),
            (0.66, 0.90, 0.032), (0.42, 0.93, 0.020), (0.12, 0.86, 0.036), (0.56, 0.28, 0.018),
            (0.73, 0.11, 0.022), (0.30, 0.74, 0.014)
        };

        public AeroBackdrop()
        {
            IsHitTestVisible = false;
            Focusable = false;
            // Drawn once per size; every frame after that only composites the cached bitmap.
            CacheMode = new BitmapCache { SnapsToDevicePixels = true };
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w <= 0 || h <= 0) return;

            dc.DrawRectangle(Decorated ? SkyBrush : PlainSkyBrush, null, new Rect(0, 0, w, h));
            if (Decorated) DrawScenery(dc, w, h);

            // Client edge: a one-pixel dark line around the content, inside the glass frame.
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            double p = 1 / scale;
            dc.DrawRectangle(EdgeBrush, null, new Rect(0, 0, w, p));
            dc.DrawRectangle(EdgeBrush, null, new Rect(0, h - p, w, p));
            dc.DrawRectangle(EdgeBrush, null, new Rect(0, p, p, h - 2 * p));
            dc.DrawRectangle(EdgeBrush, null, new Rect(w - p, p, p, h - 2 * p));
        }

        private static void DrawScenery(DrawingContext dc, double w, double h)
        {
            // A wide white ribbon sweeping across the lower half, a faint one higher up, the green one near the bottom.
            dc.DrawGeometry(WhiteRibbonBrush, null, Ribbon(w, h, 0.60, 0.46, 0.80, 0.54, 0.075));
            dc.DrawGeometry(FaintRibbonBrush, null, Ribbon(w, h, 0.36, 0.28, 0.48, 0.30, 0.03));
            dc.DrawGeometry(GreenRibbonBrush, null, Ribbon(w, h, 0.86, 0.76, 0.95, 0.80, 0.045));

            double unit = Math.Min(w, h);
            foreach (var (x, y, r) in Bubbles)
            {
                var centre = new Point(x * w, y * h);
                double radius = r * unit;
                dc.DrawEllipse(BubbleBrush, BubbleRimPen, centre, radius, radius);
                dc.DrawEllipse(BubbleHighlightBrush, null,
                    new Point(centre.X - radius * 0.38, centre.Y - radius * 0.42), radius * 0.36, radius * 0.22);
            }
        }

        /// <summary>
        /// A band between two parallel S-curves from the left edge to the right edge: starts at y0, bends through
        /// yA/yB (fractions of the height), ends at y1, and is <paramref name="thickness"/> (of the height) wide.
        /// </summary>
        private static Geometry Ribbon(double w, double h, double y0, double yA, double yB, double y1, double thickness)
        {
            double t = thickness * h;
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                ctx.BeginFigure(new Point(0, y0 * h), true, true);
                ctx.BezierTo(new Point(w * 0.33, yA * h), new Point(w * 0.62, yB * h), new Point(w, y1 * h), true, true);
                ctx.LineTo(new Point(w, y1 * h + t * 0.6), true, true);
                ctx.BezierTo(new Point(w * 0.62, yB * h + t * 1.3), new Point(w * 0.33, yA * h + t), new Point(0, y0 * h + t * 0.8), true, true);
            }
            geometry.Freeze();
            return geometry;
        }

        private static Color Rgb(byte r, byte g, byte b) => Color.FromRgb(r, g, b);

        private static T Frozen<T>(T freezable) where T : Freezable
        {
            freezable.Freeze();
            return freezable;
        }
    }
}
