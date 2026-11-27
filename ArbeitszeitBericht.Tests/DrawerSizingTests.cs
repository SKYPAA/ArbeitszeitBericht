using System.Windows;
using System.Windows.Controls;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Views;

namespace ArbeitszeitBericht.Tests;

/// <summary>The size rules of the calendar view's drawer: the minimum, the maximum for a window, what dragging the lash does.</summary>
public class DrawerSizingTests
{
    private const double Min = DrawerSizing.MinWidth;

    [Fact]
    public void TheMinimumWidthIs420()
    {
        // Pinned on purpose: changing DrawerSizing.MinWidth changes what the user is told; change the test with it.
        Assert.Equal(420, Min);
    }

    [Fact]
    public void Dragging_ShowsTheDrawerAtOnce_SnappedUpToTheMinimum()
    {
        var state = DrawerSizing.Drag(0, 10, 900);
        Assert.Equal(Min, state.Width);
        Assert.True(state.WillCollapse);   // ... but it would close again if let go here
    }

    [Fact]
    public void Dragging_PastTheCollapseLimit_KeepsTheDrawer()
    {
        Assert.True(DrawerSizing.Drag(0, Min * DrawerSizing.CollapseFraction - 1, 900).WillCollapse);
        Assert.False(DrawerSizing.Drag(0, Min * DrawerSizing.CollapseFraction + 1, 900).WillCollapse);
        Assert.Equal(Min, DrawerSizing.Drag(0, Min - 1, 900).Width);
    }

    [Fact]
    public void Dragging_FollowsTheMouseBetweenMinimumAndMaximum()
    {
        Assert.Equal(600, DrawerSizing.Drag(0, 600, 900).Width);
        Assert.Equal(900, DrawerSizing.Drag(0, 2000, 900).Width);   // limited by the window
        Assert.Equal(700, DrawerSizing.Drag(500, 200, 900).Width);  // from an open drawer: wider
        Assert.Equal(450, DrawerSizing.Drag(500, -50, 900).Width);  // narrower
    }

    [Fact]
    public void Dragging_AnOpenDrawerBackFarEnough_WillCollapse()
    {
        Assert.True(DrawerSizing.Drag(500, -400, 900).WillCollapse);   // 100 < half the minimum
        var snapped = DrawerSizing.Drag(500, -200, 900);               // 300: between half and full minimum
        Assert.False(snapped.WillCollapse);
        Assert.Equal(Min, snapped.Width);
    }

    [Fact]
    public void Dragging_InATinyView_UsesTheSmallerMinimumGiven()
    {
        var state = DrawerSizing.Drag(0, 100, max: 300, min: 300);
        Assert.Equal(300, state.Width);
        Assert.True(state.WillCollapse);   // 100 < half of 300? no: 100 < 150
    }

    [Fact]
    public void TheMaximumLeavesTheCalendarItsRoomAndNeverGoesBelowTheMinimum()
    {
        Assert.Equal(1400 - 61 - DrawerSizing.CalendarMinWidth, DrawerSizing.MaxWidth(1400, 61));
        Assert.Equal(Min, DrawerSizing.MaxWidth(500, 61));
    }

    [Fact]
    public void Resolve_UsesTheRememberedWidthOnlyAsFarAsItFits()
    {
        Assert.Equal(700, DrawerSizing.Resolve(700, 1400, 939));
        Assert.Equal(539, DrawerSizing.Resolve(700, 1000, 539));     // does not fit: as wide as fits
        Assert.Equal(Min, DrawerSizing.Resolve(100, 1400, 939));     // below the minimum
        Assert.Equal(DrawerSizing.DefaultWidth(1400), DrawerSizing.Resolve(0, 1400, 939));
    }

    // --- In the view ---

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

    private static CalendarHomeView Create(double width)
    {
        if (Application.Current == null) { var app = new App(); app.InitializeComponent(); }
        var view = new CalendarHomeView { PreferredDrawerWidth = 0 };
        Layout(view, width);
        return view;
    }

    private static void Layout(FrameworkElement view, double width)
    {
        view.Measure(new Size(width, 800));
        view.Arrange(new Rect(0, 0, width, 800));
        view.UpdateLayout();
    }

    [Fact]
    public void TheViewOpensWithTheRememberedWidth_AndClampsItToTheWindow()
    {
        Sta(() =>
        {
            var view = Create(1400);
            view.PreferredDrawerWidth = 700;
            view.OpenDrawer();
            Assert.Equal(700, view.CurrentDrawerCardWidth);
            Assert.Equal(30 + 700 + 8, ((ColumnDefinition)view.FindName("ColDrawer")).Width.Value);

            // The window shrinks: the remembered width does not fit any more, so the drawer is as wide as fits ...
            Layout(view, 1000);
            Assert.Equal(DrawerSizing.MaxWidth(1000, 61), view.CurrentDrawerCardWidth);

            // ... and the remembered width is back when the window is big again.
            Layout(view, 1400);
            Assert.Equal(700, view.CurrentDrawerCardWidth);
        });
    }

