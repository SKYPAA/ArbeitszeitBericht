using System.Collections;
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
    /// Bind, in order: the current TimeEntryItem, the ItemsControl's full Items collection,
    /// then the four theme colors the node itself uses (DefaultColor/PauseColor/
    /// FeierabendColor/ProjectColor - pass BorderColor, SecondaryTextColor, ErrorColor,
    /// PrimaryColor via DynamicResource-backed anchor elements, see TextEditorControl.xaml).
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
            if (values.Length < 6
                || values[0] is not TimeEntryItem current
                || values[1] is not IEnumerable items
                || values[2] is not Color defaultColor
                || values[3] is not Color pauseColor
                || values[4] is not Color feierabendColor
                || values[5] is not Color projectColor)
            {
                return Brushes.Transparent;
            }

            bool isTopHalf = string.Equals(parameter as string, "Top", StringComparison.OrdinalIgnoreCase);

            var list = items.Cast<TimeEntryItem>().ToList();
            int index = list.IndexOf(current);
            if (index < 0)
            {
                return Brushes.Transparent;
            }

            Color ResolveColor(TimeEntryItem item) => item.IsPause ? pauseColor
                : item.IsFeierabend ? feierabendColor
                : item.IsNormalProject ? projectColor
                : defaultColor;

            Color Midpoint(Color a, Color b) => Color.FromArgb(
                (byte)((a.A + b.A) / 2),
                (byte)((a.R + b.R) / 2),
                (byte)((a.G + b.G) / 2),
                (byte)((a.B + b.B) / 2));

            Color startColor;
            Color endColor;

            if (isTopHalf)
            {
                // Top half: runs from the (previous, this) midpoint down to this entry's
                // node. No previous entry (first row) means no line above this node.
                if (index == 0)
                {
                    return Brushes.Transparent;
                }

                var previous = list[index - 1];
                startColor = Midpoint(ResolveColor(previous), ResolveColor(current));
                endColor = ResolveColor(current);
            }
            else
            {
                // Bottom half: runs from this entry's node down to the (this, next)
                // midpoint. No next entry (last row) means no line below this node.
                if (index >= list.Count - 1)
                {
                    return Brushes.Transparent;
                }

                var next = list[index + 1];
                startColor = ResolveColor(current);
                endColor = Midpoint(ResolveColor(current), ResolveColor(next));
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
