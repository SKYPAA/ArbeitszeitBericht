using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Shell;

namespace ArbeitszeitBericht.Helpers
{
    /// <summary>
    /// The part of the Windows 98 theme that resources cannot do: hundreds of literal CornerRadius values and
    /// drop shadows in the views' own templates, and the window frame/font of windows that set their own text
    /// options. While <see cref="IsActive"/> a class handler on Loaded squares every Border's corners and every
    /// Rectangle, removes drop shadows and gives top-level windows the aliased "Microsoft Sans Serif" text and the
    /// thick raised frame. Every changed value is remembered in an attached property and put back by
    /// <see cref="SetActive"/>(false), so leaving the theme restores the original look without a restart.
    /// The handler costs one bool check per loaded element while the theme is off.
    /// </summary>
    public static class RetroChrome
    {
        public static bool IsActive { get; private set; }

        private static bool _registered;

        private enum Edge { Raised, Sunken }

        // The frame of a custom-chromed window, in pixels (two bevel rings and two face-coloured pixels).
        private const int FramePixels = 4;

        // The caption (title bar) of a Windows 98 window, in DIP: 16 x 14 caption buttons with a 2 px inset
        // (Win98Styles.xaml). WindowChrome treats ResizeBorderThickness.Top + CaptionHeight from the window's top edge
        // as the drag area, so the caption height is set to what the visible frame + title bar take (the other
        // themes keep their own value); otherwise the top of the content below the bar would drag the window.
        private const double TitleBarHeight = 18;

        private static readonly DependencyProperty SavedCornerRadiusProperty =
            DependencyProperty.RegisterAttached("SavedCornerRadius", typeof(object), typeof(RetroChrome), new PropertyMetadata(null));
        private static readonly DependencyProperty SavedRadiusProperty =
            DependencyProperty.RegisterAttached("SavedRadius", typeof(object), typeof(RetroChrome), new PropertyMetadata(null));
        private static readonly DependencyProperty SavedEffectProperty =
            DependencyProperty.RegisterAttached("SavedEffect", typeof(object), typeof(RetroChrome), new PropertyMetadata(null));
        // Set on a Border whose BorderBrush was one of the theme's edge marker brushes (Win98RaisedEdgeBrush /
        // Win98SunkenEdgeBrush): the edge is then drawn exactly (see UpdateEdge) instead of by the marker gradient.
        private static readonly DependencyProperty EdgeProperty =
            DependencyProperty.RegisterAttached("Edge", typeof(object), typeof(RetroChrome), new PropertyMetadata(null));
        private static readonly DependencyProperty SavedWindowProperty =
            DependencyProperty.RegisterAttached("SavedWindow", typeof(SavedWindowState), typeof(RetroChrome), new PropertyMetadata(null));

        private sealed class SavedWindowState
        {
            public object? FormattingMode, RenderingMode, FontFamily, BorderThickness, BorderBrush;
            public bool Framed;
            public double CaptionHeight;
        }

        /// <summary>Turns the theme's runtime chrome on or off and applies it to (or removes it from) every open window.</summary>
        public static void SetActive(bool active)
        {
            if (active && !_registered)
            {
                // WPF raises Loaded only on elements that have an instance handler for it, so Loaded alone misses
                // most template parts. SizeChanged is raised for every element on its first layout pass (before it
                // is first drawn) and whenever it resizes, which also keeps the exact edge brushes in step.
                EventManager.RegisterClassHandler(typeof(FrameworkElement), FrameworkElement.LoadedEvent,
                    new RoutedEventHandler((s, e) => { if (IsActive && s is DependencyObject d) Apply(d); }), handledEventsToo: true);
                EventManager.RegisterClassHandler(typeof(FrameworkElement), FrameworkElement.SizeChangedEvent,
                    new SizeChangedEventHandler((s, e) => { if (IsActive && s is DependencyObject d) Apply(d); }), handledEventsToo: true);
                _registered = true;
            }
            if (active == IsActive)
            {
                // Theme re-applied while Win98 stays on (e.g. a Windows setting changed): the fresh dictionary hands
                // every edge border a new marker brush through its DynamicResource, so draw the exact edges again.
                if (active && Application.Current != null && Application.Current.Dispatcher.CheckAccess())
                {
                    foreach (Window window in Application.Current.Windows) Walk(window, true);
                }
                return;
            }
            IsActive = active;

            // Windows belong to the application's thread (a test host may apply a theme from another one).
            if (Application.Current == null || !Application.Current.Dispatcher.CheckAccess()) return;
            foreach (Window window in Application.Current.Windows)
            {
                Walk(window, active);
            }
        }

