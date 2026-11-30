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
        // OLED: pure black (Themes/Midnight.xaml; the enum name stays "Midnight" so saved settings keep working).
        Midnight,
        // Windows 98: classic grey 3D look (Themes/Win98.xaml + Themes/Win98/Win98Styles.xaml + Helpers/RetroChrome).
        // Overrides the material (always Solid), the layout (always Klassisch) and the shadows while it is active.
        Win98,
        // Frutiger Aero (Vista/7 era): sky canvas, glossy gel controls, Aero glass frame (Themes/FrutigerAero.xaml +
        // Themes/FrutigerAero/AeroStyles.xaml + Helpers/AeroChrome + Views/AeroBackdrop). Brings its own glass, so the
        // saved material is ignored while it is active; layout and shadows are honoured. See FRUTIGER_AERO_THEME_PLAN.md.
        FrutigerAero
    }

    public enum AppLayoutMode
    {
        // Sidebar, view headers/footers and the log panel docked flush to the window edges,
        // separated by hairlines (the layout the app has always had).
        Classic,
        // The same elements as rounded islands with a gap around them, a rim and a soft shadow.
        Floating
    }

    public enum AppMaterialMode
    {
        // Opaque surfaces, exactly the classic look.
        Solid,
        // Translucent surfaces over a Windows 11 system backdrop (the real desktop shows through).
        Glass
    }

    public partial class App : Application
    {
        public static bool IsDarkMode { get; private set; } = false;
        public static AppThemeMode CurrentThemeMode { get; private set; } = AppThemeMode.System;
        public static AppMaterialMode CurrentMaterialMode { get; private set; } = AppMaterialMode.Solid;
        public static AppLayoutMode CurrentLayoutMode { get; private set; } = AppLayoutMode.Classic;
        public static BackdropKind CurrentBackdropKind { get; private set; } = BackdropKind.Acrylic;

        // Stored opacity of the glass tint (0 - 0.95; the Settings slider shows the effective value, which is this plus the light-theme boost); GlassResourceBuilder clamps it up to the
        // minimum that keeps text readable on any desktop content.
        public static double GlassTintOpacity { get; private set; } = GlassResourceBuilder.DefaultOpacity;

        // The material the user picked is only honored when Windows can actually deliver it:
        // Windows 11 22H2+, "Transparenzeffekte" on, and no High Contrast theme. Otherwise the
        // saved preference stays untouched but the app renders Solid, so toggling the Windows
        // setting back on restores glass without the user having to re-pick it.
        public static bool IsGlassActive =>
            CurrentMaterialMode == AppMaterialMode.Glass
            && !IsRetroTheme
            && !IsAeroTheme
            && WindowBackdropService.IsBackdropSupported
            && WindowBackdropService.AreTransparencyEffectsEnabled()
            && !SystemParameters.HighContrast;

        /// <summary>The Windows 98 theme is active: no glass, no floating layout, no shadows, square corners (see WIN98_THEME_PLAN.md).</summary>
        public static bool IsRetroTheme => CurrentThemeMode == AppThemeMode.Win98;

        /// <summary>The Frutiger Aero theme is active (see FRUTIGER_AERO_THEME_PLAN.md).</summary>
        public static bool IsAeroTheme => CurrentThemeMode == AppThemeMode.FrutigerAero;

        /// <summary>
        /// Frutiger Aero with a real glass frame: the window frame and title bar show the DWM Acrylic backdrop through a blue
        /// tint. Needs what Liquid Glass needs (Windows 11 backdrop support, "Transparenzeffekte" on, no High Contrast) and
        /// no Remote Desktop session; otherwise the frame and title bar are painted opaque glass.
        /// </summary>
        public static bool IsAeroGlassFrame =>
            IsAeroTheme
            && WindowBackdropService.IsBackdropSupported
            && WindowBackdropService.AreTransparencyEffectsEnabled()
            && !SystemParameters.HighContrast
            && !SystemParameters.IsRemoteSession;

        /// <summary>
        /// <see cref="IsAeroGlassFrame"/> as of the last ApplyTheme: what the title bar brush, the window frames and the DWM
        /// backdrop were built for. Everything that draws the Aero glass reads this, so they always agree; a change of the
        /// live value (Windows setting, Remote Desktop connect) re-applies the theme.
        /// </summary>
        public static bool AeroGlassFrameInEffect => IsAeroTheme && _lastAeroGlassFrame;

        /// <summary>The style dictionary of a theme that replaces the App.xaml control templates (Windows 98, Frutiger Aero), else null.</summary>
        internal static string? StyleDictionaryOf(AppThemeMode mode) => mode switch
        {
            AppThemeMode.Win98 => "pack://application:,,,/ArbeitszeitBericht;component/Themes/Win98/Win98Styles.xaml",
            AppThemeMode.FrutigerAero => "pack://application:,,,/ArbeitszeitBericht;component/Themes/FrutigerAero/AeroStyles.xaml",
            _ => null
        };

        /// <summary>The layout actually used: the Windows 98 and Frutiger Aero themes always dock (Klassisch - their originals had no floating panes); the saved choice is kept.</summary>
        public static AppLayoutMode EffectiveLayoutMode => IsRetroTheme || IsAeroTheme ? AppLayoutMode.Classic : CurrentLayoutMode;

        // The App.xaml dictionary. Outside Windows 98 it IS Application.Resources (with the theme, glass, layout
        // and token dictionaries merged into it); with Windows 98 it is the first merged dictionary of a separate
        // root whose LAST merged dictionary is Win98Styles.xaml, so the Win98 styles win over App.xaml's own.
        private static ResourceDictionary? _appResources;

        private static bool _lastGlassActive;
        private static bool _lastAeroGlassFrame;
        private static bool _lastOsAnimations = true;

        // Performance mode: two independent graduated sliders (Schatteneffekte, Animationen)
        // plus one independent on/off toggle for the timeline gradient - see
        // PERFORMANCE_SETTINGS_PLAN.md and the follow-up redesign that replaced the original
        // plain on/off shadow and animation checkboxes with these graduated levels, applied
        // app-wide (not just the day editor). Each slider's stage count/wording lives in
        // Helpers/PerformanceStages.cs (currently three stages each: Aus/Reduziert/Voll) -
        // that file is the only place to touch to add a stage.
        public static int ShadowLevel { get; private set; } = MaxShadowLevel;
        public static bool TimelineGradientEnabled { get; private set; } = true;
        public static int AnimationLevel { get; private set; } = MaxAnimationLevel;

        // "Glas-Effekte" slider (only has an effect with the Liquid Glass material): at or above
        // PerformanceStages.GlassLiveStage app content is blurred live (toast backdrop, overlay
        // bars), see PerformanceState.UseGlassLive / UseOverlayBars, which ApplyTheme derives
        // from this.
        public static int GlassLevel { get; private set; } = MaxGlassLevel;

        // The top stage for each slider - i.e. what the slider's Maximum should be - read
        // from Helpers.PerformanceStages so adding or removing a stage there is the only
        // change needed; nothing here hardcodes a stage count. (The bottom stage/Minimum is
        // always 0 for both sliders, so there's no matching MinShadowLevel/MinAnimationLevel.)
        public static int MaxShadowLevel => Helpers.PerformanceStages.MaxValue(Helpers.PerformanceStages.Shadow);
        public static int MaxAnimationLevel => Helpers.PerformanceStages.MaxValue(Helpers.PerformanceStages.Animation);
        public static int MaxGlassLevel => Helpers.PerformanceStages.MaxValue(Helpers.PerformanceStages.Glass);

        // Optional "Aktivitäts-Zeitleiste" (see KeystrokeActivityService / TextEditorControl):
        // off by default - unlike the performance-mode settings above, this one starts a
        // system-wide keyboard hook the moment it's turned on, so it must never be on without
        // the user having explicitly opted in via Settings. Reuses PerformanceSettingsChanged
        // to notify already-open editor tabs, even though it isn't a performance setting -
        // that event already means exactly "an app-wide display setting changed, re-read it"
        // to every subscriber (see TextEditorControl.OnPerformanceSettingsChanged).
        public static bool ActivityTimelineEnabled { get; private set; } = false;

        // Sub-option of the activity timeline: the editor suggests the start of the day and a
        // forgotten "Feierabend" from the keystroke counts. On by default, but only has an effect
        // while ActivityTimelineEnabled is on (no counts are recorded otherwise).
        public static bool ActivitySuggestionsEnabled { get; private set; } = true;

        // Fired whenever any performance-mode setting changes, so already-open views that
        // read these values once at construction time (not DynamicResource-backed, so they
        // don't update on their own the way theme colors do) can refresh live without a
        // restart, matching the theme picker's existing no-restart UX. This is what makes
        // the settings apply everywhere the app is currently showing UI, not just the tab
        // that happened to be open when the setting changed.
        public static event EventHandler? PerformanceSettingsChanged;

        // True in the app's own process. A test host also creates an App (for its resources) and the App starts
        // itself as soon as that thread's dispatcher runs; it must then not touch the settings, the autostart
        // entry or open the main window.
        private static bool IsAppProcess => System.Reflection.Assembly.GetEntryAssembly() == typeof(App).Assembly;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            if (!IsAppProcess) return;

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
                // Windows raises this for every preference change (wallpaper, unlock, locale,
                // taskbar, Remote Desktop, ...). ApplyTheme rebuilds every resource dictionary
                // and re-resolves all resources of every window, so it only runs when something
                // it depends on really changed: the Windows light/dark mode in System theme mode,
                // the glass state (Windows transparency effects or High Contrast toggled), or the
                // Windows "Animationseffekte" switch (decides whether glass motion may play).
                bool systemThemeChanged = CurrentThemeMode == AppThemeMode.System && IsWindowsInDarkMode() != IsDarkMode;
                if (systemThemeChanged || IsGlassActive != _lastGlassActive
                    || IsAeroGlassFrame != _lastAeroGlassFrame
                    || SystemParameters.ClientAreaAnimation != _lastOsAnimations)
                {
                    Current?.Dispatcher.Invoke(ApplyTheme);
                }
            };

            // Remote Desktop connect/disconnect raises no UserPreferenceChanged, but decides whether the Aero frame is glass.
            SystemEvents.SessionSwitch += (s, ev) =>
            {
                if (IsAeroGlassFrame != _lastAeroGlassFrame)
                {
                    Current?.Dispatcher.Invoke(ApplyTheme);
                }
            };

            // Load saved theme mode from settings
            string savedTheme = ArbeitszeitBericht.Properties.Settings.Default.ThemeMode;
            if (Enum.TryParse<AppThemeMode>(savedTheme, true, out var mode) && Enum.IsDefined(mode))
            {
                CurrentThemeMode = mode;
            }
            else if (RemovedDarkThemeNames.Contains(savedTheme, StringComparer.OrdinalIgnoreCase))
            {
                // Themes removed in 1.14.0.0 were all dark: keep the user on a dark look instead of resetting to System.
                CurrentThemeMode = AppThemeMode.Dark;
            }
            else
            {
                CurrentThemeMode = AppThemeMode.System;
            }

            if (Enum.TryParse<AppMaterialMode>(ArbeitszeitBericht.Properties.Settings.Default.MaterialMode, true, out var material))
            {
                CurrentMaterialMode = material;
            }
            if (Enum.TryParse<BackdropKind>(ArbeitszeitBericht.Properties.Settings.Default.BackdropKind, true, out var backdrop))
            {
                CurrentBackdropKind = backdrop;
            }
            GlassTintOpacity = Math.Clamp(ArbeitszeitBericht.Properties.Settings.Default.GlassTintOpacity, 0.0, GlassResourceBuilder.MaxOpacity);
            if (Enum.TryParse<AppLayoutMode>(ArbeitszeitBericht.Properties.Settings.Default.LayoutMode, true, out var layout))
            {
                CurrentLayoutMode = layout;
            }

