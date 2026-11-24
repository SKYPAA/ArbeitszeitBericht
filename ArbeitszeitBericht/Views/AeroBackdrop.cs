using System.Windows;
using System.Windows.Media;

namespace ArbeitszeitBericht.Views
{
    /// <summary>
    /// The content area of a Frutiger Aero window (FRUTIGER_AERO_THEME_PLAN.md): the plain, light Windows 7 window face
    /// (a pale blue-grey, a touch lighter at the top - like Windows-Fotoanzeige or WordPad) inside the glass frame, and
    /// the dark 1 px client edge that separates it from the frame. Together with the white line the frame draws along
    /// its inner edge (Helpers/AeroChrome, and the title bar's bottom line) this gives the etched Windows 7 edge:
    /// glass, white line, dark line, content. While the window is maximized only the top edge is drawn (the frame is
    /// gone there). Shown only by the Frutiger Aero theme (bound to the AeroVisibility token, Collapsed in every other
    /// theme, so it costs nothing there).
    /// <para>Static and cheap: drawn once per size from frozen brushes, bitmap-cached, no animation, no Effect.</para>
    /// </summary>
    public sealed class AeroBackdrop : FrameworkElement
    {
        /// <summary>
        /// The canvas colours from top to bottom. Text may sit straight on the canvas, so every theme text and accent
        /// colour must stay readable on each of them - FrutigerAeroThemeTests checks that.
        /// </summary>
        public static readonly IReadOnlyList<(Color Color, double Offset)> CanvasStops = new[]
        {
            (Color.FromRgb(0xF4, 0xF7, 0xFB), 0.0), (Color.FromRgb(0xE9, 0xEF, 0xF7), 1.0)
        };

        /// <summary>The dark client edge (Windows 7: a grey-blue line between the frame's white line and the content).</summary>
        public static readonly Color ClientEdgeColor = Color.FromRgb(0x84, 0x97, 0xAE);

        private static readonly Brush CanvasBrush = Frozen(new LinearGradientBrush(
            new GradientStopCollection(CanvasStops.Select(s => new GradientStop(s.Color, s.Offset))), new Point(0, 0), new Point(0, 1)));

        private static readonly Brush EdgeBrush = Frozen(new SolidColorBrush(ClientEdgeColor));

        private Window? _window;

        public AeroBackdrop()
        {
            IsHitTestVisible = false;
            Focusable = false;
            // Drawn once per size; every frame after that only composites the cached bitmap.
            CacheMode = new BitmapCache { SnapsToDevicePixels = true };
            Loaded += (s, e) =>
            {
                _window = Window.GetWindow(this);
                if (_window != null) _window.StateChanged += Window_StateChanged;
                InvalidateVisual();
            };
            Unloaded += (s, e) =>
            {
                if (_window != null) _window.StateChanged -= Window_StateChanged;
                _window = null;
            };
        }

        private void Window_StateChanged(object? sender, EventArgs e) => InvalidateVisual();

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w <= 0 || h <= 0) return;

            dc.DrawRectangle(CanvasBrush, null, new Rect(0, 0, w, h));

            // Client edge, one device pixel wide: on top always (below the title bar), on the other sides only while the
            // glass frame is there.
            double p = 1 / VisualTreeHelper.GetDpi(this).DpiScaleX;
            dc.DrawRectangle(EdgeBrush, null, new Rect(0, 0, w, p));
            if (_window?.WindowState == WindowState.Maximized) return;
            dc.DrawRectangle(EdgeBrush, null, new Rect(0, h - p, w, p));
            dc.DrawRectangle(EdgeBrush, null, new Rect(0, p, p, h - 2 * p));
            dc.DrawRectangle(EdgeBrush, null, new Rect(w - p, p, p, h - 2 * p));
        }

        private static T Frozen<T>(T freezable) where T : Freezable
        {
            freezable.Freeze();
            return freezable;
        }
    }
}
