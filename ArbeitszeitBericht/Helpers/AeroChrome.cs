using System.Windows;
using System.Windows.Media;
using System.Windows.Shell;

namespace ArbeitszeitBericht.Helpers
{
    /// <summary>
    /// The part of the Frutiger Aero theme that resources cannot do: the thick Aero glass frame around every
    /// custom-chromed window (see FRUTIGER_AERO_THEME_PLAN.md). While <see cref="IsActive"/> each such window gets a
    /// <see cref="FrameDip"/> wide border on the sides and the bottom (none at the top, where the glass title bar is the frame; none when maximized) drawn by the window template's own Border, tinted like
    /// the title bar: translucent over the DWM Acrylic backdrop when <see cref="App.AeroGlassFrameInEffect"/>, painted opaque
    /// glass otherwise. The window's own BorderThickness/BorderBrush are remembered and put back by
    /// <see cref="SetActive"/>(false), so leaving the theme restores the original look without a restart. The edge
    /// tracker gets no frame. Also hosts the attached hover/pressed brushes of the Aero caption buttons.
    /// </summary>
    public static class AeroChrome
    {
        public static bool IsActive { get; private set; }

        /// <summary>Frame width on each side in DIP (snapped to whole device pixels).</summary>
        public const double FrameDip = 8;

        private static bool _registered;

        private static readonly DependencyProperty SavedFrameProperty =
            DependencyProperty.RegisterAttached("SavedFrame", typeof(SavedFrame), typeof(AeroChrome), new PropertyMetadata(null));

        private sealed class SavedFrame
        {
            public object? BorderThickness, BorderBrush;
        }

        // The glass of the frame from the top of the window to the bottom: the top continues AeroTitleBarGlassBrush /
        // AeroTitleBarSolidBrush, the bottom is a deeper blue (Windows 7 "Himmel").
        private static readonly (Color Top, Color Bottom) GlassFrameColors =
            (Color.FromArgb(0x7A, 0x8C, 0xB8, 0xE6), Color.FromArgb(0x99, 0x5E, 0x8C, 0xC8));
        private static readonly (Color Top, Color Bottom) SolidFrameColors =
            (Color.FromRgb(0xC4, 0xD9, 0xF0), Color.FromRgb(0x9C, 0xBA, 0xE0));