#if DEBUG
            // Debug builds only: override material/theme/opacity for this run without touching
            // the saved user settings (used to check the app visually in each combination).
            // AZB_MATERIAL=Glass|Solid, AZB_THEME=<AppThemeMode>, AZB_BACKDROP=Acrylic|Mica,
            // AZB_OPACITY=0..0.95 (invariant culture), AZB_LAYOUT=Classic|Floating, AZB_GLASSLEVEL=0|1,
            // AZB_DB=<database file>, AZB_PRESET=Tag|Woche|Monat|Jahr|Alle (start timeframe).
            if (Enum.TryParse<AppMaterialMode>(Environment.GetEnvironmentVariable("AZB_MATERIAL"), true, out var envMaterial))
            {
                CurrentMaterialMode = envMaterial;
            }
            if (Enum.TryParse<AppThemeMode>(Environment.GetEnvironmentVariable("AZB_THEME"), true, out var envTheme))
            {
                CurrentThemeMode = envTheme;
            }
            if (Enum.TryParse<BackdropKind>(Environment.GetEnvironmentVariable("AZB_BACKDROP"), true, out var envBackdrop))
            {
                CurrentBackdropKind = envBackdrop;
            }
            if (Enum.TryParse<AppLayoutMode>(Environment.GetEnvironmentVariable("AZB_LAYOUT"), true, out var envLayout))
            {
                CurrentLayoutMode = envLayout;
            }
            if (double.TryParse(Environment.GetEnvironmentVariable("AZB_OPACITY"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var envOpacity))
            {
                GlassTintOpacity = Math.Clamp(envOpacity, 0.0, GlassResourceBuilder.MaxOpacity);
            }
            // AZB_DB=<file> points this run at another database file (a synthetic one for
            // visual checks, so the real data is never opened). Held in memory only.
            string? envDb = Environment.GetEnvironmentVariable("AZB_DB");
            if (!string.IsNullOrEmpty(envDb))
            {
                ArbeitszeitBericht.Properties.Settings.Default.FolderPath = envDb;
            }
            string? envPreset = Environment.GetEnvironmentVariable("AZB_PRESET");
            if (!string.IsNullOrEmpty(envPreset))
            {
                ArbeitszeitBericht.Properties.Settings.Default.DefaultTimeframePreset = envPreset;
            }
#endif

            // Load saved performance-mode settings (independent - see
            // PERFORMANCE_SETTINGS_PLAN.md). Applied together with the theme below.
            ShadowLevel = ClampShadowLevel(ArbeitszeitBericht.Properties.Settings.Default.ShadowLevel);
            TimelineGradientEnabled = ArbeitszeitBericht.Properties.Settings.Default.EnableTimelineGradient;
            AnimationLevel = ClampAnimationLevel(ArbeitszeitBericht.Properties.Settings.Default.AnimationLevel);
            GlassLevel = ClampGlassLevel(ArbeitszeitBericht.Properties.Settings.Default.GlassLevel);
#if DEBUG
            if (int.TryParse(Environment.GetEnvironmentVariable("AZB_GLASSLEVEL"), out var envGlassLevel))
            {
                GlassLevel = ClampGlassLevel(envGlassLevel);
            }
#endif

            ActivityTimelineEnabled = ArbeitszeitBericht.Properties.Settings.Default.EnableActivityTimeline;
            ActivitySuggestionsEnabled = ArbeitszeitBericht.Properties.Settings.Default.EnableActivitySuggestions;
            KeystrokeActivityService.SetEnabled(ActivityTimelineEnabled);

            // PerformanceState.Instance.ShowShadows/ShowShadowsFull drive every shared
            // Style/ControlTemplate shadow via DataTrigger (see PerformanceState.cs) - set
            // both before the first ApplyTheme() so the very first render already reflects
            // the saved setting.
            UpdateShadowFlags();

            ApplyTheme();

            // Automatically assign the project's compiled icon to all windows on load
            EventManager.RegisterClassHandler(
                typeof(Window),
                FrameworkElement.LoadedEvent,
                new RoutedEventHandler((sender, args) =>
                {
                    if (sender is Window window)
                    {
                        if (window.Icon == null)
                        {
                            window.Icon = GetAppIcon();
                        }
                        // Dialogs get their own backdrop here; MainWindow already applied it
                        // in OnSourceInitialized, and re-applying is idempotent.
                        WindowBackdropService.Apply(window);
                    }
                })
            );

            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Debug()
                .WriteTo.File("logs/arbeitszeitbericht.log", rollingInterval: RollingInterval.Day)
                .CreateLogger();

            Log.Information("Application Started (WPF)");

            // The first open of the database (daily backup, backup clean-up, schema migrations)
            // runs in the background while the main window is being built. InitializeDatabase
            // holds a lock for its whole run, so a database call from the window simply waits
            // for it if it has not finished yet.
            string startupDb = ArbeitszeitBericht.Properties.Settings.Default.FolderPath;
            if (!string.IsNullOrEmpty(startupDb))
            {
                Task.Run(() =>
                {
                    try
                    {
                        DatabaseService.InitializeDatabase(startupDb);
                    }
                    catch (Exception ex)
                    {
                        // Not marked as initialized, so the next database call retries (and reports) it.
                        Log.Error(ex, "Datenbank konnte beim Start nicht initialisiert werden");
                    }
                });
            }

            // Housekeeping of the "Beim Windows-Start automatisch starten" entry, off the UI thread: if the
            // app is registered but the registered file is gone (the user moved the app) it is repointed.
            // It never creates the entry - that is only done by the checkbox in the settings.
            Task.Run(() =>
            {
                try
                {
                    if (StartupRegistrationService.Default.UpdatePathIfRegistered())
                    {
                        Log.Information("Autostart-Eintrag auf den aktuellen Pfad der Anwendung aktualisiert.");
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Autostart-Eintrag konnte nicht geprüft werden");
                }
            });

            // Created here instead of through a StartupUri, so a test host (see IsAppProcess) gets no window.
            new Views.MainWindow().Show();

            StartUpdateCheck();
        }

        /// <summary>
        /// Once per start, in the background: reports a failed earlier update and, unless switched off in the settings
        /// (Info &amp; Diagnose), asks GitHub for a newer release. A found one shows a toast that opens
        /// Einstellungen &gt; Info &amp; Diagnose. Offline or any error: nothing is shown (the manual check reports those).
        /// </summary>
        private static void StartUpdateCheck()
        {
            Task.Run(async () =>
            {
                try
                {
                    string? failure = UpdateService.TakeInstallFailure();
                    if (failure != null)
                    {
                        Current?.Dispatcher.BeginInvoke(new Action(() => ToastService.Error(failure, 6000)));
                    }

                    if (!ArbeitszeitBericht.Properties.Settings.Default.CheckForUpdatesOnStartup) return;

                    var result = await UpdateService.Default.CheckAsync().ConfigureAwait(false);
                    if (result.Update is { } update)
                    {
                        Log.Information("Neue Version verfügbar: {Version}", update.DisplayVersion);
                        Current?.Dispatcher.BeginInvoke(new Action(() =>
                            ToastService.ShowWithAction($"Neue Version {update.DisplayVersion} verfügbar", ToastType.Info, "Anzeigen",
                                () => (Current?.MainWindow as Views.MainWindow)?.ShowUpdateInfo(), 12000)));
                    }
                    else if (result.Status == UpdateCheckStatus.Failed)
                    {
                        Log.Information("Update-Prüfung beim Start: {Message}", result.Message);
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Update-Prüfung beim Start fehlgeschlagen");
                }
            });
        }

        /// <summary>
        /// Closes the main window (which asks about unsaved editor tabs - "Abbrechen" there keeps the app running) and
        /// lets the install script copy the unpacked update over the app folder and start the app again.
        /// Returns false when nothing happened (cancelled, or the script could not be prepared).
        /// </summary>
        public static bool InstallUpdateAndExit(StagedUpdate staged)
        {
            string? executable = StartupRegistrationService.GetCurrentExecutablePath();
            if (string.IsNullOrEmpty(executable) || !System.IO.File.Exists(executable))
            {
                ToastService.Error("Das Update konnte nicht installiert werden: Die Programmdatei wurde nicht gefunden.");
                return false;
            }

            System.Diagnostics.ProcessStartInfo installer;
            try
            {
                // Everything that can fail happens before the app closes.
                installer = UpdateService.PrepareInstaller(staged, System.IO.Path.GetDirectoryName(executable)!, executable);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Update-Skript konnte nicht erstellt werden");
                ToastService.Error("Das Update konnte nicht vorbereitet werden.");
                return false;
            }

            if (Current?.MainWindow is Window main)
            {
                main.Close();
                if (main.IsVisible) return false;   // the user cancelled closing
            }

            try
            {
                System.Diagnostics.Process.Start(installer);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Update-Skript konnte nicht gestartet werden");
            }
            Current?.Shutdown();
            return true;
        }

        public static void SetThemeMode(AppThemeMode mode)
        {
            string? oldStyles = StyleDictionaryOf(CurrentThemeMode);
            CurrentThemeMode = mode;
            ArbeitszeitBericht.Properties.Settings.Default.ThemeMode = mode.ToString();
            ArbeitszeitBericht.Properties.Settings.Default.Save();
            ApplyTheme();
            // Entering or leaving a theme with its own style dictionary (Windows 98, Frutiger Aero) also changes the
            // material/layout in effect, and the named styles the open views resolved when they loaded only follow after
            // a restart: offer one. Posted, so the theme picker's drop-down closes and the new look is on screen before
            // the question appears.
            if (oldStyles != StyleDictionaryOf(mode))
            {
                PerformanceSettingsChanged?.Invoke(null, EventArgs.Empty);
                Current?.Dispatcher.BeginInvoke(new Action(AskRestartAfterThemeChange), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            }
        }

        private static void AskRestartAfterThemeChange()
        {
            var answer = Views.CustomMessageBox.Show(
                "Farben und die meisten Steuerelemente zeigen das neue Farbschema bereits. Einige Schaltflächen, Leisten "
                + "und Karten legen ihr Aussehen aber beim Öffnen der Ansichten fest und wechseln erst nach einem Neustart "
                + "- bis dahin sind beide Darstellungen gemischt." + Environment.NewLine + Environment.NewLine
                + "Jetzt neu starten? Ungespeicherte Einträge im Editor werden vorher abgefragt.",
                "Neustart empfohlen", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer == MessageBoxResult.Yes)
            {
                Restart();
            }
        }

        /// <summary>
        /// Closes the main window (which asks about unsaved editor tabs - "Abbrechen" there keeps the app running)
        /// and starts the app again.
        /// </summary>
        public static void Restart()
        {
            string? executable = StartupRegistrationService.GetCurrentExecutablePath();
            if (string.IsNullOrEmpty(executable) || !System.IO.File.Exists(executable))
            {
                ToastService.Error("Die App konnte nicht neu gestartet werden. Bitte schließen und wieder öffnen.");
                return;
            }

            if (Current?.MainWindow is Window main)
            {
                main.Close();
                if (main.IsVisible) return;   // the user cancelled closing
            }

            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(executable) { UseShellExecute = false });
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Neustart der App fehlgeschlagen");
            }
            Current?.Shutdown();
        }

        public static void SetMaterialMode(AppMaterialMode mode)
        {
            CurrentMaterialMode = mode;
            ArbeitszeitBericht.Properties.Settings.Default.MaterialMode = mode.ToString();
            ArbeitszeitBericht.Properties.Settings.Default.Save();
            ApplyTheme();
        }

        public static void SetLayoutMode(AppLayoutMode mode)
        {
            CurrentLayoutMode = mode;
            ArbeitszeitBericht.Properties.Settings.Default.LayoutMode = mode.ToString();
            ArbeitszeitBericht.Properties.Settings.Default.Save();
            ApplyTheme();
            // The layout changes values that are read in code rather than through DynamicResource
            // (the sidebar's expanded/collapsed width), so tell open views to re-read them.
            PerformanceSettingsChanged?.Invoke(null, EventArgs.Empty);
        }

        public static void SetGlassTintOpacity(double opacity)
        {
            GlassTintOpacity = Math.Clamp(opacity, 0.0, GlassResourceBuilder.MaxOpacity);
            ArbeitszeitBericht.Properties.Settings.Default.GlassTintOpacity = GlassTintOpacity;
            ArbeitszeitBericht.Properties.Settings.Default.Save();
            ApplyTheme();
        }

        public static void SetBackdropKind(BackdropKind kind)
        {
            CurrentBackdropKind = kind;
            ArbeitszeitBericht.Properties.Settings.Default.BackdropKind = kind.ToString();
            ArbeitszeitBericht.Properties.Settings.Default.Save();
            ApplyTheme();
        }

        // 0/1/2 in, clamped into that range - defends against a corrupted/out-of-range stored
        // setting (e.g. hand-edited user.config) rather than throwing or silently going
        // negative.
        private static int ClampShadowLevel(int level) => Helpers.PerformanceStages.Clamp(Helpers.PerformanceStages.Shadow, level);
        private static int ClampAnimationLevel(int level) => Helpers.PerformanceStages.Clamp(Helpers.PerformanceStages.Animation, level);
        private static int ClampGlassLevel(int level) => Helpers.PerformanceStages.Clamp(Helpers.PerformanceStages.Glass, level);

        // Performance mode setters. Each persists and re-applies immediately (no restart),
        // matching the existing theme-picker UX, and fires PerformanceSettingsChanged so
        // every open view - not just the one hosting the Settings tab - picks the change up
        // live. They are intentionally independent of each other: changing one setting never
        // changes another's stored value (see PERFORMANCE_SETTINGS_PLAN.md - "independent
        // settings, not one master toggle").
        public static void SetShadowLevel(int level)
        {
            ShadowLevel = ClampShadowLevel(level);
            ArbeitszeitBericht.Properties.Settings.Default.ShadowLevel = ShadowLevel;
            ArbeitszeitBericht.Properties.Settings.Default.Save();
            // Drives every shared Style/ControlTemplate shadow app-wide via DataTrigger - see
            // PerformanceState.cs for why this replaced the original DynamicResource-to-null
            // resource-dictionary override (Themes/PerformanceOverrides.Shadows.xaml), which
            // turned out not to reliably repaint shadowed elements that also use
            // CacheMode="BitmapCache" for render performance. ShowShadowsFull additionally
            // gates the handful of shadows kept Full-only (save/primary buttons, toasts).
            UpdateShadowFlags();
            // No ApplyTheme(): no resource dictionary depends on the performance levels (see the
            // note at the end of ApplyTheme), and rebuilding them all re-resolves every resource
            // of every window - on each step of the slider.
            PerformanceSettingsChanged?.Invoke(null, EventArgs.Empty);
        }

        public static void SetTimelineGradientEnabled(bool enabled)
        {
            TimelineGradientEnabled = enabled;
            ArbeitszeitBericht.Properties.Settings.Default.EnableTimelineGradient = enabled;
            ArbeitszeitBericht.Properties.Settings.Default.Save();
            PerformanceSettingsChanged?.Invoke(null, EventArgs.Empty);
        }

        // Not itself a "performance" setting, but follows the exact same shape as the ones
        // above: persist, apply live, notify. Turning this off also flushes/uninstalls the
        // keyboard hook immediately (see KeystrokeActivityService.SetEnabled) rather than
        // waiting for the next app start.
        public static void SetActivityTimelineEnabled(bool enabled)
        {
            ActivityTimelineEnabled = enabled;
            ArbeitszeitBericht.Properties.Settings.Default.EnableActivityTimeline = enabled;
            ArbeitszeitBericht.Properties.Settings.Default.Save();
            KeystrokeActivityService.SetEnabled(enabled);
            PerformanceSettingsChanged?.Invoke(null, EventArgs.Empty);
        }

        public static void SetActivitySuggestionsEnabled(bool enabled)
        {
            ActivitySuggestionsEnabled = enabled;
            ArbeitszeitBericht.Properties.Settings.Default.EnableActivitySuggestions = enabled;
            ArbeitszeitBericht.Properties.Settings.Default.Save();
            PerformanceSettingsChanged?.Invoke(null, EventArgs.Empty);
        }

        // Live tracker at the screen edge (Views/EdgeTrackerWindow, owned by MainWindow). Off by default:
        // it is an always-on-top window over every other app. MainWindow listens to EdgeTrackerSettingsChanged
        // to show/hide it (the edge is chosen by dragging the strip).
        public static bool EdgeTrackerEnabled => ArbeitszeitBericht.Properties.Settings.Default.EnableEdgeTracker;

        public static event EventHandler? EdgeTrackerSettingsChanged;

        /// <summary>How the collapsed tracker looks (Linie / Zeitleiste / Anzeige).</summary>
        public static TrackerStyle EdgeTrackerStyle => TrackerTimeline.ParseStyle(ArbeitszeitBericht.Properties.Settings.Default.EdgeTrackerStyle);

        public static void SetEdgeTrackerStyle(TrackerStyle style)
        {
            if (style == EdgeTrackerStyle) return;
            ArbeitszeitBericht.Properties.Settings.Default.EdgeTrackerStyle = style.ToString();
            ArbeitszeitBericht.Properties.Settings.Default.Save();
            EdgeTrackerSettingsChanged?.Invoke(null, EventArgs.Empty);
        }

        // How the dashboard picks its period: the Tag/Woche/Monat/Jahr/Alle buttons (default) or a calendar panel
        // (Helpers/PeriodSelection, Views/PeriodCalendarPanel). MainWindow applies it live.
        public static PeriodSelectionMode PeriodSelectionMode => PeriodSelection.ParseMode(ArbeitszeitBericht.Properties.Settings.Default.PeriodSelectionMode);

        public static event EventHandler? PeriodSelectionModeChanged;

        public static void SetPeriodSelectionMode(PeriodSelectionMode mode)
        {
            if (mode == PeriodSelectionMode) return;
            ArbeitszeitBericht.Properties.Settings.Default.PeriodSelectionMode = mode.ToString();
            ArbeitszeitBericht.Properties.Settings.Default.Save();
            PeriodSelectionModeChanged?.Invoke(null, EventArgs.Empty);
        }

        public static void SetEdgeTrackerEnabled(bool enabled)
        {
            ArbeitszeitBericht.Properties.Settings.Default.EnableEdgeTracker = enabled;
            ArbeitszeitBericht.Properties.Settings.Default.Save();
            EdgeTrackerSettingsChanged?.Invoke(null, EventArgs.Empty);
        }

        // Windows 98 had no shadows: the theme switches every shadow trigger off without touching the saved level.
        private static void UpdateShadowFlags()
        {
            PerformanceState.Instance.ShowShadows = ShadowLevel > 0 && !IsRetroTheme;
            PerformanceState.Instance.ShowShadowsFull = ShadowLevel >= MaxShadowLevel && !IsRetroTheme;
        }

        public static void SetGlassLevel(int level)
        {
            GlassLevel = ClampGlassLevel(level);
            ArbeitszeitBericht.Properties.Settings.Default.GlassLevel = GlassLevel;
            ArbeitszeitBericht.Properties.Settings.Default.Save();
            UpdatePerformanceFlags();
            PerformanceSettingsChanged?.Invoke(null, EventArgs.Empty);
        }

        public static void SetAnimationLevel(int level)
        {
            AnimationLevel = ClampAnimationLevel(level);
            ArbeitszeitBericht.Properties.Settings.Default.AnimationLevel = AnimationLevel;
            ArbeitszeitBericht.Properties.Settings.Default.Save();
            UpdatePerformanceFlags();
            PerformanceSettingsChanged?.Invoke(null, EventArgs.Empty);
        }

        // Saved ThemeMode values of themes that no longer exist (all of them were dark).
        private static readonly string[] RemovedDarkThemeNames = { "Nord", "Emerald", "Sunset", "Crimson", "Amethyst" };

        public static void ApplyTheme()
        {
            string themeXamlPath;
            bool isDark;

            switch (CurrentThemeMode)
            {
                case AppThemeMode.Light:
                    themeXamlPath = "pack://application:,,,/ArbeitszeitBericht;component/Themes/Light.xaml";
                    isDark = false;
                    break;
                case AppThemeMode.Dark:
                    themeXamlPath = "pack://application:,,,/ArbeitszeitBericht;component/Themes/Dark.xaml";
                    isDark = true;
                    break;
                case AppThemeMode.Midnight:
                    themeXamlPath = "pack://application:,,,/ArbeitszeitBericht;component/Themes/Midnight.xaml";
                    isDark = true;
                    break;
                case AppThemeMode.Win98:
                    themeXamlPath = "pack://application:,,,/ArbeitszeitBericht;component/Themes/Win98.xaml";
                    isDark = false;
                    break;
                case AppThemeMode.FrutigerAero:
                    themeXamlPath = "pack://application:,,,/ArbeitszeitBericht;component/Themes/FrutigerAero.xaml";
                    isDark = false;
                    break;
                case AppThemeMode.System:
                default:
                    isDark = IsWindowsInDarkMode();
                    themeXamlPath = isDark ? "pack://application:,,,/ArbeitszeitBericht;component/Themes/Dark.xaml" : "pack://application:,,,/ArbeitszeitBericht;component/Themes/Light.xaml";
                    break;
            }

            IsDarkMode = isDark;
            if (Current is App app)
            {
                bool retro = IsRetroTheme;
                bool aero = IsAeroTheme;
                string? themeStyles = StyleDictionaryOf(CurrentThemeMode);
                _appResources ??= app.Resources;
                var dict = new ResourceDictionary
                {
                    Source = new Uri(themeXamlPath)
                };

                // Leaving or entering a theme with its own style dictionary (Windows 98, Frutiger Aero) swaps the root
                // dictionary (see _appResources). Whatever the old root was, its merged dictionaries are dropped first, so
                // the App.xaml dictionary is only ever in one place.
                if (!ReferenceEquals(app.Resources, _appResources))
                {
                    app.Resources.MergedDictionaries.Clear();
                }
                _appResources.MergedDictionaries.Clear();
                ResourceDictionary target;
                if (themeStyles != null)
                {
                    target = new ResourceDictionary();
                    target.MergedDictionaries.Add(_appResources);
                    target.MergedDictionaries.Add(dict);
                    app.Resources = target;
                }
                else
                {
                    target = _appResources;
                    target.MergedDictionaries.Add(dict);
                    if (!ReferenceEquals(app.Resources, target)) app.Resources = target;
                }

                UpdateShadowFlags();

                // Material layer on top of the theme: later dictionaries win, so in Glass mode
                // this redefines the surface brushes as translucent versions of the same colors.
                _lastGlassActive = IsGlassActive;
                target.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/ArbeitszeitBericht;component/Themes/Glass/GlassStyles.xaml") });

                // Layout geometry (docked "Klassisch" or floating "Schwebend" islands). Shared
                // styles read it through DynamicResource, so this re-lays out every open window.
                bool floating = EffectiveLayoutMode == AppLayoutMode.Floating;

                _lastOsAnimations = SystemParameters.ClientAreaAnimation;
                UpdatePerformanceFlags();
                string layoutXamlPath = floating
                    ? "pack://application:,,,/ArbeitszeitBericht;component/Themes/Layout/Floating.xaml"
                    : "pack://application:,,,/ArbeitszeitBericht;component/Themes/Layout/Classic.xaml";
                target.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri(layoutXamlPath) });

                target.MergedDictionaries.Add(GlassResourceBuilder.Build(_lastGlassActive, isDark, GlassTintOpacity, floating));

                // Windows 98 / Frutiger Aero: control templates and token overrides, last so they win over everything above.
                if (themeStyles != null)
                {
                    target.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri(themeStyles) });
                }
                if (retro)
                {
                    // The hover/focus border of a field is the very same brush as its normal border: a template
                    // trigger then changes nothing, so the exact sunken edge RetroChrome drew is kept.
                    target["FieldHoverBorderBrush"] = target["FieldBorderBrush"];
                }
                _lastAeroGlassFrame = IsAeroGlassFrame;
                if (aero)
                {
                    // Over the real DWM glass the title bar is a translucent tint, without it painted opaque glass.
                    target["AeroTitleBarBrush"] = target[_lastAeroGlassFrame ? "AeroTitleBarGlassBrush" : "AeroTitleBarSolidBrush"];
                }
                // The old theme's runtime chrome goes first, before the new one remembers the windows' frame values.
                if (!retro) RetroChrome.SetActive(false);
                if (!aero) AeroChrome.SetActive(false);
                if (retro) RetroChrome.SetActive(true);
                if (aero) AeroChrome.SetActive(true);

                // Backdrop/corners/dark-mode flag for every window that already exists (windows
                // opened later apply it themselves, see the Loaded class handler in OnStartup).
                WindowBackdropService.ApplyToAllWindows();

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
            Log.Information($"Material: {(IsGlassActive ? "Glass" : "Solid")} (gespeichert: {CurrentMaterialMode}, Backdrop = {CurrentBackdropKind}), Layout = {CurrentLayoutMode}, GlasEffekte = {GlassLevel}, Deckkraft = {GlassResourceBuilder.EffectiveOpacity:0.00} (Minimum {GlassResourceBuilder.MinimumOpacity:0.00})");
            Log.Information($"Farbschema angewendet: ThemeMode = {CurrentThemeMode}, IsDarkMode = {IsDarkMode}, ShadowLevel = {ShadowLevel}, TimelineGradientEnabled = {TimelineGradientEnabled}, AnimationLevel = {AnimationLevel}");
        }

        /// <summary>
        /// Derives the runtime glass/motion flags on PerformanceState from the material, layout,
        /// the "Glas-Effekte" and "Animationen" levels and the situation (Remote Desktop, Windows
        /// animation effects). Called by ApplyTheme and, without rebuilding any resources, by the
        /// level setters.
        /// </summary>
        private static void UpdatePerformanceFlags()
        {
            bool floating = EffectiveLayoutMode == AppLayoutMode.Floating;

            // Live blur of app content needs real Liquid Glass (a solid window has nothing
            // translucent to show it through) and the "Glas-Effekte" slider switched on;
            // the overlay bars additionally need the floating layout.
            // Accessibility / hardening: over Remote Desktop WPF renders in software (blur is slow,
            // the lens shader does not run at all), so the heavy stages stay off there; and when
            // Windows animation effects are switched off, glass motion stays off too.
            bool remote = SystemParameters.IsRemoteSession;
            bool glassLive = _lastGlassActive && !remote && GlassLevel >= Helpers.PerformanceStages.GlassLiveStage;
            PerformanceState.Instance.UseGlassLive = glassLive;
            PerformanceState.Instance.UseOverlayBars = glassLive && floating;
            // Reduziert blurs with a smaller radius (cheaper per frame), Voll with the full one.
            PerformanceState.Instance.UseStrongBlur = glassLive && GlassLevel >= Helpers.PerformanceStages.GlassLensStage;

            // Control restyle (Phase 5): the glass look of buttons/fields/pills follows the
            // material alone; the press squish needs animations on at all, the droplet
            // motion of the selection pills only at the top animation stage.
            PerformanceState.Instance.UseGlassControls = _lastGlassActive;
            PerformanceState.Instance.UseGlassPress = _lastGlassActive && _lastOsAnimations && AnimationLevel > 0;
            PerformanceState.Instance.UseLiquidMotion = _lastGlassActive && _lastOsAnimations && AnimationLevel >= MaxAnimationLevel;
            PerformanceState.Instance.UseLiquidLens = _lastGlassActive && !remote
                && GlassLevel >= Helpers.PerformanceStages.GlassLensStage
                && Effects.LiquidGlassEffect.IsSupported;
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

        // Windows logoff/shutdown does not raise Window.Closing, so unsaved editor changes would
        // be dropped silently. Cancel the session end while a tab is dirty, ask (the same prompt
        // as closing the window) and shut down ourselves once the user has answered every tab.
        // While the prompt is open Windows shows the app as blocking the shutdown; the user can
        // still force it there.
        protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
        {
            base.OnSessionEnding(e);

            if (MainWindow is Views.MainWindow main && main.HasDirtyEditorTabs)
            {
                e.Cancel = true;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    main.ActivateForPrompt();
                    if (main.ConfirmCloseEditorTabs())
                    {
                        Shutdown();
                    }
                }));
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            KeystrokeActivityService.SetEnabled(false);
            Log.Information("Application Exited (WPF)");
            Log.CloseAndFlush();
            base.OnExit(e);
        }
    }
}
