using System.Windows;

namespace ArbeitszeitBericht.Effects
{
    // Puts the liquid-glass lens on an element's OWN rendering (the rim bends and gets a faint colour
    // fringe, a specular highlight runs along it) while PerformanceState.UseLiquidLens is on. For
    // things that have nothing beneath them worth refracting, like the scroll bar thumb (it sits
    // beside the content, not over it); the sliding pills use Views/LiveBlurLayer's Lens gate
    // instead, which mirrors what lies under them.
    //
    //   <Border helpers:SoftCorners.GlassMax="..."
    //           effects:LensEffect.Enabled="{Binding Source={x:Static helpers:PerformanceState.Instance}, Path=UseLiquidLens}"/>
    //
    // The effect is a capsule matched to the element's size; Bezel/Refraction are upper bounds that
    // are scaled down for small elements.
    public static class LensEffect
    {
        public static readonly DependencyProperty EnabledProperty =
            DependencyProperty.RegisterAttached("Enabled", typeof(bool), typeof(LensEffect),
                new PropertyMetadata(false, OnEnabledChanged));

        public static readonly DependencyProperty BezelProperty =
            DependencyProperty.RegisterAttached("Bezel", typeof(double), typeof(LensEffect), new PropertyMetadata(4.0));

        public static readonly DependencyProperty RefractionProperty =
            DependencyProperty.RegisterAttached("Refraction", typeof(double), typeof(LensEffect), new PropertyMetadata(3.0));

        public static bool GetEnabled(DependencyObject d) => (bool)d.GetValue(EnabledProperty);
        public static void SetEnabled(DependencyObject d, bool value) => d.SetValue(EnabledProperty, value);
        public static double GetBezel(DependencyObject d) => (double)d.GetValue(BezelProperty);
        public static void SetBezel(DependencyObject d, double value) => d.SetValue(BezelProperty, value);
        public static double GetRefraction(DependencyObject d) => (double)d.GetValue(RefractionProperty);
        public static void SetRefraction(DependencyObject d, double value) => d.SetValue(RefractionProperty, value);

        private static void OnEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not FrameworkElement fe) return;

            fe.SizeChanged -= OnSizeChanged;
            if ((bool)e.NewValue && LiquidGlassEffect.IsSupported)
            {
                fe.Effect = new LiquidGlassEffect { Specular = 0.9, Chroma = 0.08 };
                fe.SizeChanged += OnSizeChanged;
                Update(fe);
            }
            else if (fe.Effect is LiquidGlassEffect)
            {
                fe.ClearValue(UIElement.EffectProperty);
            }
        }

        private static void OnSizeChanged(object sender, SizeChangedEventArgs e) => Update((FrameworkElement)sender);

        private static void Update(FrameworkElement fe)
        {
            if (fe.Effect is not LiquidGlassEffect lens || fe.ActualWidth <= 0 || fe.ActualHeight <= 0) return;

            double shortSide = Math.Min(fe.ActualWidth, fe.ActualHeight);
            lens.Size = new Point(fe.ActualWidth, fe.ActualHeight);
            lens.CornerRadius = shortSide / 2;
            lens.BezelWidth = Math.Min(GetBezel(fe), shortSide * 0.45);
            lens.Refraction = Math.Min(GetRefraction(fe), shortSide * 0.3);
        }
    }
}
