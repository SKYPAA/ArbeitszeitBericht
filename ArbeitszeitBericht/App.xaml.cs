using System;
using System.Windows;
using Serilog;

namespace ArbeitszeitBericht
{
    public partial class App : Application
    {
        public static bool IsDarkMode = false;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Debug()
                .WriteTo.File("logs/arbeitszeitbericht.log", rollingInterval: RollingInterval.Day)
                .CreateLogger();
                
            Log.Information("Application Started (WPF)");
        }

        protected override void OnExit(ExitEventArgs e)
        {
            Log.Information("Application Exited (WPF)");
            Log.CloseAndFlush();
            base.OnExit(e);
        }

        public static void ToggleTheme()
        {
            IsDarkMode = !IsDarkMode;
            var app = (App)Application.Current;
            var dict = new ResourceDictionary();
            if (IsDarkMode)
            {
                dict.Source = new Uri("pack://application:,,,/Themes/Dark.xaml");
            }
            else
            {
                dict.Source = new Uri("pack://application:,,,/Themes/Light.xaml");
            }
            app.Resources.MergedDictionaries.Clear();
            app.Resources.MergedDictionaries.Add(dict);
        }
    }
}