        // Light line just inside the outer edge, and the white line along the inner edge (the outer half of the etched
        // Windows 7 client edge; Views/AeroBackdrop draws the dark inner half).
        private static readonly Brush OuterHighlightBrush = Frozen(new SolidColorBrush(Color.FromArgb(0x73, 0xFF, 0xFF, 0xFF)));
        private static readonly Brush InnerEdgeBrush = Frozen(new SolidColorBrush(Color.FromArgb(0xD9, 0xFF, 0xFF, 0xFF)));
        // The broad diagonal light streaks of the Windows 7 glass.
        private static readonly Brush StreakBrush = Frozen(new LinearGradientBrush(new GradientStopCollection
        {
            new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 0),
            new GradientStop(Color.FromArgb(0x47, 0xFF, 0xFF, 0xFF), 0.5),
            new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 1)
        }, new Point(0, 0), new Point(1, 0)));

        /// <summary>Background of an Aero caption button while the mouse is over it (set by the caption button styles).</summary>
        public static readonly DependencyProperty HoverBrushProperty =
            DependencyProperty.RegisterAttached("HoverBrush", typeof(Brush), typeof(AeroChrome), new PropertyMetadata(null));
        public static Brush? GetHoverBrush(DependencyObject d) => (Brush?)d.GetValue(HoverBrushProperty);
        public static void SetHoverBrush(DependencyObject d, Brush? value) => d.SetValue(HoverBrushProperty, value);

        /// <summary>Background of an Aero caption button while it is pressed.</summary>
        public static readonly DependencyProperty PressedBrushProperty =
            DependencyProperty.RegisterAttached("PressedBrush", typeof(Brush), typeof(AeroChrome), new PropertyMetadata(null));
        public static Brush? GetPressedBrush(DependencyObject d) => (Brush?)d.GetValue(PressedBrushProperty);
        public static void SetPressedBrush(DependencyObject d, Brush? value) => d.SetValue(PressedBrushProperty, value);

        /// <summary>Glow along the bottom edge of a caption button at rest (the close button's orange glow; none on glass).</summary>
        public static readonly DependencyProperty GlowBrushProperty =
            DependencyProperty.RegisterAttached("GlowBrush", typeof(Brush), typeof(AeroChrome), new PropertyMetadata(null));
        public static Brush? GetGlowBrush(DependencyObject d) => (Brush?)d.GetValue(GlowBrushProperty);
        public static void SetGlowBrush(DependencyObject d, Brush? value) => d.SetValue(GlowBrushProperty, value);

        /// <summary>Glow along the bottom edge while the mouse is over a caption button.</summary>
        public static readonly DependencyProperty HoverGlowBrushProperty =
            DependencyProperty.RegisterAttached("HoverGlowBrush", typeof(Brush), typeof(AeroChrome), new PropertyMetadata(null));
        public static Brush? GetHoverGlowBrush(DependencyObject d) => (Brush?)d.GetValue(HoverGlowBrushProperty);
        public static void SetHoverGlowBrush(DependencyObject d, Brush? value) => d.SetValue(HoverGlowBrushProperty, value);

        /// <summary>Glow along the bottom edge while a caption button is pressed.</summary>
        public static readonly DependencyProperty PressedGlowBrushProperty =
            DependencyProperty.RegisterAttached("PressedGlowBrush", typeof(Brush), typeof(AeroChrome), new PropertyMetadata(null));
        public static Brush? GetPressedGlowBrush(DependencyObject d) => (Brush?)d.GetValue(PressedGlowBrushProperty);
        public static void SetPressedGlowBrush(DependencyObject d, Brush? value) => d.SetValue(PressedGlowBrushProperty, value);

        /// <summary>The Windows 7 glyph a caption button draws (white with a dark outline), in DIP.</summary>
        public static readonly DependencyProperty GlyphProperty =
            DependencyProperty.RegisterAttached("Glyph", typeof(Geometry), typeof(AeroChrome), new PropertyMetadata(null));
        public static Geometry? GetGlyph(DependencyObject d) => (Geometry?)d.GetValue(GlyphProperty);
        public static void SetGlyph(DependencyObject d, Geometry? value) => d.SetValue(GlyphProperty, value);

        /// <summary>The outline colour of a caption button's glyph.</summary>
        public static readonly DependencyProperty GlyphEdgeBrushProperty =
            DependencyProperty.RegisterAttached("GlyphEdgeBrush", typeof(Brush), typeof(AeroChrome), new PropertyMetadata(null));
        public static Brush? GetGlyphEdgeBrush(DependencyObject d) => (Brush?)d.GetValue(GlyphEdgeBrushProperty);
        public static void SetGlyphEdgeBrush(DependencyObject d, Brush? value) => d.SetValue(GlyphEdgeBrushProperty, value);

        /// <summary>
        /// Turns the frame on or off for every open window (and every window opened later). Called by App.ApplyTheme on
        /// every theme application: while the theme stays on it redraws the frames, because the glass may have become
        /// available or unavailable (Windows transparency effects toggled).
        /// </summary>
        public static void SetActive(bool active)
        {
            if (active && !_registered)
            {
                EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
                    new RoutedEventHandler((s, e) => { if (IsActive && s is Window w) Attach(w); }));
                _registered = true;
            }
            bool wasActive = IsActive;
            IsActive = active;
            if (!active && !wasActive) return;

            // Windows belong to the application's thread (a test host may apply a theme from another one).
            if (Application.Current == null || !Application.Current.Dispatcher.CheckAccess()) return;
            foreach (Window window in Application.Current.Windows)
            {
                if (active)
                {
                    Attach(window);
                    UpdateFrame(window);
                }
                else
                {
                    Detach(window);
                }
                // Icons draw the gel look only in this theme; one whose colour did not change would not redraw by itself.
                if (active != wasActive) InvalidateIcons(window);
            }
        }

        private static void InvalidateIcons(DependencyObject root)
        {
            if (root is Views.Icon icon) icon.InvalidateVisual();
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                InvalidateIcons(VisualTreeHelper.GetChild(root, i));
            }
        }

        /// <summary>Whether a window gets the glass frame: custom-chromed windows except the edge tracker strip.</summary>
        public static bool IsFramed(Window window) =>
            WindowChrome.GetWindowChrome(window) != null && window is not Views.EdgeTrackerWindow;

        private static void Attach(Window window)
        {
            if (window.GetValue(SavedFrameProperty) != null || !IsFramed(window)) return;

            window.SetValue(SavedFrameProperty, new SavedFrame
            {
                BorderThickness = window.ReadLocalValue(System.Windows.Controls.Control.BorderThicknessProperty),
                BorderBrush = window.ReadLocalValue(System.Windows.Controls.Control.BorderBrushProperty)
            });
            window.StateChanged += Window_StateChanged;
            window.DpiChanged += Window_DpiChanged;
            window.SizeChanged += Window_SizeChanged;
            UpdateFrame(window);
        }

        private static void Detach(Window window)
        {
            if (window.GetValue(SavedFrameProperty) is not SavedFrame saved) return;
            window.ClearValue(SavedFrameProperty);
            window.StateChanged -= Window_StateChanged;
            window.DpiChanged -= Window_DpiChanged;
            window.SizeChanged -= Window_SizeChanged;
            RestoreLocal(window, System.Windows.Controls.Control.BorderThicknessProperty, saved.BorderThickness);
            RestoreLocal(window, System.Windows.Controls.Control.BorderBrushProperty, saved.BorderBrush);
        }

        private static void RestoreLocal(DependencyObject d, DependencyProperty property, object? local)
        {
            if (local == null || local == DependencyProperty.UnsetValue) d.ClearValue(property);
            else d.SetValue(property, local);
        }

        private static void Window_StateChanged(object? sender, EventArgs e)
        {
            if (sender is Window window) UpdateFrame(window);
        }

        private static void Window_DpiChanged(object sender, DpiChangedEventArgs e)
        {
            if (sender is Window window) UpdateFrame(window);
        }

        private static void Window_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (sender is Window window) UpdateFrame(window);
        }

        private static void UpdateFrame(Window window)
        {
            if (window.GetValue(SavedFrameProperty) == null) return;
            if (window.WindowState == WindowState.Maximized)
            {
                // A maximized Aero window had no visible frame (it lies outside the screen).
                window.BorderThickness = new Thickness(0);
                window.BorderBrush = null;
                return;
            }
            double scale = VisualTreeHelper.GetDpi(window).DpiScaleX;
            double p = 1 / scale;
            double thickness = Math.Max(2, Math.Round(FrameDip * scale)) / scale;
            // No top side: in Windows 7 the top frame is part of the (glass) title bar, and the caption buttons hang
            // straight from the window's top edge - a frame band above them would look like an extra border.
            window.BorderThickness = new Thickness(thickness, 0, thickness, thickness);
            double w = window.ActualWidth, h = window.ActualHeight;
            window.BorderBrush = w > 2 * thickness && h > 2 * thickness ? FrameBrush(w, h, thickness, p, App.AeroGlassFrameInEffect) : null;
        }

        /// <summary>
        /// The frame of a w x h window, drawn for exactly that size (only the border area of it is visible): the glass
        /// gradient over the whole height, three broad diagonal streaks, a light line just inside the outer edge and the
        /// white line along the inner edge - one device pixel each.
        /// </summary>
        private static Brush FrameBrush(double w, double h, double t, double p, bool glass)
        {
            var (top, bottom) = glass ? GlassFrameColors : SolidFrameColors;
            var group = new DrawingGroup();
            using (var dc = group.Open())
            {
                var fill = new LinearGradientBrush(top, bottom, new Point(0, 0), new Point(0, h)) { MappingMode = BrushMappingMode.Absolute };
                dc.DrawRectangle(fill, null, new Rect(0, 0, w, h));

                // Streaks: parallelograms leaning to the right, at fixed fractions of the width.
                foreach (var (x, width) in new[] { (0.08, 0.10), (0.22, 0.04), (0.62, 0.14) })
                {
                    double x0 = x * w, sw = Math.Max(24, width * w), lean = h * 0.35;
                    var streak = new StreamGeometry();
                    using (var ctx = streak.Open())
                    {
                        ctx.BeginFigure(new Point(x0 + lean, 0), true, true);
                        ctx.LineTo(new Point(x0 + lean + sw, 0), false, false);
                        ctx.LineTo(new Point(x0 + sw, h), false, false);
                        ctx.LineTo(new Point(x0, h), false, false);
                    }
                    streak.Freeze();
                    dc.DrawGeometry(StreakBrush, null, streak);
                }

                // Light line one pixel inside the outer edge (the outermost pixel is DWM's dark window border).
                dc.DrawRectangle(OuterHighlightBrush, null, new Rect(p, 0, p, h - p));
                dc.DrawRectangle(OuterHighlightBrush, null, new Rect(w - 2 * p, 0, p, h - p));
                dc.DrawRectangle(OuterHighlightBrush, null, new Rect(2 * p, h - 2 * p, w - 4 * p, p));

                // White line along the inner edge, next to the content's dark client edge.
                dc.DrawRectangle(InnerEdgeBrush, null, new Rect(t - p, 0, p, h - t + p));
                dc.DrawRectangle(InnerEdgeBrush, null, new Rect(w - t, 0, p, h - t + p));
                dc.DrawRectangle(InnerEdgeBrush, null, new Rect(t, h - t, w - 2 * t, p));
            }
            group.Freeze();
            var brush = new DrawingBrush(group)
            {
                Stretch = Stretch.None,
                AlignmentX = AlignmentX.Left,
                AlignmentY = AlignmentY.Top,
                Viewbox = new Rect(0, 0, w, h),
                ViewboxUnits = BrushMappingMode.Absolute,
                Viewport = new Rect(0, 0, w, h),
                ViewportUnits = BrushMappingMode.Absolute
            };
            brush.Freeze();
            return brush;
        }

        private static Brush Frozen(Brush brush)
        {
            brush.Freeze();
            return brush;
        }
    }
}
