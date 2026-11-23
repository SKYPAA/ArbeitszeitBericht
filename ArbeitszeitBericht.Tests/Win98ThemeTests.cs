using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Views;

namespace ArbeitszeitBericht.Tests;

/// <summary>
/// The Windows 98 theme (WIN98_THEME_PLAN.md): its colour dictionary has the same keys as every other theme, its
/// style dictionary wins over App.xaml while it is active, it forces Solid / Klassisch / no shadows without touching
/// the saved choices, the views load with it, and switching back restores the App.xaml dictionary.
/// Every test switches the theme back to Light (other tests expect the default resources).
/// </summary>
public class Win98ThemeTests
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

    /// <summary>Runs the action with the Win98 theme applied and always switches back to Light.</summary>
    private static void WithWin98(Action action) => Sta(() =>
    {
        EnsureApp();
        try
        {
            SetTheme(AppThemeMode.Win98);
            action();
        }
        finally
        {
            SetTheme(AppThemeMode.Light);
        }
    });

    private static HashSet<string> Keys(string file)
    {
        var dict = new ResourceDictionary { Source = new Uri($"pack://application:,,,/ArbeitszeitBericht;component/Themes/{file}") };
        return dict.Keys.OfType<string>().ToHashSet();
    }

    [Fact]
    public void Win98ColorDictionary_HasTheSameKeysAsLight()
    {
        Sta(() =>
        {
            EnsureApp();
            var light = Keys("Light.xaml");
            var win98 = Keys("Win98.xaml");
            Assert.Empty(light.Except(win98));
            Assert.Empty(win98.Except(light));
        });
    }

    [Fact]
    public void Win98Styles_WinOverAppXaml_AndForceSolidClassicNoShadows() => WithWin98(() =>
    {
        var app = Application.Current;
        Assert.True(App.IsRetroTheme);
        Assert.False(App.IsGlassActive);
        Assert.Equal(AppLayoutMode.Classic, App.EffectiveLayoutMode);
        Assert.False(PerformanceState.Instance.ShowShadows);
        Assert.False(PerformanceState.Instance.ShowShadowsFull);
        Assert.True(RetroChrome.IsActive);

        // The implicit Button style and the named PrimaryButton are the Win98 ones (a RetroBevel at the root).
        foreach (object key in new object[] { typeof(Button), "PrimaryButton", "SecondaryButtonStyle", "CaptionButtonStyle" })
        {
            var style = (Style)app.FindResource(key);
            var template = (ControlTemplate)style.Setters.OfType<Setter>().Concat(style.BasedOn?.Setters.OfType<Setter>() ?? Enumerable.Empty<Setter>())
                .First(s => s.Property == Control.TemplateProperty).Value;
            var button = new Button { Template = template };
            button.ApplyTemplate();
            Assert.IsType<RetroBevel>(VisualTreeHelper.GetChild(button, 0));
        }

        Assert.Equal("Microsoft Sans Serif, Tahoma", ((FontFamily)app.FindResource("AppFontFamily")).Source);
        Assert.Equal(Visibility.Visible, app.FindResource("RetroVisibility"));
        Assert.Equal(Visibility.Collapsed, app.FindResource("ModernVisibility"));
        Assert.Equal(Color.FromRgb(0xC0, 0xC0, 0xC0), (Color)app.FindResource("WindowBackgroundColor"));
        // Every corner token is square.
        Assert.Equal(new CornerRadius(0), app.FindResource("CardCornerRadius"));
        Assert.Equal(0.0, app.FindResource("GlassCapsuleRadius"));
    });

    [Fact]
    public void LeavingWin98_RestoresTheAppXamlDictionary() => Sta(() =>
    {
        EnsureApp();
        try
        {
            SetTheme(AppThemeMode.Light);
            var appDictionary = Application.Current.Resources;
            var lightButton = Application.Current.FindResource(typeof(Button));

            SetTheme(AppThemeMode.Win98);
            Assert.NotSame(appDictionary, Application.Current.Resources);
            Assert.NotSame(lightButton, Application.Current.FindResource(typeof(Button)));

            SetTheme(AppThemeMode.Light);
            Assert.Same(appDictionary, Application.Current.Resources);
            Assert.Same(lightButton, Application.Current.FindResource(typeof(Button)));
            Assert.False(RetroChrome.IsActive);
            Assert.Equal(Visibility.Collapsed, Application.Current.FindResource("RetroVisibility"));
            Assert.Equal(App.ShadowLevel > 0, PerformanceState.Instance.ShowShadows);
        }
        finally
        {
            SetTheme(AppThemeMode.Light);
        }
    });

    [Fact]
    public void ViewsLoadAndLayOutWithTheWin98Theme() => WithWin98(() =>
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
            () => new SqlConsoleView(() => "")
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

    [Theory]
    [InlineData(BevelKind.None, 0)]
    [InlineData(BevelKind.ThinRaised, 1)]
    [InlineData(BevelKind.ThinSunken, 1)]
    [InlineData(BevelKind.Raised, 2)]
    [InlineData(BevelKind.Sunken, 2)]
    [InlineData(BevelKind.Window, 2)]
    [InlineData(BevelKind.DefaultRaised, 3)]
    public void RetroBevel_InsetsItsChildByTheEdgeWidth(BevelKind kind, int rings)
    {
        Sta(() =>
        {
            var bevel = new RetroBevel { Kind = kind, Child = new Border { Width = 40, Height = 20 } };
            bevel.Measure(new Size(200, 200));
            // One edge line is one device pixel (a whole number of pixels per 96 DPI step).
            double scale = VisualTreeHelper.GetDpi(bevel).DpiScaleX;
            double p = Math.Max(1, Math.Round(scale)) / scale;
            Assert.Equal(40 + 2 * rings * p, bevel.DesiredSize.Width, 3);
            Assert.Equal(20 + 2 * rings * p, bevel.DesiredSize.Height, 3);

            bevel.OpenBottom = true;
            bevel.Measure(new Size(200, 200));
            Assert.Equal(20 + rings * p, bevel.DesiredSize.Height, 3);
        });
    }

    [Fact]
    public void ProjectColors_UseTheOffice97PaletteOnlyInWin98()
    {
        Sta(() =>
        {
            EnsureApp();
            Assert.Equal(ProjectColors.PaletteHex.Count, ProjectColors.RetroPaletteHex.Count);
            try
            {
                SetTheme(AppThemeMode.Win98);
                Assert.Equal((Color)ColorConverter.ConvertFromString(ProjectColors.RetroPaletteHex[0]), ProjectColors.ForIndex(0).Color);
            }
            finally
            {
                SetTheme(AppThemeMode.Light);
            }
            Assert.Equal((Color)ColorConverter.ConvertFromString(ProjectColors.PaletteHex[0]), ProjectColors.ForIndex(0).Color);
        });
    }
}
