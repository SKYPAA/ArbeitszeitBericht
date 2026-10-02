using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace ArbeitszeitBericht.Helpers
{
    // Builds the resource dictionary that is merged on top of the active theme (see
    // App.ApplyTheme; later dictionaries win). It always defines the "glass tokens" so XAML can
    // use them unconditionally:
    //
    //   Solid: every token maps to today's solid brush (GlassSurfaceBrush = ControlBackgroundBrush,
    //          GlassRimBrush = BorderBrush, GlassSheenBrush = Transparent, ...).
    //   Glass: the theme's surface brushes (WindowBackgroundBrush, ControlBackgroundBrush, ...) are
    //          redefined as translucent versions of the same theme colors - so every existing
    //          DynamicResource usage turns glassy at once and the theme keeps its character
    //          (Nord stays slate, Amethyst stays purple, ...) - and the explicit tokens get their
    //          glass look (gradient surfaces, specular rim, ...).
    //
    // Token tiers (use the lowest tier that is readable for what sits on it):
    //   GlassSurfaceBrush        islands and cards: sidebar, stat cards, settings cards, footers
    //   GlassSurfaceStrongBrush  anything that covers other content: banners, loading overlays,
    //                            toasts. Nearly opaque, so content underneath never shows muddy.
    //   GlassSurfaceSubtleBrush  a card nested inside another card (recessed, light tint)
    //   PopupBackgroundBrush     popups/menus/tooltips: separate windows with no DWM backdrop,
    //                            so they must stay (nearly) opaque even in glass mode
    public static class GlassResourceBuilder
    {
        // Measured on Windows 11 build 26300 (see LIQUID_GLASS_PLAN.md, Phase 2 notes): the DWM
        // Acrylic backdrop is not the raw desktop - in dark mode a pure white window behind the
        // app comes out as about RGB(146,146,146) (black comes out as about 53), in light mode a
        // pure black window behind comes out as about RGB(134,134,134). The contrast guard
        // below assumes the worst of those two per mode.
        private const double WorstBackdropGrayDark = 146;
        private const double WorstBackdropGrayLight = 134;

        // WCAG AA for normal text. Secondary text is smaller and dimmer by design, so the hard
        // floor only guarantees the primary text; the default opacity is picked so that
        // secondary text also stays above 3:1 in the worst case.
        private const double PrimaryTextContrast = 4.5;
        private const double SafetyMargin = 0.02;

        public const double DefaultOpacity = 0.55;
        public const double MaxOpacity = 0.95;

        // Light themes get a little extra opacity at the same slider position: Acrylic in light
        // mode over a dark desktop comes out mid-grey, and a light tint over mid-grey looks
        // dingy unless it is dense enough to read as a clean, bright pane.
        private const double LightThemeBoost = 0.12;

        // Last values computed by Build, for the Settings UI ("Mindestdeckkraft ...").
        public static double MinimumOpacity { get; private set; }
        public static double EffectiveOpacity { get; private set; } = DefaultOpacity;

        // The opacity actually used for a slider value: boosted for light themes, then clamped
        // into [contrast-guard minimum, MaxOpacity]. MinimumOpacity is from the last Build (it
        // only depends on the active theme's colors).
        public static double Resolve(double requestedOpacity, bool isDark)
        {
            double requested = double.IsNaN(requestedOpacity) ? DefaultOpacity : requestedOpacity;
            return Math.Clamp(requested + ThemeBoost(isDark), MinimumOpacity, MaxOpacity);
        }

        // What Resolve adds on top of the stored value for the given theme kind. The Settings
        // slider shows the resolved ("effective") opacity, so it subtracts this again to get the
        // value to store.
        public static double ThemeBoost(bool isDark) => isDark ? 0 : LightThemeBoost;

        // floating: the layout is "Schwebend" (rounded islands) rather than "Klassisch" (docked
        // bars). The layout geometry itself lives in Themes/Layout/*.xaml; only the brushes and
        // the shadow that depend on the theme colors and the material are built here.
        public static ResourceDictionary Build(bool glass, bool isDark, double requestedOpacity, bool floating)
        {
            var app = Application.Current;
            Color window = GetColor(app, "WindowBackgroundColor", Colors.Black);
            Color control = GetColor(app, "ControlBackgroundColor", Colors.DimGray);
            Color hover = GetColor(app, "ControlHoverColor", Colors.Gray);
            Color menu = GetColor(app, "MenuBackgroundColor", control);
            Color primary = GetColor(app, "PrimaryColor", Colors.DodgerBlue);
            Color text = GetColor(app, "TextColor", isDark ? Colors.White : Colors.Black);

            double worstGray = isDark ? WorstBackdropGrayDark : WorstBackdropGrayLight;

            // Contrast guard: the lowest tint opacity at which the primary text is still
            // readable on the surface even when the window sits on the worst possible desktop
            // content. The user's opacity setting can never go below it.
            MinimumOpacity = Math.Min(MaxOpacity,
                Math.Max(MinAlpha(window, text, PrimaryTextContrast, worstGray),
                         MinAlpha(control, text, PrimaryTextContrast, worstGray)) + SafetyMargin);
            double s = Resolve(requestedOpacity, isDark);
            EffectiveOpacity = s;

            var dict = new ResourceDictionary();

            // Popups: separate top-level windows, no DWM backdrop behind them.
            dict["PopupBackgroundBrush"] = Frozen(glass ? WithAlpha(menu, 0.97) : menu);

            if (!glass)
            {
                dict["GlassSurfaceBrush"] = Frozen(control);
                dict["GlassSurfaceStrongBrush"] = Frozen(control);
                dict["GlassSurfaceSubtleBrush"] = Frozen(window);
                dict["GlassRimBrush"] = Frozen(GetColor(app, "BorderColor", Colors.Gray));
                dict["GlassSheenBrush"] = Frozen(Colors.Transparent);
                dict["GlassAccentSurfaceBrush"] = Frozen(primary);

                AddLayoutTokens(dict, floating, isDark, glass: false,
                    rim: (Brush)dict["GlassRimBrush"],
                    hairline: Frozen(GetColor(app, "BorderColor", Colors.Gray)),
                    windowBrush: Frozen(window),
                    surface: (Brush)dict["GlassSurfaceBrush"]);
                return dict;
            }

            double canvasA = s;
            double surfaceA = Math.Min(s + 0.08, 0.97);
            // Strong must hide what is underneath: at 0.92 the content below a banner still
            // ghosts through as muddy text, so it is essentially opaque.
            double strongA = Math.Clamp(s + 0.40, 0.97, 0.99);
            double subtleA = s * 0.6;

            // Redefined theme brushes (broad override, see class comment).
            dict["WindowBackgroundBrush"] = Frozen(WithAlpha(window, canvasA));
            dict["ControlBackgroundBrush"] = Frozen(WithAlpha(control, surfaceA));
            dict["ControlHoverBrush"] = Frozen(WithAlpha(hover, Math.Min(surfaceA + 0.12, 0.95)));
            dict["InputBackgroundBrush"] = Frozen(WithAlpha(window, canvasA * 0.85));
            dict["GroupBoxBackgroundBrush"] = Frozen(WithAlpha(control, surfaceA));
            dict["MenuBackgroundBrush"] = Frozen(WithAlpha(menu, 0.97));
            dict["BorderBrush"] = Frozen(isDark ? Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x26, 0x00, 0x00, 0x00));

            // Explicit glass tokens.
            // Surface: the tint with a faint lighter top edge, so a card reads as a lit pane
            // rather than a flat rectangle.
            Color surfaceTop = isDark ? Lerp(control, Colors.White, 0.12) : control;
            dict["GlassSurfaceBrush"] = Frozen(Vertical(WithAlpha(surfaceTop, Math.Min(surfaceA + 0.06, 0.98)), WithAlpha(control, surfaceA)));
            dict["GlassSurfaceStrongBrush"] = Frozen(WithAlpha(control, strongA));
            dict["GlassSurfaceSubtleBrush"] = Frozen(WithAlpha(window, subtleA));

            // Specular rim: a 1 px edge that catches the light at the top-left and fades out
            // towards the bottom-right.
            dict["GlassRimBrush"] = Frozen(isDark
                ? Diagonal(Color.FromArgb(0x4D, 0xFF, 0xFF, 0xFF), Color.FromArgb(0x1A, 0xFF, 0xFF, 0xFF), Color.FromArgb(0x0D, 0xFF, 0xFF, 0xFF))
                : Diagonal(Color.FromArgb(0xF2, 0xFF, 0xFF, 0xFF), Color.FromArgb(0x10, 0x00, 0x00, 0x00), Color.FromArgb(0x29, 0x00, 0x00, 0x00)));

            // Sheen: top highlight overlay for layers that sit above the tint (GlassPanel).
            dict["GlassSheenBrush"] = Frozen(new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(isDark ? Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x8C, 0xFF, 0xFF, 0xFF), 0),
                    new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 0.5)
                },
                new Point(0, 0), new Point(0, 1)));

            dict["GlassAccentSurfaceBrush"] = Frozen(Vertical(WithAlpha(Lerp(primary, Colors.White, 0.18), 0.92), WithAlpha(primary, 0.85)));

            // Shadows: the theme's heavy drop shadows would show through translucent surfaces
            // as dark smudges, so glass mode uses softer ones. (Same keys, so every existing
            // Effect="{DynamicResource GroupBoxShadowEffect}" picks them up.)
            dict["GroupBoxShadowEffect"] = FrozenShadow(blur: 24, depth: 4, opacity: isDark ? 0.28 : 0.14);
            dict["InputShadowEffect"] = FrozenShadow(blur: 10, depth: 2, opacity: isDark ? 0.24 : 0.10);

            AddLayoutTokens(dict, floating, isDark, glass: true,
                rim: (Brush)dict["GlassRimBrush"],
                hairline: (Brush)dict["BorderBrush"],
                windowBrush: (Brush)dict["WindowBackgroundBrush"],
                surface: (Brush)dict["GlassSurfaceBrush"]);
            return dict;
        }

        // The tokens that differ between the two layouts (see Themes/Layout/*.xaml for the
        // geometry). Klassisch: hairline separators, no shadows, the log panel in the window
        // color. Schwebend: every island gets the specular rim and a soft shadow, the log panel
        // becomes a surface like the other islands, and the splitter handle loses its bar.
        private static void AddLayoutTokens(ResourceDictionary dict, bool floating, bool isDark, bool glass,
            Brush rim, Brush hairline, Brush windowBrush, Brush surface)
        {
            dict["IslandBorderBrush"] = floating ? rim : hairline;
            dict["LogBackgroundBrush"] = floating ? surface : windowBrush;
            dict["SplitterBackgroundBrush"] = floating ? Frozen(Colors.Transparent) : hairline;

            // null (no Effect at all) in the docked layout; DynamicResource resolves a null
            // resource value to a null property value.
            dict["IslandShadowEffect"] = floating
                ? FrozenShadow(blur: 26, depth: 5, opacity: glass ? (isDark ? 0.30 : 0.15) : (isDark ? 0.40 : 0.16))
                : null;
        }

        // --- contrast math (WCAG 2 relative luminance) -------------------------------------

        private static double Channel(double c)
        {
            c /= 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        private static double Luminance(double r, double g, double b) =>
            0.2126 * Channel(r) + 0.7152 * Channel(g) + 0.0722 * Channel(b);

        private static double ContrastRatio(double l1, double l2) =>
            (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);

        // Smallest tint opacity (0..1) at which `text` has at least `minContrast` against the
        // tint composited over a neutral backdrop of the given gray level.
        private static double MinAlpha(Color tint, Color text, double minContrast, double backdropGray)
        {
            double textLum = Luminance(text.R, text.G, text.B);
            for (double a = 0; a <= 1.0001; a += 0.01)
            {
                double r = a * tint.R + (1 - a) * backdropGray;
                double g = a * tint.G + (1 - a) * backdropGray;
                double b = a * tint.B + (1 - a) * backdropGray;
                if (ContrastRatio(textLum, Luminance(r, g, b)) >= minContrast)
                {
                    return a;
                }
            }
            return 1;
        }

        // --- small brush/color helpers -----------------------------------------------------

        private static Color GetColor(Application? app, string key, Color fallback)
        {
            return app?.TryFindResource(key) is Color c ? c : fallback;
        }

        private static Color WithAlpha(Color c, double alpha)
        {
            return Color.FromArgb((byte)Math.Round(Math.Clamp(alpha, 0, 1) * 255), c.R, c.G, c.B);
        }

        private static Color Lerp(Color a, Color b, double t)
        {
            return Color.FromRgb(
                (byte)Math.Round(a.R + (b.R - a.R) * t),
                (byte)Math.Round(a.G + (b.G - a.G) * t),
                (byte)Math.Round(a.B + (b.B - a.B) * t));
        }

        private static LinearGradientBrush Vertical(Color top, Color bottom) =>
            new LinearGradientBrush(top, bottom, new Point(0, 0), new Point(0, 1));

        private static LinearGradientBrush Diagonal(Color start, Color middle, Color end) =>
            new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(start, 0),
                    new GradientStop(middle, 0.4),
                    new GradientStop(end, 1)
                },
                new Point(0, 0), new Point(1, 1));

        private static SolidColorBrush Frozen(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        private static Brush Frozen(Brush b)
        {
            b.Freeze();
            return b;
        }

        private static DropShadowEffect FrozenShadow(double blur, double depth, double opacity)
        {
            var e = new DropShadowEffect
            {
                BlurRadius = blur,
                ShadowDepth = depth,
                Direction = 270,
                Color = Colors.Black,
                Opacity = opacity,
                RenderingBias = RenderingBias.Performance
            };
            e.Freeze();
            return e;
        }
    }
}
