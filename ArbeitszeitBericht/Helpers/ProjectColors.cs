using System.Windows.Media;

namespace ArbeitszeitBericht.Helpers
{
    /// <summary>
    /// The project color palette (the Visuell charts and the live tracker's timeline). <see cref="ForName"/> gives
    /// a project the same color every time (a stable hash of the name), so a project keeps its color all day.
    /// </summary>
    public static class ProjectColors
    {
        public static readonly IReadOnlyList<string> PaletteHex = new[]
        {
            "#4F46E5", "#10B981", "#F59E0B", "#EF4444", "#8B5CF6",
            "#EC4899", "#06B6D4", "#14B8A6", "#F97316", "#3B82F6"
        };

        /// <summary>The Windows 98 theme: the default chart series fills of Office 97, same count and order of use.</summary>
        public static readonly IReadOnlyList<string> RetroPaletteHex = new[]
        {
            "#9999FF", "#993366", "#FFFFCC", "#CCFFFF", "#660066",
            "#FF8080", "#0066CC", "#CCCCFF", "#000080", "#FF00FF"
        };

        /// <summary>The Frutiger Aero theme: vivid sky, grass, sun and water colours, same count and order of use.</summary>
        public static readonly IReadOnlyList<string> AeroPaletteHex = new[]
        {
            "#1E9BE0", "#5DBB2F", "#F5A623", "#E8533A", "#8E5CD9",
            "#E25AA8", "#17B8C4", "#2EAD6B", "#FF7F2A", "#3D6FE0"
        };

        private static SolidColorBrush[] ToBrushes(IReadOnlyList<string> hexes) => hexes.Select(hex =>
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }).ToArray();

        private static readonly SolidColorBrush[] ModernBrushes = ToBrushes(PaletteHex);
        private static readonly SolidColorBrush[] RetroBrushes = ToBrushes(RetroPaletteHex);

        private static readonly SolidColorBrush[] AeroBrushes = ToBrushes(AeroPaletteHex);

        private static SolidColorBrush[] Brushes => App.IsRetroTheme ? RetroBrushes : App.IsAeroTheme ? AeroBrushes : ModernBrushes;

        /// <summary>Index into the palette for a project name (case-insensitive, stable across runs).</summary>
        public static int IndexFor(string? projectName)
        {
            // FNV-1a over the lower-cased name: string.GetHashCode is randomized per process.
            uint hash = 2166136261;
            foreach (char c in (projectName ?? string.Empty).Trim().ToLowerInvariant())
            {
                hash = (hash ^ c) * 16777619;
            }
            return (int)(hash % (uint)PaletteHex.Count);
        }

        /// <summary>The frozen palette brush for a project name.</summary>
        public static SolidColorBrush ForName(string? projectName) => Brushes[IndexFor(projectName)];

        /// <summary>The frozen palette brush at a position (wraps around), e.g. by rank in a chart.</summary>
        public static SolidColorBrush ForIndex(int index) => Brushes[index % Brushes.Length];

        /// <summary>Neutral grey (not in any palette) for the combined "Weitere N Projekte" segment of the Visuell chart, per theme.</summary>
        public const string OtherHex = "#94A3B8", RetroOtherHex = "#808080", AeroOtherHex = "#9AABBD";

        private static readonly SolidColorBrush ModernOther = ToBrushes(new[] { OtherHex })[0];
        private static readonly SolidColorBrush RetroOther = ToBrushes(new[] { RetroOtherHex })[0];
        private static readonly SolidColorBrush AeroOther = ToBrushes(new[] { AeroOtherHex })[0];

        /// <summary>The frozen brush of the combined "Weitere N Projekte" segment.</summary>
        public static SolidColorBrush Other => App.IsRetroTheme ? RetroOther : App.IsAeroTheme ? AeroOther : ModernOther;
    }
}
