using System.Windows;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Services;
using Microsoft.Win32;
using Serilog;

namespace ArbeitszeitBericht
{
    public enum AppThemeMode
    {
        System,
        Light,
        Dark,
        Nord,
        Midnight,
        Emerald,
        Sunset,
        Crimson,
        Amethyst
    }

    // Performance mode: the three levels a slider-driven setting (shadows, animations) can
    // sit at. Named here rather than using raw 0/1/2 everywhere, so a comparison like
    // "ShadowLevel >= PerformanceLevel.Reduced" reads as intent instead of a magic number.
    // The underlying storage is still a plain int (Settings.settings / the sliders' Value),
    // so this enum is a convenience for C# call sites, not a new persisted type.
    public enum PerformanceLevel
    {
        Off = 0,
        Reduced = 1,
        Full = 2
    }

    public partial class App : Application
    {
        public static bool IsDarkMode { get; private set; } = false;
        public static AppThemeMode CurrentThemeMode { get; private set; } = AppThemeMode.System;

        // Performance mode: two independent 3-level sliders (Off/Reduced/Full) plus one
        // independent on/off toggle for the timeline gradient - see PERFORMANCE_SETTINGS_PLAN.md
        // and the follow-up redesign that replaced the original plain on/off shadow and
        // animation checkboxes with these graduated levels, applied app-wide (not just the
        // day editor).
        public static int ShadowLevel { get; private set; } = (int)PerformanceLevel.Full;
        public static bool TimelineGradientEnabled { get; private set; } = true;
        public static int AnimationLevel { get; private set; } = (int)PerformanceLevel.Full;

        // Fired whenever any performance-mode setting changes, so already-open views that
        // read these values once at construction time (not DynamicResource-backed, so they
        // don't update on their own the way theme colors do) can refresh live without a
        // restart, matching the theme picker's existing no-restart UX. This is what makes
        // the settings apply everywhere the app is currently showing UI, not just the tab
        // that happened to be open when the setting changed.
        public static event EventHandler? PerformanceSettingsChanged;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Automatically migrate user settings (database path, theme, options) from previous app version upon update
            try
            {
                if (ArbeitszeitBericht.Properties.Settings.Default.UpgradeRequired)
                {
                    ArbeitszeitBericht.Properties.Settings.Default.Upgrade();
                    ArbeitszeitBericht.Properties.Settings.Default.UpgradeRequired = false;
                    ArbeitszeitBericht.Properties.Settings.Default.Save();
                }
            }
            catch (Exception ex)
            {
                ToastService.Error("Benutzerspezifische Einstellungen konnten nicht geladen werden.");
                Log.Error(ex, "Benutzerspezifische Einstellungen konnten nicht geladen werden.");
            }

            // Listen for system theme changes in real time
            SystemEvents.UserPreferenceChanged += (s, ev) =>
            {
                if (CurrentThemeMode == AppThemeMode.System)
                {
                    Current?.Dispatcher.Invoke(ApplyTheme);
                }
            };

            // Load saved theme mode from settings
            string savedTheme = ArbeitszeitBericht.Properties.Settings.Default.ThemeMode;
            if (Enum.TryParse<AppThemeMode>(savedTheme, true, out var mode))
            {
                CurrentThemeMode = mode;
            }
            else
            {
                CurrentThemeMode = AppThemeMode.System;
            }

            // Load saved performance-mode settings (independent - see
            // PERFORMANCE_SETTINGS_PLAN.md). Applied together with the theme below.
            ShadowLevel = ClampLevel(ArbeitszeitBericht.Properties.Settings.Default.ShadowLevel);
            TimelineGradientEnabled = ArbeitszeitBericht.Properties.Settings.Default.EnableTimelineGradient;
            AnimationLevel = ClampLevel(ArbeitszeitBericht.Properties.Settings.Default.AnimationLevel);

