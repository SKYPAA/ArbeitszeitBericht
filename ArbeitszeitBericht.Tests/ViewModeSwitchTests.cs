using System.Windows;
using System.Windows.Controls;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Views;

namespace ArbeitszeitBericht.Tests;

/// <summary>The classic / calendar switch in the headers of both versions of the Hauptübersicht.</summary>
public class ViewModeSwitchTests
{
    private static void Sta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() => { try { action(); } catch (Exception ex) { error = ex; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        if (!thread.Join(TimeSpan.FromSeconds(60))) Assert.Fail("The view did not settle.");
        if (error != null) throw error;
    }

    private static T Create<T>() where T : FrameworkElement, new()
    {
        if (Application.Current == null) { var app = new App(); app.InitializeComponent(); }
        var view = new T();
        view.Measure(new Size(1200, 800));
        view.Arrange(new Rect(0, 0, 1200, 800));
        view.UpdateLayout();
        return view;
    }

    [Fact]
    public void ShowsTheModeItWasGiven_WithoutRaisingTheEvent()
    {
        Sta(() =>
        {
            var sw = Create<ViewModeSwitch>();
            int raised = 0;
            sw.ModeRequested += (s, m) => raised++;

            Assert.True(((RadioButton)sw.FindName("RadioClassic")).IsChecked);
            sw.Mode = PeriodSelectionMode.Calendar;
            Assert.True(((RadioButton)sw.FindName("RadioCalendar")).IsChecked);
            Assert.False(((RadioButton)sw.FindName("RadioClassic")).IsChecked);
            Assert.Equal(0, raised);
        });
    }

    [Fact]
    public void PickingTheOtherSegment_RaisesTheEventOnce_AndPickingTheCurrentOneDoesNot()
    {
        Sta(() =>
        {
            var sw = Create<ViewModeSwitch>();
            var picked = new List<PeriodSelectionMode>();
            sw.ModeRequested += (s, m) => picked.Add(m);

            ((RadioButton)sw.FindName("RadioCalendar")).IsChecked = true;      // what a click / the arrow keys do
            Assert.Equal([PeriodSelectionMode.Calendar], picked);
            Assert.Equal(PeriodSelectionMode.Calendar, sw.Mode);

            ((RadioButton)sw.FindName("RadioCalendar")).IsChecked = true;      // already there
            Assert.Single(picked);

            ((RadioButton)sw.FindName("RadioClassic")).IsChecked = true;
            Assert.Equal([PeriodSelectionMode.Calendar, PeriodSelectionMode.Buttons], picked);
        });
    }

    [Fact]
    public void TheCalendarViewHeader_HasTheSwitch_AndForwardsItsEvent()
    {
        Sta(() =>
        {
            var view = Create<CalendarHomeView>();
            Assert.Equal(PeriodSelectionMode.Calendar, view.ViewMode);

            var picked = new List<PeriodSelectionMode>();
            view.ModeRequested += (s, m) => picked.Add(m);
            ((RadioButton)((FrameworkElement)view.FindName("ModeSwitch")).FindName("RadioClassic")).IsChecked = true;
            Assert.Equal([PeriodSelectionMode.Buttons], picked);

            view.ViewMode = PeriodSelectionMode.Calendar;   // set from the host: no event
            Assert.Single(picked);
        });
    }
}
