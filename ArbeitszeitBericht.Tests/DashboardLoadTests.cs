using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Views;

namespace ArbeitszeitBericht.Tests;

/// <summary>
/// The dashboard froze for seconds on "Jahr"/"Alle": the Listen daily table built a row for every day (a Grid
/// Auto column measured it with infinite height) and the Visuell legend a heavy row for every project. These
/// pin down that a year-sized period stays cheap. No window is shown; the views are laid out by hand.
/// </summary>
public class DashboardLoadTests
{
    private const int Days = 355;
    private const int Projects = 137;
    private static readonly int DefaultShown = DistributionLimit.Default.MaxProjects;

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

    private static void Layout(FrameworkElement element, double width = 1200, double height = 800)
    {
        element.Measure(new Size(width, height));
        element.Arrange(new Rect(0, 0, width, height));
        element.UpdateLayout();
    }

    private static List<SummaryObject> ProjectRows() => Enumerable.Range(0, Projects)
        .Select(i => new SummaryObject($"Kunde {i} - Thema", TimeSpan.FromHours(200.0 / (i + 1)), tfsId: 10000 + i)).ToList();

    private static List<SummaryObject> DayRows()
    {
        var start = new DateTime(2026, 1, 1);
        return Enumerable.Range(0, Days)
            .Select(i => new SummaryObject(start.AddDays(i).ToString("dd.MM.yyyy (ddd)"), TimeSpan.FromHours(8), date: start.AddDays(i))).ToList();
    }

