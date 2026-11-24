using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace ArbeitszeitBericht.Helpers
{
    /// <summary>
    /// The Frutiger Aero icon set (FRUTIGER_AERO_THEME_PLAN.md, "Icons"): one full-colour Windows Vista / 7 style
    /// illustration per <see cref="IconKind"/>, drawn on the same 24 x 24 grid as the modern outlines - glossy orbs for
    /// the status icons, white paper, silver metal, a yellow folder, a blue globe and so on. Each icon is a stack of
    /// layers (a path, a paint, an optional outline); <see cref="Get"/> builds it once per colour and state as a frozen
    /// <see cref="Drawing"/>.
    /// <para>Three kinds of icon (<see cref="StyleOf"/>):</para>
    /// <list type="bullet">
    /// <item><b>Glyph</b> - window and control chrome (close, minimize, chevrons, grip, ...). These stay a monochrome
    /// gel in the colour of the surrounding text, like the glyphs on Windows 7 caption buttons; <c>Icon</c> draws them
    /// itself and this class has no drawing for them.</item>
    /// <item><b>Tinted</b> - the absence categories: the modern outline as a glossy gel in the caller's colour (the
    /// palette and the calendar colour-code the categories, so the colour must survive).</item>
    /// <item><b>Illustrated</b> - everything else: fixed colours, the caller's <c>Fill</c> is ignored (as in Vista, an
    /// icon kept its own colours on a selection or a hover).</item>
    /// </list>
    /// A disabled icon is drawn grey and half transparent. Nothing here animates; the drawings are frozen and shared.
    /// </summary>
    public static class AeroIcons
    {
        public enum IconStyle { Glyph, Tinted, Illustrated }

        // ---- paints -------------------------------------------------------------------------------------------------

        private abstract record Paint;
        private sealed record SolidPaint(Color Color) : Paint;
        /// <summary>Evenly spaced stops from top to bottom (or left to right) of the shape's bounds.</summary>
        private sealed record LinearPaint(Color[] Stops, bool Horizontal) : Paint;
        /// <summary>A lit sphere: light near the upper left, the colour in the middle, deep at the rim.</summary>
        private sealed record SpherePaint(Color Light, Color Mid, Color Deep) : Paint;
        /// <summary>White gloss over the upper half of the shape, nothing below.</summary>
        private sealed record GlossPaint(byte TopAlpha) : Paint;
        /// <summary>White shine fading out over the whole shape (highlight ellipses).</summary>
        private sealed record ShinePaint(byte TopAlpha) : Paint;
        /// <summary>A gel of the caller's colour.</summary>
        private sealed record TintPaint : Paint;
        /// <summary>A darker shade of the caller's colour (outline of a tinted icon).</summary>
        private sealed record TintEdgePaint : Paint;

        private sealed record Layer(string Path, Paint? Fill, Paint? Stroke = null, double StrokeWidth = 0.8);

        private static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);
        private static Paint Solid(string hex) => new SolidPaint(C(hex));
        private static Paint V(params string[] hex) => new LinearPaint(hex.Select(C).ToArray(), false);
        private static Paint H(params string[] hex) => new LinearPaint(hex.Select(C).ToArray(), true);
        private static Paint Sphere(string light, string mid, string deep) => new SpherePaint(C(light), C(mid), C(deep));
        private static readonly Paint Gloss = new GlossPaint(0x99);
        private static readonly Paint Shine = new ShinePaint(0xC8);
        private static readonly Paint Tint = new TintPaint();
        private static readonly Paint TintEdge = new TintEdgePaint();

        private static Layer L(string path, Paint? fill, string? stroke = null, double width = 0.8) =>
            new(path, fill, stroke == null ? null : Solid(stroke), width);

        // The shared materials of the set.
        private static readonly Paint Paper = V("#FFFFFF", "#E3EAF2");
        private const string PaperEdge = "#6E8296";
        private static readonly Paint Silver = H("#9AA6B2", "#F2F5F8", "#A3AEBA");
        private const string SilverEdge = "#56626E";
        private static readonly Paint BlueGel = V("#9AD8FF", "#1F78D1");
        private const string BlueEdge = "#0E4685";
        private static readonly Paint GreenGel = V("#B2EE7C", "#3C9B16");
        private const string GreenEdge = "#22600B";
        private static readonly Paint OrangeGel = V("#FFD98A", "#E8890C");
        private const string OrangeEdge = "#8A4E00";
        private static readonly Paint RedGel = V("#FF9C88", "#C9301F");
        private const string RedEdge = "#7A1508";
        private static readonly Paint BlueOrb = Sphere("#B5E4FF", "#2D8AE0", "#0D4A9E");
        private static readonly Paint GreenOrb = Sphere("#D2F7AE", "#43AC1F", "#1D650B");
        private static readonly Paint RedOrb = Sphere("#FFB7AA", "#DA3A2B", "#8A1307");

        // ---- geometry helpers (24 x 24 grid, invariant culture) ---------------------------------------------------

        private static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        private static string Circle(double cx, double cy, double r) => Ellipse(cx, cy, r, r);

        private static string Ellipse(double cx, double cy, double rx, double ry) =>
            $"M{F(cx - rx)},{F(cy)}A{F(rx)},{F(ry)} 0 1 1 {F(cx + rx)},{F(cy)}A{F(rx)},{F(ry)} 0 1 1 {F(cx - rx)},{F(cy)}Z";

        private static string RoundRect(double x, double y, double w, double h, double r) =>
            $"M{F(x + r)},{F(y)}H{F(x + w - r)}A{F(r)},{F(r)} 0 0 1 {F(x + w)},{F(y + r)}V{F(y + h - r)}" +
            $"A{F(r)},{F(r)} 0 0 1 {F(x + w - r)},{F(y + h)}H{F(x + r)}A{F(r)},{F(r)} 0 0 1 {F(x)},{F(y + h - r)}" +
            $"V{F(y + r)}A{F(r)},{F(r)} 0 0 1 {F(x + r)},{F(y)}Z";

        /// <summary>A four-pointed sparkle.</summary>
        private static string Sparkle(double cx, double cy, double r)
        {
            double k = r * 0.28;
            return $"M{F(cx)},{F(cy - r)}L{F(cx + k)},{F(cy - k)}L{F(cx + r)},{F(cy)}L{F(cx + k)},{F(cy + k)}" +
                   $"L{F(cx)},{F(cy + r)}L{F(cx - k)},{F(cy + k)}L{F(cx - r)},{F(cy)}L{F(cx - k)},{F(cy - k)}Z";
        }

        /// <summary>A glossy orb with a white symbol on it (the Vista status icons).</summary>
        private static Layer[] Orb(Paint sphere, string edge, string glyph) => new[]
        {
            L(Circle(12, 12, 9.6), sphere, edge, 0.9),
            L(glyph, Solid("#FFFFFF"), "#59000000", 0.5),
            L(Ellipse(12, 7.5, 6.5, 4.1), Shine)
        };

        /// <summary>A database cylinder from x0 to x1, with its top at <paramref name="top"/> and bands.</summary>
        private static Layer[] Cylinder(double x0, double x1, double top, double bottom, double ry, params double[] bands)
        {
            double cx = (x0 + x1) / 2, rx = (x1 - x0) / 2;
            var layers = new List<Layer>
            {
                L($"M{F(x0)},{F(top)}V{F(bottom)}A{F(rx)},{F(ry)} 0 0 0 {F(x1)},{F(bottom)}V{F(top)}Z",
                    H("#4F7DB3", "#DCEBFA", "#5D8CC2"), "#2F5683", 0.7)
            };
            foreach (double y in bands)
            {
                layers.Add(L($"M{F(x0)},{F(y)}A{F(rx)},{F(ry)} 0 0 0 {F(x1)},{F(y)}", null, "#3E6A9C", 0.6));
            }
            layers.Add(L(Ellipse(cx, top, rx, ry), V("#F6FBFF", "#B6D2EE"), "#2F5683", 0.7));
            return layers.ToArray();
        }

        /// <summary>A page with a coloured header and two rings (calendar sheets).</summary>
        private static Layer[] CalendarSheet(Paint header, string headerEdge) => new[]
        {
            L(RoundRect(3.4, 4.4, 17.2, 16.8, 1.6), Paper, PaperEdge),
            L("M3.4,6C3.4,5.1 4.1,4.4 5,4.4H19C19.9,4.4 20.6,5.1 20.6,6V9.2H3.4Z", header, headerEdge, 0.6),
            L("M3.6,6.2C3.6,5.3 4.2,4.7 5,4.7H19C19.8,4.7 20.4,5.3 20.4,6.2V6.8H3.6Z", Shine),
            L(RoundRect(6.6, 2.6, 1.8, 4.2, 0.9) + RoundRect(15.6, 2.6, 1.8, 4.2, 0.9), Silver, SilverEdge, 0.5)
        };

        /// <summary>An outline of the modern set filled with fixed colours, an edge and a gloss.</summary>
        private static Layer[] Shaped(IconKind outline, Paint fill, string edge, double width = 0.7)
        {
            string path = Icons.Get(outline).ToString(CultureInfo.InvariantCulture);
            return new[] { L(path, fill, edge, width), L(path, Gloss) };
        }

        private static Layer[] Concat(params Layer[][] parts) => parts.SelectMany(p => p).ToArray();

        // ---- the set ------------------------------------------------------------------------------------------------

        private static readonly HashSet<IconKind> Glyphs = new()
        {
            IconKind.Close, IconKind.Minimize, IconKind.Maximize, IconKind.Resize, IconKind.Grip,
            IconKind.ChevronLeft, IconKind.ChevronRight, IconKind.Smooth, IconKind.Step
        };

        private static readonly HashSet<IconKind> Tinted = new()
        {
            IconKind.AbsenceVacation, IconKind.AbsenceSchool, IconKind.AbsenceSick,
            IconKind.AbsenceTimeOff, IconKind.AbsenceHoliday, IconKind.AbsenceOther
        };

        private static readonly Lazy<Dictionary<IconKind, Layer[]>> Specs = new(BuildSpecs);

        private static Dictionary<IconKind, Layer[]> BuildSpecs()
        {
            var s = new Dictionary<IconKind, Layer[]>();

            // Status orbs
            s[IconKind.Add] = Orb(GreenOrb, "#1A5409", "M10.6,6.6H13.4V10.6H17.4V13.4H13.4V17.4H10.6V13.4H6.6V10.6H10.6Z");
            s[IconKind.Check] = Orb(GreenOrb, "#1A5409", "M6.8,12.4L8.8,10.5L10.9,12.6L15.3,7.9L17.3,9.8L10.9,16.4Z");
            s[IconKind.Play] = Orb(GreenOrb, "#1A5409", "M9.9,7.4L16.8,12L9.9,16.6Z");
            s[IconKind.Info] = Orb(BlueOrb, "#0A3A78", "M10.8,10.2H13.2V17.2H10.8Z" + Circle(12, 7.5, 1.45));
            s[IconKind.Help] = Orb(BlueOrb, "#0A3A78",
                "M12,6.2C14.3,6.2 15.9,7.6 15.9,9.6C15.9,11.1 15,11.9 14,12.5C13.3,12.9 13.1,13.2 13.1,13.9V14.4H10.9V13.7" +
                "C10.9,12.4 11.5,11.7 12.5,11.1C13.3,10.6 13.6,10.3 13.6,9.7C13.6,9 13,8.4 12,8.4C11,8.4 10.4,9 10.3,9.9H8.1" +
                "C8.2,7.6 9.8,6.2 12,6.2Z" + Circle(12, 16.8, 1.35));
            s[IconKind.Error] = Orb(RedOrb, "#6E0F05",
                "M7.9,9.8L9.8,7.9L12,10.1L14.2,7.9L16.1,9.8L13.9,12L16.1,14.2L14.2,16.1L12,13.9L9.8,16.1L7.9,14.2L10.1,12Z");

            s[IconKind.Warning] = new[]
            {
                L("M12,2.8C12.6,2.8 13.1,3.1 13.4,3.6L21.8,18.6C22.4,19.7 21.6,21 20.4,21H3.6C2.4,21 1.6,19.7 2.2,18.6" +
                  "L10.6,3.6C10.9,3.1 11.4,2.8 12,2.8Z", V("#FFF0A8", "#F5C52A", "#E89A00"), "#8F5E00", 0.8),
                L("M12,4.6L19.6,18.2C15.4,15.9 8.6,15.9 4.4,18.2Z", Gloss),
                L("M10.85,8.2H13.15L12.7,14.6H11.3Z" + Circle(12, 17.3, 1.25), Solid("#2A2A2A"))
            };

            // Editing
            s[IconKind.Edit] = new[]
            {
                L("M6,15L15.5,5.5L18.5,8.5L9,18Z", V("#FFE681", "#F0B323"), "#9A6B05", 0.6),
                L("M7.3,15.3L15.6,7L16.3,7.7L8,16Z", Solid("#90FFFFFF")),
                L("M3.5,20.5L6,15L9,18Z", V("#FAE6C2", "#D9B27A"), "#8A6A3A", 0.5),
                L("M3.5,20.5L4.55,18.2L5.8,19.45Z", Solid("#333B44")),
                L("M15.5,5.5L16.8,4.2L19.8,7.2L18.5,8.5Z", Silver, SilverEdge, 0.5),
                L("M16.8,4.2L17.6,3.4C18,3 18.6,3 19,3.4L20.6,5C21,5.4 21,6 20.6,6.4L19.8,7.2Z",
                  V("#F9BFCA", "#D9687F"), "#8F3446", 0.5)
            };
            s[IconKind.Delete] = new[]
            {
                L("M6,8.2H18L16.9,20C16.8,20.6 16.3,21 15.7,21H8.3C7.7,21 7.2,20.6 7.1,20Z",
                  H("#9FB8D2", "#EEF5FC", "#A9C0D8"), "#4D6886", 0.7),
                L("M9.2,10H10.4L10.7,19H9.6Z M11.4,10H12.6V19H11.4Z M13.6,10H14.8L14.4,19H13.3Z", Solid("#7090B2")),
                L("M7.7,9H8.6L9,19.6H8.4Z", Solid("#B0FFFFFF")),
                L("M9.6,5.4V4.2C9.6,3.6 10,3.2 10.6,3.2H13.4C14,3.2 14.4,3.6 14.4,4.2V5.4H13.1V4.5H10.9V5.4Z", Solid("#6F8BA9")),
                L(RoundRect(4.5, 5.4, 15, 2.7, 1.1), V("#F5F9FD", "#AFC4DA"), "#4D6886", 0.7)
            };
            s[IconKind.Search] = new[]
            {
                L("M13.6,15.4L15.4,13.6L21.2,19.4C21.7,19.9 21.7,20.7 21.2,21.2C20.7,21.7 19.9,21.7 19.4,21.2Z",
                  V("#66727F", "#1E252C"), "#14191E", 0.5),
                L(Circle(9.8, 9.8, 5), V("#D0F0FFFF", "#B08ACCF2")),
                L("F0 " + Circle(9.8, 9.8, 6.6) + Circle(9.8, 9.8, 5), V("#F7F9FB", "#8E9AA7"), "#4E5A66", 0.6),
                L(Ellipse(8.5, 7.7, 2.9, 1.7), Shine)
            };
            s[IconKind.Refresh] = Shaped(IconKind.Refresh, GreenGel, GreenEdge);
            s[IconKind.Undo] = Shaped(IconKind.Undo, BlueGel, BlueEdge);
            s[IconKind.Redo] = Shaped(IconKind.Redo, BlueGel, BlueEdge);
            s[IconKind.Copy] = new[]
            {
                L("M4,3.7C4,3.2 4.4,2.8 4.9,2.8H13.5C14,2.8 14.4,3.2 14.4,3.7V16.5H4.9C4.4,16.5 4,16.1 4,15.6Z", Paper, PaperEdge, 0.7),
                L("M8.6,7.7C8.6,7.2 9,6.8 9.5,6.8H16.4L20,10.4V20.3C20,20.8 19.6,21.2 19.1,21.2H9.5C9,21.2 8.6,20.8 8.6,20.3Z",
                  Paper, PaperEdge, 0.7),
                L("M16.4,6.8V10.4H20Z", V("#FFFFFF", "#C4D2E0"), PaperEdge, 0.6),
                L("M10.6,12.6H17.8V13.5H10.6Z M10.6,14.9H17.8V15.8H10.6Z M10.6,17.2H15.6V18.1H10.6Z", Solid("#7FA6D3"))
            };
            s[IconKind.Globe] = new[]
            {
                L(Circle(12, 12, 9.6), Sphere("#B5E8FF", "#2A8BDC", "#0C4A98"), "#0A3A78", 0.9),
                L("M7,5.6C8.6,4.8 10.4,5.1 11.2,6.4C11.8,7.5 10.6,8.6 9.5,8.9C8.6,9.2 8.7,10.7 7.6,11.2C6.5,11.6 5.2,10.6 4.9,9.3" +
                  "C5.3,7.9 6,6.6 7,5.6Z M13.4,11.2C14.8,10.7 16.7,11.2 17.6,12.4C18.3,13.5 17.5,15.2 16.3,15.9C15.4,16.5 15.2,18 14.2,18.7" +
                  "C13.4,17.6 13.3,16.3 12.6,15.4C11.8,14.4 12.1,11.9 13.4,11.2Z M5.6,15.2C6.6,15 7.6,15.6 8,16.6C8.3,17.5 7.8,18.6 7.1,19" +
                  "C6.2,18.1 5.6,16.8 5.6,15.2Z", V("#C2F08A", "#3F9C1B"), "#2D6E12", 0.4),
                L(Ellipse(12, 7.5, 6.5, 4.1), Shine)
            };
            s[IconKind.OpenExternal] = new[]
            {
                L(RoundRect(2.8, 5.5, 14.5, 14.5, 1), Paper, "#5E7590", 0.7),
                L("M2.8,6.5C2.8,5.95 3.25,5.5 3.8,5.5H16.3C16.85,5.5 17.3,5.95 17.3,6.5V8.6H2.8Z", V("#9AD5FA", "#2E7FCB")),
                L("M5,11H13V11.9H5Z M5,13.4H11.5V14.3H5Z M5,15.8H12.4V16.7H5Z", Solid("#9DB3CB")),
                L("M13.2,2.6H21.4V10.8L18.8,8.2L14.3,12.7L11.3,9.7L15.8,5.2Z", GreenGel, GreenEdge, 0.7)
            };
            s[IconKind.SwitchProject] = new[]
            {
                L("M3,6.4H13.6V3.8L19.6,8.1L13.6,12.4V9.8H3Z", BlueGel, BlueEdge, 0.7),
                L("M21,14.2H10.4V11.6L4.4,15.9L10.4,20.2V17.6H21Z", GreenGel, GreenEdge, 0.7)
            };

            // The working day
            s[IconKind.Break] = new[]
            {
                L("M8.6,6.4C7.6,5.4 9.6,4.4 8.6,2.8 M12.6,6.4C11.6,5.4 13.6,4.4 12.6,2.8", null, "#9FB3C8", 0.9),
                L("M2.5,19.3H19.5C19.5,20.4 17.5,21.2 11,21.2C4.5,21.2 2.5,20.4 2.5,19.3Z", Silver, SilverEdge, 0.5),
                L("F0 M16,9.3H18.2C19.8,9.3 21,10.5 21,12C21,13.5 19.8,14.7 18.2,14.7H15.8V13.2H18.2C19,13.2 19.5,12.7 19.5,12" +
                  "C19.5,11.3 19,10.8 18.2,10.8H16Z", V("#FFFFFF", "#CAD4DF"), "#6F7F90", 0.6),
                L("M4.5,8H16.5V13.5C16.5,16.3 14.3,18.5 11.5,18.5H9.5C6.7,18.5 4.5,16.3 4.5,13.5Z",
                  H("#D3DCE6", "#FFFFFF", "#C2CDD9"), "#6F7F90", 0.7),
                L("M5.3,8.8C5.3,8.2 8,7.9 10.5,7.9C13,7.9 15.7,8.2 15.7,8.8C15.7,9.5 13,9.9 10.5,9.9C8,9.9 5.3,9.5 5.3,8.8Z",
                  V("#A06C3E", "#4D2E14"))
            };
            s[IconKind.Finish] = new[]
            {
                L("M15.9,4.2H18.2V8.4L15.9,6.4Z", V("#E08A70", "#A23A22"), "#6E2010", 0.5),
                L("M5,11.4L12,5.4L19,11.4V20.6H5Z", V("#FFF8E6", "#E8D3A6"), "#8A6A3A", 0.7),
                L("M10.2,14.6H13.8V20.6H10.2Z", V("#B57A43", "#7A4A1F"), "#5A3412", 0.5),
                L("M6.6,12.9H9V15.3H6.6Z M15,12.9H17.4V15.3H15Z", V("#C8ECFF", "#4AA3E6"), "#2E5F8A", 0.5),
                L("M12,2.6L22.4,11.6L20.9,13.1L12,5.4L3.1,13.1L1.6,11.6Z", RedGel, RedEdge, 0.7)
            };
            s[IconKind.Flag] = new[]
            {
                L(RoundRect(4.6, 2.6, 1.9, 19, 0.6), Silver, SilverEdge, 0.5),
                L("M6.5,4C9.3,3 11.4,5.2 14.2,4.4C16,3.9 17.5,3.6 19.6,4.6V13C17.5,12 16,12.3 14.2,12.8C11.4,13.6 9.3,11.4 6.5,12.4Z",
                  RedGel, RedEdge, 0.7),
                L("M6.8,4.4C9.4,3.5 11.4,5.6 14.2,4.8C16,4.3 17.4,4 19.3,4.9V8.2C17.4,7.4 16,7.6 14.2,8.1C11.4,8.9 9.4,6.9 6.8,7.7Z", Shine)
            };
            s[IconKind.Clock] = new[]
            {
                L(Circle(12, 12, 9.8), Sphere("#FFFFFF", "#C9D2DC", "#7D8996"), "#4E5A66", 0.7),
                L(Circle(12, 12, 7.9), V("#FFFFFF", "#E4ECF5"), "#8C9AA8", 0.4),
                L("M11.5,4.8H12.5V6.4H11.5Z M11.5,17.6H12.5V19.2H11.5Z M4.8,11.5H6.4V12.5H4.8Z M17.6,11.5H19.2V12.5H17.6Z",
                  Solid("#5E6C7B")),
                L("M11.35,6.2H12.65V12.4H11.35Z M12.3,11.2L16.2,13.5L15.55,14.6L11.65,12.3Z", Solid("#1F2D3D")),
                L(Circle(12, 12, 1.1), Solid("#D23A2A")),
                L(Ellipse(12, 7.6, 6, 3.6), Shine)
            };
            s[IconKind.Overtime] = Shaped(IconKind.Overtime, V("#FFF5A6", "#F2A000"), "#9A5A00");
            s[IconKind.WorkWindow] = new[]
            {
                L("M12,2.5C8.4,2.5 5.5,5.4 5.5,9C5.5,11.3 6.7,13.3 8.5,14.5V16.5H15.5V14.5C17.3,13.3 18.5,11.3 18.5,9" +
                  "C18.5,5.4 15.6,2.5 12,2.5Z", Sphere("#FFFEE8", "#FFE680", "#F2B21E"), "#A27200", 0.7),
                L("M10,12.5L11,10L12,12.5L13,10L14,12.5", null, "#D9600A", 0.7),
                L(Ellipse(10.2, 6.4, 2.8, 1.8), Shine),
                L("M8.5,17H15.5V19.2C15.5,20.2 14.7,21 13.7,21H10.3C9.3,21 8.5,20.2 8.5,19.2Z", Silver, SilverEdge, 0.6),
                L("M8.6,18.4H15.4 M8.9,19.8H15.1", null, "#7C8894", 0.5)
            };

            // Navigation and data
            s[IconKind.Dashboard] = new[]
            {
                L(RoundRect(2.8, 3.4, 18.4, 17.2, 1.6), Paper, PaperEdge),
                L("M6,11.2H9V17.6H6Z", BlueGel, BlueEdge, 0.5),
                L("M10.5,7H13.5V17.6H10.5Z", GreenGel, GreenEdge, 0.5),
                L("M15,12.8H18V17.6H15Z", OrangeGel, OrangeEdge, 0.5),
                L("M5,17.6H19V18.4H5Z", Solid("#7D8FA3"))
            };
            var cells = new System.Text.StringBuilder();
            foreach (double y in new[] { 11.0, 14.2, 17.4 })
                foreach (double x in new[] { 5.8, 9.2, 12.6, 16.0 })
                    if (!(x == 12.6 && y == 14.2)) cells.Append(RoundRect(x, y, 2.2, 2.2, 0.3));
            s[IconKind.Calendar] = Concat(CalendarSheet(RedGel, RedEdge), new[]
            {
                L(cells.ToString(), Solid("#8FA9C6")),
                L(RoundRect(12.6, 14.2, 2.2, 2.2, 0.3), Solid("#2F86DD"))
            });
            s[IconKind.EmptyDay] = Concat(CalendarSheet(V("#EEF2F6", "#9CABBB"), SilverEdge), new[]
            {
                L("F0 " + Circle(12, 15.2, 3.1) + Circle(12, 15.2, 2), Solid("#9DB0C4"))
            });
            s[IconKind.Projects] = new[]
            {
                L("M2.5,6C2.5,5.2 3.1,4.6 3.9,4.6H9L10.8,6.5H20.1C20.9,6.5 21.5,7.1 21.5,7.9V18.6C21.5,19.4 20.9,20 20.1,20H3.9" +
                  "C3.1,20 2.5,19.4 2.5,18.6Z", V("#F2C55C", "#D89A1C"), "#9A6A10", 0.7),
                L("M4.6,7.8H19.4V13H4.6Z", V("#FFFFFF", "#E6ECF2"), "#9AA8B6", 0.4),
                L("M2.5,10.2C2.5,9.6 3,9.2 3.6,9.2H20.4C21,9.2 21.5,9.6 21.5,10.2V18.6C21.5,19.4 20.9,20 20.1,20H3.9" +
                  "C3.1,20 2.5,19.4 2.5,18.6Z", V("#FFE9A6", "#F2BC3E"), "#9A6A10", 0.7),
                L("M3.2,10.4C3.2,10.1 3.5,9.9 3.8,9.9H20.2C20.5,9.9 20.8,10.1 20.8,10.4V13.6H3.2Z", Shine)
            };
            s[IconKind.Settings] = Concat(Shaped(IconKind.Settings, V("#F6F9FC", "#9AA7B4"), "#535E69", 0.6), new[]
            {
                L(Circle(12, 12, 2.4), BlueOrb, BlueEdge, 0.5)
            });
            s[IconKind.Database] = Cylinder(4.5, 19.5, 6.4, 17.6, 3.1, 10.4, 14.2);
            s[IconKind.Backup] = Concat(Cylinder(2.8, 14.8, 11.4, 19.2, 2.4, 15.2), new[]
            {
                L("M15.6,2.6H19.6V7.6H22.2L17.6,12.8L13,7.6H15.6Z", GreenGel, GreenEdge, 0.7)
            });
            s[IconKind.Restore] = Concat(Cylinder(2.8, 14.8, 11.4, 19.2, 2.4, 15.2), new[]
            {
                L("M17.6,2.4L22.2,7.6H19.6V12.6H15.6V7.6H13Z", BlueGel, BlueEdge, 0.7)
            });
            s[IconKind.Optimize] = Concat(Shaped(IconKind.Optimize, V("#F8DE8A", "#C98F1C"), "#7A5308", 0.6), new[]
            {
                L(Sparkle(19, 16, 3), V("#FFFFFF", "#FFE27A"), "#B58A00", 0.4),
                L(Sparkle(21.2, 11.2, 1.4), V("#FFFFFF", "#FFE27A"), "#B58A00", 0.3)
            });
            var heat = new List<Layer> { L(RoundRect(3, 3, 18, 18, 1.6), Paper, PaperEdge) };
            string[,] heatColours =
            {
                { "#E5533D", "#F2A93B", "#F7D046" },
                { "#F2A93B", "#8BCB4C", "#3FA9F5" },
                { "#8BCB4C", "#3FA9F5", "#2C6FD1" }
            };
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 3; col++)
                {
                    var c = C(heatColours[row, col]);
                    var light = Color.FromRgb((byte)((c.R + 255) / 2), (byte)((c.G + 255) / 2), (byte)((c.B + 255) / 2));
                    heat.Add(new Layer(RoundRect(4.8 + col * 4.9, 4.8 + row * 4.9, 4.4, 4.4, 0.7),
                        new LinearPaint(new[] { light, c }, false), new SolidPaint(Color.FromArgb(0x80, 0, 0, 0)), 0.3));
                }
            s[IconKind.HeatMap] = heat.ToArray();

            // Themes
            s[IconKind.ThemeSystem] = new[]
            {
                L("M10,16.8H14L14.9,19.6H9.1Z", Silver, SilverEdge, 0.5),
                L(RoundRect(6.8, 19.3, 10.4, 1.9, 0.9), Silver, SilverEdge, 0.5),
                L(RoundRect(2.4, 3.6, 19.2, 13.4, 1.2), V("#4A5563", "#161C23"), "#0C1015", 0.6),
                L("M3.9,5.1H20.1V15.5H3.9Z", V("#8ADAF9", "#1E6CC0")),
                L("M3.9,13.2C8,10.6 13,12.6 20.1,9.4V11.4C13.5,14.3 8,12.8 3.9,15Z", Solid("#B0B6F08A")),
                L("M3.9,5.1H20.1V8.6C14,10 9,7.4 3.9,9.6Z", Solid("#40FFFFFF"))
            };
            var rays = new System.Text.StringBuilder();
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4, spread = 0.26;
                rays.Append($"M{F(12 + 10.6 * Math.Cos(a))},{F(12 + 10.6 * Math.Sin(a))}" +
                            $"L{F(12 + 6.4 * Math.Cos(a + spread))},{F(12 + 6.4 * Math.Sin(a + spread))}" +
                            $"L{F(12 + 6.4 * Math.Cos(a - spread))},{F(12 + 6.4 * Math.Sin(a - spread))}Z");
            }
            s[IconKind.ThemeLight] = new[]
            {
                L(rays.ToString(), V("#FFE66E", "#F29A00"), "#B56A00", 0.4),
                L(Circle(12, 12, 5.1), Sphere("#FFFCD8", "#FFC93A", "#F08A00"), "#B56A00", 0.6),
                L(Ellipse(11.4, 9.7, 3.1, 1.9), Shine)
            };
            s[IconKind.ThemeDark] = Concat(Shaped(IconKind.ThemeDark, V("#F4F7FF", "#A8B8DA"), "#4D5F85"), new[]
            {
                L(Sparkle(17.4, 4.6, 1.8) + Sparkle(20.4, 7.6, 1.2), V("#FFFBE0", "#FFD54A"), "#B58A00", 0.3)
            });
            s[IconKind.ThemeMidnight] = Shaped(IconKind.ThemeMidnight, V("#4A5360", "#0B0E12"), "#C9D3DE", 0.8);
            s[IconKind.ThemeWin98] = new[]
            {
                L("M2,3H22V21H2Z", Solid("#C0C0C0"), "#404040", 0.6),
                L("M2.6,3.6H21.4V4.2H3.2V20.4H2.6Z", Solid("#FFFFFF")),
                L("M3.4,4.6H20.6V8.2H3.4Z", H("#000080", "#1084D0")),
                L("M15.6,5.2H17.4V7.6H15.6Z M18,5.2H19.8V7.6H18Z", Solid("#C0C0C0")),
                L("M3.6,9.4H20.4V19.8H3.6Z", Solid("#FFFFFF"), "#808080", 0.5),
                L("M5.4,11.2H13V12.2H5.4Z M5.4,13.6H11V14.6H5.4Z", Solid("#404040"))
            };
            var bubble = Sphere("#38FFFFFF", "#5064C8F5", "#C82E9AE6");
            s[IconKind.ThemeAero] = new[]
            {
                L(Circle(10, 13.4, 8), bubble, "#3E8FCC", 0.6),
                L(Ellipse(7.2, 9.9, 2.8, 1.7), Shine),
                L(Circle(19, 4.8, 2.9), bubble, "#3E8FCC", 0.5),
                L(Ellipse(18.1, 3.8, 1.1, 0.7), Shine),
                L(Circle(20.4, 12.4, 1.4), bubble, "#3E8FCC", 0.4)
            };

            // Absence categories: tinted gels of the modern outline.
            foreach (var kind in Tinted)
            {
                string path = Icons.Get(kind).ToString(CultureInfo.InvariantCulture);
                s[kind] = new[] { new Layer(path, Tint, TintEdge, 0.7), new Layer(path, Gloss) };
            }
            return s;
        }

        // ---- public API ---------------------------------------------------------------------------------------------

        public static IconStyle StyleOf(IconKind kind) =>
            Glyphs.Contains(kind) ? IconStyle.Glyph : Tinted.Contains(kind) ? IconStyle.Tinted : IconStyle.Illustrated;

        /// <summary>The kinds that have a drawing (everything except the glyphs).</summary>
        public static IEnumerable<IconKind> All => Specs.Value.Keys;

        /// <summary>Number of layers of an icon (tests).</summary>
        public static int LayerCount(IconKind kind) => Specs.Value.TryGetValue(kind, out var layers) ? layers.Length : 0;

        private static readonly Dictionary<(IconKind, Color, bool), Drawing> Cache = new();

        /// <summary>
        /// The frozen drawing of an icon on the 24 x 24 grid, or null for a glyph. <paramref name="tint"/> is the
        /// colour a tinted icon takes (ignored by an illustrated one); <paramref name="disabled"/> draws it grey.
        /// </summary>
        public static Drawing? Get(IconKind kind, Color tint, bool disabled)
        {
            if (!Specs.Value.TryGetValue(kind, out var layers)) return null;
            if (!Tinted.Contains(kind)) tint = Colors.Transparent;   // one cache entry per state for illustrated icons
            var key = (kind, tint, disabled);
            lock (Cache)
            {
                if (Cache.TryGetValue(key, out var cached)) return cached;
            }

            Func<Color, Color> map = disabled ? Grey : c => c;
            var group = new DrawingGroup();
            foreach (var layer in layers)
            {
                var geometry = Geometry.Parse(layer.Path);
                Brush? fill = layer.Fill == null ? null : BuildBrush(layer.Fill, tint, map);
                Pen? pen = null;
                if (layer.Stroke != null)
                {
                    pen = new Pen(BuildBrush(layer.Stroke, tint, map), layer.StrokeWidth)
                    {
                        LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round
                    };
                }
                group.Children.Add(new GeometryDrawing(fill, pen, geometry));
            }
            group.Freeze();
            lock (Cache)
            {
                // Bounded: a handful of states per icon; a pathological tint source cannot grow it without limit.
                if (Cache.Count < 1024) Cache[key] = group;
            }
            return group;
        }

        private static Color Grey(Color c)
        {
            byte l = (byte)Math.Round(0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B);
            l = (byte)(l + (255 - l) * 0.25);   // a little lighter, like a disabled Vista icon
            return Color.FromArgb((byte)(c.A / 2), l, l, l);
        }

        private static Color Lerp(Color from, Color to, double t) => Color.FromArgb(
            from.A,
            (byte)Math.Round(from.R + (to.R - from.R) * t),
            (byte)Math.Round(from.G + (to.G - from.G) * t),
            (byte)Math.Round(from.B + (to.B - from.B) * t));

        private static Brush BuildBrush(Paint paint, Color tint, Func<Color, Color> map)
        {
            Brush brush;
            switch (paint)
            {
                case SolidPaint p:
                    brush = new SolidColorBrush(map(p.Color));
                    break;
                case LinearPaint p:
                {
                    var stops = new GradientStopCollection();
                    for (int i = 0; i < p.Stops.Length; i++)
                        stops.Add(new GradientStop(map(p.Stops[i]), p.Stops.Length == 1 ? 0 : (double)i / (p.Stops.Length - 1)));
                    brush = new LinearGradientBrush(stops, new Point(0, 0), p.Horizontal ? new Point(1, 0) : new Point(0, 1));
                    break;
                }
                case SpherePaint p:
                    brush = new RadialGradientBrush(new GradientStopCollection
                    {
                        new GradientStop(map(p.Light), 0),
                        new GradientStop(map(p.Mid), 0.55),
                        new GradientStop(map(p.Deep), 1)
                    })
                    {
                        GradientOrigin = new Point(0.36, 0.3), Center = new Point(0.45, 0.42), RadiusX = 0.62, RadiusY = 0.62
                    };
                    break;
                case GlossPaint p:
                    brush = new LinearGradientBrush(new GradientStopCollection
                    {
                        new GradientStop(map(Color.FromArgb(p.TopAlpha, 255, 255, 255)), 0),
                        new GradientStop(map(Color.FromArgb((byte)(p.TopAlpha / 4), 255, 255, 255)), 0.48),
                        new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.5),
                        new GradientStop(Color.FromArgb(0, 255, 255, 255), 1)
                    }, new Point(0, 0), new Point(0, 1));
                    break;
                case ShinePaint p:
                    brush = new LinearGradientBrush(
                        map(Color.FromArgb(p.TopAlpha, 255, 255, 255)), Color.FromArgb(0, 255, 255, 255), new Point(0, 0), new Point(0, 1));
                    break;
                case TintPaint:
                    brush = new LinearGradientBrush(new GradientStopCollection
                    {
                        new GradientStop(map(Lerp(tint, Colors.White, 0.4)), 0),
                        new GradientStop(map(tint), 0.55),
                        new GradientStop(map(Lerp(tint, Colors.Black, 0.15)), 1)
                    }, new Point(0, 0), new Point(0, 1));
                    break;
                case TintEdgePaint:
                    brush = new SolidColorBrush(map(Lerp(tint, Colors.Black, 0.45)));
                    break;
                default:
                    throw new InvalidOperationException(paint.GetType().Name);
            }
            brush.Freeze();
            return brush;
        }
    }
}
