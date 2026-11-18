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
        }

        /// <summary>The brush that is drawn: <see cref="Fill"/>, or the text color of the surroundings when it is not set.</summary>
        public Brush? ResolvedFill => Fill ?? TextElement.GetForeground(this);

        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            // the inherited text color changes with hover / disabled / theme: redraw when it is what we draw with
            if (e.Property == TextElement.ForegroundProperty && Fill == null) InvalidateVisual();
        }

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
            if (Kind is not { } kind || ResolvedFill is not { } fill) return;
            double side = Math.Min(RenderSize.Width, RenderSize.Height);
            if (side <= 0) return;

            double scale = side / 24.0;
            drawingContext.PushTransform(new TranslateTransform((RenderSize.Width - side) / 2, (RenderSize.Height - side) / 2));
            drawingContext.PushTransform(new ScaleTransform(scale, scale));
            drawingContext.DrawGeometry(fill, null, Icons.Get(kind));
            drawingContext.Pop();
            drawingContext.Pop();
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
