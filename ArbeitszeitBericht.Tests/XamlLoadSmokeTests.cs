using System.Windows;
using System.Windows.Controls;
using ArbeitszeitBericht.Views;

namespace ArbeitszeitBericht.Tests;

/// <summary>
/// Loads the views' XAML (no window is shown) so a typo in a template, a missing resource or an unknown
/// attribute fails here instead of when the user opens the view. The app resources come from a real
/// <see cref="App"/> instance (Light theme). Only views whose constructors do no database or window work.
/// </summary>
public class XamlLoadSmokeTests
{
    private static void Sta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() => { try { action(); } catch (Exception ex) { error = ex; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null) throw error;
    }

    private static void EnsureApp()
    {
        if (Application.Current != null) return;
        var app = new App();
        app.InitializeComponent();
    }

    private static void LoadsAndLaysOut(Func<FrameworkElement> create)
    {
        Sta(() =>
        {
            EnsureApp();
            var element = create();
            element.Measure(new Size(900, 700));
            element.Arrange(new Rect(0, 0, 900, 700));
            element.UpdateLayout();
        });
    }

    [Fact] public void StatCard() => LoadsAndLaysOut(() => new StatCard { Icon = Helpers.IconKind.Clock, Title = "t" });
    [Fact] public void CustomTitleBar() => LoadsAndLaysOut(() => new CustomTitleBar());
    [Fact] public void ToastNotification() => LoadsAndLaysOut(() => new ToastNotificationControl());
    [Fact] public void Overviews() => LoadsAndLaysOut(() => new OverviewsControl());
    [Fact] public void Settings() => LoadsAndLaysOut(() => new SettingsView());
    [Fact] public void Absence() => LoadsAndLaysOut(() => new AbsenceView());
    [Fact] public void Analytics() => LoadsAndLaysOut(() => new AnalyticsControl());
    [Fact] public void MonthCalendar() => LoadsAndLaysOut(() => new CustomMonthCalendar());
    [Fact] public void PeriodCalendar() => LoadsAndLaysOut(() => new PeriodCalendarPanel());
    [Fact] public void CalendarHome() => LoadsAndLaysOut(() => new CalendarHomeView());
    [Fact] public void TextEditor() => LoadsAndLaysOut(() => new TextEditorControl());
    [Fact] public void ProjectManagement() => LoadsAndLaysOut(() => new ProjectManagementView());
    [Fact] public void MainWindowShell() => Sta(() => { EnsureApp(); _ = new MainWindow(); });
    [Fact] public void SqlConsole() => LoadsAndLaysOut(() => new SqlConsoleView(() => ""));
    [Fact] public void TargetHours() => LoadsAndLaysOut(() => new TargetHoursView());
    [Fact] public void Plausibility() => LoadsAndLaysOut(() => new PlausibilityView());
    // The tracker window only needs its host once it is shown; the constructor just loads the XAML.
    [Fact] public void VersionPicker() => Sta(() => { EnsureApp(); _ = new VersionPickerDialog(new[] { new Services.UpdateInfo(new Version(1, 0, 0, 0), "v1.0.0.0", "https://github.com/x/y", "a.zip", "https://github.com/x/y/a.zip", 1, null, DateTime.UtcNow) }, new Version(2, 0, 0, 0)); });

    [Fact]
    public void VersionPicker_WhenInstallIsBlocked_ShowsTheReasonAndDisablesInstall() => Sta(() =>
    {
        EnsureApp();
        var releases = new[] { new Services.UpdateInfo(new Version(1, 0, 0, 0), "v1.0.0.0", "https://github.com/x/y", "a.zip", "https://github.com/x/y/a.zip", 1, null, DateTime.UtcNow) };

        var blocked = new VersionPickerDialog(releases, new Version(2, 0, 0, 0), "Die App läuft aus einem Build-Ordner (Visual Studio).");
        Assert.Equal(System.Windows.Visibility.Visible, blocked.FindName("BorderBlocked") is System.Windows.FrameworkElement b ? b.Visibility : System.Windows.Visibility.Collapsed);
        Assert.False(((System.Windows.Controls.Button)blocked.FindName("ButtonInstall")).IsEnabled);
        Assert.Contains("Build-Ordner", ((System.Windows.Controls.TextBlock)blocked.FindName("TextBlocked")).Text);

        var normal = new VersionPickerDialog(releases, new Version(2, 0, 0, 0));
        Assert.Equal(System.Windows.Visibility.Collapsed, ((System.Windows.FrameworkElement)normal.FindName("BorderBlocked")).Visibility);
        Assert.True(((System.Windows.Controls.Button)normal.FindName("ButtonInstall")).IsEnabled);
    });
    [Fact] public void EdgeTracker() => Sta(() => { EnsureApp(); _ = new EdgeTrackerWindow(new NoEdgeTrackerHost()); });
}
