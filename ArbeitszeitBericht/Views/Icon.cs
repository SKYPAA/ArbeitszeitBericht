using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using ArbeitszeitBericht.Helpers;

namespace ArbeitszeitBericht.Views
{
    /// <summary>
    /// The one way to show an icon: <c>&lt;local:Icon Kind="Edit"/&gt;</c>. The glyph comes from the
    /// central catalog (<see cref="Icons"/>), is always drawn on its 24 x 24 grid scaled to the
    /// element's size - so every icon has the same optical size and the same spacing, whatever its
    /// outline - and, unless <see cref="Fill"/> is set, takes the color of the surrounding text
    /// (button, menu item, hover state ...).
    /// <para>
    /// Size: set <c>Width</c>/<c>Height</c>, or set nothing and it follows the font size of its
    /// surroundings (1.2 x), which is what an icon in front of a label wants.
    /// </para>
    /// </summary>
    public sealed class Icon : FrameworkElement
    {
        public static readonly DependencyProperty KindProperty =
            DependencyProperty.Register(nameof(Kind), typeof(IconKind?), typeof(Icon),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty FillProperty =
            DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(Icon),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public IconKind? Kind
        {
            get => (IconKind?)GetValue(KindProperty);
            set => SetValue(KindProperty, value);
        }

        public Brush? Fill
        {
            get => (Brush?)GetValue(FillProperty);
            set => SetValue(FillProperty, value);
        }

        static Icon()
        {
            // Not stretched: without an explicit size an icon is exactly as big as its measure says (font size based) and
            // sits centered in its slot, like a fixed-size glyph - never a wide cell with the glyph floating in the middle.
            HorizontalAlignmentProperty.OverrideMetadata(typeof(Icon), new FrameworkPropertyMetadata(HorizontalAlignment.Center));
            VerticalAlignmentProperty.OverrideMetadata(typeof(Icon), new FrameworkPropertyMetadata(VerticalAlignment.Center));
        }

        public Icon()
        {
            // No default value for Fill on purpose: a local binding to the inherited foreground would be a LOCAL value and
            // beat every Fill coming from a style, template or trigger (the nav icons lost their color that way).
            // The fallback to the text color happens in OnRender / ResolvedFill instead.
            IsHitTestVisible = false;
            SnapsToDevicePixels = false;
            // An icon outside the visual tree when the theme changed (an unselected tab page) was not reached by the
            // theme's InvalidateVisual walk: redraw it when it comes back if it was drawn for another icon set.
            Loaded += (s, e) => { if (_renderedLook != CurrentLook) InvalidateVisual(); };
        }

        // Which look the icon was last drawn in: 0 = modern outline, 1 = Windows 98 pixels, 2 = Frutiger Aero gel.
        private int _renderedLook = -1;
        private static int CurrentLook => App.IsRetroTheme ? 1 : App.IsAeroTheme ? 2 : 0;

        /// <summary>The brush that is drawn: <see cref="Fill"/>, or the text color of the surroundings when it is not set.</summary>
        public Brush? ResolvedFill => Fill ?? TextElement.GetForeground(this);

        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            // the inherited text color changes with hover / disabled / theme: redraw when it is what we draw with
            if (e.Property == TextElement.ForegroundProperty && Fill == null) InvalidateVisual();
            // Frutiger Aero draws a disabled icon grey (the other sets follow the foreground of the disabled control).
            else if (e.Property == IsEnabledProperty && App.IsAeroTheme) InvalidateVisual();
        }

        /// <summary>Tint of a tinted Aero icon whose fill is not a solid colour.</summary>
        private static readonly Color DefaultAeroTint = Color.FromRgb(0x0B, 0x5F, 0xB0);

        protected override Size MeasureOverride(Size availableSize)
        {
            double side = !double.IsNaN(Width) ? Width
                        : !double.IsNaN(Height) ? Height
                        : TextElement.GetFontSize(this) * 1.2;
            side = Math.Min(side, Math.Min(availableSize.Width, availableSize.Height));
            return new Size(side, side);
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            _renderedLook = CurrentLook;
            if (Kind is not { } kind || ResolvedFill is not { } fill) return;
            double side = Math.Min(RenderSize.Width, RenderSize.Height);
            if (side <= 0) return;

            if (App.IsRetroTheme)
            {
                RenderRetro(drawingContext, kind, fill, side);
                return;
            }

            double scale = side / 24.0;
            drawingContext.PushTransform(new TranslateTransform((RenderSize.Width - side) / 2, (RenderSize.Height - side) / 2));
            drawingContext.PushTransform(new ScaleTransform(scale, scale));
            Drawing? aeroDrawing = null;
            if (App.IsAeroTheme && AeroIcons.StyleOf(kind) != AeroIcons.IconStyle.Glyph)
            {
                // Frutiger Aero's own icon set: a full-colour illustration (tinted icons take the fill colour).
                var tint = fill is SolidColorBrush tintBrush ? tintBrush.Color : DefaultAeroTint;
                aeroDrawing = AeroIcons.Get(kind, tint, !IsEnabled);
            }
            if (aeroDrawing != null)
            {
                drawingContext.DrawDrawing(aeroDrawing);
            }
            else if (App.IsAeroTheme && fill is SolidColorBrush solid)
            {
                RenderAero(drawingContext, Icons.Get(kind), solid, scale);
            }
            else
            {
                drawingContext.DrawGeometry(fill, null, Icons.Get(kind));
            }
            drawingContext.Pop();
            drawingContext.Pop();
        }