    [Fact]
    public void ARememberedWidthBelowTheMinimumOpensAtTheMinimum()
    {
        Sta(() =>
        {
            var view = Create(1400);
            view.PreferredDrawerWidth = 100;
            view.OpenDrawer();
            Assert.Equal(Min, view.CurrentDrawerCardWidth);
        });
    }

    // The lash drag, driven through the same methods the mouse handlers call (x = position in the body).

    [Fact]
    public void DraggingTheClosedLash_OpensTheDrawerAtOnce_AndFollowsTheMouse()
    {
        Sta(() =>
        {
            var view = Create(1400);
            double? remembered = null;
            view.DrawerWidthChanged += (s, w) => remembered = w;
            Assert.False(view.IsDrawerOpen);

            view.LashPress(1370);
            view.LashMove(1370 - 20, buttonStillDown: true);      // 20 px: already open (at the minimum), not final yet
            Assert.True(view.IsDrawerOpen);
            Assert.Equal(Min, view.CurrentDrawerCardWidth);

            view.LashMove(1370 - 650, buttonStillDown: true);
            Assert.Equal(650, view.CurrentDrawerCardWidth);

            view.LashRelease(1370 - 650);
            Assert.True(view.IsDrawerOpen);
            Assert.Equal(650, view.CurrentDrawerCardWidth);
            Assert.Equal(650, remembered);
            Assert.Equal(650, view.PreferredDrawerWidth);
        });
    }

    [Fact]
    public void DraggingTheLashOnlyALittle_ClosesTheDrawerAgainOnRelease()
    {
        Sta(() =>
        {
            var view = Create(1400);
            double? remembered = null;
            view.DrawerWidthChanged += (s, w) => remembered = w;

            view.LashPress(1370);
            view.LashMove(1370 - 100, buttonStillDown: true);
            Assert.True(view.IsDrawerOpen);                        // shown while dragging ...
            view.LashRelease(1370 - 100);
            Assert.False(view.IsDrawerOpen);                       // ... gone when let go: not far enough
            Assert.Null(remembered);
        });
    }

    [Fact]
    public void DraggingAnOpenLash_ResizesIt_AndFarBackClosesIt()
    {
        Sta(() =>
        {
            var view = Create(1400);
            view.PreferredDrawerWidth = 600;
            view.OpenDrawer();
            Assert.Equal(600, view.CurrentDrawerCardWidth);

            view.LashPress(700);
            view.LashMove(500, buttonStillDown: true);             // 200 px to the left: wider
            view.LashRelease(500);
            Assert.Equal(800, view.CurrentDrawerCardWidth);
            Assert.Equal(800, view.PreferredDrawerWidth);

            view.LashPress(500);
            view.LashMove(500 + 700, buttonStillDown: true);       // 700 px to the right: 100 wide - closes
            view.LashRelease(500 + 700);
            Assert.False(view.IsDrawerOpen);
            Assert.Equal(800, view.PreferredDrawerWidth);          // the remembered width stays
        });
    }

    [Fact]
    public void AClickOnTheLash_IsNotADrag()
    {
        Sta(() =>
        {
            var view = Create(1400);
            view.LashPress(1370);
            view.LashMove(1368, buttonStillDown: true);            // 2 px: below the drag threshold
            view.LashRelease(1368);
            Assert.False(view.IsDrawerOpen);                       // nothing happened; the Click event does the toggling
            Assert.Equal(0, view.PreferredDrawerWidth);
        });
    }

    [Fact]
    public void InANarrowView_TheDrawerFloatsOverTheCalendar_AndItsWidthCanBeDragged()
    {
        Sta(() =>
        {
            var view = Create(700);
            var host = (Grid)view.FindName("DrawerHost");

            view.LashPress(670);
            view.LashMove(670 - 500, buttonStillDown: true);
            view.LashRelease(670 - 500);
            Assert.True(view.IsDrawerOpen);
            Assert.Equal(500, view.CurrentDrawerCardWidth);
            Layout(view, 700);
            Assert.Equal(0, Grid.GetColumn(host));
            Assert.Equal(2, Grid.GetColumnSpan(host));
            Assert.Equal(HorizontalAlignment.Right, host.HorizontalAlignment);
            Assert.Equal(30 + 500 + 8, host.ActualWidth);          // the calendar stays visible left of it

            // As wide as the view allows at most (a strip stays free on the left).
            view.LashPress(200);
            view.LashMove(200 - 2000, buttonStillDown: true);
            view.LashRelease(200 - 2000);
            Assert.True(view.CurrentDrawerCardWidth <= 700 - 15 - 30 - 8);
        });
    }
}
