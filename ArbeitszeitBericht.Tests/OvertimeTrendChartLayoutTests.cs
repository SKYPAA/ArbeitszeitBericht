using System.Windows;
using System.Windows.Controls;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Views;

namespace ArbeitszeitBericht.Tests;

/// <summary>The overtime trend card must follow the width it gets (the narrow drawer of the calendar view), not demand a minimum.</summary>
public class OvertimeTrendChartLayoutTests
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

    [Theory]
    [InlineData(258)]
    [InlineData(320)]
    [InlineData(650)]
    public void Plot_FitsTheCardWidth_AtEveryWidth(double width)
    {
        Sta(() =>
        {
            if (Application.Current == null) new App().InitializeComponent();

            var chart = new OvertimeTrendChart();
            var balances = new List<DayBalance>
            {
                new(new DateTime(2026, 11, 23), TimeSpan.FromHours(7.5), TimeSpan.Zero, TimeSpan.FromHours(8)),
                new(new DateTime(2026, 11, 24), TimeSpan.FromHours(8.5), TimeSpan.Zero, TimeSpan.FromHours(8)),
                new(new DateTime(2026, 11, 25), TimeSpan.FromHours(8), TimeSpan.Zero, TimeSpan.FromHours(8)),
            };
            chart.SetData(balances, TimeSpan.Zero, new DateTime(2026, 11, 23), new DateTime(2026, 11, 25));

            chart.Measure(new Size(width, 400));
            chart.Arrange(new Rect(0, 0, width, 400));
            chart.UpdateLayout();

            var canvas = (Canvas)chart.FindName("CanvasTrend");
            Assert.True(canvas.ActualWidth > 0);
            Assert.True(canvas.ActualWidth <= width, $"plot is {canvas.ActualWidth} px wide in a card of {width} px");
            Assert.NotEmpty(canvas.Children);   // it drew (width >= 120)
        });
    }
}