        // Frutiger Aero: per colour, the gel brush and the engraving brush (frozen, built once per colour).
        private static readonly Dictionary<Color, (Brush Gel, Brush Engraving)> AeroBrushes = new();

        /// <summary>
        /// Frutiger Aero theme, glyphs only (window and control chrome; every other kind has its own illustration in
        /// <see cref="AeroIcons"/>): the same outline, drawn as a small gel - lighter at the top, the colour in the middle, a
        /// little deeper at the bottom - over an engraved copy one device-independent pixel lower (light under a dark
        /// glyph, dark under a light one: the etched Vista look). The drawing context is already scaled to the 24 grid.
        /// </summary>
        private static void RenderAero(DrawingContext drawingContext, Geometry geometry, SolidColorBrush fill, double scale)
        {
            var color = fill.Color;
            color.A = (byte)Math.Round(color.A * Math.Clamp(fill.Opacity, 0, 1));
            if (!AeroBrushes.TryGetValue(color, out var brushes))
            {
                double luminance = (0.2126 * color.R + 0.7152 * color.G + 0.0722 * color.B) / 255;
                var engraving = luminance > 0.6
                    ? Color.FromArgb((byte)(0x47 * color.A / 255), 0x0B, 0x25, 0x40)
                    : Color.FromArgb((byte)(0xB3 * color.A / 255), 0xFF, 0xFF, 0xFF);
                var gel = new LinearGradientBrush(new GradientStopCollection
                {
                    new GradientStop(Lerp(color, Colors.White, 0.35), 0),
                    new GradientStop(color, 0.5),
                    new GradientStop(Lerp(color, Colors.Black, 0.12), 1)
                }, new Point(0, 0), new Point(0, 1));
                gel.Freeze();
                var engravingBrush = new SolidColorBrush(engraving);
                engravingBrush.Freeze();
                brushes = (gel, engravingBrush);
                // Bounded: the app uses a few dozen colours; a pathological caller cannot grow it without limit.
                if (AeroBrushes.Count < 256) AeroBrushes[color] = brushes;
            }

            drawingContext.PushTransform(new TranslateTransform(0, 1 / scale));
            drawingContext.DrawGeometry(brushes.Engraving, null, geometry);
            drawingContext.Pop();
            drawingContext.DrawGeometry(brushes.Gel, null, geometry);
        }

        private static Color Lerp(Color from, Color to, double t) => Color.FromArgb(
            from.A,
            (byte)Math.Round(from.R + (to.R - from.R) * t),
            (byte)Math.Round(from.G + (to.G - from.G) * t),
            (byte)Math.Round(from.B + (to.B - from.B) * t));

        /// <summary>
        /// Windows 98 theme: the 16 x 16 pixel bitmap of <see cref="RetroIcons"/>, one bitmap pixel = a whole number of device
        /// pixels (1 below a 28 px slot, 2 below 44 px, ...) and drawn aliased, so it stays a crisp pixel icon instead of a
        /// blurred scaled one. A slot a bit smaller than 16 px still gets the full 16 px icon, centered (the glyphs keep a
        /// margin inside their grid, so nothing visible spills over).
        /// </summary>
        private void RenderRetro(DrawingContext drawingContext, IconKind kind, Brush fill, double side)
        {
            double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
            int pixel = Math.Max(1, (int)Math.Floor(side * dpi / RetroIcons.GridSize + 0.25));
            double scale = pixel / dpi;   // DIP per bitmap pixel
            double drawn = RetroIcons.GridSize * scale;

            var group = new DrawingGroup();
            RenderOptions.SetEdgeMode(group, EdgeMode.Aliased);
            group.Children.Add(new GeometryDrawing(fill, null, RetroIcons.Get(kind)));
            var transform = new TransformGroup();
            transform.Children.Add(new ScaleTransform(scale, scale));
            transform.Children.Add(new TranslateTransform(
                Math.Round((RenderSize.Width - drawn) / 2 * dpi) / dpi,
                Math.Round((RenderSize.Height - drawn) / 2 * dpi) / dpi));
            group.Transform = transform;
            drawingContext.DrawDrawing(group);
        }
    }

    /// <summary>An icon followed by a label, for a button or toggle whose content is built in code.</summary>
    public static class IconLabel
    {
        public static System.Windows.Controls.StackPanel Create(IconKind kind, string text, double iconSize = 0)
        {
            var panel = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            var icon = new Icon { Kind = kind, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            if (iconSize > 0) { icon.Width = iconSize; icon.Height = iconSize; }
            panel.Children.Add(icon);
            panel.Children.Add(new System.Windows.Controls.TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            return panel;
        }
    }
}
