using System.Windows.Media;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;

namespace ArbeitszeitBericht.Tests;

/// <summary>What a user sees before they changed anything (the setting defaults, not a saved user.config).</summary>
public sealed class FirstRunDefaultsTests
{
    [Fact]
    public void LiveTracker_IsOffByDefault_AndPreselectsTheAnzeigeStyle()
    {
        // The Settings class is internal to the app: read its declared defaults by reflection.
        var type = typeof(App).Assembly.GetType("ArbeitszeitBericht.Properties.Settings")!;
        dynamic settings = type.GetProperty("Default")!.GetValue(null)!;
        dynamic defaults = settings.Properties;

        Assert.Equal("False", (string)defaults["EnableEdgeTracker"].DefaultValue);
        Assert.Equal("Label", (string)defaults["EdgeTrackerStyle"].DefaultValue);
        Assert.Equal(TrackerStyle.Label, TrackerTimeline.ParseStyle((string)defaults["EdgeTrackerStyle"].DefaultValue));
    }

    [Fact]
    public void HeatmapDefault_HasTheFourConfiguredStops()
    {
        var stops = HeatMapConfig.CreateThemeDefault().Stops;

        Assert.Collection(stops,
            s => Check(s, 0.0, "#DC2626", HeatMapTransitionMode.Gradient),
            s => Check(s, 5.5, "#EAB308", HeatMapTransitionMode.Gradient),
            s => Check(s, 8.0, "#10B981", HeatMapTransitionMode.Threshold),
            s => Check(s, 10.0, "#3B82F6", HeatMapTransitionMode.Gradient));

        static void Check(HeatMapColorStop s, double hours, string hex, HeatMapTransitionMode mode)
        {
            Assert.Equal(hours, s.Hours);
            Assert.Equal(hex, s.ColorHex);
            Assert.Equal(mode, s.TransitionMode);
        }
    }

    [Fact]
    public void ContrastText_IsDarkOnLightColorsAndLightOnDarkColors()
    {
        Assert.Equal(Colors.White, ContrastText.On(Color.FromRgb(0x1E, 0x40, 0xAF)).Color);   // deep blue
        Assert.NotEqual(Colors.White, ContrastText.On(Color.FromRgb(0xEA, 0xB3, 0x08)).Color); // yellow
        Assert.NotEqual(Colors.White, ContrastText.On(Color.FromRgb(0x10, 0xB9, 0x81)).Color); // green
    }

    [Fact]
    public void ContrastText_ReadsAtLeast4Point5OnTheDefaultHeatmapTiles()
    {
        var config = HeatMapConfig.CreateThemeDefault();
        foreach (double hours in new[] { 2.0, 5.5, 8.0, 9.0, 10.0 })
        {
            var tile = config.EvaluateColor(hours);
            var text = ContrastText.On(tile).Color;
            Assert.True(Ratio(tile, text) >= 4.5, $"{hours} h: tile {tile} text {text} = {Ratio(tile, text):0.00}");
        }

        static double Lum(Color c)
        {
            static double Ch(byte v) { double x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
            return 0.2126 * Ch(c.R) + 0.7152 * Ch(c.G) + 0.0722 * Ch(c.B);
        }
        static double Ratio(Color a, Color b) => (Math.Max(Lum(a), Lum(b)) + 0.05) / (Math.Min(Lum(a), Lum(b)) + 0.05);
    }
}
