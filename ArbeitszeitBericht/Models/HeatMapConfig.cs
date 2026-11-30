using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Media;
using Serilog;

namespace ArbeitszeitBericht.Models
{
    public enum HeatMapTransitionMode
    {
        /// <summary>
        /// Smooth linear gradient into the next color stop.
        /// </summary>
        Gradient,

        /// <summary>
        /// Hard threshold step at this stop's hours: the color abruptly changes here.
        /// </summary>
        Threshold
    }

    public class HeatMapColorStop
    {
        public double Hours { get; set; }
        public string ColorHex { get; set; } = "#EF4444";
        public HeatMapTransitionMode TransitionMode { get; set; } = HeatMapTransitionMode.Gradient;

        // Parsed once per ColorHex value: EvaluateColor reads Color up to four times for every
        // calendar cell and DatePicker day button, and ColorConverter parsing (with a try/catch)
        // on every read was the most expensive part of it.
        private bool _hasParsedColor;
        private string? _parsedColorHex;
        private Color _parsedColor;

        [JsonIgnore]
        public Color Color
        {
            get
            {
                if (!_hasParsedColor || !string.Equals(_parsedColorHex, ColorHex, StringComparison.Ordinal))
                {
                    _parsedColor = ParseColor(ColorHex);
                    _parsedColorHex = ColorHex;
                    _hasParsedColor = true;
                }
                return _parsedColor;
            }
            set
            {
                ColorHex = $"#{value.R:X2}{value.G:X2}{value.B:X2}";
            }
        }

        private static Color ParseColor(string hex)
        {
            try
            {
                var converted = ColorConverter.ConvertFromString(hex);
                if (converted is Color c) return c;
            }
            catch
            {
            }
            return Colors.Red;
        }

        public HeatMapColorStop Clone()
        {
            return new HeatMapColorStop
            {
                Hours = Hours,
                ColorHex = ColorHex,
                TransitionMode = TransitionMode
            };
        }
    }

    public class HeatMapConfig
    {
        public List<HeatMapColorStop> Stops { get; set; } = new();

        public static event EventHandler? ConfigChanged;

        private static HeatMapConfig? _current;
        public static HeatMapConfig Current
        {
            get
            {
                if (_current == null)
                {
                    _current = LoadFromSettings();
                }
                return _current;
            }
        }

        public static void Reload()
        {
            _current = LoadFromSettings();
            ConfigChanged?.Invoke(null, EventArgs.Empty);
        }

        public static HeatMapConfig LoadFromSettings()
        {
            string json = Properties.Settings.Default.HeatMapGradientConfig;
            if (!string.IsNullOrWhiteSpace(json))
            {
                try
                {
                    var loaded = JsonSerializer.Deserialize<HeatMapConfig>(json);
                    if (loaded != null && loaded.Stops != null && loaded.Stops.Count >= 2)
                    {
                        loaded.Normalize();
                        return loaded;
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning($"Fehler beim Deserialisieren der HeatMap-Gradient-Konfiguration: {ex.Message}");
                }
            }

            return CreateThemeDefault();
        }

        public void SaveToSettings()
        {
            Normalize();
            try
            {
                string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = false });
                Properties.Settings.Default.HeatMapGradientConfig = json;
                Properties.Settings.Default.Save();
                _current = this;
                ConfigChanged?.Invoke(null, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Fehler beim Speichern der HeatMap-Gradient-Konfiguration");
            }
        }

        public static void ResetToThemeDefault()
        {
            Properties.Settings.Default.HeatMapGradientConfig = string.Empty;
            Properties.Settings.Default.Save();
            _current = CreateThemeDefault();
            ConfigChanged?.Invoke(null, EventArgs.Empty);
        }

        public void Normalize()
        {
            if (Stops == null) Stops = new List<HeatMapColorStop>();
            Stops = Stops.OrderBy(s => s.Hours).ToList();
        }

