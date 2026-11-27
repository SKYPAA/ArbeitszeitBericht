using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Views;

namespace ArbeitszeitBericht.Tests;

/// <summary>
/// The Frutiger Aero theme (FRUTIGER_AERO_THEME_PLAN.md): its colour dictionary has the same keys as every other theme,
/// its style dictionary wins over App.xaml while it is active and is removed cleanly (also when switching directly to and
/// from Windows 98), it ignores the saved material and layout (always Klassisch) but honours shadows, the views load and lay out with it,
/// the text/background pairs it defines are readable (WCAG 4.5:1), and the new tokens keep their old value in every
/// other theme. Every test switches the theme back to Light (other tests expect the default resources).
/// </summary>
public class FrutigerAeroThemeTests
{
    private static void Sta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() => { try { action(); } catch (Exception ex) { error = ex; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
    }

    private static void EnsureApp()
    {
        if (Application.Current != null) return;
        var app = new App();
        app.InitializeComponent();
    }

    private static void SetTheme(AppThemeMode mode)
    {
        // CurrentThemeMode has a private setter; App.SetThemeMode would save the user settings.
        typeof(App).GetProperty(nameof(App.CurrentThemeMode))!.SetValue(null, mode);
        App.ApplyTheme();
    }

    /// <summary>Runs the action with the Frutiger Aero theme applied and always switches back to Light.</summary>
    private static void WithAero(Action action) => Sta(() =>
    {
        EnsureApp();
        try
        {
            SetTheme(AppThemeMode.FrutigerAero);
            action();
        }
        finally
        {
            SetTheme(AppThemeMode.Light);
        }
    });

    private static ResourceDictionary Load(string file) =>
        new() { Source = new Uri($"pack://application:,,,/ArbeitszeitBericht;component/Themes/{file}") };

    // --- WCAG 2 contrast ---------------------------------------------------------------------------------------

    private static double Channel(double c)
    {
        c /= 255.0;
        return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    private static double Luminance(Color c) => 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);

    private static double Contrast(Color a, Color b)
    {
        double la = Luminance(a), lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    /// <summary>The colour of a gradient at an offset (linear between the stops, like WPF in sRGB mode).</summary>
    private static Color At(GradientBrush brush, double offset)
    {
        var stops = brush.GradientStops.OrderBy(s => s.Offset).ToList();
        if (offset <= stops[0].Offset) return stops[0].Color;
        for (int i = 1; i < stops.Count; i++)
        {
            if (offset <= stops[i].Offset)
            {
                var (a, b) = (stops[i - 1], stops[i]);
                double t = b.Offset == a.Offset ? 1 : (offset - a.Offset) / (b.Offset - a.Offset);
                return Color.FromArgb(
                    (byte)Math.Round(a.Color.A + (b.Color.A - a.Color.A) * t),
                    (byte)Math.Round(a.Color.R + (b.Color.R - a.Color.R) * t),
                    (byte)Math.Round(a.Color.G + (b.Color.G - a.Color.G) * t),
                    (byte)Math.Round(a.Color.B + (b.Color.B - a.Color.B) * t));
            }
        }
        return stops[^1].Color;
    }

    private static void AssertReadable(Color text, Color background, string what)
    {
        double ratio = Contrast(text, background);
        Assert.True(ratio >= 4.5, $"{what}: {ratio:0.00}:1 (text {text}, background {background})");
    }

    // --- tests -------------------------------------------------------------------------------------------------

    [Fact]
    public void AeroColorDictionary_HasTheSameKeysAsLight()
    {
        Sta(() =>
        {
            EnsureApp();
            var light = Load("Light.xaml").Keys.OfType<string>().ToHashSet();
            var aero = Load("FrutigerAero.xaml").Keys.OfType<string>().ToHashSet();
            Assert.Empty(light.Except(aero));
            Assert.Empty(aero.Except(light));
        });
    }

    [Fact]
    public void AeroStyles_WinOverAppXaml_IgnoreMaterialAndLayout_HonourShadows() => WithAero(() =>
    {
        var app = Application.Current;
        Assert.True(App.IsAeroTheme);
        Assert.False(App.IsRetroTheme);
        Assert.False(App.IsGlassActive);
        Assert.Equal(AppLayoutMode.Classic, App.EffectiveLayoutMode);   // Windows 7 apps only docked
        Assert.False((bool)app.FindResource("MaterialLayoutChoiceEnabled"));   // Settings > Material & Layout is locked
        Assert.Equal(App.ShadowLevel > 0, PerformanceState.Instance.ShowShadows);
        Assert.True(AeroChrome.IsActive);
        Assert.False(RetroChrome.IsActive);

        // The implicit Button and the named PrimaryButton are the Aero ones (their templates have the gloss parts).
        foreach (var (key, part) in new (object, string)[] { (typeof(Button), "highlight"), ("SecondaryButtonStyle", "highlight"), ("PrimaryButton", "gloss") })
        {
            var style = (Style)app.FindResource(key);
            var template = (ControlTemplate)style.Setters.OfType<Setter>().Concat(style.BasedOn?.Setters.OfType<Setter>() ?? Enumerable.Empty<Setter>())
                .First(s => s.Property == Control.TemplateProperty).Value;
            var button = new Button { Template = template };
            button.ApplyTemplate();
            Assert.NotNull(template.FindName(part, button));
        }

        Assert.Equal("Segoe UI", ((FontFamily)app.FindResource("AppFontFamily")).Source);
        Assert.Equal(Visibility.Visible, app.FindResource("AeroVisibility"));
        Assert.Equal(Visibility.Collapsed, app.FindResource("RetroVisibility"));
        Assert.Equal(Visibility.Visible, app.FindResource("ModernVisibility"));
        Assert.Equal(Colors.Transparent, ((SolidColorBrush)app.FindResource("ShellBackgroundBrush")).Color);
        Assert.NotNull(app.FindResource("TitleBarTextEffect"));
        // The title bar tint is the glass or the opaque variant, depending on what Windows can deliver.
        string expected = App.AeroGlassFrameInEffect ? "AeroTitleBarGlassBrush" : "AeroTitleBarSolidBrush";
        Assert.Same(app.FindResource(expected), app.FindResource("AeroTitleBarBrush"));
        Assert.Equal(1000.0, app.FindResource("BarTubeRadius"));
    });

    [Fact]
    public void SwitchingBetweenStyleThemes_SwapsDictionariesAndChromeCleanly() => Sta(() =>
    {
        EnsureApp();
        try
        {
            SetTheme(AppThemeMode.Light);
            var appDictionary = Application.Current.Resources;
            var lightButton = Application.Current.FindResource(typeof(Button));

            SetTheme(AppThemeMode.FrutigerAero);
            Assert.NotSame(appDictionary, Application.Current.Resources);
            var aeroButton = Application.Current.FindResource(typeof(Button));
            Assert.NotSame(lightButton, aeroButton);
            Assert.True(AeroChrome.IsActive);

            // Directly to Windows 98 and back: only one style dictionary and one chrome at a time.
            SetTheme(AppThemeMode.Win98);
            Assert.True(RetroChrome.IsActive);
            Assert.False(AeroChrome.IsActive);
            Assert.Equal(Visibility.Collapsed, Application.Current.FindResource("AeroVisibility"));
            Assert.Equal(Visibility.Visible, Application.Current.FindResource("RetroVisibility"));
            Assert.NotSame(aeroButton, Application.Current.FindResource(typeof(Button)));

            SetTheme(AppThemeMode.FrutigerAero);
            Assert.False(RetroChrome.IsActive);
            Assert.True(AeroChrome.IsActive);
            Assert.Equal(Visibility.Visible, Application.Current.FindResource("AeroVisibility"));
            Assert.Equal(Visibility.Collapsed, Application.Current.FindResource("RetroVisibility"));
            Assert.Equal(1, Application.Current.Resources.MergedDictionaries.Count(d => ReferenceEquals(d, appDictionary)));

            SetTheme(AppThemeMode.Light);
            Assert.Same(appDictionary, Application.Current.Resources);
            Assert.Same(lightButton, Application.Current.FindResource(typeof(Button)));
            Assert.False(AeroChrome.IsActive);
            Assert.Equal(Visibility.Collapsed, Application.Current.FindResource("AeroVisibility"));
        }
        finally
        {
            SetTheme(AppThemeMode.Light);
        }
    });

    /// <summary>The same brush, or (Windows 98 redefines its surfaces as plain colours) a solid brush of the same colour.</summary>
    private static void AssertSameLook(Brush expected, Brush actual, AppThemeMode mode)
    {
        if (ReferenceEquals(expected, actual)) return;
        var e = Assert.IsType<SolidColorBrush>(expected);
        var a = Assert.IsType<SolidColorBrush>(actual);
        Assert.True(e.Color == a.Color && e.Opacity == a.Opacity, $"{mode}: {a.Color} instead of {e.Color}");
    }

    [Fact]
    public void NewTokens_KeepTheirOldValueInOtherThemes()
    {
        Sta(() =>
        {
            EnsureApp();
            try
            {
                foreach (var mode in new[] { AppThemeMode.Light, AppThemeMode.Dark, AppThemeMode.Win98 })
                {
                    SetTheme(mode);
                    var app = Application.Current;
                    Assert.Same(app.FindResource("WindowBackgroundBrush"), app.FindResource("ShellBackgroundBrush"));
                    AssertSameLook((Brush)app.FindResource("GlassSurfaceBrush"), (Brush)app.FindResource("SidebarSurfaceBrush"), mode);
                    Assert.Equal(app.FindResource("GlassCapsuleRadius"), app.FindResource("BarTubeRadius"));
                    Assert.Equal(Visibility.Collapsed, app.FindResource("AeroVisibility"));
                    Assert.Null(app.TryFindResource("TitleBarTextEffect"));
                }
            }
            finally
            {
                SetTheme(AppThemeMode.Light);
            }
        });
    }

    [Fact]
    public void AeroColours_AreReadable()
    {
        Sta(() =>
        {
            EnsureApp();
            var colors = Load("FrutigerAero.xaml");
            var styles = Load("FrutigerAero/AeroStyles.xaml");
            Color C(string key) => (Color)colors[key];

            Color text = C("TextColor"), secondary = C("SecondaryTextColor");
            foreach (var surface in new[] { "WindowBackgroundColor", "ControlBackgroundColor", "InputBackgroundColor", "MenuBackgroundColor", "ControlHoverColor" })
            {
                AssertReadable(text, C(surface), $"text on {surface}");
            }
            foreach (var surface in new[] { "WindowBackgroundColor", "ControlBackgroundColor" })
            {
                AssertReadable(secondary, C(surface), $"secondary text on {surface}");
            }
            foreach (var accent in new[] { "PrimaryColor", "SuccessColor", "WarningColor", "ErrorColor" })
            {
                AssertReadable(C(accent), C("ControlBackgroundColor"), $"{accent} text on a card");
            }
            AssertReadable(C("PrimaryColor"), C("WindowBackgroundColor"), "accent text on the window");
            foreach (var heat in new[] { "HeatMapLowColor", "HeatMapMediumColor", "HeatMapTargetColor", "HeatMapHighColor" })
            {
                AssertReadable(text, C(heat), $"text on {heat}");
            }

            // Text on the theme's gradients, at every stop.
            foreach (var key in new[] { "AeroCommandBarBrush", "AeroStatusBarBrush", "AeroButtonBrush", "AeroButtonHoverBrush", "AeroButtonPressedBrush",
                                        "NavIndicatorBackgroundBrush", "ControlHoverBrush", "AeroHotTrackBrush", "AeroSelectedBrush", "AeroMenuHighlightBrush",
                                        "GlassSurfaceStrongBrush", "PopupBackgroundBrush", "AeroToolTipBrush", "AeroGridHeaderBrush", "AeroTitleBarSolidBrush" })
            {
                foreach (var stop in ((GradientBrush)styles[key]).GradientStops)
                {
                    AssertReadable(text, stop.Color, $"text on {key} at {stop.Offset}");
                }
            }

            // Accent text also sits on the selection and hover boxes (the day numbers of the selected editor tab).
            foreach (var key in new[] { "NavIndicatorBackgroundBrush", "ControlHoverBrush", "AeroSelectedBrush", "SidebarSurfaceBrush" })
            {
                foreach (var stop in ((GradientBrush)styles[key]).GradientStops)
                {
                    var c = stop.Color;
                    var opaque = Color.FromRgb(c.R, c.G, c.B);   // translucent sidebar: its own colour is the lightest case
                    AssertReadable(C("PrimaryColor"), opaque, $"accent text on {key} at {stop.Offset}");
                }
            }

            // White text on the blue gel where the text sits (30 % - 70 % of the height; the faint gloss above is excluded).
            foreach (var key in new[] { "SelectedPillBrush", "AeroGelBrush", "AeroGelHoverBrush", "AeroGelPressedBrush" })
            {
                foreach (double offset in new[] { 0.3, 0.45, 0.5, 0.6, 0.7 })
                {
                    AssertReadable(Colors.White, At((GradientBrush)styles[key], offset), $"white text on {key} at {offset}");
                }
            }

            // Text drawn straight onto the window canvas: every text and accent colour.
            foreach (var sky in AeroBackdrop.CanvasStops.Select(s => s.Color))
            {
                foreach (var key in new[] { "TextColor", "SecondaryTextColor", "PrimaryColor", "SuccessColor", "WarningColor", "ErrorColor" })
                {
                    AssertReadable(C(key), sky, $"{key} on the window canvas {sky}");
                }
            }
        });
    }

    [Fact]
    public void ViewsLoadAndLayOutWithTheAeroTheme() => WithAero(() =>
    {
        var views = new Func<FrameworkElement>[]
        {
            () => new StatCard { Icon = IconKind.Clock, Title = "t" },
            () => new CustomTitleBar(),
            () => new ToastNotificationControl(),
            () => new OverviewsControl(),
            () => new SettingsView(),
            () => new AbsenceView(),
            () => new AnalyticsControl(),
            () => new CustomMonthCalendar(),
            () => new TextEditorControl(),
            () => new ProjectManagementView(),
            () => new TargetHoursView(),
            () => new SqlConsoleView(() => ""),
            () => new AeroBackdrop()
        };
        foreach (var create in views)
        {
            var element = create();
            element.Measure(new Size(900, 700));
            element.Arrange(new Rect(0, 0, 900, 700));
            element.UpdateLayout();
        }
        _ = new MainWindow();
    });

    /// <summary>Calls OnRender into an in-memory drawing (no window, no bitmap): the Aero paths must not throw.</summary>
    private static void RenderToDrawing(FrameworkElement element, Size size)
    {
        element.Measure(size);
        element.Arrange(new Rect(size));
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            typeof(UIElement).GetMethod("OnRender", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(element, new object[] { dc });
        }
        Assert.False(visual.Drawing == null || visual.Drawing.Bounds.IsEmpty, element.GetType().Name + " drew nothing");
    }

    [Fact]
    public void IconsAndBackdrop_DrawInTheAeroTheme() => WithAero(() =>
    {
        foreach (var fill in new Brush[] { Brushes.White, new SolidColorBrush(Color.FromRgb(0x0F, 0x27, 0x40)) { Opacity = 0.5 }, new LinearGradientBrush(Colors.Red, Colors.Blue, 90) })
        {
            RenderToDrawing(new Icon { Kind = IconKind.ThemeAero, Fill = fill, Width = 18, Height = 18 }, new Size(18, 18));
        }
        RenderToDrawing(new AeroBackdrop(), new Size(800, 600));
    });

    /// <summary>
    /// The Windows 7 caption group: minimise / maximise / close are 26 / 27 / 47 DIP wide and 20 high, joined (neighbours
    /// share their 1 px edge), with no top edge, and each button draws its Windows 7 glyph instead of the modern icon.
    /// </summary>
    [Fact]
    public void CaptionButtons_FormTheWindows7Group() => WithAero(() =>
    {
        var (panel, min, max, close) = BuildCaptionGroup();
        panel.Measure(new Size(400, 40));
        panel.Arrange(new Rect(0, 0, 400, 40));
        panel.UpdateLayout();

        Assert.Equal(20, min.ActualHeight);
        Assert.Equal(26, min.ActualWidth);
        Assert.Equal(27, max.ActualWidth + max.Margin.Left);
        Assert.Equal(47, close.ActualWidth + close.Margin.Left);
        foreach (var button in new[] { min, max, close })
        {
            Assert.Equal(0, button.BorderThickness.Top);
            Assert.NotNull(AeroChrome.GetGlyph(button));
        }
        Assert.NotSame(AeroChrome.GetGlyph(min), AeroChrome.GetGlyph(max));
        Assert.NotSame(AeroChrome.GetGlyph(max), AeroChrome.GetGlyph(close));
    });

    private static (StackPanel Panel, Button Min, Button Max, Button Close) BuildCaptionGroup()
    {
        var app = Application.Current;
        Button Make(string style) => new() { Style = (Style)app.FindResource(style), Content = new Icon { Kind = IconKind.Close } };
        var min = Make("MinButtonStyle");
        var max = Make("MaxButtonStyle");
        var close = Make("CloseButtonStyle");
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Children = { min, max, close } };
        return (panel, min, max, close);
    }

    /// <summary>
    /// Not a check: with AZB_AERO_CAPTION_SHEET set to a file name, renders the caption group (normal, minimise hovered,
    /// close hovered, pressed) over the Aero title bar glass at 4x to a PNG, without opening a window.
    /// </summary>
    [Fact]
    public void RenderCaptionSheet_WhenAsked()
    {
        string? target = Environment.GetEnvironmentVariable("AZB_AERO_CAPTION_SHEET");
        if (string.IsNullOrEmpty(target)) return;
        WithAero(() =>
        {
            var app = Application.Current;
            var rows = new StackPanel { Background = (Brush)app.FindResource("AeroTitleBarSolidBrush") };
            for (int state = 0; state < 4; state++)
            {
                var (panel, min, max, close) = BuildCaptionGroup();
                panel.HorizontalAlignment = HorizontalAlignment.Right;
                panel.Margin = new Thickness(0, 0, 0, 4);
                // The template shows the hover / pressed look through the attached brushes; set them as the resting look.
                void Light(Button b, bool pressed)
                {
                    b.Background = pressed ? AeroChrome.GetPressedBrush(b) : AeroChrome.GetHoverBrush(b);
                    AeroChrome.SetGlowBrush(b, pressed ? AeroChrome.GetPressedGlowBrush(b) : AeroChrome.GetHoverGlowBrush(b));
                }
                if (state == 1) Light(min, false);
                if (state == 2) Light(close, false);
                if (state == 3) { Light(max, true); Light(close, true); }
                rows.Children.Add(new Border { Width = 180, Height = 32, Child = panel });
            }
            var size = new Size(180, 4 * 32);
            rows.Measure(size);
            rows.Arrange(new Rect(size));
            rows.UpdateLayout();
            var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(180 * 4, 128 * 4, 96 * 4, 96 * 4, PixelFormats.Pbgra32);
            bitmap.Render(rows);
            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using var stream = System.IO.File.Create(target);
            encoder.Save(stream);
        });
    }

    [Fact]
    public void ProjectColors_UseTheAeroPaletteOnlyInAero()
    {
        Sta(() =>
        {
            EnsureApp();
            Assert.Equal(ProjectColors.PaletteHex.Count, ProjectColors.AeroPaletteHex.Count);
            try
            {
                SetTheme(AppThemeMode.FrutigerAero);
                Assert.Equal((Color)ColorConverter.ConvertFromString(ProjectColors.AeroPaletteHex[0]), ProjectColors.ForIndex(0).Color);
            }
            finally
            {
                SetTheme(AppThemeMode.Light);
            }
            Assert.Equal((Color)ColorConverter.ConvertFromString(ProjectColors.PaletteHex[0]), ProjectColors.ForIndex(0).Color);
        });
    }
}
