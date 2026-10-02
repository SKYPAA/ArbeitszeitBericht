using System.Windows;
using System.Windows.Controls;

namespace ArbeitszeitBericht.Views
{
    // How far a GlassPanel appears to float above what is behind it; picks its shadow.
    public enum GlassElevation
    {
        // No shadow: sits flush (e.g. a banner that fills its area).
        Flat,
        // Soft card shadow (the same shadow cards use today, softened in glass mode).
        Raised
    }

    // The glass surface primitive: a rounded panel with a tint, a specular top sheen and a
    // 1 px rim, drawn from the glass tokens (see GlassResourceBuilder). In Solid mode the same
    // tokens resolve to today's solid colors, so a GlassPanel is then just a themed card.
    //
    // Default look comes from the implicit style in Themes/Glass/GlassStyles.xaml:
    //   Tint        GlassSurfaceBrush   - use GlassSurfaceStrongBrush for anything that covers
    //                                     other content, GlassSurfaceSubtleBrush when nested
    //   BorderBrush GlassRimBrush       - settable, e.g. a status color
    //   Elevation   Raised
    //
    // Phase 2 draws a static tint over the DWM backdrop. Live blur of app content behind the
    // panel and the refraction shader arrive in later phases (see LIQUID_GLASS_PLAN.md) and
    // build on this same template.
    public class GlassPanel : ContentControl
    {
        static GlassPanel()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(GlassPanel), new FrameworkPropertyMetadata(typeof(GlassPanel)));
        }

        public static readonly DependencyProperty CornerRadiusProperty =
            DependencyProperty.Register(nameof(CornerRadius), typeof(CornerRadius), typeof(GlassPanel), new FrameworkPropertyMetadata(new CornerRadius(12), FrameworkPropertyMetadataOptions.AffectsRender));

        public CornerRadius CornerRadius
        {
            get => (CornerRadius)GetValue(CornerRadiusProperty);
            set => SetValue(CornerRadiusProperty, value);
        }

        public static readonly DependencyProperty TintProperty =
            DependencyProperty.Register(nameof(Tint), typeof(System.Windows.Media.Brush), typeof(GlassPanel), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public System.Windows.Media.Brush? Tint
        {
            get => (System.Windows.Media.Brush?)GetValue(TintProperty);
            set => SetValue(TintProperty, value);
        }

        public static readonly DependencyProperty ElevationProperty =
            DependencyProperty.Register(nameof(Elevation), typeof(GlassElevation), typeof(GlassPanel), new FrameworkPropertyMetadata(GlassElevation.Raised));

        public GlassElevation Elevation
        {
            get => (GlassElevation)GetValue(ElevationProperty);
            set => SetValue(ElevationProperty, value);
        }
    }
}
