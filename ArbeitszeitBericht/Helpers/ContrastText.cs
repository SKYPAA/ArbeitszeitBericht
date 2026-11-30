using System.Windows.Media;

namespace ArbeitszeitBericht.Helpers
{
    /// <summary>Picks black or white text for a colored surface that is not part of the theme (e.g. the heatmap colors).</summary>
    public static class ContrastText
    {
        private static readonly Color Dark = Color.FromRgb(0x11, 0x18, 0x27);
        private static readonly Color Light = Colors.White;

        /// <summary>The text color (near-black or white, frozen brush) with the better WCAG contrast against <paramref name="background"/>.</summary>
        public static SolidColorBrush On(Color background)
        {
            double bg = Luminance(background);
            double withLight = (1.0 + 0.05) / (bg + 0.05);
            double withDark = (bg + 0.05) / (Luminance(Dark) + 0.05);
            var brush = new SolidColorBrush(withLight >= withDark ? Light : Dark);
            brush.Freeze();
            return brush;
        }

        private static double Channel(byte value)
        {
            double c = value / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        private static double Luminance(Color c) => 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
    }
}