    private static int CountDescendants<T>(DependencyObject root) where T : DependencyObject
    {
        int n = root is T ? 1 : 0;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            n += CountDescendants<T>(VisualTreeHelper.GetChild(root, i));
        }
        return n;
    }

    // --- ProjectDistribution / DistributionLimit ---

    private static readonly TimeSpan[] Hours = new[] { 50.0, 30, 10, 5, 3, 1, 1 }.Select(TimeSpan.FromHours).ToArray(); // total 100 h

    private static (IReadOnlyList<TimeSpan> Shown, IReadOnlyList<TimeSpan> Others) SplitHours(DistributionLimit limit) =>
        ProjectDistribution.Split(Hours, h => h, limit);

    private static DistributionLimit Count(int n) => new(DistributionLimitMode.Count, n, 0, DistributionThresholdUnit.Percent);
    private static DistributionLimit Threshold(double value, DistributionThresholdUnit unit) => new(DistributionLimitMode.Threshold, 10, value, unit);

    [Fact]
    public void Defaults_AreTheTenLargest()
    {
        Assert.Equal(new DistributionLimit(DistributionLimitMode.Count, 10, 5, DistributionThresholdUnit.Percent), DistributionLimit.Default);
        // The test host gets the settings' default values: they must match.
        Assert.Equal(DistributionLimit.Default, DistributionLimit.Current);
    }

    [Fact]
    public void Count_KeepsTheLargestAndCombinesTheRest()
    {
        var items = Enumerable.Range(0, Projects).Reverse().Select(i => TimeSpan.FromHours(i + 1)).ToList();
        var (shown, others) = ProjectDistribution.Split(items, h => h, Count(10));
        Assert.Equal(items.Take(10), shown);
        Assert.Equal(items.Skip(10), others);
    }

    [Fact]
    public void Count_AtLeastAllProjects_ShowsEverything()
    {
        var (shown, others) = SplitHours(Count(Hours.Length));
        Assert.Equal(Hours, shown);
        Assert.Empty(others);
    }

    [Fact]
    public void Count_OneLeftOver_IsShownInsteadOfAWeitereOfOne()
    {
        var (shown, others) = SplitHours(Count(Hours.Length - 1));
        Assert.Equal(Hours.Length, shown.Count);
        Assert.Empty(others);
    }

    [Fact]
    public void ThresholdPercent_ShowsEveryProjectAtOrAboveIt()
    {
        var (shown, others) = SplitHours(Threshold(5, DistributionThresholdUnit.Percent)); // 5 % of 100 h = 5 h
        Assert.Equal(Hours.Take(4), shown);
        Assert.Equal(Hours.Skip(4), others);
    }

    [Fact]
    public void ThresholdHours_ShowsEveryProjectAtOrAboveIt()
    {
        var (shown, others) = SplitHours(Threshold(10, DistributionThresholdUnit.Hours));
        Assert.Equal(Hours.Take(3), shown);
        Assert.Equal(Hours.Skip(3), others);
    }

    [Fact]
    public void ThresholdAboveEveryProject_StillShowsTheLargest()
    {
        var (shown, others) = SplitHours(Threshold(500, DistributionThresholdUnit.Hours));
        Assert.Equal(Hours.Take(1), shown);
        Assert.Equal(Hours.Length - 1, others.Count);
    }

    [Fact]
    public void ThresholdZero_ShowsEverything()
    {
        var (shown, others) = SplitHours(Threshold(0, DistributionThresholdUnit.Percent));
        Assert.Equal(Hours.Length, shown.Count);
        Assert.Empty(others);
    }

    [Fact]
    public void EmptyList_IsEmpty()
    {
        var (shown, others) = ProjectDistribution.Split(Array.Empty<TimeSpan>(), h => h, DistributionLimit.Default);
        Assert.Empty(shown);
        Assert.Empty(others);
    }

    [Theory]
    [InlineData("Threshold", 3, 2.5, "Hours", DistributionLimitMode.Threshold, 3, 2.5, DistributionThresholdUnit.Hours)]
    [InlineData("threshold", 0, -1.0, "percent", DistributionLimitMode.Threshold, 1, 5.0, DistributionThresholdUnit.Percent)]
    [InlineData("Unsinn", 999, double.NaN, "", DistributionLimitMode.Count, 200, 5.0, DistributionThresholdUnit.Percent)]
    [InlineData(null, 10, 5.0, null, DistributionLimitMode.Count, 10, 5.0, DistributionThresholdUnit.Percent)]
    public void FromSettings_ParsesAndClamps(string? mode, int max, double threshold, string? unit,
        DistributionLimitMode expMode, int expMax, double expThreshold, DistributionThresholdUnit expUnit)
    {
        Assert.Equal(new DistributionLimit(expMode, expMax, expThreshold, expUnit), DistributionLimit.FromSettings(mode, max, threshold, unit));
    }

    [Fact]
    public void RestLabel_IsGerman() => Assert.Equal("Weitere 126 Projekte", ProjectDistribution.RestLabel(126));

    // --- Listen ---

    [Fact]
    public void Listen_YearOfDays_OnlyBuildsTheVisibleRows() => Sta(() =>
    {
        EnsureApp();
        var view = new OverviewsControl();
        view.BindDailySummaries(DayRows());
        view.BindProjectSummaries(ProjectRows());
        Layout(view);

        var daily = (DataGrid)view.FindName("DataGridDaily");
        var projects = (DataGrid)view.FindName("DataGridProject");
        // 800 px hold a few dozen rows; building all 355 / 137 is what froze the dashboard.
        Assert.InRange(CountDescendants<DataGridRow>(daily), 1, 60);
        Assert.InRange(CountDescendants<DataGridRow>(projects), 1, 60);

        // Still only as wide as its content, the project table takes the rest.
        Assert.InRange(daily.ActualWidth, 1, 450);
        Assert.True(projects.ActualWidth > 600, $"project table {projects.ActualWidth} px");
    });

    [Fact]
    public void Listen_SingleDay_ProjectTableTakesTheFullWidth() => Sta(() =>
    {
        EnsureApp();
        var view = new OverviewsControl { IsDailySummaryVisible = false };
        view.BindProjectSummaries(ProjectRows());
        Layout(view);

        var projects = (DataGrid)view.FindName("DataGridProject");
        Assert.True(projects.ActualWidth > 1150, $"project table {projects.ActualWidth} px");
    });

    // --- Visuell ---

    private static void Render(AnalyticsControl view, List<SummaryObject> projects, List<SummaryObject> days)
    {
        // RenderData only remembers the data while the control is not on screen (it never is in a test).
        var renderNow = typeof(AnalyticsControl).GetMethod("RenderDataNow", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new MissingMethodException(nameof(AnalyticsControl), "RenderDataNow");
        renderNow.Invoke(view, [projects, days, new TargetHoursConfig(), days[0].Date!.Value, days[^1].Date!.Value, null, null]);
    }

    [Fact]
    public void Visuell_ManyProjects_LegendAndBarShowTopPlusWeitere() => Sta(() =>
    {
        EnsureApp();
        var view = new AnalyticsControl();
        Render(view, ProjectRows(), DayRows());
        Layout(view);

        var legend = (ItemsControl)view.FindName("ItemsProjectLegend");
        var bar = (Grid)view.FindName("GridDistributionBar");
        var toggle = (Button)view.FindName("ButtonLegendToggle");

        Assert.Equal(DefaultShown + 1, legend.Items.Count);
        Assert.Equal(DefaultShown + 1, bar.ColumnDefinitions.Count);
        var other = Assert.IsType<ProjectLegendItem>(legend.Items[^1]);
        Assert.True(other.IsOther);
        Assert.Equal(ProjectDistribution.RestLabel(Projects - (DefaultShown)), other.ProjectName);
        Assert.Equal(Visibility.Visible, toggle.Visibility);

        // Expanding lists every project (the bar keeps its combined segment), collapsing goes back.
        toggle.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.Equal(Projects, legend.Items.Count);
        Assert.DoesNotContain(legend.Items.Cast<ProjectLegendItem>(), i => i.IsOther);
        Assert.Equal(DefaultShown + 1, bar.ColumnDefinitions.Count);

        toggle.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.Equal(DefaultShown + 1, legend.Items.Count);
    });

    [Fact]
    public void Visuell_FewProjects_NoWeitereAndNoToggle() => Sta(() =>
    {
        EnsureApp();
        var view = new AnalyticsControl();
        Render(view, ProjectRows().Take(5).ToList(), DayRows());
        Layout(view);

        var legend = (ItemsControl)view.FindName("ItemsProjectLegend");
        Assert.Equal(5, legend.Items.Count);
        Assert.DoesNotContain(legend.Items.Cast<ProjectLegendItem>(), i => i.IsOther);
        Assert.Equal(Visibility.Collapsed, ((Button)view.FindName("ButtonLegendToggle")).Visibility);
    });
}
