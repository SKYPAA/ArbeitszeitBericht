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
    //          (Dark stays grey, OLED stays black, ...) - and the explicit tokens get their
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

            AddControlTokens(dict, glass, isDark, primary,
                GetColor(app, "PrimaryHoverColor", primary),
                GetColor(app, "PrimaryForegroundColor", Colors.White),
                window, control, Math.Min(s + 0.08, 0.97),
                app?.TryFindResource("InputShadowEffect") as Effect);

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
                AddRetroDefaults(dict, app);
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
            AddRetroDefaults(dict, app);
            return dict;
        }

        /// <summary>
        /// Tokens that only the Windows 98 theme changes (Themes/Win98/Win98Styles.xaml redefines them). Here they
        /// get exactly what the elements used before the tokens existed, so every other theme looks the same.
        /// </summary>
        private static void AddRetroDefaults(ResourceDictionary dict, Application? app)
        {
            dict["TitleBarForegroundBrush"] = app?.TryFindResource("TextBrush") as Brush ?? Brushes.Black;
            // Title text while the window is not active (only Windows 98 draws it differently).
            dict["TitleBarInactiveForegroundBrush"] = dict["TitleBarForegroundBrush"];
            // Sidebar navigation pill: hover colour with an accent border (the glass hover tint in Glass).
            dict["NavIndicatorBackgroundBrush"] = dict.Contains("ControlHoverBrush")
                ? dict["ControlHoverBrush"]
                : app?.TryFindResource("ControlHoverBrush") as Brush ?? Brushes.Gray;
            dict["NavIndicatorBorderBrush"] = app?.TryFindResource("PrimaryBrush") as Brush ?? Brushes.DodgerBlue;
            dict["NavIndicatorBorderThickness"] = new Thickness(1.5);
            // Fields drawn by a view's own template (the editor's project combo box): hairline, accent on hover.
            dict["FieldBorderBrush"] = dict.Contains("BorderBrush")
                ? dict["BorderBrush"]
                : app?.TryFindResource("BorderBrush") as Brush ?? Brushes.Gray;
            dict["FieldHoverBorderBrush"] = app?.TryFindResource("PrimaryBrush") as Brush ?? Brushes.DodgerBlue;
            dict["FieldBorderThickness"] = new Thickness(1);
            dict["FieldPopupBorderBrush"] = dict["FieldBorderBrush"];
            // Equalizer slider groove (Soll-Zeiten).
            dict["SliderGrooveBorderBrush"] = dict["FieldBorderBrush"];
            dict["SliderGrooveBorderThickness"] = new Thickness(1);
            // The track around a group of pills (presets, Settings tabs, absence palette): the hairline colour.
            dict["PillTrackBorderBrush"] = dict.Contains("BorderBrush")
                ? dict["BorderBrush"]
                : app?.TryFindResource("BorderBrush") as Brush ?? Brushes.Gray;

            // Tokens the Frutiger Aero theme changes (Themes/FrutigerAero/AeroStyles.xaml), again with exactly the value the
            // elements used before. Window roots: the window colour (Aero: transparent, the frame/title glass shows and
            // Views/AeroBackdrop paints the content area). Sidebar: the island surface. Chart tubes: the glass capsule bound.
            dict["ShellBackgroundBrush"] = dict.Contains("WindowBackgroundBrush")
                ? dict["WindowBackgroundBrush"]
                : app?.TryFindResource("WindowBackgroundBrush") as Brush ?? Brushes.White;
            dict["SidebarSurfaceBrush"] = dict["GlassSurfaceBrush"];
            dict["BarTubeRadius"] = dict["GlassCapsuleRadius"];
        }

        // Tokens for the shared control styles in App.xaml (Phase 5). The rule is the same as for
        // the surface tokens: Solid maps every one of them to exactly what the control looked
        // like before, so a control template can use them unconditionally and Solid stays
        // pixel-identical.
        private static void AddControlTokens(ResourceDictionary dict, bool glass, bool isDark,
            Color primary, Color primaryHover, Color primaryForeground,
            Color window, Color control, double surfaceAlpha, Effect? themeInputShadow)
        {
            // Upper bounds for Helpers/SoftCorners.GlassMax. 0 = the behavior is off and the
            // control keeps the CornerRadius written in its template (Solid). A huge bound
            // gives a capsule at any size; the finite ones give soft corners that stop growing
            // on big boxes.
            dict["GlassCapsuleRadius"] = glass ? 1000.0 : 0.0;
            dict["GlassFieldRadius"] = glass ? 12.0 : 0.0;
            dict["GlassPopupRadius"] = glass ? 12.0 : 0.0;
            // Tall icon-over-label tiles (Abwesenheiten category palette) are not capsules, they
            // get big soft corners; their track is concentric with them (tile radius + padding).
            dict["GlassTileRadius"] = glass ? 14.0 : 0.0;
            dict["GlassTileTrackRadius"] = glass ? 17.0 : 0.0;
            // The Settings tab strip wraps onto several lines in a narrow window: a capsule would
            // swell into a huge stadium, so its track is a capsule only while it is one row high.
            dict["GlassWrapTrackRadius"] = glass ? 21.0 : 0.0;

            // Segoe UI Variable is the Windows 11 text face (optical sizes, crisper at small
            // sizes) and the closest counterpart to the system font of Apple's glass design.
            dict["AppFontFamily"] = new FontFamily(glass ? "Segoe UI Variable Text, Segoe UI" : "Segoe UI");

            // Save / OK / Yes button. Solid: the outlined look (12 % accent tint, accent border and
            // text). Glass: a filled accent glass capsule with light text and a lit rim.
            //
            // Shared by every "selected / on" accent element: SelectedPill* (the preset pill,
            // selected tab, checked check box / radio button), FieldBackgroundBrush (text boxes,
            // combo boxes: Solid = the card color as before, Glass = recessed, in the window
            // color), FieldFocusEffect (what a focused field glows with: Solid = its ordinary
            // shadow, so nothing changes; Glass = a soft accent glow), ScrollRailOpacity (the
            // scroll bar track is drawn in Solid and invisible in Glass) and GlassPopupPadding
            // (inset of popup content, so item highlights stay inside the rounded corners).
            if (!glass)
            {
                dict["FieldBackgroundBrush"] = Frozen(control);
                dict["ButtonFaceBrush"] = Frozen(control);
                dict["ToolbarFaceBrush"] = Frozen(window);       // the dashboard toolbar buttons sit in the window color
                dict["CalendarNavFaceBrush"] = Frozen(Colors.Transparent);
                dict["GlassRimThickness"] = new Thickness(0);
                dict["CalendarPadding"] = new Thickness(4);
                dict["GlassCircleCells"] = false;
                Color secondaryText = GetColor(Application.Current, "SecondaryTextColor", Colors.Gray);
                dict["ScrollThumbBrush"] = Frozen(secondaryText);          // drawn at 40 % opacity, as before
                dict["ScrollThumbOpacity"] = 0.4;
                dict["ScrollThumbHoverBrush"] = Frozen(primary);
                dict["ScrollThumbHoverOpacity"] = 0.9;
                dict["ScrollThumbDragBrush"] = Frozen(primaryHover);
                dict["GridHeaderBrush"] = Frozen(control);
                dict["SelectedPillBrush"] = Frozen(primary);
                dict["SelectedPillRimBrush"] = Frozen(primary);      // only visible where a border exists (check box / radio button): Solid keeps the accent border
                dict["SelectedPillRimThickness"] = new Thickness(0);
                dict["FieldFocusEffect"] = themeInputShadow;
                dict["ScrollRailOpacity"] = 0.45;
                dict["GlassPopupPadding"] = new Thickness(0);

                dict["PrimaryButtonTintBrush"] = Frozen(new SolidColorBrush(primary) { Opacity = 0.12 });
                dict["PrimaryButtonTintHoverBrush"] = Frozen(new SolidColorBrush(primary) { Opacity = 0.22 });
                dict["PrimaryButtonForegroundBrush"] = Frozen(primary);
                dict["PrimaryButtonHoverForegroundBrush"] = Frozen(primaryHover);
                dict["PrimaryButtonBorderBrush"] = Frozen(primary);
                dict["PrimaryButtonHoverBorderBrush"] = Frozen(primaryHover);

                // Chart bars (Views/AnalyticsControl): nothing is drawn over the plain colored bar.
                dict["BarBodyMaskVerticalBrush"] = null;
                dict["BarBodyMaskHorizontalBrush"] = null;
                dict["BarGlowOpacity"] = 0.0;
                dict["BarGlowEffect"] = null;
                dict["BarGlowSmallEffect"] = null;
                dict["BarGlossVerticalBrush"] = Frozen(Colors.Transparent);
                dict["BarGlossHorizontalBrush"] = Frozen(Colors.Transparent);
                dict["BarRimBrush"] = Frozen(Colors.Transparent);
                dict["BarRimThickness"] = new Thickness(0);
                dict["BarSeparatorBrush"] = Frozen(Colors.Transparent);
                return;
            }

            dict["FieldBackgroundBrush"] = Frozen(WithAlpha(window, surfaceAlpha));
            // DataGrid column header: the grid already has the card tint behind it, so a second
            // full tint on the header would stack to an opaque strip. A faint shade is enough.
            dict["GridHeaderBrush"] = Frozen(WithAlpha(isDark ? Colors.White : Colors.Black, 0.05));
            // Button face: the card tint with a glossy upper half (the top-lit look of the
            // surface tokens, a little stronger), flat again below the middle.
            Color faceTop = isDark ? Lerp(control, Colors.White, 0.22) : Colors.White;
            Color faceMid = isDark ? Lerp(control, Colors.White, 0.07) : Lerp(control, Colors.White, 0.5);
            dict["ButtonFaceBrush"] = Frozen(new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(WithAlpha(faceTop, Math.Min(surfaceAlpha + 0.08, 0.98)), 0),
                    new GradientStop(WithAlpha(faceMid, surfaceAlpha), 0.5),
                    new GradientStop(WithAlpha(control, surfaceAlpha), 1)
                },
                new Point(0, 0), new Point(0, 1)));
            // Same glossy face for the dashboard toolbar buttons (Solid: window color) and for the
            // calendar's round navigation buttons (Solid: invisible until hovered); GlassRimThickness
            // is the width of the rim those draw in Glass.
            dict["ToolbarFaceBrush"] = dict["ButtonFaceBrush"];
            dict["CalendarNavFaceBrush"] = dict["ButtonFaceBrush"];
            dict["GlassRimThickness"] = new Thickness(1);
            dict["CalendarPadding"] = new Thickness(10);      // roomier calendar popup
            dict["GlassCircleCells"] = true;                  // calendar day cells: perfect circles, not ovals
            // Scroll bar thumb: a translucent glass capsule with a lit rim, accent glass while hovered or dragged.
            dict["ScrollThumbBrush"] = Frozen(isDark
                ? Vertical(Color.FromArgb(0x8C, 0xFF, 0xFF, 0xFF), Color.FromArgb(0x4D, 0xFF, 0xFF, 0xFF))
                : Vertical(Color.FromArgb(0x80, 0x00, 0x00, 0x00), Color.FromArgb(0x4D, 0x00, 0x00, 0x00)));
            dict["ScrollThumbOpacity"] = 1.0;
            dict["ScrollThumbHoverOpacity"] = 1.0;
            dict["SelectedPillBrush"] = Frozen(Vertical(
                WithAlpha(Lerp(primary, Colors.White, 0.18), 0.96), WithAlpha(primary, 0.92)));
            dict["SelectedPillRimBrush"] = Frozen(Diagonal(
                Color.FromArgb(0xB4, 0xFF, 0xFF, 0xFF),
                WithAlpha(primary, 0.85),
                WithAlpha(Lerp(primary, Colors.Black, 0.25), 0.95)));
            dict["SelectedPillRimThickness"] = new Thickness(1);
            dict["ScrollThumbHoverBrush"] = dict["SelectedPillBrush"];      // the accent glass of a selected pill
            dict["ScrollThumbDragBrush"] = dict["SelectedPillBrush"];
            dict["FieldFocusEffect"] = new DropShadowEffect
            {
                Color = primary,
                BlurRadius = 14,
                ShadowDepth = 0,
                Opacity = 0.55,
                RenderingBias = RenderingBias.Performance
            };
            ((Freezable)dict["FieldFocusEffect"]!).Freeze();
            dict["ScrollRailOpacity"] = 0.0;
            dict["GlassPopupPadding"] = new Thickness(4);

            dict["PrimaryButtonTintBrush"] = Frozen(Vertical(
                WithAlpha(Lerp(primary, Colors.White, 0.20), 0.97), WithAlpha(primary, 0.93)));
            dict["PrimaryButtonTintHoverBrush"] = Frozen(Vertical(
                WithAlpha(Lerp(primaryHover, Colors.White, 0.28), 1.0), WithAlpha(primaryHover, 0.96)));
            dict["PrimaryButtonForegroundBrush"] = Frozen(primaryForeground);
            dict["PrimaryButtonHoverForegroundBrush"] = Frozen(primaryForeground);
            Brush accentRim = Diagonal(
                Color.FromArgb(0xB4, 0xFF, 0xFF, 0xFF),
                WithAlpha(primary, 0.85),
                WithAlpha(Lerp(primary, Colors.Black, 0.25), 0.95));
            dict["PrimaryButtonBorderBrush"] = Frozen(accentRim);
            dict["PrimaryButtonHoverBorderBrush"] = Frozen(accentRim);

            // Chart bars: Apple-style liquid glass - a clear, tinted body (the bar keeps its own
            // color, a code-built or data-bound brush, but lets the card show through) that is lit
            // only along its EDGES: a faint milky veil, soft light hugging the two long edges and
            // nothing in between (no gradient across the body - that is the Windows 7 gel look), plus
            // a thin specular rim that is brightest at the top-left and bottom-right. The glass is
            // laid over the body (the stacked bar); the light runs ACROSS a bar's short side, so
            // a horizontal bar gets the vertical variant and a column the horizontal one.
            dict["BarBodyMaskVerticalBrush"] = Frozen(BarBodyMask(isDark, new Point(0, 0), new Point(0, 1)));
            dict["BarBodyMaskHorizontalBrush"] = Frozen(BarBodyMask(isDark, new Point(0, 0), new Point(1, 0)));
            dict["BarGlossVerticalBrush"] = Frozen(BarGloss(isDark, new Point(0, 0), new Point(0, 1)));
            dict["BarGlossHorizontalBrush"] = Frozen(BarGloss(isDark, new Point(0, 0), new Point(1, 0)));
            // On a dark card the rim is light all round; on a light card white alone would vanish, so
            // between the two lit corners it turns into a faint dark outline that keeps the edge crisp.
            Color rimMid = isDark ? Color.FromArgb(0x38, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x30, 0x00, 0x00, 0x00);
            dict["BarRimBrush"] = Frozen(new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromArgb(0xF2, 0xFF, 0xFF, 0xFF), 0),
                    new GradientStop(rimMid, 0.3),
                    new GradientStop(rimMid, 0.7),
                    new GradientStop(Color.FromArgb(0xB4, 0xFF, 0xFF, 0xFF), 1)
                },
                new Point(0, 0), new Point(1, 1)));
            dict["BarRimThickness"] = new Thickness(1);
            dict["BarSeparatorBrush"] = Frozen(Color.FromArgb(0x4D, 0xFF, 0xFF, 0xFF));
            // Light the glass casts: a blurred copy of the bar in its own color, a little below it
            // (a soft colored glow instead of a hard shadow, as glass picks up and gives back light).
            dict["BarGlowOpacity"] = isDark ? 0.45 : 0.16;
            dict["BarGlowEffect"] = FrozenBlur(9);
            dict["BarGlowSmallEffect"] = FrozenBlur(4);
        }

        private static BlurEffect FrozenBlur(double radius)
        {
            var e = new BlurEffect { Radius = radius, KernelType = KernelType.Gaussian, RenderingBias = RenderingBias.Performance };
            e.Freeze();
            return e;
        }

        // How much of the bar's own color the body shows across its short side: full at both edges
        // (glass is thickest there and takes up the most tint), a clearer, more translucent middle.
        private static LinearGradientBrush BarBodyMask(bool isDark, Point start, Point end)
        {
            byte middle = isDark ? (byte)0xB8 : (byte)0xD0;
            return new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromArgb(0xFF, 0, 0, 0), 0),
                    new GradientStop(Color.FromArgb((byte)((0xFF + middle) / 2), 0, 0, 0), 0.2),
                    new GradientStop(Color.FromArgb(middle, 0, 0, 0), 0.5),
                    new GradientStop(Color.FromArgb((byte)((0xFF + middle) / 2), 0, 0, 0), 0.8),
                    new GradientStop(Color.FromArgb(0xFF, 0, 0, 0), 1)
                },
                start, end);
        }

        // Edge lighting across the short side: light along both edges, clear in the middle.
        private static LinearGradientBrush BarGloss(bool isDark, Point start, Point end)
        {
            byte edge = isDark ? (byte)0x5C : (byte)0x70;
            return new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromArgb(edge, 0xFF, 0xFF, 0xFF), 0),
                    new GradientStop(Color.FromArgb(0x1E, 0xFF, 0xFF, 0xFF), 0.16),
                    new GradientStop(Color.FromArgb(0x0C, 0xFF, 0xFF, 0xFF), 0.34),
                    new GradientStop(Color.FromArgb(0x0C, 0xFF, 0xFF, 0xFF), 0.66),
                    new GradientStop(Color.FromArgb(0x1A, 0xFF, 0xFF, 0xFF), 0.86),
                    new GradientStop(Color.FromArgb((byte)(edge * 0.7), 0xFF, 0xFF, 0xFF), 1)
                },
                start, end);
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
