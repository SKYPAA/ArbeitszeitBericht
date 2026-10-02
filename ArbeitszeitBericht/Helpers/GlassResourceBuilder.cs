using System.Windows;
using System.Windows.Media;

namespace ArbeitszeitBericht.Helpers
{
    // Builds the resource dictionary that is merged on top of the active theme (see
    // App.ApplyTheme). In Liquid Glass mode it redefines the theme's surface brushes as
    // translucent versions of the same colors, so every existing DynamicResource usage turns
    // glassy at once while the theme keeps its character (Nord stays slate, Amethyst stays
    // purple, ...). In Solid mode it only defines the new tokens, mapped to today's solid
    // brushes, so XAML can use them unconditionally.
    //
    // Phase 1 deliberately covers only the basic surface/border brushes - the full token set
    // (strong/subtle surfaces, rim/sheen, accent glass, ...) arrives with the GlassPanel work.
    public static class GlassResourceBuilder
    {
        // Surfaces that hold text must keep enough tint to stay readable over any desktop
        // content (a bright white window behind a dark theme is the worst case).
        private const double DarkWindowAlpha = 0.55;
        private const double DarkControlAlpha = 0.65;
        private const double LightWindowAlpha = 0.62;
        private const double LightControlAlpha = 0.70;

        public static ResourceDictionary Build(bool glass, bool isDark)
        {
            var app = Application.Current;
            Color window = GetColor(app, "WindowBackgroundColor", Colors.Black);
            Color control = GetColor(app, "ControlBackgroundColor", Colors.DimGray);
            Color hover = GetColor(app, "ControlHoverColor", Colors.Gray);
            Color menu = GetColor(app, "MenuBackgroundColor", control);

            var dict = new ResourceDictionary();

            // Popups (combo boxes, context menus, tooltips, calendar drop-downs) are separate
            // top-level windows, so the DWM backdrop is not behind them: they must stay
            // (nearly) opaque even in glass mode or they'd show whatever is under them.
            dict["PopupBackgroundBrush"] = Frozen(glass ? WithAlpha(menu, 0.97) : menu);

            if (glass)
            {
                dict["WindowBackgroundBrush"] = Frozen(WithAlpha(window, isDark ? DarkWindowAlpha : LightWindowAlpha));
                dict["ControlBackgroundBrush"] = Frozen(WithAlpha(control, isDark ? DarkControlAlpha : LightControlAlpha));
                dict["ControlHoverBrush"] = Frozen(WithAlpha(hover, 0.80));
                dict["InputBackgroundBrush"] = Frozen(WithAlpha(window, isDark ? 0.45 : 0.55));
                dict["GroupBoxBackgroundBrush"] = Frozen(WithAlpha(control, isDark ? DarkControlAlpha : LightControlAlpha));
                dict["MenuBackgroundBrush"] = Frozen(WithAlpha(menu, 0.97));
                dict["BorderBrush"] = Frozen(isDark ? Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x26, 0x00, 0x00, 0x00));
            }

            return dict;
        }

        private static Color GetColor(Application? app, string key, Color fallback)
        {
            return app?.TryFindResource(key) is Color c ? c : fallback;
        }

        private static Color WithAlpha(Color c, double alpha)
        {
            return Color.FromArgb((byte)Math.Round(Math.Clamp(alpha, 0, 1) * 255), c.R, c.G, c.B);
        }

        private static SolidColorBrush Frozen(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
    }
}
