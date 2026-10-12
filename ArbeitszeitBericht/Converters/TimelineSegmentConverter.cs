using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using ArbeitszeitBericht.Models;

namespace ArbeitszeitBericht.Converters
{
    /// <summary>
    /// Builds one HALF of the track-segment line connecting two consecutive timeline nodes.
    ///
    /// Each row is its own independently-sized Grid, so a single element can never paint
    /// past its own row's bottom edge to physically reach the next row's node - WPF layout
    /// doesn't allow a child to overflow its container that way. Instead, the "line from
    /// circle to circle" is built from two pieces that each stay fully inside their own row:
    ///   - This row's BOTTOM half: from this entry's node down to this row's bottom edge.
    ///   - The NEXT row's TOP half: from that row's top edge down to that entry's node.
    /// Stacked (with the existing tiny inter-row gap bridged), the two pieces line up into
    /// what reads as one continuous line - even though structurally they're two separate
    /// Border.Backgrounds in two separate rows.
    ///
    /// Because each piece only covers half the visual distance between the two nodes, each
    /// one only covers HALF of the total color transition too - otherwise the line would go
    /// through the full color change twice (once per half) and look wrong at the midpoint.
    /// So every piece's gradient runs to/from the ARITHMETIC MIDPOINT color between the two
    /// entries involved, not the far entry's full color: the bottom half of row N goes from
    /// this entry's color to the midpoint of (this entry, next entry); the top half of row
    /// N+1 goes from that SAME midpoint down to the next entry's color. The two pieces meet
    /// at the row boundary with identical colors on both sides, so there's no seam, and
    /// together they form one smooth top-to-bottom transition from node-color to node-color.
    ///
    /// Bind, in order: the current row's Project, the neighbor row (PreviousEntry for "Top",
    /// NextEntry for "Bottom"; null = no neighbor), the neighbor's Project (only so the segment
    /// repaints when the neighbor's project changes), then the four theme colors the node itself
    /// uses (DefaultColor/PauseColor/FeierabendColor/ProjectColor - pass BorderColor,
    /// SecondaryTextColor, ErrorColor, PrimaryColor via DynamicResource-backed anchor elements,
    /// see TextEditorControl.xaml). Binding the projects (not the row object) also repaints the
    /// segment when a row's project is edited, which the old row-object binding never did.
    /// Passing the theme colors in as bound values, rather than looking them up once in
    /// code, is what makes the segment repaint automatically when the user switches themes.
    ///
    /// ConverterParameter selects which half this binding produces: "Top" or "Bottom".
    ///   - "Bottom" (this row): gradient from THIS entry's color to the (this, next)
    ///     midpoint. Transparent when there is no next entry (last row - no line below it).
    ///   - "Top" (this row): gradient from the (previous, this) midpoint to THIS entry's
    ///     color. Transparent when there is no previous entry (first row - no line above it).
    /// </summary>
    public class TimelineSegmentConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            // No neighbor (first row for "Top", last row for "Bottom") means no line on that side.
            if (values.Length < 7
                || values[1] is not TimeEntryItem neighbor
                || values[3] is not Color defaultColor
                || values[4] is not Color pauseColor
                || values[5] is not Color feierabendColor
                || values[6] is not Color projectColor)
            {
                return Brushes.Transparent;
            }

            bool isTopHalf = string.Equals(parameter as string, "Top", StringComparison.OrdinalIgnoreCase);
            string currentProject = values[0] as string ?? string.Empty;

            // Same rules as TimeEntryItem.IsPause / IsFeierabend / IsNormalProject.
            Color ResolveColor(string project) =>
                project.Equals("Pause", StringComparison.OrdinalIgnoreCase) ? pauseColor
                : project.Equals("Feierabend", StringComparison.OrdinalIgnoreCase) ? feierabendColor
                : !string.IsNullOrWhiteSpace(project) ? projectColor
                : defaultColor;

            Color Midpoint(Color a, Color b) => Color.FromArgb(
                (byte)((a.A + b.A) / 2),
                (byte)((a.R + b.R) / 2),
                (byte)((a.G + b.G) / 2),
                (byte)((a.B + b.B) / 2));

            Color startColor;
            Color endColor;

            Color currentColor = ResolveColor(currentProject);
            Color neighborColor = ResolveColor(neighbor.Project ?? string.Empty);

            if (isTopHalf)
            {
                // Top half: runs from the (previous, this) midpoint down to this entry's node.
                startColor = Midpoint(neighborColor, currentColor);
                endColor = currentColor;
            }
            else
            {
                // Bottom half: runs from this entry's node down to the (this, next) midpoint.
                startColor = currentColor;
                endColor = Midpoint(currentColor, neighborColor);
            }

            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1),
            };
            brush.GradientStops.Add(new GradientStop(startColor, 0.0));
            brush.GradientStops.Add(new GradientStop(endColor, 1.0));
            brush.Freeze();
            return brush;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
