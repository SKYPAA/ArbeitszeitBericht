using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ArbeitszeitBericht.Helpers;

namespace ArbeitszeitBericht.Tests;

/// <summary>The Frutiger Aero icon set (Helpers/AeroIcons): complete, inside the grid, one illustration per meaning.</summary>
public class AeroIconTests
{
    private static readonly Color Tint = Color.FromRgb(0x2D, 0x8A, 0xE0);

    [Fact]
    public void EveryIconKindIsAGlyphOrHasADrawing()
    {
        foreach (IconKind kind in Enum.GetValues<IconKind>())
        {
            var drawing = AeroIcons.Get(kind, Tint, false);
            if (AeroIcons.StyleOf(kind) == AeroIcons.IconStyle.Glyph)
                Assert.Null(drawing);
            else
                Assert.NotNull(drawing);
        }
    }

    [Fact]
    public void DrawingsAreFrozenAndStayInsideTheGrid()
    {
        foreach (var kind in AeroIcons.All)
        {
            var drawing = AeroIcons.Get(kind, Tint, false)!;
            Assert.True(drawing.IsFrozen, kind.ToString());
            var b = drawing.Bounds;   // includes the outline pens
            Assert.True(b.Left >= -0.6 && b.Top >= -0.6 && b.Right <= 24.6 && b.Bottom <= 24.6, $"{kind}: {b}");
            // fills its slot like the outlines do (the "more" dots of AbsenceOther are a flat row on purpose)
            Assert.True(Math.Max(b.Width, b.Height) > 14, $"{kind} is too small: {b}");
        }
    }

    [Fact]
    public void IllustratedIconsHaveSeveralLayers_AndOnlyTheAbsenceKindsAreTinted()
    {
        foreach (IconKind kind in Enum.GetValues<IconKind>())
        {
            var style = AeroIcons.StyleOf(kind);
            Assert.Equal(kind.ToString().StartsWith("Absence"), style == AeroIcons.IconStyle.Tinted);
            if (style == AeroIcons.IconStyle.Illustrated)
                Assert.True(AeroIcons.LayerCount(kind) >= 2, $"{kind} is a single flat shape");
        }
    }

    [Fact]
    public void NoTwoKindsShareADrawing_ExceptTheDocumentedAliases()
    {
        var allowed = new HashSet<IconKind> { IconKind.AbsenceTimeOff, IconKind.AbsenceHoliday };
        var seen = new Dictionary<string, IconKind>();
        foreach (var kind in AeroIcons.All)
        {
            string key = Describe(AeroIcons.Get(kind, Tint, false)!);
            if (seen.TryGetValue(key, out var other))
                Assert.True(allowed.Contains(kind) || allowed.Contains(other), $"{kind} duplicates {other}");
            else
                seen[key] = kind;
        }
    }

    [Fact]
    public void TintedIconsFollowTheTint_IllustratedIconsDoNot()
    {
        var red = Color.FromRgb(0xC0, 0x20, 0x20);
        Assert.NotEqual(Describe(AeroIcons.Get(IconKind.AbsenceVacation, Tint, false)!),
                        Describe(AeroIcons.Get(IconKind.AbsenceVacation, red, false)!));
        Assert.Same(AeroIcons.Get(IconKind.Calendar, Tint, false), AeroIcons.Get(IconKind.Calendar, red, false));
    }

    [Fact]
    public void DisabledIconsAreGrey()
    {
        var drawing = (DrawingGroup)AeroIcons.Get(IconKind.Add, Tint, true)!;
        foreach (var child in drawing.Children.OfType<GeometryDrawing>())
        {
            foreach (var color in ColorsOf(child.Brush).Concat(ColorsOf(child.Pen?.Brush)))
            {
                Assert.True(color.R == color.G && color.G == color.B, $"not grey: {color}");
                Assert.True(color.A <= 128, $"not faded: {color}");
            }
        }
    }

    private static IEnumerable<Color> ColorsOf(Brush? brush) => brush switch
    {
        SolidColorBrush s => new[] { s.Color },
        GradientBrush g => g.GradientStops.Select(st => st.Color),
        _ => Array.Empty<Color>()
    };

    private static string Describe(Drawing drawing)
    {
        var parts = new List<string>();
        foreach (var child in ((DrawingGroup)drawing).Children.OfType<GeometryDrawing>())
        {
            parts.Add(child.Geometry.ToString(CultureInfo.InvariantCulture) + "|" +
                      string.Join(",", ColorsOf(child.Brush)) + "|" + string.Join(",", ColorsOf(child.Pen?.Brush)));
        }
        return string.Join(";", parts);
    }

    /// <summary>Not a check: with AZB_AERO_ICON_SHEET set to a file name, renders the set (large, 24 px, 14 px, disabled) to a PNG.</summary>
    [Fact]
    public void RenderContactSheet_WhenAsked()
    {
        string? target = Environment.GetEnvironmentVariable("AZB_AERO_ICON_SHEET");
        if (string.IsNullOrEmpty(target)) return;

        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { Render(target); } catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null) throw error;
        Assert.True(File.Exists(target));
    }

    private static void Render(string target)
    {
        var kinds = Enum.GetValues<IconKind>();
        const int cols = 8, cell = 150, big = 64;
        int rows = (kinds.Length + cols - 1) / cols;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0xDD, 0xF1, 0xFC), Color.FromRgb(0xF0, 0xF9, 0xFE), 90),
                null, new Rect(0, 0, cols * cell, rows * cell));
            var typeface = new Typeface("Segoe UI");
            for (int i = 0; i < kinds.Length; i++)
            {
                double x = (i % cols) * cell, y = (i / cols) * cell;
                var kind = kinds[i];
                void Draw(double size, double ox, double oy, bool disabled)
                {
                    dc.PushTransform(new TranslateTransform(x + ox, y + oy));
                    dc.PushTransform(new ScaleTransform(size / 24.0, size / 24.0));
                    var drawing = AeroIcons.Get(kind, Tint, disabled);
                    if (drawing != null) dc.DrawDrawing(drawing);
                    else dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(0x0F, 0x27, 0x40)), null, Icons.Get(kind));
                    dc.Pop(); dc.Pop();
                }
                Draw(big, 8, 8, false);
                Draw(24, 84, 10, false);
                Draw(14, 116, 15, false);
                Draw(24, 84, 46, true);
                var text = new FormattedText(kind.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, 11, Brushes.DimGray, 1.0);
                dc.DrawText(text, new Point(x + 6, y + 80));
                dc.DrawRectangle(null, new Pen(Brushes.Gainsboro, 1), new Rect(x, y, cell, 100));
            }
        }
        var bitmap = new RenderTargetBitmap(cols * cell, rows * cell, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(target);
        encoder.Save(stream);
    }
}
