using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace ArbeitszeitBericht.Converters
{
    /// <summary>
    /// Drives the hover background of a sidebar nav item's own Border.
    /// values[0]: bool IsMouseOver (the button itself, via RelativeSource TemplatedParent).
    /// values[1]: either the "is this item currently active/selected" bool directly
    ///            (e.g. an EditorTabItem's IsSelected), or a string to compare against
    ///            ConverterParameter (e.g. the Window's ActiveNavView compared to this
    ///            button's view name).
    ///
    /// While the item is the active/selected one, this deliberately returns Transparent
    /// even on hover: the selected item's highlight (fill + colored border) is painted by
    /// the separate sliding "NavSlidingIndicator" pill sitting behind the button. If the
    /// button painted its own opaque hover background on top of that indicator, it would
    /// hide the indicator's border while hovering the already-selected tab.
    /// </summary>
    public class NavItemHoverBackgroundConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            bool isMouseOver = values.Length > 0 && values[0] is bool b0 && b0;

            bool isActive = false;
            if (values.Length > 1)
            {
                if (values[1] is bool b1)
                {
                    isActive = b1;
                }
                else if (values[1] is string s)
                {
                    string? param = parameter as string;
                    isActive = param != null && string.Equals(s, param, StringComparison.Ordinal);
                }
            }

            if (isMouseOver && !isActive)
            {
                return Application.Current.TryFindResource("ControlHoverBrush") as Brush ?? Brushes.Transparent;
            }

            return Brushes.Transparent;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
