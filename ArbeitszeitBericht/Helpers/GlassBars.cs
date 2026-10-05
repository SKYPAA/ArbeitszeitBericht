using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using ArbeitszeitBericht.Effects;

namespace ArbeitszeitBericht.Helpers
{
    // Builds a chart bar in code with the Liquid Glass look. The bar keeps its own fill (a project /
    // absence color); the glass is a transparent layer laid over it, as a SIBLING of the colored
    // body (so the body can be translucent without dimming the rim and the light along the edges),
    // plus properties that follow the material tokens (BarBodyMask*Brush, BarGloss*Brush, BarRim*, BarGlow*,
    // GlassCapsuleRadius - see GlassResourceBuilder.AddControlTokens). All of them are resource
    // references, so the bar follows a live material switch, and in Solid they resolve to "nothing
    // drawn" (no mask, transparent layer, no rim, no rounding), i.e. the bar looks as it always did.
    //
    // Bars that are declared in XAML do the same with the tokens directly (see the mini bars in
    // Views/AnalyticsControl.xaml).
    public static class GlassBars
    {
        // vertical: a column (grows upwards, so its light runs across the width); otherwise a
        // horizontal bar (light runs across the height). lens: also refract the bar's rim at the top
        // "Glas-Effekte" stage (PerformanceState.UseLiquidLens) - worth it only for bars big
        // enough to show it. solidRadius is the corner radius the bar has in Solid.
        public static Grid Create(Brush fill, double width, double height, CornerRadius solidRadius, bool vertical, bool lens)
        {
            var body = new Border { Background = fill, CornerRadius = solidRadius };
            body.SetResourceReference(UIElement.OpacityMaskProperty, vertical ? "BarBodyMaskHorizontalBrush" : "BarBodyMaskVerticalBrush");
            body.SetResourceReference(SoftCorners.GlassMaxProperty, "GlassCapsuleRadius");

            var glass = new Border { IsHitTestVisible = false };
            glass.SetResourceReference(Border.BackgroundProperty, vertical ? "BarGlossHorizontalBrush" : "BarGlossVerticalBrush");
            glass.SetResourceReference(Border.BorderBrushProperty, "BarRimBrush");
            glass.SetResourceReference(Border.BorderThicknessProperty, "BarRimThickness");
            glass.SetResourceReference(SoftCorners.GlassMaxProperty, "GlassCapsuleRadius");

            // The glow sits OUTSIDE the lens-effected part: a shader effect only draws inside its
            // element's bounds, so a glow inside it would be cut off at the bar's edge.
            var glow = new Border { Background = fill, CornerRadius = solidRadius, IsHitTestVisible = false, Margin = new Thickness(0, 4, 0, -4) };
            glow.SetResourceReference(UIElement.OpacityProperty, "BarGlowOpacity");
            glow.SetResourceReference(UIElement.EffectProperty, "BarGlowEffect");
            glow.SetResourceReference(SoftCorners.GlassMaxProperty, "GlassCapsuleRadius");

            var glassBar = new Grid();
            glassBar.Children.Add(body);
            glassBar.Children.Add(glass);

            if (lens)
            {
                BindingOperations.SetBinding(glassBar, LensEffect.EnabledProperty,
                    new Binding(nameof(PerformanceState.UseLiquidLens)) { Source = PerformanceState.Instance });
            }

            var bar = new Grid { Width = width, Height = height };
            bar.Children.Add(glow);
            bar.Children.Add(glassBar);
            return bar;
        }
    }
}
