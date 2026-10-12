using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace ArbeitszeitBericht.Converters
{
    /// <summary>
    /// Converts a (DateTime, Dictionary&lt;DateTime, TimeSpan&gt;) pair into a SolidColorBrush
    /// for the calendar heat map colour coding.
    ///
    /// Rules:
    ///   - No entry in dictionary → Transparent (default theme bg)
    ///   - 0 min ... 5 h         → Solid Red (#E74C3C)
    ///   - 5 h ... &lt;8 h      → Power-curve gradient Red → Bright Yellow (#FFEB3B)
    ///   - exactly 8 h           → Jump to Green (#2ECC71)
    ///   - 8 h ... 10 h          → Gradient Green → Cobalt Blue (#2980B9)
    ///   - &gt;= 10 h            → Solid Cobalt Blue
    /// </summary>
    public class DayColorConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values.Length < 2)
            {
                return Brushes.Transparent;
            }

            DateTime date = DateTime.MinValue;
            if (values[0] is DateTime dt)
            {
                date = dt;
            }
            else if (values[0] is FrameworkElement fe && fe.DataContext is DateTime dtCtx)
            {
                date = dtCtx;
            }
            else
            {
                return Brushes.Transparent;
            }

            TimeSpan duration = TimeSpan.Zero;
            string primaryAbsence = string.Empty;
            bool foundValue = false;

            for (int i = 1; i < values.Length; i++)
            {
                var val = values[i];
                if (val is Dictionary<DateTime, Models.DayDetails> dayDetailsDict)
                {
                    if (dayDetailsDict.TryGetValue(date.Date, out var details))
                    {
                        duration = details.Duration;
                        primaryAbsence = details.PrimaryAbsence;
                        foundValue = true;
                        break;
                    }
                }
                else if (val is Dictionary<DateTime, TimeSpan> durations)
                {
                    if (durations.TryGetValue(date.Date, out duration))
                    {
                        foundValue = true;
                        break;
                    }
                }
            }

            if (!foundValue)
            {
                return Brushes.Transparent;
            }

            if (!string.IsNullOrEmpty(primaryAbsence))
            {
                string lower = primaryAbsence.Trim().ToLowerInvariant();
                string resourceKey = lower switch
                {
                    "urlaub" => "AbsenceUrlaubBrush",
                    "berufsschule" or "schule" => "AbsenceSchuleBrush",
                    "krankheit" or "krank" => "AbsenceKrankheitBrush",
                    "freizeitausgleich" or "zeitausgleich" => "AbsenceFreizeitBrush",
                    "feiertag" => "AbsenceFeiertagBrush",
                    _ => string.Empty
                };

                if (!string.IsNullOrEmpty(resourceKey) && Application.Current != null)
                {
                    if (Application.Current.TryFindResource(resourceKey) is Brush absenceBrush)
                    {
                        return absenceBrush;
                    }
                }
            }

            double hours = duration.TotalHours;
            double targetHours = 8.0;

            for (int i = 1; i < values.Length; i++)
            {
                if (values[i] is Dictionary<DateTime, Models.DayDetails> dayDetailsDict)
                {
                    if (dayDetailsDict.TryGetValue(date.Date, out var details))
                    {
                        targetHours = details.TargetHours;
                        break;
                    }
                }
            }

            return GetBrushForHours(hours, targetHours);
        }

        /// <summary>
        /// Calculates the heat map SolidColorBrush for a given duration in hours based on day target hours (Soll-Stunden).
        /// Rules:
        ///   - Everything below target hours  → Linear gradient Red → Bright Yellow proportional to hours / targetHours
        ///   - At target hours or above       → Linear gradient Green → Cobalt Blue
        /// </summary>
        // Frozen: these brushes are only ever used as a Background (no animation), and a frozen
        // brush needs no change tracking - there is one per calendar cell / DatePicker day button.
        public static SolidColorBrush GetBrushForHours(double hours, double targetHours = 8.0)
        {
            var brush = CreateBrushForHours(hours, targetHours);
            brush.Freeze();
            return brush;
        }

        private static SolidColorBrush CreateBrushForHours(double hours, double targetHours)
        {
            // If customized HeatMapConfig is present, use its evaluated color
            var config = Models.HeatMapConfig.Current;
            if (config != null && config.Stops != null && config.Stops.Count >= 2)
            {
                Color evaluated = config.EvaluateColor(hours, targetHours);
                return new SolidColorBrush(evaluated);
            }

            Color low = Color.FromRgb(231, 76, 60);       // Red (#E74C3C)
            Color medium = Color.FromRgb(255, 235, 59);   // Yellow (#FFEB3B)
            Color target = Color.FromRgb(46, 204, 113);   // Green (#2ECC71)
            Color high = Color.FromRgb(41, 128, 185);     // Cobalt Blue (#2980B9)

            if (Application.Current != null)
            {
                if (Application.Current.TryFindResource("HeatMapLowColor") is Color lowResource) low = lowResource;
                if (Application.Current.TryFindResource("HeatMapMediumColor") is Color mediumResource) medium = mediumResource;
                if (Application.Current.TryFindResource("HeatMapTargetColor") is Color targetResource) target = targetResource;
                if (Application.Current.TryFindResource("HeatMapHighColor") is Color highResource) high = highResource;
            }

            if (targetHours <= 0)
            {
                if (hours <= 0) return new SolidColorBrush(Colors.Transparent);
                double t0 = Math.Min(1.0, hours / 2.0);
                return new SolidColorBrush(Color.FromRgb(
                    (byte)(target.R + (high.R - target.R) * t0),
                    (byte)(target.G + (high.G - target.G) * t0),
                    (byte)(target.B + (high.B - target.B) * t0)));
            }

            if (hours < targetHours)
            {
                // Below target hours: Red -> Yellow gradient
                double t = Math.Clamp(hours / targetHours, 0.0, 1.0);
                return new SolidColorBrush(Color.FromRgb(
                    (byte)(low.R + (medium.R - low.R) * t),
                    (byte)(low.G + (medium.G - low.G) * t),
                    (byte)(low.B + (medium.B - low.B) * t)));
            }
            else
            {
                // At or above target hours: Green -> Cobalt Blue gradient
                double excess = hours - targetHours;
                double t = Math.Min(1.0, excess / 2.0);
                return new SolidColorBrush(Color.FromRgb(
                    (byte)(target.R + (high.R - target.R) * t),
                    (byte)(target.G + (high.G - target.G) * t),
                    (byte)(target.B + (high.B - target.B) * t)));
            }
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }
}
