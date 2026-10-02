using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace ArbeitszeitBericht.Converters
{
    /// <summary>
    /// Turns a single 0..1 activity fraction (TimeEntryItem.ActivityFraction - this row's
    /// keystrokes/minute, normalized against the day's busiest interval) into the Star
    /// GridLength for one half of a two-row Grid: an "Empty" row on top and a "Fill" row on
    /// the bottom, so the fill Border in the bottom row visually occupies exactly `fraction`
    /// of the available height - a bottom-anchored bar that grows with activity, entirely
    /// within whatever height this row's Grid actually ends up with (see
    /// TextEditorControl.xaml's activity-timeline column). Mirrors the Star-based
    /// proportional-bar technique AnalyticsControl.xaml.cs already uses for its own
    /// percentage bars (PercentageGridLength/RemainingGridLength).
    ///
    /// ConverterParameter selects which half this binding produces: "Fill" or "Empty".
    /// </summary>
    public class ActivityFractionToGridLengthConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            double fraction = value is double d ? Math.Clamp(d, 0.0, 1.0) : 0.0;
            bool isFill = string.Equals(parameter as string, "Fill", StringComparison.OrdinalIgnoreCase);
            double star = isFill ? fraction : 1.0 - fraction;
            return new GridLength(Math.Max(star, 0.0), GridUnitType.Star);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
