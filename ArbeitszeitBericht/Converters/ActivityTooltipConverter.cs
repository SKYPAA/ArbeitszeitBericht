using System.Globalization;
using System.Windows.Data;
using ArbeitszeitBericht.Models;

namespace ArbeitszeitBericht.Converters
{
    /// <summary>
    /// Builds the activity-timeline bar's tooltip text for one row: either "no data" (feature
    /// just enabled / this entry predates it / genuinely zero keystrokes recorded) or the
    /// row's activity relative to the day's busiest interval, as a percentage.
    /// </summary>
    public class ActivityTooltipConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is not TimeEntryItem item || !item.HasActivityData)
            {
                return "Keine Aktivitätsdaten für diesen Zeitraum";
            }

            return $"Aktivität: {item.ActivityFraction:P0} der Tagesspitze";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