        /// <summary>
        /// The colors a user gets until they pick their own (also "Auf Standard zurücksetzen"): the same in every theme.
        /// </summary>
        public static HeatMapConfig CreateThemeDefault()
        {
            return new HeatMapConfig
            {
                Stops = new List<HeatMapColorStop>
                {
                    new HeatMapColorStop { Hours = 0.0, ColorHex = "#DC2626", TransitionMode = HeatMapTransitionMode.Gradient },
                    new HeatMapColorStop { Hours = 5.5, ColorHex = "#EAB308", TransitionMode = HeatMapTransitionMode.Gradient },
                    new HeatMapColorStop { Hours = 8.0, ColorHex = "#10B981", TransitionMode = HeatMapTransitionMode.Threshold },
                    new HeatMapColorStop { Hours = 10.0, ColorHex = "#3B82F6", TransitionMode = HeatMapTransitionMode.Gradient }
                }
            };
        }

        public static HeatMapConfig CreatePresetClassicAmpel()
        {
            return new HeatMapConfig
            {
                Stops = new List<HeatMapColorStop>
                {
                    new HeatMapColorStop { Hours = 0.0, ColorHex = "#EF4444", TransitionMode = HeatMapTransitionMode.Gradient },
                    new HeatMapColorStop { Hours = 4.0, ColorHex = "#F59E0B", TransitionMode = HeatMapTransitionMode.Gradient },
                    new HeatMapColorStop { Hours = 8.0, ColorHex = "#10B981", TransitionMode = HeatMapTransitionMode.Threshold },
                    new HeatMapColorStop { Hours = 10.0, ColorHex = "#3B82F6", TransitionMode = HeatMapTransitionMode.Gradient }
                }
            };
        }

        public static HeatMapConfig CreatePresetOcean()
        {
            return new HeatMapConfig
            {
                Stops = new List<HeatMapColorStop>
                {
                    new HeatMapColorStop { Hours = 0.0, ColorHex = "#0E7490", TransitionMode = HeatMapTransitionMode.Gradient },
                    new HeatMapColorStop { Hours = 4.0, ColorHex = "#06B6D4", TransitionMode = HeatMapTransitionMode.Gradient },
                    new HeatMapColorStop { Hours = 8.0, ColorHex = "#3B82F6", TransitionMode = HeatMapTransitionMode.Gradient },
                    new HeatMapColorStop { Hours = 10.0, ColorHex = "#6366F1", TransitionMode = HeatMapTransitionMode.Gradient }
                }
            };
        }

        public static HeatMapConfig CreatePresetSunset()
        {
            return new HeatMapConfig
            {
                Stops = new List<HeatMapColorStop>
                {
                    new HeatMapColorStop { Hours = 0.0, ColorHex = "#991B1B", TransitionMode = HeatMapTransitionMode.Gradient },
                    new HeatMapColorStop { Hours = 4.0, ColorHex = "#EA580C", TransitionMode = HeatMapTransitionMode.Gradient },
                    new HeatMapColorStop { Hours = 8.0, ColorHex = "#F59E0B", TransitionMode = HeatMapTransitionMode.Threshold },
                    new HeatMapColorStop { Hours = 10.0, ColorHex = "#EC4899", TransitionMode = HeatMapTransitionMode.Gradient }
                }
            };
        }

        public static HeatMapConfig CreatePresetDiscreteThresholds()
        {
            return new HeatMapConfig
            {
                Stops = new List<HeatMapColorStop>
                {
                    new HeatMapColorStop { Hours = 0.0, ColorHex = "#EF4444", TransitionMode = HeatMapTransitionMode.Threshold },
                    new HeatMapColorStop { Hours = 4.0, ColorHex = "#F59E0B", TransitionMode = HeatMapTransitionMode.Threshold },
                    new HeatMapColorStop { Hours = 8.0, ColorHex = "#10B981", TransitionMode = HeatMapTransitionMode.Threshold },
                    new HeatMapColorStop { Hours = 9.5, ColorHex = "#3B82F6", TransitionMode = HeatMapTransitionMode.Threshold }
                }
            };
        }

        public static HeatMapConfig CreatePresetEmerald()
        {
            return new HeatMapConfig
            {
                Stops = new List<HeatMapColorStop>
                {
                    new HeatMapColorStop { Hours = 0.0, ColorHex = "#DC2626", TransitionMode = HeatMapTransitionMode.Gradient },
                    new HeatMapColorStop { Hours = 5.0, ColorHex = "#D97706", TransitionMode = HeatMapTransitionMode.Gradient },
                    new HeatMapColorStop { Hours = 8.0, ColorHex = "#059669", TransitionMode = HeatMapTransitionMode.Threshold },
                    new HeatMapColorStop { Hours = 10.0, ColorHex = "#047857", TransitionMode = HeatMapTransitionMode.Gradient }
                }
            };
        }

