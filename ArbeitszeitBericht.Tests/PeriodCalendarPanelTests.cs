using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Views;

namespace ArbeitszeitBericht.Tests;

/// <summary>
/// The zoom levels of the dashboard's period calendar (days -> months of a year -> years of a decade) and what the
/// zooming must NOT do: select a period. No window is shown; the panel is laid out in memory.
/// </summary>
public class PeriodCalendarPanelTests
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

    private static PeriodCalendarPanel Create()
    {
        EnsureApp();
        var panel = new PeriodCalendarPanel();
        panel.Measure(new Size(420, 560));
        panel.Arrange(new Rect(0, 0, 420, 560));
        panel.UpdateLayout();
        return panel;
    }

    private static void Click(FrameworkElement panel, string buttonName)
    {
        var button = (Button)panel.FindName(buttonName);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private static string Title(FrameworkElement panel) => ((TextBlock)panel.FindName("TextTitle")).Text;

    private static Border Tile(FrameworkElement panel, int index) => (Border)((Grid)panel.FindName("GridPicker")).Children[index];

    // A press and a release on a month / year tile, as a click (clickCount 2 = the second click of a double-click).
    private static void ClickTile(FrameworkElement panel, int index, int clickCount = 1)
    {
        var tile = Tile(panel, index);

        var down = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
        {
            RoutedEvent = UIElement.MouseLeftButtonDownEvent
        };
        // ClickCount has an internal setter (WPF counts the clicks itself).
        typeof(MouseButtonEventArgs).GetProperty(nameof(MouseButtonEventArgs.ClickCount))!
            .GetSetMethod(nonPublic: true)!.Invoke(down, new object[] { clickCount });
        tile.RaiseEvent(down);

        tile.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
        {
            RoutedEvent = UIElement.MouseLeftButtonUpEvent
        });
    }

    [Fact]
    public void TitleClick_ZoomsOutToTheMonthsAndThenToTheDecade_WithoutSelectingAnything()
    {
        Sta(() =>
        {
            var panel = Create();
            int selected = 0;
            panel.PeriodSelected += (s, e) => selected++;

            int year = DateTime.Today.Year;
            int decade = year / 10 * 10;

            Click(panel, "ButtonTitle");
            Assert.Equal(year.ToString(), Title(panel));
            Assert.Equal(Visibility.Visible, ((Grid)panel.FindName("GridPicker")).Visibility);
            Assert.Equal(Visibility.Collapsed, ((Grid)panel.FindName("GridDays")).Visibility);
            Assert.Equal(12, ((Grid)panel.FindName("GridPicker")).Children.Count);

            Click(panel, "ButtonTitle");
            Assert.Equal($"{decade} – {decade + 9}", Title(panel));
            Assert.Equal(12, ((Grid)panel.FindName("GridPicker")).Children.Count);

            // Nothing above the decade: another click on the title changes nothing.
            Click(panel, "ButtonTitle");
            Assert.Equal($"{decade} – {decade + 9}", Title(panel));

            Assert.Equal(0, selected);
        });
    }

    [Fact]
    public void Arrows_StepByMonthYearAndDecade_DependingOnTheView()
    {
        Sta(() =>
        {
            var panel = Create();
            int monthsChanged = 0;
            panel.DisplayMonthChanged += (s, e) => monthsChanged++;

            Click(panel, "ButtonNext");
            Assert.Equal(1, monthsChanged);
            Assert.Equal(DateTime.Today.AddMonths(1).Month, panel.DisplayMonth.Month);

            Click(panel, "ButtonTitle");                // months of the displayed year
            int shownYear = panel.DisplayMonth.Year;
            Click(panel, "ButtonPrev");
            Assert.Equal((shownYear - 1).ToString(), Title(panel));
            Assert.Equal(1, monthsChanged);              // zooming around does not reload the month data

            Click(panel, "ButtonTitle");                // decade of that year
            int shownDecade = (shownYear - 1) / 10 * 10;
            Click(panel, "ButtonNext");
            Assert.Equal($"{shownDecade + 10} – {shownDecade + 19}", Title(panel));
        });
    }

    [Fact]
    public void ClickOnAMonthTile_SelectsThatWholeMonth_AndStaysInTheMonthView()
    {
        Sta(() =>
        {
            var panel = Create();
            PeriodRangeEventArgs? picked = null;
            panel.PeriodSelected += (s, e) => picked = e;

            Click(panel, "ButtonTitle");
            int year = int.Parse(Title(panel));

            ClickTile(panel, 2);                         // March
            Assert.NotNull(picked);
            Assert.Equal(new DateTime(year, 3, 1), picked!.From);
            Assert.Equal(new DateTime(year, 3, 31), picked.To);
            Assert.Equal(Visibility.Visible, ((Grid)panel.FindName("GridPicker")).Visibility);
            Assert.Equal(year.ToString(), Title(panel));
        });
    }

    [Fact]
    public void ClickOnAYearTile_SelectsThatWholeYear()
    {
        Sta(() =>
        {
            var panel = Create();
            PeriodRangeEventArgs? picked = null;
            panel.PeriodSelected += (s, e) => picked = e;

            int decade = DateTime.Today.Year / 10 * 10;

            Click(panel, "ButtonTitle");
            Click(panel, "ButtonTitle");                // decade view: the tiles are decade-1 .. decade+10
            ClickTile(panel, 3);                         // decade + 2

            Assert.NotNull(picked);
            Assert.Equal(new DateTime(decade + 2, 1, 1), picked!.From);
            Assert.Equal(new DateTime(decade + 2, 12, 31), picked.To);
            Assert.Equal(Visibility.Visible, ((Grid)panel.FindName("GridPicker")).Visibility);
        });
    }

    [Fact]
    public void DoubleClickOnATile_ZoomsIn_FromYearsToMonthsAndFromMonthsToDays()
    {
        Sta(() =>
        {
            var panel = Create();
            int decade = DateTime.Today.Year / 10 * 10;
            int monthsChanged = 0;
            panel.DisplayMonthChanged += (s, e) => monthsChanged++;

            Click(panel, "ButtonTitle");
            Click(panel, "ButtonTitle");
            ClickTile(panel, 1, clickCount: 2);          // the first year of the decade -> its months
            Assert.Equal(decade.ToString(), Title(panel));
            Assert.Equal(Visibility.Visible, ((Grid)panel.FindName("GridPicker")).Visibility);

            ClickTile(panel, 2, clickCount: 2);          // March -> its days
            Assert.Equal(new DateTime(decade, 3, 1), panel.DisplayMonth);
            Assert.Equal(1, monthsChanged);
            Assert.Equal(Visibility.Visible, ((Grid)panel.FindName("GridDays")).Visibility);
            Assert.Equal(Visibility.Collapsed, ((Grid)panel.FindName("GridPicker")).Visibility);
            Assert.StartsWith(new DateTime(decade, 3, 1).ToString("MMMM", System.Globalization.CultureInfo.GetCultureInfo("de-DE")), Title(panel));
        });
    }

    [Fact]
    public void SelectedMonths_AreMarked_WhenTheSelectionCoversThemCompletely()
    {
        Sta(() =>
        {
            var panel = Create();
            Click(panel, "ButtonTitle");
            int year = int.Parse(Title(panel));

            // What a drag over February to April ends up as (the host echoes the committed range back).
            panel.SetSelection(new DateTime(year, 2, 1), new DateTime(year, 4, 30), ensureMonthVisible: false);

            // The tile of a month inside the range has the 2 px selection border, one outside it does not.
            Assert.Equal(2.0, Tile(panel, 2).BorderThickness.Left);   // March
            Assert.NotEqual(2.0, Tile(panel, 6).BorderThickness.Left); // July
        });
    }

    [Fact]
    public void SetSelection_FromTheHost_ReturnsFromTheMonthViewToTheDays()
    {
        Sta(() =>
        {
            var panel = Create();
            Click(panel, "ButtonTitle");
            Assert.Equal(Visibility.Visible, ((Grid)panel.FindName("GridPicker")).Visibility);

            // Heute / the stepper keys: the day view of the selection's month.
            panel.SetSelection(new DateTime(2025, 8, 4), new DateTime(2025, 8, 10), ensureMonthVisible: true);
            Assert.Equal(Visibility.Visible, ((Grid)panel.FindName("GridDays")).Visibility);
            Assert.Equal(new DateTime(2025, 8, 1), panel.DisplayMonth);
        });
    }

    [Fact]
    public void SetSelection_EchoOfTheUsersOwnPick_StaysInTheMonthView()
    {
        Sta(() =>
        {
            var panel = Create();
            Click(panel, "ButtonTitle");

            // A quick button used in the month view reaches the host and comes back as an echo.
            panel.SetSelection(new DateTime(2025, 8, 1), new DateTime(2025, 8, 31), ensureMonthVisible: false);
            Assert.Equal(Visibility.Visible, ((Grid)panel.FindName("GridPicker")).Visibility);
        });
    }

    private static void Layout(FrameworkElement panel, double width, double height)
    {
        panel.Measure(new Size(width, height));
        panel.Arrange(new Rect(0, 0, width, height));
        panel.UpdateLayout();
    }

    [Fact]
    public void QuickButtons_MoveToTheSide_WhenThePanelIsWideAndShort_AndBackWhenItGrows()
    {
        Sta(() =>
        {
            var panel = Create();                       // 420 x 560: narrow and tall
            var footer = (FrameworkElement)panel.FindName("FooterPanel");
            Assert.Equal(0, Grid.GetColumn(footer));
            Assert.Equal(3, Grid.GetRow(footer));

            // The calendar on top of a narrow dashboard: wide, but only a few hundred pixels high.
            Layout(panel, 640, 320);
            Assert.Equal(1, Grid.GetColumn(footer));
            Assert.Equal(0, Grid.GetRow(footer));
            Assert.Equal(4, Grid.GetRowSpan(footer));

            // Dragged taller: under the grid again.
            Layout(panel, 640, 520);
            Assert.Equal(0, Grid.GetColumn(footer));
            Assert.Equal(3, Grid.GetRow(footer));

            // And a narrow column never uses the side, however short.
            Layout(panel, 300, 320);
            Assert.Equal(0, Grid.GetColumn(footer));
        });
    }

    private static int DetailLevel(PeriodCalendarPanel panel) =>
        (int)typeof(PeriodCalendarPanel).GetField("_detail", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(panel)!;

    [Fact]
    public void DayCells_ShowMoreWhenThereIsRoom_AndFollowTheSizeLive()
    {
        Sta(() =>
        {
            var panel = Create();

            Layout(panel, 560, 700);                    // wide, tall: cells of ~70 x 80 px
            Assert.Equal(2, DetailLevel(panel));

            Layout(panel, 300, 700);                    // a narrow column: only the number
            Assert.Equal(0, DetailLevel(panel));

            Layout(panel, 440, 700);                    // in between: the hours
            Assert.Equal(1, DetailLevel(panel));
        });
    }

    [Fact]
    public void DayCellDetail_HasABandAroundEveryThreshold()
    {
        Sta(() =>
        {
            var panel = Create();

            // 460 px: cells of ~58 px, enough for the hours (level 1; the number alone is level 0 below ~50 px).
            Layout(panel, 460, 340);
            Assert.Equal(1, DetailLevel(panel));

            // A vertical scroll bar of the host coming and going takes ~17 px of width (2-3 px per cell): the cells
            // must not flip back and forth because of it.
            for (int i = 0; i < 4; i++)
            {
                Layout(panel, 460 - 17, 340);
                Assert.Equal(1, DetailLevel(panel));
                Layout(panel, 460, 340);
                Assert.Equal(1, DetailLevel(panel));
            }

            // Only a clearly narrower panel takes the hours away again.
            Layout(panel, 380, 340);
            Assert.Equal(0, DetailLevel(panel));
        });
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        foreach (object child in LogicalTreeHelper.GetChildren(root))
        {
            if (child is not DependencyObject element) continue;
            yield return element;
            foreach (var nested in Descendants(element)) yield return nested;
        }
    }

    // Monday 2 March 2026 with two projects (8:30 of work against a target of 8 h), Wednesday a booked vacation.
    private static Dictionary<DateTime, DayDetails> MarchDetails() => new()
    {
        [new DateTime(2026, 3, 2)] = new DayDetails
        {
            Duration = TimeSpan.FromHours(8.5),
            Work = TimeSpan.FromHours(8.5),
            TargetHours = 8,
            Projects = new[] { new DayProject("ProjB", TimeSpan.FromHours(4.5)), new DayProject("ProjA", TimeSpan.FromHours(4)) }
        },
        [new DateTime(2026, 3, 4)] = new DayDetails
        {
            Duration = TimeSpan.FromHours(8),
            PrimaryAbsence = "Urlaub",
            TargetHours = 8,
            AbsenceCredit = TimeSpan.FromHours(8)
        }
    };

    private static void ShowMarch(PeriodCalendarPanel panel, double width, double height)
    {
        Layout(panel, width, height);
        panel.SetSelection(new DateTime(2026, 3, 2), new DateTime(2026, 3, 2), ensureMonthVisible: true);
        panel.SetData(MarchDetails(), null);
        panel.UpdateLayout();
    }

    [Fact]
    public void WideCells_ShowTheMainProject_TheProjectStrip_TheAbsenceName_AndTheWeeklySums()
    {
        Sta(() =>
        {
            var panel = Create();
            ShowMarch(panel, 800, 640);                  // cells of ~100 x 65 px
            Assert.Equal(3, DetailLevel(panel));

            var texts = Descendants((DependencyObject)panel.FindName("GridDays")).OfType<TextBlock>().Select(t => t.Text).ToList();
            Assert.Contains("ProjB", texts);              // the project with the most time
            Assert.Contains("+1", texts);                 // and one more
            Assert.Contains("Urlaub", texts);             // an absence day says which absence
            Assert.Contains("+0:30", texts);              // the week of Monday: 8:30 against 8 h

            // One strip with a segment per project.
            var strips = Descendants((DependencyObject)panel.FindName("GridDays")).OfType<Grid>().Where(g => g.Height == 5).ToList();
            Assert.Single(strips);
            Assert.Equal(2, strips[0].ColumnDefinitions.Count);

            // The KW column is wide enough for the sums, and the weekday header moved with it.
            Assert.Equal(CalendarCellDetail.KwColumnWidthWithSums, ((Grid)panel.FindName("GridDays")).ColumnDefinitions[0].Width.Value);
            Assert.Equal(CalendarCellDetail.KwColumnWidthWithSums, ((Grid)panel.FindName("GridWeekdays")).ColumnDefinitions[0].Width.Value);
        });
    }

    [Fact]
    public void NarrowerCells_KeepTheirOldContent_AndTheNarrowKwColumn()
    {
        Sta(() =>
        {
            var panel = Create();
            ShowMarch(panel, 560, 700);                  // cells of ~70 px: hours and holiday name, nothing more
            Assert.Equal(2, DetailLevel(panel));

            var texts = Descendants((DependencyObject)panel.FindName("GridDays")).OfType<TextBlock>().Select(t => t.Text).ToList();
            Assert.DoesNotContain("ProjB", texts);
            Assert.DoesNotContain("Urlaub", texts);
            Assert.DoesNotContain("+0:30", texts);
            Assert.DoesNotContain(Descendants((DependencyObject)panel.FindName("GridDays")).OfType<Grid>(), g => g.Height == 5);

            Assert.Equal(CalendarCellDetail.KwColumnWidth, ((Grid)panel.FindName("GridDays")).ColumnDefinitions[0].Width.Value);
            Assert.Equal(CalendarCellDetail.KwColumnWidth, ((Grid)panel.FindName("GridWeekdays")).ColumnDefinitions[0].Width.Value);
        });
    }

    [Fact]
    public void ResizingBackAndForth_MovesTheKwColumnWithTheLevel()
    {
        Sta(() =>
        {
            var panel = Create();
            ShowMarch(panel, 800, 640);
            Assert.Equal(3, DetailLevel(panel));

            Layout(panel, 460, 640);
            Assert.True(DetailLevel(panel) < 3);
            Assert.Equal(CalendarCellDetail.KwColumnWidth, ((Grid)panel.FindName("GridWeekdays")).ColumnDefinitions[0].Width.Value);

            Layout(panel, 800, 640);
            Assert.Equal(3, DetailLevel(panel));
            Assert.Equal(CalendarCellDetail.KwColumnWidthWithSums, ((Grid)panel.FindName("GridWeekdays")).ColumnDefinitions[0].Width.Value);
        });
    }

    [Fact]
    public void QuickMonth_ReportsTheWholeMonthOfTheSelection()
    {
        Sta(() =>
        {
            var panel = Create();
            panel.SetSelection(new DateTime(2026, 2, 11), new DateTime(2026, 2, 11), ensureMonthVisible: true);

            PeriodRangeEventArgs? picked = null;
            panel.PeriodSelected += (s, e) => picked = e;

            Click(panel, "ButtonQuickMonth");
            Assert.NotNull(picked);
            Assert.Equal(new DateTime(2026, 2, 1), picked!.From);
            Assert.Equal(new DateTime(2026, 2, 28), picked.To);
        });
    }
}