        private static void Walk(DependencyObject root, bool apply)
        {
            if (apply) Apply(root); else Restore(root);
            // Icons draw the pixel set (RetroIcons) or the modern outlines depending on the theme.
            if (root is Views.Icon icon) icon.InvalidateVisual();
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                Walk(VisualTreeHelper.GetChild(root, i), apply);
            }
        }

        private static void Apply(DependencyObject d)
        {
            if (d is Border border)
            {
                var r = border.CornerRadius;
                if ((r.TopLeft != 0 || r.TopRight != 0 || r.BottomLeft != 0 || r.BottomRight != 0) && border.GetValue(SavedCornerRadiusProperty) == null)
                {
                    border.SetValue(SavedCornerRadiusProperty, r);
                    border.SetCurrentValue(Border.CornerRadiusProperty, new CornerRadius(0));
                }

                if (border.GetValue(EdgeProperty) is Edge edge)
                {
                    UpdateEdge(border, edge);
                }
                else if (MarkerEdge(border.BorderBrush) is Edge kind)
                {
                    border.SetValue(EdgeProperty, kind);
                    UpdateEdge(border, kind);
                    // When the element is moved to another parent (an editor tab is re-parented on every tab
                    // switch) its BorderBrush is resolved again - back to the marker gradient, which draws only half
                    // of a wide edge - but its size does not change, so SizeChanged never comes. Loaded does, but WPF
                    // raises it only on elements with an instance handler, hence this one.
                    border.Loaded += EdgeBorder_Loaded;
                    border.Unloaded += EdgeBorder_Unloaded;
                    WatchBrush(border, true);
                }
            }
            else if (d is Rectangle rect)
            {
                if ((rect.RadiusX != 0 || rect.RadiusY != 0) && rect.GetValue(SavedRadiusProperty) == null)
                {
                    rect.SetValue(SavedRadiusProperty, new Point(rect.RadiusX, rect.RadiusY));
                    rect.SetCurrentValue(Rectangle.RadiusXProperty, 0.0);
                    rect.SetCurrentValue(Rectangle.RadiusYProperty, 0.0);
                }
            }

            if (d is UIElement element && element.Effect is DropShadowEffect shadow && element.GetValue(SavedEffectProperty) == null)
            {
                element.SetValue(SavedEffectProperty, shadow);
                element.SetCurrentValue(UIElement.EffectProperty, null);
            }

            if (d is Window window)
            {
                ApplyWindow(window);
            }
        }

        private static void EdgeBorder_Loaded(object sender, RoutedEventArgs e)
        {
            if (IsActive && sender is Border border && border.GetValue(EdgeProperty) is Edge edge)
            {
                WatchBrush(border, true);
                UpdateEdge(border, edge);
            }
        }

        private static void EdgeBorder_Unloaded(object sender, RoutedEventArgs e)
        {
            // The property descriptor keeps its target alive, so only a loaded border is watched.
            if (sender is Border border) WatchBrush(border, false);
        }

        private static readonly DependencyPropertyDescriptor BorderBrushDescriptor =
            DependencyPropertyDescriptor.FromProperty(Border.BorderBrushProperty, typeof(Border));
        private static readonly EventHandler BorderBrushChangedHandler = BorderBrush_Changed;

