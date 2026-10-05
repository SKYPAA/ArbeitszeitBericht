using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ArbeitszeitBericht.Helpers
{
    // Press feedback for glass controls: a quick scale change and a springy release - by default
    // a squish to 95 % for buttons, or (Scale > 1) a grow for things you hold, like a slider thumb.
    //
    // It lives in code instead of a Storyboard in each template because it must not exist at
    // all in Solid: a RenderTransform on the element - even an identity one - makes WPF place the
    // text with sub-pixel positioning, and Solid has to stay pixel-identical. The behavior only
    // creates the transform while Enabled is true (PerformanceState.UseGlassPress: Liquid Glass
    // with animations on), and removes it again when it turns false.
    //
    // In a button template, on the root Border:
    //   helpers:GlassPress.Enabled="{Binding Source={x:Static helpers:PerformanceState.Instance}, Path=UseGlassPress}"
    //   helpers:GlassPress.Pressed="{Binding IsPressed, RelativeSource={RelativeSource TemplatedParent}}"
    // Both are bindings, so nothing subscribes to events and nothing can leak.
    public static class GlassPress
    {
        private const double DefaultPressedScale = 0.95;

        public static readonly DependencyProperty EnabledProperty =
            DependencyProperty.RegisterAttached("Enabled", typeof(bool), typeof(GlassPress),
                new PropertyMetadata(false, OnEnabledChanged));

        public static readonly DependencyProperty PressedProperty =
            DependencyProperty.RegisterAttached("Pressed", typeof(bool), typeof(GlassPress),
                new PropertyMetadata(false, OnPressedChanged));

        // The scale while pressed (0.95 squish by default; e.g. 1.25 makes a held slider thumb grow).
        public static readonly DependencyProperty ScaleProperty =
            DependencyProperty.RegisterAttached("Scale", typeof(double), typeof(GlassPress),
                new PropertyMetadata(DefaultPressedScale));

        public static double GetScale(DependencyObject d) => (double)d.GetValue(ScaleProperty);
        public static void SetScale(DependencyObject d, double value) => d.SetValue(ScaleProperty, value);

        public static bool GetEnabled(DependencyObject d) => (bool)d.GetValue(EnabledProperty);
        public static void SetEnabled(DependencyObject d, bool value) => d.SetValue(EnabledProperty, value);
        public static bool GetPressed(DependencyObject d) => (bool)d.GetValue(PressedProperty);
        public static void SetPressed(DependencyObject d, bool value) => d.SetValue(PressedProperty, value);

        private static void OnEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not UIElement element) return;

            if ((bool)e.NewValue)
            {
                element.RenderTransformOrigin = new Point(0.5, 0.5);
                element.RenderTransform = new ScaleTransform(1, 1);
            }
            else
            {
                if (element.RenderTransform is ScaleTransform scale)
                {
                    scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                    scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                }
                element.ClearValue(UIElement.RenderTransformProperty);
                element.ClearValue(UIElement.RenderTransformOriginProperty);
            }
        }

        private static void OnPressedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not UIElement element || !GetEnabled(d)) return;
            if (element.RenderTransform is not ScaleTransform scale) return;

            bool pressed = (bool)e.NewValue;
            AnimationTimeline anim = pressed
                ? new DoubleAnimation(GetScale(d), TimeSpan.FromMilliseconds(90))
                  { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }
                : new DoubleAnimation(1, TimeSpan.FromMilliseconds(320))
                  { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.9 } };

            scale.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, anim.Clone());
        }
    }
}
