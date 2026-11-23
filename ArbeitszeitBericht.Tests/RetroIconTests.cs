using ArbeitszeitBericht.Helpers;

namespace ArbeitszeitBericht.Tests;

/// <summary>The Windows 98 pixel icon set (Helpers/RetroIcons): complete, well-formed, one bitmap per meaning.</summary>
public class RetroIconTests
{
    [Fact]
    public void EveryIconKindHasAPixelBitmap()
    {
        foreach (IconKind kind in Enum.GetValues<IconKind>())
        {
            Assert.Contains(kind, RetroIcons.All);
        }
    }

    [Fact]
    public void BitmapsAre16By16PixelsOfHashAndDot_AndNotEmpty()
    {
        foreach (IconKind kind in Enum.GetValues<IconKind>())
        {
            var rows = RetroIcons.Rows(kind);
            Assert.Equal(RetroIcons.GridSize, rows.Count);
            foreach (string row in rows)
            {
                Assert.Equal(RetroIcons.GridSize, row.Length);
                Assert.True(row.All(c => c == '#' || c == '.'), $"{kind}: '{row}'");
            }
            Assert.True(rows.Any(r => r.Contains('#')), $"{kind} is empty");
        }
    }

    [Fact]
    public void GeometriesAreFrozenAndStayInsideTheGrid()
    {
        foreach (IconKind kind in Enum.GetValues<IconKind>())
        {
            var geometry = RetroIcons.Get(kind);
            Assert.True(geometry.IsFrozen, kind.ToString());
            var b = geometry.Bounds;
            Assert.True(b.Left >= 0 && b.Top >= 0 && b.Right <= RetroIcons.GridSize && b.Bottom <= RetroIcons.GridSize, $"{kind}: {b}");
        }
    }

    [Fact]
    public void NoTwoKindsShareABitmap_ExceptTheDocumentedAliases()
    {
        // Same rule as the modern set: the absence kinds deliberately repeat Clock / Flag.
        var allowed = new HashSet<IconKind> { IconKind.AbsenceTimeOff, IconKind.AbsenceHoliday };
        var seen = new Dictionary<string, IconKind>();
        foreach (IconKind kind in Enum.GetValues<IconKind>())
        {
            string key = string.Join("|", RetroIcons.Rows(kind));
            if (seen.TryGetValue(key, out var other))
                Assert.True(allowed.Contains(kind) || allowed.Contains(other), $"{kind} duplicates {other}");
            else
                seen[key] = kind;
        }
    }
}
