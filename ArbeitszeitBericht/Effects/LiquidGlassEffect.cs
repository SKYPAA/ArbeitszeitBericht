using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace ArbeitszeitBericht.Effects
{
    // WPF wrapper for Effects/LiquidGlass.fx (see there for what it does). The parameters map to
    // the shader's constant registers c0..c6 in the order they are declared below. Size and
    // CornerRadius have to follow the element the effect sits on (Views/LiveBlurLayer does that).
    public sealed class LiquidGlassEffect : ShaderEffect
    {
        private static readonly PixelShader Shader = new PixelShader
        {
            UriSource = new Uri("pack://application:,,,/Effects/LiquidGlass.ps")
        };

        // ps_3_0 needs the GPU: without it (software rendering, e.g. over Remote Desktop, or an
        // old driver) WPF cannot run the shader and the patch would simply not show. Callers
        // check this before they use the effect.
        public static bool IsSupported =>
            !SystemParameters.IsRemoteSession && RenderCapability.IsPixelShaderVersionSupported(3, 0) && (RenderCapability.Tier >> 16) >= 2;

        public static readonly DependencyProperty InputProperty =
            RegisterPixelShaderSamplerProperty(nameof(Input), typeof(LiquidGlassEffect), 0);

        public static readonly DependencyProperty SizeProperty = DependencyProperty.Register(
            nameof(Size), typeof(Point), typeof(LiquidGlassEffect), new UIPropertyMetadata(new Point(1, 1), PixelShaderConstantCallback(0)));

        public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.Register(
            nameof(CornerRadius), typeof(double), typeof(LiquidGlassEffect), new UIPropertyMetadata(0.0, PixelShaderConstantCallback(1)));

        public static readonly DependencyProperty BezelWidthProperty = DependencyProperty.Register(
            nameof(BezelWidth), typeof(double), typeof(LiquidGlassEffect), new UIPropertyMetadata(12.0, PixelShaderConstantCallback(2)));

        public static readonly DependencyProperty RefractionProperty = DependencyProperty.Register(
            nameof(Refraction), typeof(double), typeof(LiquidGlassEffect), new UIPropertyMetadata(9.0, PixelShaderConstantCallback(3)));

        public static readonly DependencyProperty ChromaProperty = DependencyProperty.Register(
            nameof(Chroma), typeof(double), typeof(LiquidGlassEffect), new UIPropertyMetadata(0.06, PixelShaderConstantCallback(4)));

        public static readonly DependencyProperty SpecularProperty = DependencyProperty.Register(
            nameof(Specular), typeof(double), typeof(LiquidGlassEffect), new UIPropertyMetadata(0.5, PixelShaderConstantCallback(5)));

        // Direction the light comes from, in radians (0 = right, pi/2 = below). Up-left by default.
        public static readonly DependencyProperty LightAngleProperty = DependencyProperty.Register(
            nameof(LightAngle), typeof(double), typeof(LiquidGlassEffect), new UIPropertyMetadata(-2.356, PixelShaderConstantCallback(6)));

        public LiquidGlassEffect()
        {
            PixelShader = Shader;
            UpdateShaderValue(InputProperty);
            UpdateShaderValue(SizeProperty);
            UpdateShaderValue(CornerRadiusProperty);
            UpdateShaderValue(BezelWidthProperty);
            UpdateShaderValue(RefractionProperty);
            UpdateShaderValue(ChromaProperty);
            UpdateShaderValue(SpecularProperty);
            UpdateShaderValue(LightAngleProperty);
        }

        public Brush Input
        {
            get => (Brush)GetValue(InputProperty);
            set => SetValue(InputProperty, value);
        }

        public Point Size
        {
            get => (Point)GetValue(SizeProperty);
            set => SetValue(SizeProperty, value);
        }

        public double CornerRadius
        {
            get => (double)GetValue(CornerRadiusProperty);
            set => SetValue(CornerRadiusProperty, value);
        }

        public double BezelWidth
        {
            get => (double)GetValue(BezelWidthProperty);
            set => SetValue(BezelWidthProperty, value);
        }

        public double Refraction
        {
            get => (double)GetValue(RefractionProperty);
            set => SetValue(RefractionProperty, value);
        }

        public double Chroma
        {
            get => (double)GetValue(ChromaProperty);
            set => SetValue(ChromaProperty, value);
        }

        public double Specular
        {
            get => (double)GetValue(SpecularProperty);
            set => SetValue(SpecularProperty, value);
        }

        public double LightAngle
        {
            get => (double)GetValue(LightAngleProperty);
            set => SetValue(LightAngleProperty, value);
        }
    }
}
