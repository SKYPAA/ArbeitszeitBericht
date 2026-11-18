using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ArbeitszeitBericht.Helpers;

namespace ArbeitszeitBericht.Tests;

public class IconCatalogTests
{
    [Fact]
    public void EveryIconKindHasAGeometry()
    {
        foreach (IconKind kind in Enum.GetValues<IconKind>())
        {
            var geometry = Icons.Get(kind);
            Assert.True(geometry.IsFrozen, kind.ToString());
            Assert.False(geometry.Bounds.IsEmpty, kind.ToString());
        }
    }

    [Fact]
    public void IconsStayInsideTheirGrid()
    {
        // Every icon is drawn on a 24 x 24 grid (Icon scales that grid to the element), so nothing may reach outside it.
        foreach (IconKind kind in Enum.GetValues<IconKind>())
        {
            var b = Icons.Get(kind).Bounds;
            Assert.True(b.Left >= -0.01 && b.Top >= -0.01 && b.Right <= 24.01 && b.Bottom <= 24.01, $"{kind}: {b}");
        }
    }

    [Fact]
    public void NoTwoKindsShareADuplicatePath_ExceptTheDocumentedAliases()
    {
        // One icon per thing: a second kind may only reuse a geometry on purpose (the absence kinds name the
        // same meaning as Clock / Flag so a calendar badge and the palette cannot drift apart).
        var allowed = new HashSet<string> { "AbsenceTimeOff", "AbsenceHoliday" };
        var seen = new Dictionary<string, IconKind>();
        foreach (IconKind kind in Enum.GetValues<IconKind>())
        {
            string key = Icons.Get(kind).ToString(CultureInfo.InvariantCulture);
            if (seen.TryGetValue(key, out var other))
                Assert.True(allowed.Contains(kind.ToString()) || allowed.Contains(other.ToString()), $"{kind} duplicates {other}");
            else
                seen[key] = kind;
        }
    }

    /// <summary>Not a check: with AZB_ICON_SHEET set to a file name, renders every icon (large and at 14 px) to a PNG so a human can look at them.</summary>
    [Fact]
    public void RenderContactSheet_WhenAsked()
    {
        string? target = Environment.GetEnvironmentVariable("AZB_ICON_SHEET");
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
        const int cols = 8, cell = 120, big = 56, small = 14;
        int rows = (kinds.Length + cols - 1) / cols;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, cols * cell, rows * cell));
            var typeface = new Typeface("Segoe UI");
            for (int i = 0; i < kinds.Length; i++)
            {
                double x = (i % cols) * cell, y = (i / cols) * cell;
                var geometry = Icons.Get(kinds[i]);
                dc.PushTransform(new TranslateTransform(x + 10, y + 8));
                dc.PushTransform(new ScaleTransform(big / 24.0, big / 24.0));
                dc.DrawGeometry(Brushes.Black, null, geometry);
                dc.Pop(); dc.Pop();
                // same icon at the size it has on a button
                dc.PushTransform(new TranslateTransform(x + 80, y + 20));
                dc.PushTransform(new ScaleTransform(small / 24.0, small / 24.0));
                dc.DrawGeometry(Brushes.Black, null, geometry);
                dc.Pop(); dc.Pop();
                var text = new FormattedText(kinds[i].ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, 11, Brushes.DimGray, 1.0);
                dc.DrawText(text, new Point(x + 6, y + 80));
                dc.DrawRectangle(null, new Pen(Brushes.Gainsboro, 1), new Rect(x, y, cell, cell));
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
