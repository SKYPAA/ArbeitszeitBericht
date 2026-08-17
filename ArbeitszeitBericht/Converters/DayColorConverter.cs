using System;
using System.Collections.Generic;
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
                if (val is Dictionary<DateTime, ArbeitszeitBericht.Models.DayDetails> dayDetailsDict)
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

                if (!string.IsNullOrEmpty(resourceKey) && System.Windows.Application.Current != null)
                {
                    if (System.Windows.Application.Current.TryFindResource(resourceKey) is Brush absenceBrush)
                    {
                        return absenceBrush;
                    }
                }
            }

            double hours = duration.TotalHours;
            return GetBrushForHours(hours);
        }

        /// <summary>
        /// Calculates the heat map SolidColorBrush for a given duration in hours.
        /// Rules:
        ///   - 0 h ... 5 h           → Solid Red
        ///   - 5 h ... &lt;8 h        → Linear gradient Red → Bright Yellow
        ///   - 8 h (break)           → Jump to Green
        ///   - 8 h ... 10 h          → Linear gradient Green → Cobalt Blue
        ///   - &gt;= 10 h             → Solid Cobalt Blue
        /// </summary>
        public static SolidColorBrush GetBrushForHours(double hours)
        {
            Color low = Color.FromRgb(231, 76, 60);
            Color medium = Color.FromRgb(255, 235, 59);
            Color target = Color.FromRgb(46, 204, 113);
            Color high = Color.FromRgb(41, 128, 185);

            if (System.Windows.Application.Current != null)
            {
                if (System.Windows.Application.Current.TryFindResource("HeatMapLowColor") is Color lowResource) low = lowResource;
                if (System.Windows.Application.Current.TryFindResource("HeatMapMediumColor") is Color mediumResource) medium = mediumResource;
                if (System.Windows.Application.Current.TryFindResource("HeatMapTargetColor") is Color targetResource) target = targetResource;
                if (System.Windows.Application.Current.TryFindResource("HeatMapHighColor") is Color highResource) high = highResource;
            }

            // <= 5 h : solid Red
            if (hours <= 5.0)
            {
                return new SolidColorBrush(low);
            }

            // 5 h ... <8 h : linear gradient Red -> Bright Yellow
            if (hours < 8.0)
            {
                double t = (hours - 5.0) / 3.0;
                return new SolidColorBrush(Color.FromRgb(
                    (byte)(low.R + (medium.R - low.R) * t),
                    (byte)(low.G + (medium.G - low.G) * t),
                    (byte)(low.B + (medium.B - low.B) * t)));
            }

            // 8 h ... 10 h : linear gradient Green -> Cobalt Blue (break at 8 h)
            {
                double t = Math.Min(1.0, (hours - 8.0) / 2.0);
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
