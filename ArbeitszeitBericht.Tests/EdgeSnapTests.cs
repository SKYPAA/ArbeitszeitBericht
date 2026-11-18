using ArbeitszeitBericht.Helpers;

namespace ArbeitszeitBericht.Tests;

public class EdgeSnapTests
{
    // A 1920 x 1032 work area (taskbar below it) on a monitor starting at x = 0.
    private static readonly PixelBounds Work = new(0, 0, 1920, 1032);

    [Theory]
    [InlineData(1900, 500, TrackerEdge.Right)]
    [InlineData(15, 500, TrackerEdge.Left)]
    [InlineData(960, 10, TrackerEdge.Top)]
    [InlineData(960, 1020, TrackerEdge.Bottom)]
    [InlineData(960, 1060, TrackerEdge.Bottom)]   // over the taskbar, outside the work area
    [InlineData(2500, 500, TrackerEdge.Right)]    // past the right edge
    public void SnapsToTheNearestEdge(int x, int y, TrackerEdge expected)
    {
        Assert.Equal(expected, EdgeSnap.Snap(Work, x, y).Edge);
    }

    [Fact]
    public void Position_IsAlongTheEdge()
    {
        var (edge, position) = EdgeSnap.Snap(Work, 1910, 258);
        Assert.Equal(TrackerEdge.Right, edge);
        Assert.Equal(0.25, position, 3);

        (edge, position) = EdgeSnap.Snap(Work, 480, 1025);
        Assert.Equal(TrackerEdge.Bottom, edge);
        Assert.Equal(0.25, position, 3);
    }

    [Fact]
    public void Orientation_FollowsTheEdge()
    {
        Assert.True(EdgeSnap.IsVertical(TrackerEdge.Left));
        Assert.True(EdgeSnap.IsVertical(TrackerEdge.Right));
        Assert.False(EdgeSnap.IsVertical(TrackerEdge.Top));
        Assert.False(EdgeSnap.IsVertical(TrackerEdge.Bottom));
    }

    [Fact]
    public void NearACorner_TheCurrentEdgeIsKept_WithinTheHysteresis()
    {
        // 30 px from the right edge, 20 px from the bottom: Bottom is nearer, but only by 10 px.
        Assert.Equal(TrackerEdge.Bottom, EdgeSnap.Snap(Work, 1890, 1012).Edge);
        Assert.Equal(TrackerEdge.Right, EdgeSnap.Snap(Work, 1890, 1012, TrackerEdge.Right, hysteresis: 24).Edge);

        // Clearly nearer to the bottom (100 px vs 5 px): it switches despite the hysteresis.
        Assert.Equal(TrackerEdge.Bottom, EdgeSnap.Snap(Work, 1820, 1027, TrackerEdge.Right, hysteresis: 24).Edge);
    }

    [Fact]
    public void SecondMonitor_UsesItsOwnBounds()
    {
        var right = new PixelBounds(1920, 0, 4480, 1400);

        var (edge, position) = EdgeSnap.Snap(right, 1930, 700);

        Assert.Equal(TrackerEdge.Left, edge);
        Assert.Equal(0.5, position, 3);
    }
}
