using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Views;

namespace ArbeitszeitBericht.Tests;

/// <summary>
/// WPF lays a window out at no less than the system minimum window size (136 x 39 px) even when the window is
/// smaller (and ignores the window's own MinWidth/Width/WM_GETMINMAXINFO tweaks). The tracker's collapsed tiles
/// are smaller than that, so their stretched content was laid out too wide and cut off at the window's edge:
/// the Anzeige tile on a side edge showed "00:15" / "von 0" with the dot at the far right, and the old Ring
/// (38 x 38) was drawn outside its window. The window HANDLE has always had the right size - only the layout
/// was wrong - and the clamp only shows once the window is shown on a monitor.
///
/// So these tests really show the window - but DWM-CLOAKED before it is shown, so it is never visible (not even
/// for a frame) and never takes the focus (WS_EX_NOACTIVATE, tool window). If cloaking fails, the test does
/// nothing rather than flash a window on the screen.
/// </summary>
public class EdgeTrackerSizeTests
{
    private const int DWMWA_CLOAK = 13;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private sealed class NoHost : IEdgeTrackerHost
    {
        public string DatabasePath => string.Empty;
        public TextEditorControl? FindEditor(DateTime date) => null;
        public void OpenEditorFromTracker(DateTime date) { }
        public void OnTrackerSavedDay(DateTime date) { }
    }

    [Theory]
    [InlineData(TrackerStyle.Line, TrackerEdge.Right)]
    [InlineData(TrackerStyle.Line, TrackerEdge.Top)]
    [InlineData(TrackerStyle.Timeline, TrackerEdge.Left)]
    [InlineData(TrackerStyle.Timeline, TrackerEdge.Bottom)]
    [InlineData(TrackerStyle.Label, TrackerEdge.Right)]
    [InlineData(TrackerStyle.Label, TrackerEdge.Left)]
    [InlineData(TrackerStyle.Label, TrackerEdge.Top)]
    [InlineData(TrackerStyle.Label, TrackerEdge.Bottom)]
    public void CollapsedTile_HasItsOwnSize_AndItsContentIsLaidOutAtThatSize(TrackerStyle style, TrackerEdge edge)
    {
        Exception? error = null;
        string? failure = null;

        var thread = new Thread(() =>
        {
            try
            {
                if (Application.Current == null) { var app = new App(); app.InitializeComponent(); }

                var window = new EdgeTrackerWindow(new NoHost());
                var flags = BindingFlags.NonPublic | BindingFlags.Instance;
                typeof(EdgeTrackerWindow).GetField("_style", flags)!.SetValue(window, style);
                typeof(EdgeTrackerWindow).GetField("_edge", flags)!.SetValue(window, edge);

                IntPtr hwnd = new WindowInteropHelper(window).EnsureHandle();
                int cloak = 1;
                if (DwmSetWindowAttribute(hwnd, DWMWA_CLOAK, ref cloak, sizeof(int)) != 0)
                {
                    window.Close();
                    return; // cannot hide it: do not show a window in a test
                }

                var (expectedWidth, expectedHeight) = ((double, double))typeof(EdgeTrackerWindow).GetMethod("CollapsedSize", flags)!.Invoke(window, null)!;

                window.ShowTracker();
                window.UpdateLayout();

                double scale = System.Windows.Media.VisualTreeHelper.GetDpi(window).DpiScaleX;
                GetWindowRect(hwnd, out var rect);
                var strip = (FrameworkElement)window.FindName("StripView");
                var labelView = (FrameworkElement)window.FindName("LabelView");

                if (Math.Abs((rect.Right - rect.Left) - expectedWidth * scale) > 1 || Math.Abs((rect.Bottom - rect.Top) - expectedHeight * scale) > 1)
                {
                    failure = $"window is {rect.Right - rect.Left}x{rect.Bottom - rect.Top} px, expected {expectedWidth * scale}x{expectedHeight * scale}";
                }
                else if (strip.Width != expectedWidth || strip.Height != expectedHeight)
                {
                    failure = $"StripView is set to {strip.Width}x{strip.Height}, expected {expectedWidth}x{expectedHeight}";
                }
                else if (strip.ActualWidth > 0 && (Math.Abs(strip.ActualWidth - expectedWidth) > 1 || Math.Abs(strip.ActualHeight - expectedHeight) > 1))
                {
                    failure = $"content is laid out {strip.ActualWidth}x{strip.ActualHeight}, expected {expectedWidth}x{expectedHeight}";
                }
                else if (style == TrackerStyle.Label && labelView.ActualWidth > expectedWidth)
                {
                    failure = $"Anzeige content is {labelView.ActualWidth} wide in a {expectedWidth} wide tile";
                }

                window.Close();
            }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (error != null) throw error;
        Assert.Null(failure);
    }
}
