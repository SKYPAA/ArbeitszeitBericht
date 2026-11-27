using System.Configuration;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using ArbeitszeitBericht.Views;

namespace ArbeitszeitBericht.Tests;

/// <summary>
/// The Hauptübersicht in "Kalender" mode shows the calendar view (a drawer beside the calendar in a wide window,
/// over it in a narrow one). Resizing a window across such a switch point once froze the app (a different layout then), so
/// these lay the main window out in memory (nothing is shown) at the sizes of such a resize, in every material / layout
/// combination, and fail on a hang.
/// </summary>
public class PeriodPanelLayoutTests
{
    private static void StaWithTimeout(Action action, int seconds = 40)
    {
        Exception? error = null;
        var thread = new Thread(() => { try { action(); } catch (Exception ex) { error = ex; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true; // a hung layout must not keep the test host alive
        thread.Start();
        if (!thread.Join(TimeSpan.FromSeconds(seconds)))
        {
            Assert.Fail($"The layout did not settle within {seconds} s (an endless layout loop).");
        }
        if (error != null) throw error;
    }

    private static void EnsureApp()
    {
        if (Application.Current != null) return;
        var app = new App();
        app.InitializeComponent();
    }

    // An unshown window is not laid out by Measure/Arrange on itself (its size stays 0), so its content - the root
    // Border of MainWindow.xaml, which holds the title bar and the whole shell - is laid out directly.
    private static void Layout(Window window, double width, double height)
    {
        var root = (FrameworkElement)window.Content;
        root.Measure(new Size(width, height));
        root.Arrange(new Rect(0, 0, width, height));
        root.UpdateLayout();
    }

    private static T Find<T>(Window window, string name) where T : class => (T)window.FindName(name);

    // Properties.Settings is internal: values are set in memory through the public indexer (never saved).
    private static ApplicationSettingsBase Settings()
    {
        var type = typeof(App).Assembly.GetType("ArbeitszeitBericht.Properties.Settings")!;
        return (ApplicationSettingsBase)type
            .GetProperty("Default", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!
            .GetValue(null)!;
    }

    [Theory]
    [InlineData("Solid", "Classic")]
    [InlineData("Solid", "Floating")]
    [InlineData("Glass", "Classic")]
    [InlineData("Glass", "Floating")]
    public void WideningAndNarrowingTheWindow_AcrossTheSwitchPoint_Settles(string material, string layout)
    {
        using var db = new TestDatabase();
        var settings = Settings();
        var keys = new Dictionary<string, object>
        {
            ["PeriodSelectionMode"] = "Calendar",
            ["FolderPath"] = db.DbPath,
            ["MaterialMode"] = material,
            ["LayoutMode"] = layout,
            ["GlassLevel"] = 2
        };
        var old = keys.Keys.ToDictionary(k => k, k => settings[k]);
        foreach (var (key, value) in keys) settings[key] = value;

        try
        {
            StaWithTimeout(() =>
            {
                EnsureApp();
                App.ApplyTheme();
                var window = new MainWindow();

                // The sizes of a drag over the switch point (a dashboard of 900 px is a window of about 1150 px),
                // forwards and back, at a short and a tall window.
                foreach (double height in new[] { 560.0, 900.0 })
                {
                    foreach (double width in new[] { 700.0, 900.0, 1000.0, 1100.0, 1140.0, 1150.0, 1151.0, 1160.0, 1200.0, 1400.0, 1700.0, 1400.0, 1200.0, 1160.0, 1150.0, 1140.0, 1000.0, 700.0 })
                    {
                        Layout(window, width, height);
                    }
                }

                // The layout really reached the Hauptübersicht (otherwise the loop above proved nothing): in calendar mode it
                // shows the calendar view and not the classic dashboard, and the drawer follows the width.
                var home = Find<CalendarHomeView>(window, "CalendarHome");
                var classic = Find<FrameworkElement>(window, "DashboardMainGrid");
                Layout(window, 1700, 900);
                Assert.Equal(Visibility.Visible, home.Visibility);
                Assert.Equal(Visibility.Collapsed, classic.Visibility);
                Assert.True(home.ActualWidth > 900, $"calendar view width {home.ActualWidth}");

                home.OpenDrawer();
                var card = (FrameworkElement)home.FindName("DrawerHost");
                Layout(window, 1700, 900);
                Assert.Equal(1, Grid.GetColumn(card));      // wide: beside the calendar
                Layout(window, 700, 900);
                Assert.Equal(0, Grid.GetColumn(card));      // narrow: over it
                Assert.Equal(2, Grid.GetColumnSpan(card));
            });
        }
        finally
        {
            foreach (var (key, value) in old) settings[key] = value;
            StaWithTimeout(() => { EnsureApp(); App.ApplyTheme(); });
        }
    }
}