            // PerformanceState.Instance.ShowShadows/ShowShadowsFull drive every shared
            // Style/ControlTemplate shadow via DataTrigger (see PerformanceState.cs) - set
            // both before the first ApplyTheme() so the very first render already reflects
            // the saved setting.
            PerformanceState.Instance.ShowShadows = ShadowLevel != (int)PerformanceLevel.Off;
            PerformanceState.Instance.ShowShadowsFull = ShadowLevel == (int)PerformanceLevel.Full;

            ApplyTheme();

            // Automatically assign the project's compiled icon to all windows on load
            EventManager.RegisterClassHandler(
                typeof(Window),
                FrameworkElement.LoadedEvent,
                new RoutedEventHandler((sender, args) =>
                {
                    if (sender is Window window && window.Icon == null)
                    {
                        window.Icon = GetAppIcon();
                    }
                })
            );

            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Debug()
                .WriteTo.File("logs/arbeitszeitbericht.log", rollingInterval: RollingInterval.Day)
                .CreateLogger();

            Log.Information("Application Started (WPF)");
        }

        public static void SetThemeMode(AppThemeMode mode)
        {
            CurrentThemeMode = mode;
            ArbeitszeitBericht.Properties.Settings.Default.ThemeMode = mode.ToString();
            ArbeitszeitBericht.Properties.Settings.Default.Save();
            ApplyTheme();
        }

        // 0/1/2 in, clamped into that range - defends against a corrupted/out-of-range stored
        // setting (e.g. hand-edited user.config) rather than throwing or silently going
        // negative.
        private static int ClampLevel(int level) => Math.Clamp(level, (int)PerformanceLevel.Off, (int)PerformanceLevel.Full);

        // Performance mode setters. Each persists and re-applies immediately (no restart),
        // matching the existing theme-picker UX, and fires PerformanceSettingsChanged so
        // every open view - not just the one hosting the Settings tab - picks the change up
        // live. They are intentionally independent of each other: changing one setting never
        // changes another's stored value (see PERFORMANCE_SETTINGS_PLAN.md - "independent
        // settings, not one master toggle").
        public static void SetShadowLevel(int level)
        {
            ShadowLevel = ClampLevel(level);
            ArbeitszeitBericht.Properties.Settings.Default.ShadowLevel = ShadowLevel;
            ArbeitszeitBericht.Properties.Settings.Default.Save();
            // Drives every shared Style/ControlTemplate shadow app-wide via DataTrigger - see
            // PerformanceState.cs for why this replaced the original DynamicResource-to-null
            // resource-dictionary override (Themes/PerformanceOverrides.Shadows.xaml), which
            // turned out not to reliably repaint shadowed elements that also use
            // CacheMode="BitmapCache" for render performance. ShowShadowsFull additionally
            // gates the handful of shadows kept Full-only (save/primary buttons, toasts).
            PerformanceState.Instance.ShowShadows = ShadowLevel != (int)PerformanceLevel.Off;
            PerformanceState.Instance.ShowShadowsFull = ShadowLevel == (int)PerformanceLevel.Full;
            ApplyTheme();
            PerformanceSettingsChanged?.Invoke(null, EventArgs.Empty);
        }

        public static void SetTimelineGradientEnabled(bool enabled)
        {
            TimelineGradientEnabled = enabled;
            ArbeitszeitBericht.Properties.Settings.Default.EnableTimelineGradient = enabled;
            ArbeitszeitBericht.Properties.Settings.Default.Save();
            ApplyTheme();
            PerformanceSettingsChanged?.Invoke(null, EventArgs.Empty);
        }

        public static void SetAnimationLevel(int level)
        {
            AnimationLevel = ClampLevel(level);
            ArbeitszeitBericht.Properties.Settings.Default.AnimationLevel = AnimationLevel;
            ArbeitszeitBericht.Properties.Settings.Default.Save();
            ApplyTheme();
            PerformanceSettingsChanged?.Invoke(null, EventArgs.Empty);
        }

