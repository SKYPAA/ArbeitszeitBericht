using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace ArbeitszeitBericht.Converters
{
    /// <summary>
    /// Drives the duration badge's Background/BorderBrush in TextEditorControl (idle / hover /
    /// warning), the same MultiBinding-driven-by-converter approach already used for the sidebar
    /// nav's hover background (see NavItemHoverBackgroundConverter) - triggers on this particular
    /// Border turned out to be unreliable (a MultiTrigger Condition on the object-typed Tag
    /// property compares against the literal string "True" rather than a converted bool, so it
    /// never matched a Tag bound to an actual bool), so this sidesteps that trigger machinery
    /// entirely and just computes the brush directly.
    ///
    /// values[0]: bool IsMouseOver (the Border itself, via RelativeSource Self).
    /// values[1]: bool IsCopyableDuration (this row's TimeEntryItem.IsCopyableDuration).
    /// values[2]: bool IsDurationWarning (this row's TimeEntryItem.IsDurationWarning).
    /// ConverterParameter: "Background" or "BorderBrush" - which resource set to pick from.
    ///
    /// Precedence: warning beats hover beats idle, matching the order the old Style.Triggers had.
    /// </summary>
    public class DurationBadgeColorConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            bool isMouseOver = values.Length > 0 && values[0] is bool b0 && b0;
            bool isCopyable = values.Length > 1 && values[1] is bool b1 && b1;
            bool isWarning = values.Length > 2 && values[2] is bool b2 && b2;

            bool wantBorder = string.Equals(parameter as string, "BorderBrush", StringComparison.Ordinal);

            string key;
            if (isWarning)
            {
                key = wantBorder ? "ErrorBrush" : "WarningBadgeBackgroundBrush";
            }
            else if (isMouseOver && isCopyable)
            {
                key = wantBorder ? "PrimaryBrush" : "ControlHoverBrush";
            }
            else
            {
                key = wantBorder ? "BorderBrush" : "ControlBackgroundBrush";
            }

            return Application.Current.TryFindResource(key) as Brush ?? Brushes.Transparent;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