        /// <summary>
        /// Evaluates color for a given duration in hours, considering target hours scaling if applicable.
        /// </summary>
        public Color EvaluateColor(double hours, double targetHours = 8.0)
        {
            if (Stops == null || Stops.Count == 0)
            {
                return Colors.Transparent;
            }

            if (hours <= 0.001)
            {
                return Colors.Transparent;
            }

            // Normalize() keeps the list sorted, so a sorted copy is only made when an edit left it
            // out of order (same result: OrderBy is stable, equal hours keep their order).
            var sorted = IsSortedByHours(Stops) ? Stops : Stops.OrderBy(s => s.Hours).ToList();

            if (sorted.Count == 1)
            {
                return sorted[0].Color;
            }

            // If hours is at or before first stop
            if (hours <= sorted[0].Hours)
            {
                return sorted[0].Color;
            }

            // If hours is at or beyond last stop
            if (hours >= sorted[^1].Hours)
            {
                return sorted[^1].Color;
            }

            // Find segment [i, i+1]
            for (int i = 0; i < sorted.Count - 1; i++)
            {
                var curr = sorted[i];
                var next = sorted[i + 1];

                if (hours >= curr.Hours && hours <= next.Hours)
                {
                    // Check transition mode:
                    // If next stop has TransitionMode == Threshold:
                    // Exactly at next.Hours (hours >= next.Hours), it takes next.Color!
                    // Prior to next.Hours (hours < next.Hours), it stays at curr.Color.
                    if (next.TransitionMode == HeatMapTransitionMode.Threshold)
                    {
                        if (hours >= next.Hours)
                        {
                            return next.Color;
                        }
                        return curr.Color;
                    }

                    // Otherwise smooth gradient
                    double range = next.Hours - curr.Hours;
                    if (range <= 0.0001)
                    {
                        return next.Color;
                    }

                    double t = Math.Clamp((hours - curr.Hours) / range, 0.0, 1.0);
                    Color c1 = curr.Color;
                    Color c2 = next.Color;

                    return Color.FromRgb(
                        (byte)(c1.R + (c2.R - c1.R) * t),
                        (byte)(c1.G + (c2.G - c1.G) * t),
                        (byte)(c1.B + (c2.B - c1.B) * t));
                }
            }

            return sorted[^1].Color;
        }

        private static bool IsSortedByHours(List<HeatMapColorStop> stops)
        {
            for (int i = 1; i < stops.Count; i++)
            {
                if (stops[i].Hours < stops[i - 1].Hours) return false;
            }
            return true;
        }

        /// <summary>
        /// Generates a LinearGradientBrush for rendering the gradient bar graphically in the UI.
        /// </summary>
        public LinearGradientBrush CreatePreviewBrush(double maxHours = 10.0)
        {
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 0)
            };

            var sorted = Stops.OrderBy(s => s.Hours).ToList();
            if (sorted.Count == 0)
            {
                brush.GradientStops.Add(new GradientStop(Colors.Transparent, 0.0));
                return brush;
            }

            if (sorted.Count == 1)
            {
                brush.GradientStops.Add(new GradientStop(sorted[0].Color, 0.0));
                brush.GradientStops.Add(new GradientStop(sorted[0].Color, 1.0));
                return brush;
            }

            double range = Math.Max(maxHours, sorted[^1].Hours);
            if (range <= 0) range = 10.0;

            for (int i = 0; i < sorted.Count; i++)
            {
                var stop = sorted[i];
                double offset = Math.Clamp(stop.Hours / range, 0.0, 1.0);

                if (i > 0 && stop.TransitionMode == HeatMapTransitionMode.Threshold)
                {
                    // Add previous color stop right before this offset to render the crisp threshold edge
                    var prev = sorted[i - 1];
                    double edgeOffset = Math.Max(0.0, offset - 0.0001);
                    brush.GradientStops.Add(new GradientStop(prev.Color, edgeOffset));
                }

                brush.GradientStops.Add(new GradientStop(stop.Color, offset));
            }

            return brush;
        }
    }
}
