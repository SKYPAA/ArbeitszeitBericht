using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace ArbeitszeitBericht.Converters
{
    /// <summary>
    /// True -> a fixed-pixel GridLength (from ConverterParameter, e.g. "20"; defaults to 20
    /// if missing/unparsable). False -> GridLength(0), i.e. the column disappears entirely.
    ///
    /// Exists specifically to let a ColumnDefinition.Width react to a plain bool
    /// DependencyProperty (TextEditorControl.ShowActivityTimeline). ColumnDefinition isn't
    /// part of the visual tree, so RelativeSource={RelativeSource AncestorType=...} - which
    /// works fine for ordinary FrameworkElements elsewhere in this same file (see
    /// ShowNodeShadow/ShowTimelineGradient DataTriggers) - can't reach it. The workaround
    /// (see TextEditorControl.xaml's ShowActivityAnchor) is a zero-size FrameworkElement
    /// whose Tag picks up the DP via a normal RelativeSource binding, referenced here via
    /// ElementName instead - the same anchor trick already used for the theme-color
    /// DynamicResource bindings a few lines above it.
    /// </summary>
    public class BooleanToGridLengthConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool show = value is bool b && b;
            if (!show)
            {
                return new GridLength(0);
            }

            double width = 20;
            if (parameter != null && double.TryParse(parameter.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
            {
                width = parsed;
            }

            return new GridLength(width);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