        private static void WatchBrush(Border border, bool watch)
        {
            BorderBrushDescriptor.RemoveValueChanged(border, BorderBrushChangedHandler);
            if (watch) BorderBrushDescriptor.AddValueChanged(border, BorderBrushChangedHandler);
        }

        /// <summary>
        /// A hover/focus trigger or a re-resolved template binding hands the Border the theme's raw marker gradient
        /// again (the field hover brush IS the field brush in Win98) without any size change, which would draw only
        /// half of a wide edge. Every time the marker comes back, the exact edge is drawn over it again. Our own
        /// brush is a DrawingBrush, so setting it does not loop.
        /// </summary>
        private static void BorderBrush_Changed(object? sender, EventArgs e)
        {
            if (IsActive && sender is Border border && MarkerEdge(border.BorderBrush) is Edge kind)
            {
                border.SetValue(EdgeProperty, kind);
                UpdateEdge(border, kind);
            }
        }

        private static void Restore(DependencyObject d)
        {
            if (d.GetValue(SavedCornerRadiusProperty) is CornerRadius radius && d is Border border)
            {
                border.ClearValue(SavedCornerRadiusProperty);
                border.InvalidateProperty(Border.CornerRadiusProperty);
                if (border.CornerRadius == new CornerRadius(0)) border.SetCurrentValue(Border.CornerRadiusProperty, radius);
            }
            if (d.GetValue(EdgeProperty) != null && d is Border edged)
            {
                edged.Loaded -= EdgeBorder_Loaded;
                edged.Unloaded -= EdgeBorder_Unloaded;
                WatchBrush(edged, false);
                edged.ClearValue(EdgeProperty);
                edged.InvalidateProperty(Border.BorderBrushProperty);
            }
            if (d.GetValue(SavedRadiusProperty) is Point r && d is Rectangle rect)
            {
                rect.ClearValue(SavedRadiusProperty);
                rect.InvalidateProperty(Rectangle.RadiusXProperty);
                rect.InvalidateProperty(Rectangle.RadiusYProperty);
                if (rect.RadiusX == 0) rect.SetCurrentValue(Rectangle.RadiusXProperty, r.X);
                if (rect.RadiusY == 0) rect.SetCurrentValue(Rectangle.RadiusYProperty, r.Y);
            }
            if (d.GetValue(SavedEffectProperty) is Effect effect && d is UIElement element)
            {
                element.ClearValue(SavedEffectProperty);
                element.InvalidateProperty(UIElement.EffectProperty);
                // The shadow triggers decide whether it comes back (performance setting "Schatten").
                if (element.Effect == null && PerformanceState.Instance.ShowShadows) element.SetCurrentValue(UIElement.EffectProperty, effect);
            }
            if (d is Window window)
            {
                RestoreWindow(window);
            }
        }

        private static void ApplyWindow(Window window)
        {
            if (window.GetValue(SavedWindowProperty) != null) return;

            var saved = new SavedWindowState
            {
                FormattingMode = window.ReadLocalValue(TextOptions.TextFormattingModeProperty),
                RenderingMode = window.ReadLocalValue(TextOptions.TextRenderingModeProperty),
                FontFamily = window.ReadLocalValue(Control.FontFamilyProperty),
                BorderThickness = window.ReadLocalValue(Control.BorderThicknessProperty),
                BorderBrush = window.ReadLocalValue(Control.BorderBrushProperty),
                // Only custom-chromed windows get the frame; the edge tracker (a strip on the screen edge) does not.
                Framed = WindowChrome.GetWindowChrome(window) != null && window is not Views.EdgeTrackerWindow,
                CaptionHeight = WindowChrome.GetWindowChrome(window)?.CaptionHeight ?? 0
            };
            window.SetValue(SavedWindowProperty, saved);

            window.SetValue(TextOptions.TextFormattingModeProperty, TextFormattingMode.Display);
            window.SetValue(TextOptions.TextRenderingModeProperty, TextRenderingMode.Aliased);
            window.SetResourceReference(Control.FontFamilyProperty, "AppFontFamily");

            if (saved.Framed)
            {
                window.SizeChanged += Window_FrameChanged;
                window.StateChanged += Window_FrameChanged;
                window.DpiChanged += Window_DpiChanged;
                UpdateFrame(window);
            }
        }

