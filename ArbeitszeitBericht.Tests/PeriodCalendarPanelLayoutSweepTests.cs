using System.Windows;
using System.Windows.Controls;
using ArbeitszeitBericht.Views;

namespace ArbeitszeitBericht.Tests;

/// <summary>
/// The calendar panel changes its own structure from its size (how much a day cell shows, where the quick buttons sit),
/// and its host is a ScrollViewer whose scroll bar takes width away when it appears. Such a loop (size -> structure
/// -> size) can never settle, so every size the user can drag the panel to is laid out here, and a hang fails the test.
/// </summary>
public class PeriodCalendarPanelLayoutSweepTests
{
    [Fact]
    public void EverySizeTheUserCanDragTheCalendarTo_SettlesInsideItsScrollViewer()
    {
        Exception? error = null;
        string? hungAt = null;

        var thread = new Thread(() =>
        {
            try
            {
                if (Application.Current == null) { var app = new App(); app.InitializeComponent(); }

                var panel = new PeriodCalendarPanel();
                var host = new ScrollViewer
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    Content = panel
                };

                // Widths: the left column (240-560) and the top row (up to a wide window); heights from the smallest top
                // row to a tall column. Sizes in steps that cross every threshold of the panel (cell 50 / 58 px, 500 x 430).
                for (double width = 240; width <= 1400; width += width < 700 ? 3 : 25)
                {
                    foreach (double height in new[] { 120.0, 150.0, 200.0, 250.0, 300.0, 340.0, 360.0, 380.0, 400.0, 420.0, 430.0, 440.0, 460.0, 500.0, 600.0, 800.0 })
                    {
                        hungAt = $"{width} x {height}";
                        host.Measure(new Size(width, height));
                        host.Arrange(new Rect(0, 0, width, height));
                        host.UpdateLayout();
                    }
                }
                hungAt = null;
            }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true; // a loop must not keep the test host alive
        thread.Start();

        if (!thread.Join(TimeSpan.FromSeconds(90)))
        {
            Assert.Fail($"The calendar panel's layout never settled at {hungAt} (a size <-> structure feedback loop).");
        }
        if (error != null) throw error;
    }
}
