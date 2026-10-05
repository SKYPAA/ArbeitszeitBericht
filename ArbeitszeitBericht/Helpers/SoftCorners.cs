using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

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

        // Glass only (token false in Solid): makes a template root square - the largest centred square
        // that fits into the control it belongs to - so that a capsule radius on it is a true circle
        // instead of an oval (calendar day cells stretch to their grid cell, which is wider than tall).
        public static readonly DependencyProperty FitSquareProperty =
            DependencyProperty.RegisterAttached("FitSquare", typeof(bool), typeof(SoftCorners),
                new PropertyMetadata(false, OnFitSquareChanged));

        public static bool GetFitSquare(DependencyObject d) => (bool)d.GetValue(FitSquareProperty);
        public static void SetFitSquare(DependencyObject d, bool value) => d.SetValue(FitSquareProperty, value);

        private static void OnFitSquareChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not FrameworkElement fe) return;

            fe.Loaded -= OnFitLoaded;
            if ((bool)e.NewValue)
            {
                fe.Loaded += OnFitLoaded;
                if (fe.IsLoaded) HookFit(fe);
            }
            else
            {
                if (FitHost(fe) is FrameworkElement host) host.SizeChanged -= OnHostSizeChanged;
                fe.ClearValue(FrameworkElement.WidthProperty);
                fe.ClearValue(FrameworkElement.HeightProperty);
                fe.ClearValue(FrameworkElement.HorizontalAlignmentProperty);
                fe.ClearValue(FrameworkElement.VerticalAlignmentProperty);
            }
        }

        private static FrameworkElement? FitHost(FrameworkElement fe) =>
            fe.TemplatedParent as FrameworkElement ?? fe.Parent as FrameworkElement;

        private static void OnFitLoaded(object sender, RoutedEventArgs e) => HookFit((FrameworkElement)sender);

        private static void HookFit(FrameworkElement fe)
        {
            if (FitHost(fe) is not FrameworkElement host) return;
            host.SizeChanged -= OnHostSizeChanged;
            host.SizeChanged += OnHostSizeChanged;
            Fit(fe, host);
        }

        // The host raises SizeChanged; find the element(s) that asked to fit it via the tree below.
        private static void OnHostSizeChanged(object sender, SizeChangedEventArgs e)
        {
            var host = (FrameworkElement)sender;
            if (VisualTreeHelper.GetChildrenCount(host) > 0 && VisualTreeHelper.GetChild(host, 0) is FrameworkElement root && GetFitSquare(root))
            {
                Fit(root, host);
            }
        }

        private static void Fit(FrameworkElement fe, FrameworkElement host)
        {
            Thickness m = fe.Margin;
            double side = Math.Min(host.ActualWidth - m.Left - m.Right, host.ActualHeight - m.Top - m.Bottom);
            if (side <= 0) return;
            fe.HorizontalAlignment = HorizontalAlignment.Center;
            fe.VerticalAlignment = VerticalAlignment.Center;
            if (fe.Width != side) fe.Width = side;
            if (fe.Height != side) fe.Height = side;
        }

        // Glass only (follows GlassMax): clips the Border's child to the Border's rounded inner
        // outline. A Border does not clip its child, so a bar made of square-cornered pieces (the
        // stacked project bar) would poke out of a capsule. In Solid (GlassMax = 0) no clip is set,
        // so the child draws exactly as before.
        public static readonly DependencyProperty ClipChildProperty =
            DependencyProperty.RegisterAttached("ClipChild", typeof(bool), typeof(SoftCorners),
                new PropertyMetadata(false, (d, e) => { if (d is Border b) UpdateClip(b); }));

        public static bool GetClipChild(DependencyObject d) => (bool)d.GetValue(ClipChildProperty);
        public static void SetClipChild(DependencyObject d, bool value) => d.SetValue(ClipChildProperty, value);

        private static void UpdateClip(Border border)
        {
            if (border.Child is not FrameworkElement child) return;

            if (!GetClipChild(border) || GetGlassMax(border) <= 0)
            {
                child.ClearValue(UIElement.ClipProperty);
                return;
            }

            double w = border.ActualWidth - border.BorderThickness.Left - border.BorderThickness.Right;
            double h = border.ActualHeight - border.BorderThickness.Top - border.BorderThickness.Bottom;
            if (w <= 0 || h <= 0) return;      // not laid out yet; SizeChanged follows

            double inner = Math.Max(0, border.CornerRadius.TopLeft - Math.Max(border.BorderThickness.Left, border.BorderThickness.Top));
            var clip = new RectangleGeometry(new Rect(0, 0, w, h), inner, inner);
            clip.Freeze();
            child.Clip = clip;
        }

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
            UpdateClip(border);
        }

        private static void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            Apply((Border)sender);
            UpdateClip((Border)sender);
        }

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
