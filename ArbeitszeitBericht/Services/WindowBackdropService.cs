using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using Serilog;

namespace ArbeitszeitBericht.Services
{
    public enum BackdropKind
    {
        // Blurs the desktop and whatever windows are behind this one (Windows 11 "Acrylic").
        Acrylic,
        // Only tints with the desktop wallpaper, calmer and cheaper (Windows 11 "Mica").
        Mica
    }

    // Asks Windows 11's compositor (DWM) for a system backdrop behind a window and for native
    // rounded corners. This is what lets the real desktop shine through the app's translucent
    // "Liquid Glass" surfaces: DWM blurs what is behind the window, WPF only paints translucent
    // pixels on top.
    //
    // Requirements this relies on (see LIQUID_GLASS_PLAN.md, section 1.1):
    //  - the window must NOT use AllowsTransparency (a layered window ignores the backdrop),
    //  - WindowChrome.GlassFrameThickness = -1 so the DWM frame covers the whole client area,
    //  - Windows 11 22H2 (build 22621) or newer for DWMWA_SYSTEMBACKDROP_TYPE.
    // On anything older the call is skipped and the app simply stays Solid.
    public static class WindowBackdropService
    {
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;

        private const int DWMWA_BORDER_COLOR = 34;

        private const int DWMWCP_DONOTROUND = 1;
        private const int DWMWCP_ROUND = 2;

        private const int DWMWA_COLOR_DEFAULT = unchecked((int)0xFFFFFFFF);
        private const int DWMWA_COLOR_NONE = unchecked((int)0xFFFFFFFE);

        private const int AeroOuterEdgeColor = 0x00553F2E;

        private const int DWMSBT_NONE = 1;
        private const int DWMSBT_MAINWINDOW = 2;       // Mica
        private const int DWMSBT_TRANSIENTWINDOW = 3;  // Acrylic

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        // Square corners and no DWM border, for a window too thin for rounding (the edge tracker's 6 px strip, which
        // sits flush on the screen edge): DWM rounds even its smallest radius into a squashed, jagged outline on it.
        // Read by every Apply, so ApplyTheme keeps it; change it and call Apply again.
        public static readonly DependencyProperty IsFlatStripProperty =
            DependencyProperty.RegisterAttached("IsFlatStrip", typeof(bool), typeof(WindowBackdropService), new PropertyMetadata(false));

        public static bool GetIsFlatStrip(DependencyObject obj) => (bool)obj.GetValue(IsFlatStripProperty);
        public static void SetIsFlatStrip(DependencyObject obj, bool value) => obj.SetValue(IsFlatStripProperty, value);

        public static bool IsBackdropSupported => Environment.OSVersion.Version.Build >= 22621;

        // "Transparenzeffekte" in Windows' Personalization > Colors settings. Windows also
        // turns the backdrop off itself when this is off (and in battery saver), in which case
        // our translucent tints would sit on a flat, unexpected color - so the app switches to
        // opaque tints instead (see App.IsGlassActive).
        public static bool AreTransparencyEffectsEnabled()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                if (key?.GetValue("EnableTransparency") is int i)
                {
                    return i != 0;
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"Fehler beim Lesen der Windows-Transparenzeinstellung: {ex.Message}");
            }
            return true;
        }

        public static void ApplyToAllWindows()
        {
            // Windows belong to the application's thread (a test host may apply a theme from another one).
            if (Application.Current == null || !Application.Current.Dispatcher.CheckAccess())
            {
                return;
            }

            foreach (Window window in Application.Current.Windows)
            {
                Apply(window);
            }
        }

        public static void Apply(Window window)
        {
            var helper = new WindowInteropHelper(window);
            if (helper.Handle == IntPtr.Zero)
            {
                // No HWND yet - apply as soon as it exists (fires once per window).
                window.SourceInitialized += OnSourceInitialized;
                return;
            }

            ApplyToHandle(window, helper.Handle);
        }

        private static void OnSourceInitialized(object? sender, EventArgs e)
        {
            if (sender is Window window)
            {
                window.SourceInitialized -= OnSourceInitialized;
                ApplyToHandle(window, new WindowInteropHelper(window).Handle);
            }
        }

        private static void ApplyToHandle(Window window, IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            // Liquid Glass, or the Frutiger Aero glass frame (its frame and title bar show the backdrop; the content area
            // is painted opaque by Views/AeroBackdrop).
            bool glass = App.IsGlassActive || App.AeroGlassFrameInEffect;

            try
            {
                if (IsBackdropSupported)
                {
                    int dark = App.IsDarkMode ? 1 : 0;
                    DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));

                    // Windows 98 theme: square corners and no DWM border (RetroChrome draws the classic frame).
                    bool flat = GetIsFlatStrip(window) || App.IsRetroTheme;
                    int corners = flat ? DWMWCP_DONOTROUND : DWMWCP_ROUND;
                    DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corners, sizeof(int));

                    // Set every time (DWM keeps the value), so a window that stops being a strip gets its border back.
                    // Frutiger Aero: the dark outer edge of a Windows 7 window (COLORREF 0x00BBGGRR = #2E3F55).
                    int border = flat ? DWMWA_COLOR_NONE : App.IsAeroTheme ? AeroOuterEdgeColor : DWMWA_COLOR_DEFAULT;
                    DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref border, sizeof(int));

                    // Aero glass was blurred: always Acrylic there, whatever backdrop the Liquid Glass setting names.
                    int backdrop = !glass
                        ? DWMSBT_NONE
                        : App.CurrentBackdropKind == BackdropKind.Mica && !App.IsAeroTheme ? DWMSBT_MAINWINDOW : DWMSBT_TRANSIENTWINDOW;
                    DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
                }

                // Whatever WPF doesn't paint shows through as this color. Transparent lets the
                // backdrop through; in Solid mode an opaque window color avoids a black flash
                // on the newly exposed edge while resizing.
                if (PresentationSource.FromVisual(window) is HwndSource source && source.CompositionTarget != null)
                {
                    source.CompositionTarget.BackgroundColor = glass ? Colors.Transparent : GetOpaqueWindowColor();
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"Fenster-Hintergrundmaterial konnte nicht angewendet werden: {ex.Message}");
            }
        }

        private static Color GetOpaqueWindowColor()
        {
            if (Application.Current?.TryFindResource("WindowBackgroundColor") is Color c)
            {
                return Color.FromRgb(c.R, c.G, c.B);
            }
            return Colors.Black;
        }
    }
}
