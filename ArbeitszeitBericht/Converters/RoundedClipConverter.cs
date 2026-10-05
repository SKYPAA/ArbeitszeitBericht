using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace ArbeitszeitBericht.Converters
{
    /// <summary>
    /// Builds a rounded-rectangle clip geometry from an element's actual size, so that
    /// square-cornered children (e.g. DataGridColumnHeader) don't overflow a parent
    /// Border's rounded corners. Bind ActualWidth and ActualHeight as the two values;
    /// pass the corner radius (matching the Border's CornerRadius) as the ConverterParameter -
    /// or, when the radius is not a constant (it follows the layout), bind it as an optional third
    /// value (a double, e.g. the Border's CornerRadius.TopLeft), which then takes precedence.
    /// </summary>
    public class RoundedClipConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values.Length < 2 || !(values[0] is double width) || !(values[1] is double height))
            {
                return Binding.DoNothing;
            }

            if (width <= 0 || height <= 0 || double.IsNaN(width) || double.IsNaN(height))
            {
                return Binding.DoNothing;
            }

            double radius = 0;
            if (parameter != null)
            {
                double.TryParse(System.Convert.ToString(parameter, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out radius);
            }

            if (values.Length >= 3 && values[2] is double boundRadius && boundRadius >= 0 && !double.IsNaN(boundRadius))
            {
                radius = boundRadius;
            }

            return new RectangleGeometry(new Rect(0, 0, width, height), radius, radius);
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