        private static void RestoreWindow(Window window)
        {
            if (window.GetValue(SavedWindowProperty) is not SavedWindowState saved) return;
            window.ClearValue(SavedWindowProperty);

            RestoreLocal(window, TextOptions.TextFormattingModeProperty, saved.FormattingMode);
            RestoreLocal(window, TextOptions.TextRenderingModeProperty, saved.RenderingMode);
            RestoreLocal(window, Control.FontFamilyProperty, saved.FontFamily);
            if (saved.Framed)
            {
                window.SizeChanged -= Window_FrameChanged;
                window.StateChanged -= Window_FrameChanged;
                window.DpiChanged -= Window_DpiChanged;
                RestoreLocal(window, Control.BorderThicknessProperty, saved.BorderThickness);
                RestoreLocal(window, Control.BorderBrushProperty, saved.BorderBrush);
                var chrome = WindowChrome.GetWindowChrome(window);
                if (chrome != null && !chrome.IsFrozen) chrome.CaptionHeight = saved.CaptionHeight;
            }
        }

        private static void RestoreLocal(DependencyObject d, DependencyProperty property, object? local)
        {
            if (local == null || local == DependencyProperty.UnsetValue) d.ClearValue(property);
            else d.SetValue(property, local);
        }

        private static void Window_FrameChanged(object? sender, EventArgs e)
        {
            if (sender is Window window) UpdateFrame(window);
        }

        private static void Window_DpiChanged(object sender, DpiChangedEventArgs e)
        {
            if (sender is Window window) UpdateFrame(window);
        }

        /// <summary>
        /// The thick raised frame of a Windows 98 window, drawn by the window template's own Border (its
        /// BorderThickness/BorderBrush) so nothing is re-templated: the brush is rebuilt for each size, with every
        /// line on a whole device pixel. Maximized windows have no frame (Windows 98 pushed it off screen).
        /// </summary>
        private static void UpdateFrame(Window window)
        {
            double scale = VisualTreeHelper.GetDpi(window).DpiScaleX;
            double p = Math.Max(1, Math.Round(scale)) / scale;   // one "pixel" in DIP

            if (window.WindowState == WindowState.Maximized)
            {
                window.BorderThickness = new Thickness(0);
                window.BorderBrush = null;
                SetCaptionHeight(window, TitleBarHeight);
                return;
            }

            SetCaptionHeight(window, FramePixels * p + TitleBarHeight);
            double w = window.ActualWidth, h = window.ActualHeight;
            window.BorderThickness = new Thickness(FramePixels * p);
            if (w <= 0 || h <= 0) return;

            window.BorderBrush = RingBrush(w, h, p, Color.FromRgb(0xC0, 0xC0, 0xC0),
                (Color.FromRgb(0xDF, 0xDF, 0xDF), Colors.Black),
                (Colors.White, Color.FromRgb(0x80, 0x80, 0x80)));
        }

        /// <summary>Makes the drag area (resize border + caption height) exactly <paramref name="dragArea"/> DIP tall.</summary>
        private static void SetCaptionHeight(Window window, double dragArea)
        {
            var chrome = WindowChrome.GetWindowChrome(window);
            if (chrome == null || chrome.IsFrozen) return;
            double caption = Math.Max(0, dragArea - chrome.ResizeBorderThickness.Top);
            if (Math.Abs(chrome.CaptionHeight - caption) > 0.01) chrome.CaptionHeight = caption;
        }

        private static readonly Color MarkerShadow = Color.FromRgb(0x80, 0x80, 0x80);