        public static void ApplyTheme()
        {
            string themeXamlPath;
            bool isDark;

            switch (CurrentThemeMode)
            {
                case AppThemeMode.Light:
                    themeXamlPath = "pack://application:,,,/Themes/Light.xaml";
                    isDark = false;
                    break;
                case AppThemeMode.Dark:
                    themeXamlPath = "pack://application:,,,/Themes/Dark.xaml";
                    isDark = true;
                    break;
                case AppThemeMode.Nord:
                    themeXamlPath = "pack://application:,,,/Themes/Nord.xaml";
                    isDark = true;
                    break;
                case AppThemeMode.Midnight:
                    themeXamlPath = "pack://application:,,,/Themes/Midnight.xaml";
                    isDark = true;
                    break;
                case AppThemeMode.Emerald:
                    themeXamlPath = "pack://application:,,,/Themes/Emerald.xaml";
                    isDark = true;
                    break;
                case AppThemeMode.Sunset:
                    themeXamlPath = "pack://application:,,,/Themes/Sunset.xaml";
                    isDark = true;
                    break;
                case AppThemeMode.Crimson:
                    themeXamlPath = "pack://application:,,,/Themes/Crimson.xaml";
                    isDark = true;
                    break;
                case AppThemeMode.Amethyst:
                    themeXamlPath = "pack://application:,,,/Themes/Amethyst.xaml";
                    isDark = true;
                    break;
                case AppThemeMode.System:
                default:
                    isDark = IsWindowsInDarkMode();
                    themeXamlPath = isDark ? "pack://application:,,,/Themes/Dark.xaml" : "pack://application:,,,/Themes/Light.xaml";
                    break;
            }

            IsDarkMode = isDark;
            if (Current is App app)
            {
                var dict = new ResourceDictionary
                {
                    Source = new Uri(themeXamlPath)
                };
                app.Resources.MergedDictionaries.Clear();
                app.Resources.MergedDictionaries.Add(dict);

                // Performance mode: shadows (ShadowLevel), the timeline gradient
                // (TimelineGradientEnabled) and animations (AnimationLevel) are NOT resource
                // overrides. Shadows used to be nulled out via a DynamicResource-to-{x:Null}
                // resource-dictionary merge (Themes/PerformanceOverrides.Shadows.xaml), but
                // that didn't reliably repaint elements that also use CacheMode="BitmapCache"
                // for render performance - see PerformanceState.cs, which SetShadowLevel now
                // drives instead, reaching every shared Style/ControlTemplate shadow via a
                // DataTrigger bound to PerformanceState.Instance.ShowShadows. A DynamicResource
                // Duration inside a Storyboard's EnterActions is separately not valid WPF
                // (throws XamlParseException at parse time), so animations and the gradient
                // are likewise gated per-view via bindable DPs + (Multi)DataTriggers (see
                // MainWindow, CustomTitleBar, AnalyticsControl, TextEditorControl, and
                // PERFORMANCE_SETTINGS_PLAN.md).
            }
            Log.Information($"Farbschema angewendet: ThemeMode = {CurrentThemeMode}, IsDarkMode = {IsDarkMode}, ShadowLevel = {ShadowLevel}, TimelineGradientEnabled = {TimelineGradientEnabled}, AnimationLevel = {AnimationLevel}");
        }

        public static bool IsWindowsInDarkMode()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    var value = key?.GetValue("AppsUseLightTheme");
                    if (value is int i)
                    {
                        return i == 0;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"Fehler beim Lesen des Windows-Farbschemas aus der Registry: {ex.Message}");
            }
            return false;
        }

        private static System.Windows.Media.ImageSource? _appIcon;
        private static System.Windows.Media.ImageSource? GetAppIcon()
        {
            if (_appIcon != null) return _appIcon;
            try
            {
                string? processPath = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(processPath))
                {
                    using (var icon = System.Drawing.Icon.ExtractAssociatedIcon(processPath))
                    {
                        if (icon != null)
                        {
                            _appIcon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
                                icon.Handle,
                                Int32Rect.Empty,
                                System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"Fehler beim Laden des Anwendungs-Icons: {ex.Message}");
            }
            return _appIcon;
        }

        protected override void OnExit(ExitEventArgs e)
        {
            Log.Information("Application Exited (WPF)");
            Log.CloseAndFlush();
            base.OnExit(e);
        }
    }
}
