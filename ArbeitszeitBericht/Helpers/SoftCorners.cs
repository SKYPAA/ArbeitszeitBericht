using System.Windows;
using System.Windows.Controls;

namespace ArbeitszeitBericht.Helpers
{
    // Lets a Border take rounder corners in the Liquid Glass material without changing a pixel
    // in Solid.
    //
    // WPF does not clamp a Border's CornerRadius to its size: a radius larger than half the
    // height does not give a capsule, it gives a lopsided blob (measured: radius 22 on a
    // 30 px high border already overlaps). A capsule therefore needs radius = min(width,
    // height) / 2, which a static value cannot express for controls of varying size. This
    // behavior computes it:
    //
    //   <Border CornerRadius="4" helpers:SoftCorners.GlassMax="{DynamicResource GlassCapsuleRadius}">
    //
    // GlassMax is a token that is 0 in Solid (the behavior is then inactive and the Border keeps
    // the CornerRadius written in the XAML, exactly as before) and an upper bound in Glass: the
    // Border gets min(GlassMax, min(width, height) / 2). A huge bound (GlassCapsuleRadius) yields
    // a capsule at any size; a finite one (GlassFieldRadius) yields soft rounded corners that
    // stop growing on big boxes. Switching the material re-evaluates it live (the token is a
    // DynamicResource).
    //
    // Use it on Borders inside control templates or styles. If the CornerRadius is set locally
    // on the element itself, the local value is remembered and restored when GlassMax goes back
    // to 0.
    public static class SoftCorners
    {
        public static readonly DependencyProperty GlassMaxProperty =
            DependencyProperty.RegisterAttached("GlassMax", typeof(double), typeof(SoftCorners),
                new PropertyMetadata(0.0, OnGlassMaxChanged));

        // The element's own local CornerRadius (set in XAML, possibly AFTER this attached property
        // was applied - attribute order), and the radius this behavior last wrote.
        private static readonly DependencyProperty OriginalLocalProperty =
            DependencyProperty.RegisterAttached("OriginalLocal", typeof(object), typeof(SoftCorners));
        private static readonly DependencyProperty LastAppliedProperty =
            DependencyProperty.RegisterAttached("LastApplied", typeof(object), typeof(SoftCorners));

        public static double GetGlassMax(DependencyObject d) => (double)d.GetValue(GlassMaxProperty);
        public static void SetGlassMax(DependencyObject d, double value) => d.SetValue(GlassMaxProperty, value);

        private static void OnGlassMaxChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not Border border) return;

            double max = (double)e.NewValue;
            border.SizeChanged -= OnSizeChanged;
            if (max > 0)
            {
                border.SizeChanged += OnSizeChanged;
                Apply(border);
            }
            else
            {
                Restore(border);
            }
        }

        private static void OnSizeChanged(object sender, SizeChangedEventArgs e) => Apply((Border)sender);

        private static void Apply(Border border)
        {
            double max = GetGlassMax(border);
            if (max <= 0) return;

            double limit = Math.Min(border.ActualWidth, border.ActualHeight) / 2;
            if (limit <= 0) return;      // not laid out yet; SizeChanged follows

            // A local radius that is not ours was set by the XAML: remember it for Restore.
            object local = border.ReadLocalValue(Border.CornerRadiusProperty);
            if (local is CornerRadius lc && !(border.GetValue(LastAppliedProperty) is CornerRadius la && la == lc))
            {
                border.SetValue(OriginalLocalProperty, lc);
            }

            var radius = new CornerRadius(Math.Min(max, limit));
            border.SetValue(LastAppliedProperty, radius);
            if (border.CornerRadius != radius) border.CornerRadius = radius;
        }

        private static void Restore(Border border)
        {
            if (border.GetValue(LastAppliedProperty) == null) return;      // never applied

            border.ClearValue(LastAppliedProperty);
            if (border.GetValue(OriginalLocalProperty) is CornerRadius original)
            {
                border.ClearValue(OriginalLocalProperty);
                border.CornerRadius = original;
            }
            else
            {
                border.ClearValue(Border.CornerRadiusProperty);      // the template/style value shows again
            }
        }
    }
}