        /// <summary>
        /// Recognizes the edge marker brushes of Win98Styles.xaml (Win98RaisedEdgeBrush, GlassRimBrush,
        /// PillTrackBorderBrush, ...): a diagonal gradient white|grey (raised) or grey|white (sunken) with a hard
        /// stop at 0.5. By content, not by instance, because every key holds its own copy.
        /// </summary>
        private static Edge? MarkerEdge(Brush? brush)
        {
            if (brush is not LinearGradientBrush g || g.GradientStops.Count != 4) return null;
            if (g.StartPoint != new Point(0, 0) || g.EndPoint != new Point(1, 1)) return null;
            var s = g.GradientStops;
            if (s[1].Offset != 0.5 || s[2].Offset != 0.5 || s[0].Color != s[1].Color || s[2].Color != s[3].Color) return null;
            if (s[0].Color == Colors.White && s[2].Color == MarkerShadow) return Edge.Raised;
            if (s[0].Color == MarkerShadow && s[2].Color == Colors.White) return Edge.Sunken;
            return null;
        }

        /// <summary>
        /// Draws a one-pixel raised or sunken edge on a Border (cards, panels, stat cards: their BorderBrush is
        /// the theme's marker brush). A gradient brush cannot do it - its split runs perpendicular to the
        /// diagonal, so on a wide card half of the top edge turned grey - so the brush is drawn for the
        /// Border's exact size, one device pixel per line, and rebuilt when it resizes.
        /// </summary>
        private static void UpdateEdge(Border border, Edge edge)
        {
            double w = border.ActualWidth, h = border.ActualHeight;
            if (w <= 0 || h <= 0) return;
            double scale = VisualTreeHelper.GetDpi(border).DpiScaleX;
            double p = Math.Max(1, Math.Round(scale)) / scale;
            var white = Colors.White;
            var light = Color.FromRgb(0xDF, 0xDF, 0xDF);
            var shadow = Color.FromRgb(0x80, 0x80, 0x80);
            var black = Colors.Black;
            // One pixel: the thin edge. Two pixels or more: the full two-level edge of a button (raised) or a
            // text field (sunken), one pixel per level.
            bool twoLevel = border.BorderThickness.Left >= 2 * p - 0.01 || border.BorderThickness.Top >= 2 * p - 0.01;
            var rings = (edge, twoLevel) switch
            {
                (Edge.Raised, false) => new[] { (white, shadow) },
                (Edge.Sunken, false) => new[] { (shadow, white) },
                (Edge.Raised, true) => new[] { (white, black), (light, shadow) },
                _ => new[] { (shadow, white), (black, light) }
            };
            border.SetCurrentValue(Border.BorderBrushProperty, RingBrush(w, h, p, null, rings));
        }

        /// <summary>
        /// A brush for exactly a w x h element: optionally filled with fill, with one ring per entry (outermost
        /// first), each p DIP wide, top/left in the first colour and bottom/right in the second (the two odd
        /// corners belong to bottom/right, like in Windows).
        /// </summary>
        private static Brush RingBrush(double w, double h, double p, Color? fill, params (Color TopLeft, Color BottomRight)[] rings)
        {
            var group = new DrawingGroup();
            using (var dc = group.Open())
            {
                if (fill is Color f) dc.DrawRectangle(new SolidColorBrush(f), null, new Rect(0, 0, w, h));
                for (int i = 0; i < rings.Length; i++)
                {
                    double o = i * p, rw = w - 2 * o, rh = h - 2 * o;
                    if (rw < 2 * p || rh < 2 * p) break;
                    var tl = new SolidColorBrush(rings[i].TopLeft);
                    var br = new SolidColorBrush(rings[i].BottomRight);
                    dc.DrawRectangle(br, null, new Rect(o, o + rh - p, rw, p));
                    dc.DrawRectangle(br, null, new Rect(o + rw - p, o, p, rh));
                    dc.DrawRectangle(tl, null, new Rect(o, o, rw - p, p));
                    dc.DrawRectangle(tl, null, new Rect(o, o, p, rh - p));
                }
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
    }
}
