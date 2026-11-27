using System.Windows;
using System.Windows.Controls;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Views;

namespace ArbeitszeitBericht.Tests;

/// <summary>
/// The Hauptübersicht in "Kalender" mode (CalendarHomeView): the calendar fills the tab, the evaluation of what was
/// picked is in a drawer. No window is shown; the view is laid out in memory.
/// </summary>
public class CalendarHomeViewTests
{
    private static void Sta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() => { try { action(); } catch (Exception ex) { error = ex; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        if (!thread.Join(TimeSpan.FromSeconds(60))) Assert.Fail("The view did not settle (an endless layout loop).");
        if (error != null) throw error;
    }

    private static CalendarHomeView Create(double width = 1400, double height = 800)
    {
        if (Application.Current == null) { var app = new App(); app.InitializeComponent(); }
        var view = new CalendarHomeView();
        Layout(view, width, height);
        return view;
    }

    private static void Layout(FrameworkElement view, double width, double height)
    {
        view.Measure(new Size(width, height));
        view.Arrange(new Rect(0, 0, width, height));
        view.UpdateLayout();
    }

    private static T Find<T>(FrameworkElement view, string name) where T : class => (T)view.FindName(name);

    private static PeriodSummary SummaryOf(params SummaryObject[] days) => new()
    {
        WorkedDays = days.Length,
        TotalActualDuration = TimeSpan.FromHours(8 * days.Length),
        DailySummaries = days.ToList(),
        ProjectSummaries = [new SummaryObject("Alpha", TimeSpan.FromHours(6 * days.Length)), new SummaryObject("Beta", TimeSpan.FromHours(2 * days.Length))]
    };

    private static List<TimeEntryItem> OneDay() =>
    [
        new TimeEntryItem { Time = "08:00", Project = "Alpha" },
        new TimeEntryItem { Time = "12:00", Project = "Pause" },
        new TimeEntryItem { Time = "12:30", Project = "Beta" },
        new TimeEntryItem { Time = "17:00", Project = "Feierabend" }
    ];

    [Fact]
    public void TheDrawerIsClosed_UntilThereIsAPick()
    {
        Sta(() =>
        {
            var view = Create();
            Assert.False(view.IsDrawerOpen);
            Assert.Equal(Visibility.Collapsed, Find<Border>(view, "DrawerCard").Visibility);
            Assert.Equal(30, Find<ColumnDefinition>(view, "ColDrawer").Width.Value);   // closed: just the lash

            view.OpenDrawer();
            Assert.True(view.IsDrawerOpen);
            Assert.Equal(Visibility.Visible, Find<Border>(view, "DrawerCard").Visibility);
            Assert.True(Find<ColumnDefinition>(view, "ColDrawer").Width.Value >= 30 + 420);   // lash + drawer

            view.CloseDrawer(animate: false);
            Assert.False(view.IsDrawerOpen);
            Assert.Equal(30, Find<ColumnDefinition>(view, "ColDrawer").Width.Value);
        });
    }

    [Fact]
    public void APick_OpensTheDrawerInAWideViewButNotInANarrowOne()
    {
        Sta(() =>
        {
            var wide = Create(1400, 800);
            wide.OpenDrawerForPick();
            Assert.True(wide.IsDrawerOpen);

            var narrow = Create(700, 800);
            narrow.OpenDrawerForPick();
            Assert.False(narrow.IsDrawerOpen);   // it would cover the calendar being picked in

            narrow.OpenDrawer();                 // the lash still opens it
            Assert.True(narrow.IsDrawerOpen);
        });
    }

    [Fact]
    public void TheDrawerTabHeadersStretchOverTheFullWidth()
    {
        Sta(() =>
        {
            var view = Create(1400, 800);
            view.OpenDrawer();
            Layout(view, 1400, 800);

            var tabs = Find<TabControl>(view, "DrawerTabs");
            double sum = new[] { "TabAnalysis", "TabLists", "TabEntries" }.Sum(n => Find<TabItem>(view, n).ActualWidth);
            Assert.True(tabs.ActualWidth > 300, $"tab control width {tabs.ActualWidth}");
            Assert.True(sum > tabs.ActualWidth - 30, $"the headers ({sum}) fill the tab control ({tabs.ActualWidth})");
        });
    }

    [Fact]
    public void TheDrawerSitsBesideTheCalendarInAWideViewAndOverItInANarrowOne()
    {
        Sta(() =>
        {
            var view = Create(1400, 800);
            view.OpenDrawer();
            var card = Find<Grid>(view, "DrawerHost");

            Assert.Equal(1, Grid.GetColumn(card));
            Assert.Equal(1, Grid.GetColumnSpan(card));

            Layout(view, 700, 800);
            Assert.Equal(0, Grid.GetColumn(card));
            Assert.Equal(2, Grid.GetColumnSpan(card));
            Assert.Equal(30, Find<ColumnDefinition>(view, "ColDrawer").Width.Value);   // the lash column stays

            Layout(view, 1400, 800);
            Assert.Equal(1, Grid.GetColumn(card));
        });
    }

    [Fact]
    public void ASingleDayShowsItsEntries_ARangeTheEvaluation()
    {
        Sta(() =>
        {
            var view = Create();
            var tabs = Find<TabControl>(view, "DrawerTabs");
            view.OpenDrawer();

            var day = new DateTime(2026, 11, 24);
            view.ShowSummary(SummaryOf(new SummaryObject("24.11.2026", TimeSpan.FromHours(8), date: day)), new TargetHoursConfig(), day, day, null, OneDay(), "x.db");
            Assert.Same(Find<TabItem>(view, "TabEntries"), tabs.SelectedItem);

            // 3 blocks: Alpha, Pause, Beta (Feierabend is the end of the last one).
            var rows = ((IEnumerable<DayEntryRow>)Find<ItemsControl>(view, "EntriesList").ItemsSource).ToList();
            Assert.Equal(3, rows.Count);
            Assert.Equal("Alpha", rows[0].Project);
            Assert.Equal("08:00 – 12:00", rows[0].Range);
            Assert.Equal("04:00 h", rows[0].Duration);
            Assert.True(rows[1].Opacity < 1);                 // the break is dimmed
            Assert.Equal("Beta", rows[2].Project);
            Assert.Equal("04:30 h", rows[2].Duration);

            // A range: the evaluation tab, and the entries tab asks for a single day.
            view.ShowSummary(SummaryOf(new SummaryObject("23.11.2026", TimeSpan.FromHours(8)), new SummaryObject("24.11.2026", TimeSpan.FromHours(8))),
                             new TargetHoursConfig(), new DateTime(2026, 11, 23), new DateTime(2026, 11, 29), TimeSpan.Zero, null, "x.db");
            Assert.Same(Find<TabItem>(view, "TabAnalysis"), tabs.SelectedItem);
            Assert.Empty((IEnumerable<DayEntryRow>)Find<ItemsControl>(view, "EntriesList").ItemsSource);
            Assert.Equal(Visibility.Collapsed, Find<Button>(view, "ButtonOpenEditor").Visibility);
        });
    }

    [Fact]
    public void AChosenTab_IsNotTakenAwayOnTheNextPickOfTheSameKind()
    {
        Sta(() =>
        {
            var view = Create();
            var tabs = Find<TabControl>(view, "DrawerTabs");
            view.OpenDrawer();

            DateTime from = new(2026, 11, 2), to = new(2026, 11, 6);
            view.ShowSummary(SummaryOf(new SummaryObject("a", TimeSpan.FromHours(8))), new TargetHoursConfig(), from, to, TimeSpan.Zero, null, "x.db");
            tabs.SelectedItem = Find<TabItem>(view, "TabLists");

            view.ShowSummary(SummaryOf(new SummaryObject("a", TimeSpan.FromHours(8))), new TargetHoursConfig(), from.AddDays(7), to.AddDays(7), TimeSpan.Zero, null, "x.db");
            Assert.Same(Find<TabItem>(view, "TabLists"), tabs.SelectedItem);
        });
    }

    [Fact]
    public void TheOpenEditorButton_AsksForTheSelectedDay()
    {
        Sta(() =>
        {
            var view = Create();
            DateTime? asked = null;
            view.OpenEditorRequested += (s, d) => asked = d;

            var day = new DateTime(2026, 11, 24);
            view.ShowSummary(SummaryOf(), new TargetHoursConfig(), day, day, null, new List<TimeEntryItem>(), "x.db");
            Find<Button>(view, "ButtonOpenEditor").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.Equal(day, asked);
            // No entries: the hint says so instead of an empty list.
            Assert.Equal(Visibility.Visible, Find<TextBlock>(view, "TextEntriesHint").Visibility);
        });
    }

    [Fact]
    public void WithoutADatabase_TheCardPointsToTheSettings_AndTheDrawerCloses()
    {
        Sta(() =>
        {
            var view = Create();
            view.OpenDrawer();

            view.HasDatabase = false;
            Assert.False(view.IsDrawerOpen);
            Assert.Equal(Visibility.Visible, Find<Border>(view, "NoDatabasePanel").Visibility);

            view.OpenDrawer();                              // refused: nothing to evaluate
            Assert.False(view.IsDrawerOpen);

            view.HasDatabase = true;
            Assert.Equal(Visibility.Collapsed, Find<Border>(view, "NoDatabasePanel").Visibility);
        });
    }

    [Fact]
    public void EverySizeOfTheView_SettlesWithTheDrawerOpenAndClosed()
    {
        Sta(() =>
        {
            var view = Create();
            foreach (bool open in new[] { false, true })
            {
                if (open) view.OpenDrawer(); else view.CloseDrawer();
                for (double width = 600; width <= 1900; width += 25)
                {
                    foreach (double height in new[] { 420.0, 560.0, 800.0, 1100.0 })
                    {
                        Layout(view, width, height);
                    }
                }
            }
        });
    }
}
