using System.Windows;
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

    public partial class App : Application
    {
        public static bool IsDarkMode { get; private set; } = false;
        public static AppThemeMode CurrentThemeMode { get; private set; } = AppThemeMode.System;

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
            }
            Log.Information($"Farbschema angewendet: ThemeMode = {CurrentThemeMode}, IsDarkMode = {IsDarkMode}");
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
