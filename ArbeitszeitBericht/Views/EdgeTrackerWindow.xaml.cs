using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using ArbeitszeitBericht.Converters;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;
using Serilog;

namespace ArbeitszeitBericht.Views
{
    /// <summary>What the edge tracker needs from the main window.</summary>
    public interface IEdgeTrackerHost
    {
        /// <summary>The database file the app works on (may be empty).</summary>
        string DatabasePath { get; }

        /// <summary>The open editor tab for <paramref name="date"/>, or null.</summary>
        TextEditorControl? FindEditor(DateTime date);

        /// <summary>Brings the main window to the front and opens/selects the editor for <paramref name="date"/>.</summary>
        void OpenEditorFromTracker(DateTime date);

        /// <summary>The tracker wrote the entries of <paramref name="date"/> to the database.</summary>
        void OnTrackerSavedDay(DateTime date);
    }

    /// <summary>
    /// The live tracker at the screen edge: a thin always-on-top strip that shows how much of today's target is
    /// done (heatmap color) and opens into a card on hover - current project, time since, today vs. target,
    /// estimated end of the day, overtime balance, ArbZG hints, and buttons that enter a row at the current time
    /// (rounded like the editor's "Jetzt"): another project, Pause, Feierabend. Writes go to the database at once
    /// (with "Rückgängig"), unless today's editor tab has unsaved changes - then into that editor, unsaved.
    /// The numbers are <see cref="LiveTracker"/>. Owned (created/closed) by MainWindow; see AGENTS.md.
    /// </summary>
    public partial class EdgeTrackerWindow : Window
    {
        // Collapsed sizes in DIP per style ("across" = away from the edge, "along" = along the edge).
        private const double StripThickness = 6;     // Linie
        private const double StripLength = 120;
        private const double TimelineThickness = 8;  // Zeitleiste
        private const double TimelineLength = 160;
        private const double LabelWideWidth = 250;   // Anzeige on the top/bottom edge
        private const double LabelWideHeight = 30;
        private const double LabelTallWidth = 72;    // Anzeige on the left/right edge ("05:40:12" must fit)
        private const double LabelTallHeight = 70;
        private const double CardWidth = 300;
        private const double TargetMarkerThickness = 2;
        private const double CardHorizontalPadding = 28; // CardView.Padding left + right
        private const int DragThresholdPx = 4;
        // Near a corner the strip keeps its edge until another edge is this much nearer (DIP).
        private const double CornerHysteresis = 24;
        private const int MaxPickerItems = 8;

        private readonly IEdgeTrackerHost _host;
        private readonly DispatcherTimer _minuteTimer = new();
        private readonly DispatcherTimer _hoverTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
        private readonly DispatcherTimer _collapseTimer = new() { Interval = TimeSpan.FromMilliseconds(450) };
        private readonly DispatcherTimer _statusTimer = new() { Interval = TimeSpan.FromSeconds(12) };
        // The "Anzeige" style shows seconds: this ticks once a second, but only while that style is shown collapsed
        // and work is running (otherwise the number does not change) - see UpdateSecondTimer.
        private readonly DispatcherTimer _secondTimer = new() { Interval = TimeSpan.FromSeconds(1) };
        // Runs only while the mouse button is held on the strip or the card header.
        private readonly DispatcherTimer _dragTimer = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(15) };

        private IntPtr _hwnd;
        private bool _expanded;
        private bool _pickerOpen;
        private bool _keyboardMode;
        private bool _hiddenForFullscreen;
        private bool _busy;

        // Placement (settings EdgeTrackerEdge / EdgeTrackerPosition = 0..1 along the edge / EdgeTrackerMonitor = device name).
        private TrackerEdge _edge;
        private TrackerStyle _style;
        private bool _menuOpen;
        private double _position;
        private string _monitorName = string.Empty;

        // Dragging the strip along the edge.
        private bool _mouseDown;
        private bool _dragging;
        private bool _dragFromStrip;
        private NativeMethods.POINT _downPoint;

        // Data. Database reads run in the background; _dbRows are today's stored rows (an open editor tab for
        // today is read live instead, see Refresh).
        private string _path = string.Empty;
        private DateTime _rowsDate;
        private bool _rowsStale = true;
        private bool _balanceStale = true;
        private bool _loading;
        private bool _reloadPending;
        private List<(string Time, string Project)> _dbRows = new();
        private TargetHoursConfig? _config;
        private TimeSpan? _balanceBefore;
        private TrackerStatus? _status;
        private IReadOnlyList<(string Time, string Project)> _rows = Array.Empty<(string, string)>();

        // Picker data (loaded when the picker opens).
        private List<string> _recentProjects = new();
        private List<string> _allProjects = new();

        // The last write, for "Rückgängig".
        private (DateTime Date, List<(string Time, string Project)> Before, List<(string Time, string Project)> After)? _undo;

        private NativeMethods.WinEventDelegate? _winEventProc;
        private IntPtr _winEventHook;

        public EdgeTrackerWindow(IEdgeTrackerHost host)
        {
            _host = host;
            InitializeComponent();
            ReadPlacementSettings();

            // Applied by WindowBackdropService once the window handle exists.
            WindowBackdropService.SetIsFlatStrip(this, IsFlatStrip);

            _minuteTimer.Tick += (s, e) => { ScheduleMinuteTimer(); Refresh(); CheckFullscreen(); };
            _secondTimer.Tick += (s, e) => SecondTick();
            _hoverTimer.Tick += (s, e) => { _hoverTimer.Stop(); if (!_mouseDown) Expand(); };
            _collapseTimer.Tick += (s, e) =>
            {
                _collapseTimer.Stop();
                if (!_keyboardMode && !_mouseDown && !IsCursorOverWindow()) Collapse();
            };
            _statusTimer.Tick += (s, e) => { _statusTimer.Stop(); HideStatus(); };
            _dragTimer.Tick += DragTimer_Tick;

            SourceInitialized += OnSourceInitialized;
            DpiChanged += (s, e) => Dispatcher.BeginInvoke(ApplyLayout, DispatcherPriority.Background);
            Closed += OnClosed;
        }

        /// <summary>Creates the window at its place (no flash at a default position) and shows it without activating it.</summary>
        public void ShowTracker()
        {
            new WindowInteropHelper(this).EnsureHandle();
            RenderStrip();
            ApplyLayout();
            Show();
            ApplyLayout();
            ScheduleMinuteTimer();
            Refresh();
            CheckFullscreen();
        }

        /// <summary>The edge setting changed.</summary>
        public void ReloadPlacement()
        {
            ReadPlacementSettings();
            if (_expanded) Collapse(); // redraws the strip in the new style
            else ShowCollapsed();
        }

        // Linie and Zeitleiste are a few pixels thin: square corners, no DWM border (see
        // WindowBackdropService.IsFlatStrip). Anzeige and the card get the normal rounded corners.
        private bool IsFlatStrip => !_expanded && _style is (TrackerStyle.Line or TrackerStyle.Timeline);

        private void ApplyChrome()
        {
            WindowBackdropService.SetIsFlatStrip(this, IsFlatStrip);
            WindowBackdropService.Apply(this);
        }

        /// <summary>Draws the collapsed tracker with its chrome and puts it at its place.</summary>
        private void ShowCollapsed()
        {
            ApplyChrome();
            RenderStrip();
            ApplyLayout();
        }

        /// <summary>The collapsed window size in DIP for the current style and edge.</summary>
        private (double Width, double Height) CollapsedSize()
        {
            bool vertical = EdgeSnap.IsVertical(_edge);
            (double across, double along) = _style switch
            {
                TrackerStyle.Timeline => (TimelineThickness, TimelineLength),
                TrackerStyle.Label => vertical ? (LabelTallWidth, LabelTallHeight) : (LabelWideHeight, LabelWideWidth),
                _ => (StripThickness, StripLength)
            };
            return vertical ? (across, along) : (along, across);
        }

        /// <summary>Something was saved somewhere in the app: today's rows and the balance are read again.</summary>
        public void Invalidate()
        {
            _rowsStale = true;
            _balanceStale = true;
            Refresh();
        }

        private void ReadPlacementSettings()
        {
            var settings = Properties.Settings.Default;
            _edge = Enum.TryParse<TrackerEdge>(settings.EdgeTrackerEdge, true, out var edge) ? edge : TrackerEdge.Right;
            _style = TrackerTimeline.ParseStyle(settings.EdgeTrackerStyle);
            _position = double.IsFinite(settings.EdgeTrackerPosition) ? Math.Clamp(settings.EdgeTrackerPosition, 0.0, 1.0) : 0.5;
            _monitorName = settings.EdgeTrackerMonitor ?? string.Empty;
        }

        #region Window, placement and native

        private void OnSourceInitialized(object? sender, EventArgs e)
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            SetNoActivate(true);
            if (HwndSource.FromHwnd(_hwnd) is HwndSource source)
            {
                source.AddHook(WndProc);
            }

            // Foreground changes: hide while a full-screen app (video, presentation, game) is in front.
            _winEventProc = (hook, evt, hwnd, idObject, idChild, thread, time) => CheckFullscreen();
            _winEventHook = NativeMethods.SetWinEventHook(NativeMethods.EVENT_SYSTEM_FOREGROUND, NativeMethods.EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero, _winEventProc, 0, 0, NativeMethods.WINEVENT_OUTOFCONTEXT);
        }

        private void OnClosed(object? sender, EventArgs e)
        {
            _minuteTimer.Stop();
            _secondTimer.Stop();
            _hoverTimer.Stop();
            _collapseTimer.Stop();
            _statusTimer.Stop();
            if (_dragTimer.IsEnabled)
            {
                _dragTimer.Stop();
                Mouse.OverrideCursor = null;
            }
            if (_winEventHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWinEvent(_winEventHook);
                _winEventHook = IntPtr.Zero;
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            // Windows' minimum track size would keep the 6 px strip from getting that thin.
            if (msg == NativeMethods.WM_GETMINMAXINFO)
            {
                var info = Marshal.PtrToStructure<NativeMethods.MINMAXINFO>(lParam);
                info.ptMinTrackSize.X = 1;
                info.ptMinTrackSize.Y = 1;
                Marshal.StructureToPtr(info, lParam, true);
                handled = true;
            }
            // Alt+F4 while the search box has the keyboard: the tracker is switched off in the settings, not closed.
            else if (msg == NativeMethods.WM_SYSCOMMAND && (wParam.ToInt64() & 0xFFF0) == NativeMethods.SC_CLOSE)
            {
                handled = true;
                Collapse();
            }
            return IntPtr.Zero;
        }

        // WS_EX_NOACTIVATE: clicking the strip or a button does not take the focus from the app the user works in.
        // Lifted only while the search box is used (it needs the keyboard).
        private void SetNoActivate(bool noActivate)
        {
            if (_hwnd == IntPtr.Zero) return;
            long style = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
            style |= NativeMethods.WS_EX_TOOLWINDOW;
            style = noActivate ? style | NativeMethods.WS_EX_NOACTIVATE : style & ~NativeMethods.WS_EX_NOACTIVATE;
            NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(style));
        }

        private IntPtr ResolveMonitor()
        {
            if (!string.IsNullOrEmpty(_monitorName))
            {
                IntPtr found = IntPtr.Zero;
                NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr monitor, IntPtr hdc, ref NativeMethods.RECT rect, IntPtr data) =>
                {
                    var info = NativeMethods.MONITORINFOEX.Create();
                    if (NativeMethods.GetMonitorInfo(monitor, ref info) && string.Equals(info.szDevice, _monitorName, StringComparison.OrdinalIgnoreCase))
                    {
                        found = monitor;
                        return false;
                    }
                    return true;
                }, IntPtr.Zero);
                if (found != IntPtr.Zero) return found;
            }
            return NativeMethods.MonitorFromPoint(new NativeMethods.POINT(), NativeMethods.MONITOR_DEFAULTTOPRIMARY);
        }

        private double GetMonitorScale(IntPtr monitor)
        {
            // Already on that monitor: the DPI WPF lays the content out with, so window and content always match.
            if (_hwnd != IntPtr.Zero && NativeMethods.MonitorFromWindow(_hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST) == monitor)
            {
                return VisualTreeHelper.GetDpi(this).DpiScaleX;
            }
            try
            {
                if (NativeMethods.GetDpiForMonitor(monitor, 0, out uint dpiX, out _) == 0 && dpiX > 0)
                {
                    return dpiX / 96.0;
                }
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                // No per-monitor DPI API: the window's own DPI.
            }
            return VisualTreeHelper.GetDpi(this).DpiScaleX;
        }

        /// <summary>Puts the window at its edge, as strip or card, in device pixels of its monitor.</summary>
        private void ApplyLayout()
        {
            if (_hwnd == IntPtr.Zero) return;

            IntPtr monitor = ResolveMonitor();
            var info = NativeMethods.MONITORINFOEX.Create();
            if (!NativeMethods.GetMonitorInfo(monitor, ref info)) return;
            var work = info.rcWork;
            double scale = GetMonitorScale(monitor);

            bool vertical = EdgeSnap.IsVertical(_edge);
            double widthDip, heightDip;
            if (_expanded)
            {
                CardView.Width = CardWidth;
                CardView.Measure(new Size(CardWidth, double.PositiveInfinity));
                widthDip = CardWidth;
                heightDip = Math.Ceiling(CardView.DesiredSize.Height);
            }
            else
            {
                (widthDip, heightDip) = CollapsedSize();
                // The content gets exactly the tile's size (see the note on StripView in the XAML): the window's
                // own layout size can be larger than the window (WPF clamps it to the system minimum 136 x 39).
                StripView.Width = widthDip;
                StripView.Height = heightDip;
            }

            int workWidth = work.Right - work.Left, workHeight = work.Bottom - work.Top;
            int w = Math.Min(workWidth, Math.Max(1, (int)Math.Round(widthDip * scale)));
            int h = Math.Min(workHeight, Math.Max(1, (int)Math.Round(heightDip * scale)));

            // Strip and card hug the edge; along it they are centered on the stored position and kept on screen.
            int x, y;
            if (vertical)
            {
                x = _edge == TrackerEdge.Right ? work.Right - w : work.Left;
                int center = work.Top + (int)Math.Round(_position * workHeight);
                y = Math.Clamp(center - h / 2, work.Top, work.Bottom - h);
            }
            else
            {
                y = _edge == TrackerEdge.Bottom ? work.Bottom - h : work.Top;
                int center = work.Left + (int)Math.Round(_position * workWidth);
                x = Math.Clamp(center - w / 2, work.Left, work.Right - w);
            }

            NativeMethods.SetWindowPos(_hwnd, NativeMethods.HWND_TOPMOST, x, y, w, h, NativeMethods.SWP_NOACTIVATE);
        }

        private bool IsCursorOverWindow()
        {
            if (_hwnd == IntPtr.Zero || !NativeMethods.GetCursorPos(out var p) || !NativeMethods.GetWindowRect(_hwnd, out var r)) return false;
            return p.X >= r.Left && p.X < r.Right && p.Y >= r.Top && p.Y < r.Bottom;
        }

        // Hidden while the foreground window covers the tracker's whole monitor (full-screen video, presentation,
        // game). Checked on every foreground change and once a minute (going full screen inside the same window
        // raises no foreground change).
        private void CheckFullscreen()
        {
            if (_hwnd == IntPtr.Zero) return;
            bool fullscreen = IsForegroundFullscreen();
            if (fullscreen == _hiddenForFullscreen) return;

            _hiddenForFullscreen = fullscreen;
            if (fullscreen)
            {
                Collapse();
                Hide();
            }
            else
            {
                Show();
                ApplyLayout();
            }
            UpdateSecondTimer();
        }

        private bool IsForegroundFullscreen()
        {
            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == _hwnd || fg == NativeMethods.GetShellWindow() || fg == NativeMethods.GetDesktopWindow()) return false;

            var className = new System.Text.StringBuilder(64);
            NativeMethods.GetClassName(fg, className, className.Capacity);
            string cls = className.ToString();
            if (cls is "WorkerW" or "Progman" or "Shell_TrayWnd") return false;

            // A maximized window is not full screen (with an auto-hidden taskbar it covers the monitor, too).
            if (NativeMethods.IsZoomed(fg)) return false;
            if (NativeMethods.MonitorFromWindow(fg, NativeMethods.MONITOR_DEFAULTTONEAREST) != ResolveMonitor()) return false;
            var info = NativeMethods.MONITORINFOEX.Create();
            if (!NativeMethods.GetMonitorInfo(ResolveMonitor(), ref info) || !NativeMethods.GetWindowRect(fg, out var r)) return false;

            var m = info.rcMonitor;
            return r.Left <= m.Left && r.Top <= m.Top && r.Right >= m.Right && r.Bottom >= m.Bottom;
        }

        private void ScheduleMinuteTimer()
        {
            // Just after the next full minute, so "seit"/elapsed tick with the clock.
            var now = DateTime.Now;
            _minuteTimer.Stop();
            _minuteTimer.Interval = TimeSpan.FromSeconds(60 - now.Second) - TimeSpan.FromMilliseconds(now.Millisecond) + TimeSpan.FromMilliseconds(200);
            _minuteTimer.Start();
        }

        #endregion

        #region Hover, expand, collapse, drag

        private void Window_MouseEnter(object sender, MouseEventArgs e)
        {
            if (_expanded)
            {
                _collapseTimer.Stop();
            }
            else if (e.LeftButton != MouseButtonState.Pressed)
            {
                _hoverTimer.Start();
            }
        }

        private void Window_MouseLeave(object sender, MouseEventArgs e)
        {
            _hoverTimer.Stop();
            if (_expanded && !_keyboardMode)
            {
                _collapseTimer.Start();
            }
        }

        private void Window_Deactivated(object? sender, EventArgs e)
        {
            // Only reachable in keyboard mode (otherwise the window is never active).
            if (_keyboardMode) Collapse();
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Collapse();
                e.Handled = true;
            }
        }

        private void Expand()
        {
            if (_expanded || _hiddenForFullscreen || _mouseDown || _menuOpen) return;
            _expanded = true;
            UpdateSecondTimer(); // the card shows minutes; the strip's per-second tick pauses
            _hoverTimer.Stop();
            StripView.Visibility = Visibility.Collapsed;
            CardView.Visibility = Visibility.Visible;
            ApplyChrome();
            Refresh(); // renders the card and lays the window out
            ApplyLayout();
        }

        private void Collapse()
        {
            _collapseTimer.Stop();
            _hoverTimer.Stop();
            if (!_expanded) return;
            _expanded = false;
            ExitKeyboardMode();
            ClosePicker(layout: false);
            HideStatus(layout: false);
            CardView.Visibility = Visibility.Collapsed;
            StripView.Visibility = Visibility.Visible;
            ShowCollapsed();
        }

        private void EnterKeyboardMode()
        {
            if (_keyboardMode) return;
            _keyboardMode = true;
            _collapseTimer.Stop();
            SetNoActivate(false);
            Activate();
        }

        private void ExitKeyboardMode()
        {
            if (!_keyboardMode) return;
            _keyboardMode = false;
            SetNoActivate(true);
        }

        // Right-click on the collapsed tracker: choose its look (the same setting as in Einstellungen > Allgemein).
        private void Strip_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (_mouseDown) return;
            _hoverTimer.Stop();

            var menu = new ContextMenu { PlacementTarget = StripView, Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint };
            foreach (TrackerStyle style in Enum.GetValues<TrackerStyle>())
            {
                var item = new MenuItem
                {
                    Header = TrackerTimeline.DisplayName(style),
                    IsCheckable = true,
                    IsChecked = style == _style
                };
                item.Click += (s, args) => App.SetEdgeTrackerStyle(style);
                menu.Items.Add(item);
            }
            menu.Opened += (s, args) => _menuOpen = true;
            menu.Closed += (s, args) => _menuOpen = false;
            menu.IsOpen = true;
        }

        // Dragging: started by pressing on the strip or on the card's header. It follows the real cursor and mouse
        // button (polled while the button is down) instead of WPF mouse events: the strip is only 6 px wide and
        // this window never becomes active, so the drag must not depend on the cursor staying over it or on the
        // mouse capture. Capture is still taken, so the move cursor shows over other windows too.
        private void Strip_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            BeginPointerDrag(fromStrip: true);
            e.Handled = true;
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            BeginPointerDrag(fromStrip: false);
            e.Handled = true;
        }

        private void BeginPointerDrag(bool fromStrip)
        {
            if (_mouseDown || !NativeMethods.GetCursorPos(out _downPoint)) return;
            _hoverTimer.Stop();
            _collapseTimer.Stop();
            _mouseDown = true;
            _dragging = false;
            _dragFromStrip = fromStrip;
            CaptureMouse();
            _dragTimer.Start();
        }

        private void DragTimer_Tick(object? sender, EventArgs e)
        {
            if (!IsPrimaryButtonDown())
            {
                EndPointerDrag();
                return;
            }
            if (!NativeMethods.GetCursorPos(out var p)) return;

            if (!_dragging)
            {
                if (Math.Abs(p.X - _downPoint.X) < DragThresholdPx && Math.Abs(p.Y - _downPoint.Y) < DragThresholdPx) return;
                _dragging = true;
                Mouse.OverrideCursor = Cursors.SizeAll;
                Collapse(); // dragged from the card: it turns into the strip that snaps to the edges
            }

            DragTo(p);
        }

        private void EndPointerDrag()
        {
            _dragTimer.Stop();
            bool wasDragging = _dragging;
            _mouseDown = false;
            _dragging = false;
            Mouse.OverrideCursor = null;
            if (IsMouseCaptured) ReleaseMouseCapture();

            if (wasDragging) SavePlacement();
            else if (_dragFromStrip) Expand(); // a click on the strip opens the card
        }

        private static bool IsPrimaryButtonDown()
        {
            // The primary button is the right one when the buttons are swapped (left-handed setting).
            int vk = NativeMethods.GetSystemMetrics(NativeMethods.SM_SWAPBUTTON) != 0 ? NativeMethods.VK_RBUTTON : NativeMethods.VK_LBUTTON;
            return (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0;
        }

        /// <summary>
        /// Snaps the strip to the edge nearest to <paramref name="p"/> on the monitor under it; it turns vertical on
        /// the left/right edge and horizontal on the top/bottom edge.
        /// </summary>
        private void DragTo(NativeMethods.POINT p)
        {
            IntPtr monitor = NativeMethods.MonitorFromPoint(p, NativeMethods.MONITOR_DEFAULTTONEAREST);
            var info = NativeMethods.MONITORINFOEX.Create();
            if (!NativeMethods.GetMonitorInfo(monitor, ref info)) return;
            var work = new PixelBounds(info.rcWork.Left, info.rcWork.Top, info.rcWork.Right, info.rcWork.Bottom);
            bool sameMonitor = string.Equals(info.szDevice, _monitorName, StringComparison.OrdinalIgnoreCase);
            int hysteresis = (int)Math.Round(CornerHysteresis * GetMonitorScale(monitor));

            var (edge, position) = EdgeSnap.Snap(work, p.X, p.Y, sameMonitor ? _edge : null, hysteresis);
            bool edgeChanged = edge != _edge;
            bool changed = edgeChanged || !sameMonitor || Math.Abs(position - _position) > 0.0001;
            _monitorName = info.szDevice;
            _edge = edge;
            _position = position;
            if (edgeChanged) RenderStrip();
            if (changed) ApplyLayout();
        }

        // Saved once at the drop (Settings.Save rewrites user.config - not on every mouse move).
        private void SavePlacement()
        {
            var settings = Properties.Settings.Default;
            settings.EdgeTrackerEdge = _edge.ToString();
            settings.EdgeTrackerPosition = _position;
            settings.EdgeTrackerMonitor = _monitorName;
            settings.Save();
        }

        #endregion

        #region Data

        /// <summary>Recomputes the status from the current rows; starts a background read when the data is stale.</summary>
        private void Refresh()
        {
            string path = _host.DatabasePath ?? string.Empty;
            if (!string.Equals(path, _path, StringComparison.OrdinalIgnoreCase))
            {
                _path = path;
                _config = null;
                // Nothing of the old database stays on screen (and the Anzeige second tick stops until the new
                // database was read - if it cannot be read, the minute tick retries instead of every second).
                _status = null;
                _balanceBefore = null;
                _dbRows = new();
                _rowsStale = true;
                _balanceStale = true;
                _undo = null;
            }

            if (string.IsNullOrEmpty(path) || !DatabaseService.DatabaseExists(path))
            {
                _status = null;
                RenderStrip();
                if (_expanded) RenderCard();
                return;
            }

            DateTime today = DateTime.Today;
            if (_rowsDate != today)
            {
                _rowsStale = true;
                _balanceStale = true;
            }

            if (_rowsStale || _config == null || (_expanded && _balanceStale))
            {
                StartLoad(path, today);
            }

            // An open editor tab for today is what the user sees (saved or not): read it live.
            var editor = _host.FindEditor(today);
            _rows = editor != null
                ? editor.GetRowsSnapshot()
                : (_rowsDate == today ? _dbRows : Array.Empty<(string, string)>());

            if (_config != null)
            {
                _status = ComputeStatus(_config, today);
            }

            RenderStrip();
            if (_expanded) RenderCard();
        }

        private TrackerStatus ComputeStatus(TargetHoursConfig config, DateTime today) =>
            LiveTracker.Compute(_rows, DateTime.Now.TimeOfDay, config.GetTargetHoursForDate(today), config.IsHoliday(today),
                Properties.Settings.Default.EnableBreakWarnings);

        // The per-second tick of the Anzeige style: recomputes from the stored rows already read (the minute tick
        // and Invalidate read them again) or from today's editor tab (cheap, and its unsaved edits show at once) -
        // no path or file check.
        private void SecondTick()
        {
            DateTime today = DateTime.Today;
            if (_config == null || _rowsDate != today)
            {
                Refresh(); // nothing for today yet (or past midnight): the full path
                return;
            }
            _rows = _host.FindEditor(today)?.GetRowsSnapshot() ?? _dbRows;
            _status = ComputeStatus(_config, today);
            RenderStrip();
        }

        private void StartLoad(string path, DateTime today)
        {
            if (_loading)
            {
                _reloadPending = true;
                return;
            }

            _loading = true;
            _reloadPending = false;
            // The balance (every day up to yesterday) is only needed for the card.
            bool needBalance = _expanded && _balanceStale;
            // Cleared before the read: an Invalidate during the read sets them again and triggers one more read.
            _rowsStale = false;
            if (needBalance) _balanceStale = false;

            Task.Run(() =>
            {
                var config = DatabaseService.GetTargetHoursConfig(path);
                var rows = DatabaseService.GetEntriesForDate(path, today).Select(i => (i.Time, i.Project)).ToList();
                TimeSpan? balance = needBalance ? DatabaseService.GetOvertimeBalanceBefore(path, today) : null;
                return (config, rows, balance);
            }).ContinueWith(task =>
            {
                _loading = false;
                if (task.IsFaulted)
                {
                    Log.Warning(task.Exception?.GetBaseException(), "Live-Tracker: Daten konnten nicht gelesen werden");
                }
                else if (string.Equals(path, _path, StringComparison.OrdinalIgnoreCase))
                {
                    var (config, rows, balance) = task.Result;
                    _config = config;
                    _dbRows = rows;
                    _rowsDate = today;
                    if (balance != null) _balanceBefore = balance;
                }

                if (_reloadPending)
                {
                    _reloadPending = false;
                    _rowsStale = true;
                }
                // A failed read is not retried in a loop: it waits for the next minute or Invalidate.
                if (task.IsFaulted) return;
                Refresh();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        #endregion

        #region Rendering

        /// <summary>Draws the collapsed tracker in the chosen style.</summary>
        private void RenderStrip()
        {
            LineView.Visibility = _style == TrackerStyle.Line ? Visibility.Visible : Visibility.Collapsed;
            TimelineView.Visibility = _style == TrackerStyle.Timeline ? Visibility.Visible : Visibility.Collapsed;
            LabelView.Visibility = _style == TrackerStyle.Label ? Visibility.Visible : Visibility.Collapsed;

            switch (_style)
            {
                case TrackerStyle.Timeline: RenderTimeline(); break;
                case TrackerStyle.Label: RenderLabel(); break;
                default: RenderLine(); break;
            }
            UpdateSecondTimer();
        }

        private void UpdateSecondTimer()
        {
            bool needed = _style == TrackerStyle.Label && !_expanded && !_hiddenForFullscreen && IsVisible
                && _status?.State == TrackerState.Working;
            if (needed && !_secondTimer.IsEnabled) _secondTimer.Start();
            else if (!needed && _secondTimer.IsEnabled) _secondTimer.Stop();
        }

        // An ArbZG hint tints the empty part of the bar (Linie, Zeitleiste).
        private static string TrackResourceKey(TrackerStatus? status) =>
            status?.BreakHint == null ? "BorderBrush" : (status.BreakHintSevere ? "ErrorBrush" : "WarningBrush");

        /// <summary>The color of the state dot (Anzeige and the card).</summary>
        private static string StateResourceKey(TrackerStatus? status) => status?.State switch
        {
            TrackerState.Working => "SuccessBrush",
            TrackerState.OnBreak => "WarningBrush",
            _ => "SecondaryTextBrush"
        };

        /// <summary>What the day is doing right now (Anzeige and the card title).</summary>
        private static string StateTitle(TrackerStatus status) => status.State switch
        {
            TrackerState.NotStarted => "Noch nicht gestartet",
            TrackerState.OnBreak => "Pause",
            TrackerState.Finished => "Feierabend",
            _ => status.CurrentProject ?? string.Empty
        };

        /// <summary>A horizontal progress bar (Anzeige and the card): fill in the heatmap color, the target notch.</summary>
        private static void RenderProgressBar(Border fill, Border marker, double barWidth, TrackerStatus? status)
        {
            fill.Width = (status?.Progress ?? 0.0) * barWidth;
            fill.Background = status != null && status.Credited > TimeSpan.Zero ? HeatBrush(status) : null;
            if (status?.TargetMarker is double at)
            {
                marker.Visibility = Visibility.Visible;
                marker.Margin = new Thickness(Math.Clamp(at * barWidth - TargetMarkerThickness / 2, 0, barWidth - TargetMarkerThickness), 0, 0, 0);
            }
            else
            {
                marker.Visibility = Visibility.Collapsed;
            }
        }

        /// <summary>Zeitleiste: one rectangle per block (project color; Pause in the warning color, absences muted).</summary>
        private void RenderTimeline()
        {
            TimelineTrack.SetResourceReference(Border.BackgroundProperty, TrackResourceKey(_status));
            TimelineCanvas.Children.Clear();
            if (_status == null) return;

            var layout = TrackerTimeline.Build(_rows, DateTime.Now.TimeOfDay, _status);
            if (layout == null) return;

            bool vertical = EdgeSnap.IsVertical(_edge);
            double length = TimelineLength, thickness = TimelineThickness;

            System.Windows.Shapes.Rectangle Bar(double start, double end)
            {
                double size = Math.Max(1, (end - start) * length);
                var rect = new System.Windows.Shapes.Rectangle
                {
                    Width = vertical ? thickness : size,
                    Height = vertical ? size : thickness
                };
                // Vertical: the day runs from the bottom up (like the Linie fill), horizontal: left to right.
                Canvas.SetLeft(rect, vertical ? 0 : start * length);
                Canvas.SetTop(rect, vertical ? (1 - end) * length : 0);
                TimelineCanvas.Children.Add(rect);
                return rect;
            }

            foreach (var segment in layout.Segments)
            {
                var rect = Bar(segment.Start, segment.End);
                switch (segment.Kind)
                {
                    case TimelineSegmentKind.Pause:
                        rect.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "WarningBrush");
                        rect.Opacity = 0.45;
                        break;
                    case TimelineSegmentKind.Absence:
                        rect.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "SecondaryTextBrush");
                        rect.Opacity = 0.6;
                        break;
                    default:
                        rect.Fill = ProjectColors.ForName(segment.Project);
                        break;
                }
            }

            if (layout.TargetReached is double target)
            {
                double half = TargetMarkerThickness / 2 / length;
                var marker = Bar(Math.Max(0, target - half), Math.Min(1, target + half));
                marker.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "TextBrush");
            }
        }

        /// <summary>Anzeige: "05:40:12 / 08:00 · Projekt" on the top/bottom edge, "05:40:12" / "von 08:00" stacked on the sides.</summary>
        private void RenderLabel()
        {
            var status = _status;
            bool vertical = EdgeSnap.IsVertical(_edge);
            double barWidth = vertical ? LabelTallWidth - 16 : LabelWideWidth - 24;
            LabelView.Margin = vertical ? new Thickness(8, 0, 8, 0) : new Thickness(12, 0, 12, 0);
            LabelLine.Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal;
            LabelDot.Margin = vertical ? new Thickness(0, 0, 0, 3) : new Thickness(0, 0, 6, 0);
            LabelDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, StateResourceKey(status));
            LabelText.MaxWidth = vertical ? barWidth : barWidth - 13;

            LabelText.Inlines.Clear();
            if (status == null)
            {
                LabelText.Inlines.Add(new Run("–"));
            }
            else
            {
                // No target: "Std."; over the target: the overtime; else the target ("von"/"/" before it).
                string secondary;
                if (status.Target <= TimeSpan.Zero)
                {
                    secondary = "Std.";
                }
                else if (status.TargetMarker != null)
                {
                    string overtime = LiveTracker.FormatClock(status.Delta, signed: true);
                    secondary = vertical ? overtime : $"({overtime})";
                }
                else
                {
                    secondary = $"{(vertical ? "von" : "/")} {TimeHelper.FormatTimeSpan(status.Target)}";
                }

                LabelText.Inlines.Add(new Run(LiveTracker.FormatClock(status.Credited)) { FontWeight = FontWeights.SemiBold });
                if (vertical) LabelText.Inlines.Add(new LineBreak());
                var secondaryRun = new Run(vertical ? secondary : " " + secondary);
                secondaryRun.SetResourceReference(TextElement.ForegroundProperty, "SecondaryTextBrush");
                LabelText.Inlines.Add(secondaryRun);

                if (!vertical)
                {
                    string what = StateTitle(status);
                    if (what.Length > 0)
                    {
                        var whatRun = new Run($" · {what}");
                        whatRun.SetResourceReference(TextElement.ForegroundProperty, "SecondaryTextBrush");
                        LabelText.Inlines.Add(whatRun);
                    }
                }
            }

            RenderProgressBar(LabelBarFill, LabelBarMarker, barWidth, status);
        }

        /// <summary>Linie: the share of today's target in the heatmap color.</summary>
        private void RenderLine()
        {
            bool vertical = EdgeSnap.IsVertical(_edge);
            var status = _status;
            bool started = status != null && status.State != TrackerState.NotStarted;

            double progress = status?.Progress ?? 0.0;
            if (started) progress = Math.Max(progress, 0.08); // a visible stub as soon as the day runs
            double length = progress * StripLength;

            if (vertical)
            {
                StripFill.VerticalAlignment = VerticalAlignment.Bottom;
                StripFill.HorizontalAlignment = HorizontalAlignment.Stretch;
                StripFill.Width = double.NaN;
                StripFill.Height = length;
            }
            else
            {
                StripFill.HorizontalAlignment = HorizontalAlignment.Left;
                StripFill.VerticalAlignment = VerticalAlignment.Stretch;
                StripFill.Height = double.NaN;
                StripFill.Width = length;
            }

            StripFill.Background = started ? HeatBrush(status!) : null;
            StripFill.Opacity = status?.State is TrackerState.OnBreak or TrackerState.Finished ? 0.55 : 1.0;

            // Over the target the strip is full and stands for the whole day; a 2 DIP notch across it marks where
            // the target was reached (measured from the start of the fill: the bottom, or the left end).
            if (status?.TargetMarker is double marker)
            {
                double offset = Math.Clamp(marker * StripLength - TargetMarkerThickness / 2, 0, StripLength - TargetMarkerThickness);
                StripTargetMarker.Visibility = Visibility.Visible;
                if (vertical)
                {
                    StripTargetMarker.HorizontalAlignment = HorizontalAlignment.Stretch;
                    StripTargetMarker.VerticalAlignment = VerticalAlignment.Bottom;
                    StripTargetMarker.Width = double.NaN;
                    StripTargetMarker.Height = TargetMarkerThickness;
                    StripTargetMarker.Margin = new Thickness(0, 0, 0, offset);
                }
                else
                {
                    StripTargetMarker.HorizontalAlignment = HorizontalAlignment.Left;
                    StripTargetMarker.VerticalAlignment = VerticalAlignment.Stretch;
                    StripTargetMarker.Width = TargetMarkerThickness;
                    StripTargetMarker.Height = double.NaN;
                    StripTargetMarker.Margin = new Thickness(offset, 0, 0, 0);
                }
            }
            else
            {
                StripTargetMarker.Visibility = Visibility.Collapsed;
            }

            StripTrack.SetResourceReference(Border.BackgroundProperty, TrackResourceKey(status));
        }

        private static Brush HeatBrush(TrackerStatus status)
        {
            double target = status.Target.TotalHours;
            return DayColorConverter.GetBrushForHours(status.Credited.TotalHours, target > 0 ? target : 8.0);
        }

        private void RenderCard()
        {
            var status = _status;
            DateTime today = DateTime.Today;
            var editor = _host.FindEditor(today);

            if (status == null)
            {
                bool noDatabase = string.IsNullOrEmpty(_path) || !DatabaseService.DatabaseExists(_path);
                TitleText.Text = noDatabase ? "Keine Datenbank" : "Wird geladen…";
                SubtitleText.Text = noDatabase ? "Bitte in den Einstellungen eine Datenbank wählen." : string.Empty;
                StateDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, StateResourceKey(null));
                NumbersPanel.Visibility = Visibility.Collapsed;
                HintRow.Visibility = Visibility.Collapsed;
                SubtitleIcon.Visibility = Visibility.Collapsed;
                NoteText.Visibility = Visibility.Collapsed;
                ActionsPanel.Visibility = Visibility.Collapsed;
                ClosePicker(layout: false);
                ApplyLayout();
                return;
            }

            NumbersPanel.Visibility = Visibility.Visible;
            ActionsPanel.Visibility = Visibility.Visible;

            string? holiday = _config?.GetHolidayName(today);
            string since = status.CurrentSince is TimeSpan s ? LiveTracker.Format(s) : string.Empty;
            string elapsed = LiveTracker.FormatDuration(status.CurrentElapsed);

            TitleText.Text = StateTitle(status);
            TitleText.ToolTip = TitleText.Text;
            SubtitleIcon.Visibility = Visibility.Collapsed;
            switch (status.State)
            {
                case TrackerState.NotStarted:
                    SubtitleIcon.Visibility = holiday != null ? Visibility.Visible : Visibility.Collapsed;
                    SubtitleText.Text = holiday != null ? $"Feiertag: {holiday}"
                        : status.Target > TimeSpan.Zero ? $"Soll heute {LiveTracker.FormatDuration(status.Target)} Std."
                        : "Heute kein Soll";
                    break;
                case TrackerState.Working:
                case TrackerState.OnBreak:
                    SubtitleText.Text = $"seit {since} · {elapsed} Std.";
                    break;
                case TrackerState.Absent:
                    SubtitleText.Text = $"ab {since}";
                    break;
                case TrackerState.Finished:
                    SubtitleText.Text = $"seit {since}";
                    break;
            }

            StateDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, StateResourceKey(status));

            RenderProgressBar(ProgressFill, ProgressTargetMarker, CardWidth - CardHorizontalPadding, status);
            ProgressTargetMarker.ToolTip = status.TargetReachedAt is TimeSpan reached
                ? $"Soll-Zeit erreicht um {LiveTracker.Format(reached)}"
                : "Soll-Zeit erreicht";

            HoursText.Text = status.Target > TimeSpan.Zero
                ? $"{LiveTracker.FormatDuration(status.Credited)} / {LiveTracker.FormatDuration(status.Target)} Std."
                : $"{LiveTracker.FormatDuration(status.Credited)} Std.";

            EtaText.Text = status.EstimatedEnd is TimeSpan end
                ? $"Feierabend ≈ {LiveTracker.Format(end)}"
                : status.Target > TimeSpan.Zero && status.Remaining == TimeSpan.Zero
                    ? (status.TargetReachedAt is TimeSpan reachedAt
                        ? $"Soll erreicht um {LiveTracker.Format(reachedAt)} ({LiveTracker.FormatDuration(status.Delta, signed: true)})"
                        : $"Soll erreicht ({LiveTracker.FormatDuration(status.Delta, signed: true)})")
                    : string.Empty;
            EtaText.ToolTip = status.EstimatedEnd != null && status.MissingBreak > TimeSpan.Zero
                ? $"Inklusive {status.MissingBreak.TotalMinutes:0} Min. noch fehlender Pause (ArbZG §4)"
                : null;

            var parts = new List<string>();
            if (status.State != TrackerState.NotStarted)
            {
                parts.Add($"Heute {LiveTracker.FormatDuration(status.Delta, signed: true)}");
            }
            if (_balanceBefore is TimeSpan before)
            {
                // The real account: initial balance + every day before today + today so far.
                TimeSpan balance = before + (status.State == TrackerState.NotStarted ? TimeSpan.Zero : status.Delta);
                parts.Add($"Saldo {LiveTracker.FormatDuration(balance, signed: true)}");
            }
            BalanceText.Text = string.Join(" · ", parts);
            BalanceText.Visibility = parts.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            HintText.Text = status.BreakHint ?? string.Empty;
            string hintBrush = status.BreakHintSevere ? "ErrorBrush" : "WarningBrush";
            HintText.SetResourceReference(TextBlock.ForegroundProperty, hintBrush);
            HintIcon.SetResourceReference(Views.Icon.FillProperty, hintBrush);
            HintRow.Visibility = status.BreakHint != null ? Visibility.Visible : Visibility.Collapsed;

            NoteText.Text = "Ungespeicherte Änderungen im Editor – Einträge landen dort und werden nicht gespeichert.";
            NoteText.Visibility = editor?.IsDirty == true ? Visibility.Visible : Visibility.Collapsed;

            RenderActions(status);
            ApplyLayout();
        }

        private void RenderActions(TrackerStatus status)
        {
            string? resume = status.State == TrackerState.OnBreak ? LiveTracker.LastWorkProject(_rows) : null;
            ButtonResume.Visibility = resume != null ? Visibility.Visible : Visibility.Collapsed;
            ButtonResume.Tag = resume;
            ResumeText.Text = resume ?? string.Empty;
            ButtonResume.ToolTip = resume != null ? $"Weiter mit '{resume}'" : null;

            ProjectIcon.Kind = status.State is TrackerState.NotStarted or TrackerState.Finished ? IconKind.Play : IconKind.SwitchProject;
            ProjectText.Text = status.State switch
            {
                TrackerState.NotStarted => "Arbeitsbeginn",
                TrackerState.Finished => "Weiterarbeiten",
                _ => "Projekt"
            };
            ButtonPause.Visibility = status.State == TrackerState.Working ? Visibility.Visible : Visibility.Collapsed;
            ButtonEnd.Visibility = status.State is TrackerState.Working or TrackerState.OnBreak ? Visibility.Visible : Visibility.Collapsed;

            bool enabled = !_busy;
            ButtonResume.IsEnabled = ButtonProject.IsEnabled = ButtonPause.IsEnabled = ButtonEnd.IsEnabled = enabled;
        }

        private void ShowStatus(string message, bool canUndo)
        {
            StatusText.Text = message;
            ButtonUndo.Visibility = canUndo ? Visibility.Visible : Visibility.Collapsed;
            StatusPanel.Visibility = Visibility.Visible;
            _statusTimer.Stop();
            _statusTimer.Start();
            if (_expanded) ApplyLayout();
        }

        private void HideStatus(bool layout = true)
        {
            _statusTimer.Stop();
            StatusPanel.Visibility = Visibility.Collapsed;
            // The undo stays possible only while its line is shown.
            _undo = null;
            if (layout && _expanded) ApplyLayout();
        }

        #endregion

        #region Picker

        private sealed record PickerItem(string Label, string Project);

        private void ButtonProject_Click(object sender, RoutedEventArgs e)
        {
            if (_pickerOpen) ClosePicker();
            else OpenPicker();
        }

        private void OpenPicker()
        {
            if (string.IsNullOrEmpty(_path)) return;
            _pickerOpen = true;
            SearchBox.Text = string.Empty;
            PickerPanel.Visibility = Visibility.Visible;
            UpdatePickerList();
            ApplyLayout();

            string path = _path;
            DateTime today = DateTime.Today;
            Task.Run(() =>
            {
                var recent = DatabaseService.GetRecentProjects(path, today, MaxPickerItems);
                var all = DatabaseService.GetUniqueProjects(path).Where(LiveTracker.IsWorkProject).ToList();
                return (recent, all);
            }).ContinueWith(task =>
            {
                if (task.IsFaulted)
                {
                    Log.Warning(task.Exception?.GetBaseException(), "Live-Tracker: Projekte konnten nicht gelesen werden");
                    return;
                }
                (_recentProjects, _allProjects) = task.Result;
                if (_pickerOpen)
                {
                    UpdatePickerList();
                    ApplyLayout();
                }
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void ClosePicker(bool layout = true)
        {
            if (!_pickerOpen) return;
            _pickerOpen = false;
            PickerPanel.Visibility = Visibility.Collapsed;
            ExitKeyboardMode();
            if (layout && _expanded) ApplyLayout();
        }

        private List<PickerItem> BuildPickerItems()
        {
            string query = SearchBox.Text.Trim();
            var items = new List<PickerItem>();

            if (query.Length == 0)
            {
                var source = _recentProjects.Count > 0 ? _recentProjects : _allProjects;
                items.AddRange(source.Take(MaxPickerItems).Select(p => new PickerItem(p, p)));
                PickerCaption.Text = _recentProjects.Count > 0 ? "Zuletzt verwendet" : "Projekte";
                return items;
            }

            // Names starting with the text first, then the ones containing it.
            var matches = _allProjects
                .Where(p => p.Contains(query, StringComparison.CurrentCultureIgnoreCase))
                .OrderBy(p => p.StartsWith(query, StringComparison.CurrentCultureIgnoreCase) ? 0 : 1)
                .ThenBy(p => p, StringComparer.CurrentCultureIgnoreCase)
                .Take(MaxPickerItems)
                .ToList();
            items.AddRange(matches.Select(p => new PickerItem(p, p)));

            // A name that does not exist yet becomes a new project when it is saved (as in the editor).
            if (!_allProjects.Any(p => string.Equals(p, query, StringComparison.CurrentCultureIgnoreCase))
                && !LiveTracker.IsPause(query) && !LiveTracker.IsFeierabend(query))
            {
                items.Add(new PickerItem($"+ Neu: {query}", query));
            }
            PickerCaption.Text = matches.Count > 0 ? "Treffer" : "Kein Projekt gefunden";
            return items;
        }

        private void UpdatePickerList()
        {
            ProjectList.ItemsSource = BuildPickerItems();
        }

        private void SearchBox_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            // Typing needs the keyboard: the window may be activated now (and collapses when it loses it).
            EnterKeyboardMode();
            Dispatcher.BeginInvoke(() => SearchBox.Focus(), DispatcherPriority.Input);
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            SearchPlaceholder.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (!_pickerOpen) return;
            UpdatePickerList();
            ApplyLayout();
        }

        private void SearchBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && BuildPickerItems().FirstOrDefault() is PickerItem first)
            {
                e.Handled = true;
                Track(first.Project);
            }
        }

        private void ProjectItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement { Tag: string project }) Track(project);
        }

        #endregion

        #region Actions

        private void ButtonPause_Click(object sender, RoutedEventArgs e) => Track(LiveTracker.Pause);

        private void ButtonEnd_Click(object sender, RoutedEventArgs e) => Track(LiveTracker.Feierabend);

        private void ButtonResume_Click(object sender, RoutedEventArgs e)
        {
            if (ButtonResume.Tag is string project) Track(project);
        }

        private void ButtonOpenEditor_Click(object sender, RoutedEventArgs e)
        {
            Collapse();
            _host.OpenEditorFromTracker(DateTime.Today);
        }

        /// <summary>"<paramref name="project"/> from now on" (time rounded like the editor's "Jetzt").</summary>
        private async void Track(string project)
        {
            if (_busy || string.IsNullOrWhiteSpace(project)) return;
            string path = _path;
            if (string.IsNullOrEmpty(path) || !DatabaseService.DatabaseExists(path)) return;

            _busy = true;
            ClosePicker(layout: false);
            if (_status != null) RenderActions(_status);

            try
            {
                DateTime today = DateTime.Today;
                var settings = Properties.Settings.Default;
                TimeSpan time = TimeRounding.Round(DateTime.Now.TimeOfDay, settings.NowRoundingMinutes, TimeRounding.ParseMode(settings.NowRoundingMode));

                var editor = _host.FindEditor(today);
                if (editor != null && editor.IsDirty)
                {
                    // Never write behind unsaved edits: the row goes into the editor, which stays unsaved.
                    var edit = editor.ApplyTrackerEntry(time, project);
                    ShowStatus(edit.Kind == TrackerEditKind.Unchanged ? edit.Message : $"{edit.Message} – im Editor, noch nicht gespeichert", canUndo: false);
                    return;
                }

                var (planned, before, after) = await Task.Run(() =>
                {
                    var stored = DatabaseService.GetEntriesForDate(path, today).Select(i => (i.Time, i.Project)).ToList();
                    var edit = LiveTracker.Plan(stored, time, project);
                    if (edit.Kind == TrackerEditKind.Unchanged)
                    {
                        return (edit, stored, (List<(string Time, string Project)>?)null);
                    }
                    var changed = new List<(string Time, string Project)>(stored);
                    LiveTracker.Apply(changed, edit, project);
                    DatabaseService.SaveEntriesForDate(path, today, ToItems(changed));
                    return (edit, stored, changed);
                });

                if (after == null)
                {
                    ShowStatus(planned.Message, canUndo: false);
                    return;
                }

                _host.OnTrackerSavedDay(today);
                ShowStatus(planned.Message, canUndo: true);
                _undo = (today, before, after);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Live-Tracker: Eintrag konnte nicht gespeichert werden");
                ShowStatus($"Eintragen fehlgeschlagen: {ex.Message}", canUndo: false);
            }
            finally
            {
                _busy = false;
                _rowsStale = true;
                Refresh();
            }
        }

        private async void ButtonUndo_Click(object sender, RoutedEventArgs e)
        {
            if (_undo is not { } undo || _busy) return;
            _undo = null;
            string path = _path;

            if (_host.FindEditor(undo.Date)?.IsDirty == true)
            {
                ShowStatus("Nicht rückgängig gemacht: Der Tag hat ungespeicherte Änderungen im Editor.", canUndo: false);
                return;
            }

            _busy = true;
            try
            {
                bool restored = await Task.Run(() =>
                {
                    // Only if nobody changed the day since (an editor save, an absence booking).
                    var current = DatabaseService.GetEntriesForDate(path, undo.Date).Select(i => (i.Time, i.Project)).ToList();
                    if (!EditorUndoStack.AreEqual(current, undo.After)) return false;
                    DatabaseService.SaveEntriesForDate(path, undo.Date, ToItems(undo.Before));
                    return true;
                });

                if (restored)
                {
                    _host.OnTrackerSavedDay(undo.Date);
                    ShowStatus("Rückgängig gemacht", canUndo: false);
                }
                else
                {
                    ShowStatus("Nicht rückgängig gemacht: Der Tag wurde inzwischen geändert.", canUndo: false);
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Live-Tracker: Rückgängig fehlgeschlagen");
                ShowStatus($"Rückgängig fehlgeschlagen: {ex.Message}", canUndo: false);
            }
            finally
            {
                _busy = false;
                _rowsStale = true;
                Refresh();
            }
        }

        private static List<TimeEntryItem> ToItems(IEnumerable<(string Time, string Project)> rows) =>
            rows.Select(r => new TimeEntryItem { Time = r.Time, Project = r.Project }).ToList();

        #endregion

        private static class NativeMethods
        {
            public const int GWL_EXSTYLE = -20;
            public const long WS_EX_NOACTIVATE = 0x08000000;
            public const long WS_EX_TOOLWINDOW = 0x00000080;
            public const int WM_GETMINMAXINFO = 0x0024;
            public const int WM_SYSCOMMAND = 0x0112;
            public const int SC_CLOSE = 0xF060;
            public const int SM_SWAPBUTTON = 23;
            public const int VK_LBUTTON = 0x01;
            public const int VK_RBUTTON = 0x02;
            public const uint SWP_NOACTIVATE = 0x0010;
            public static readonly IntPtr HWND_TOPMOST = new(-1);
            public const uint MONITOR_DEFAULTTONEAREST = 2;
            public const uint MONITOR_DEFAULTTOPRIMARY = 1;
            public const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
            public const uint WINEVENT_OUTOFCONTEXT = 0x0000;

            [StructLayout(LayoutKind.Sequential)]
            public struct POINT
            {
                public int X;
                public int Y;
            }

            [StructLayout(LayoutKind.Sequential)]
            public struct RECT
            {
                public int Left;
                public int Top;
                public int Right;
                public int Bottom;
            }

            [StructLayout(LayoutKind.Sequential)]
            public struct MINMAXINFO
            {
                public POINT ptReserved;
                public POINT ptMaxSize;
                public POINT ptMaxPosition;
                public POINT ptMinTrackSize;
                public POINT ptMaxTrackSize;
            }

            [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
            public struct MONITORINFOEX
            {
                public int cbSize;
                public RECT rcMonitor;
                public RECT rcWork;
                public uint dwFlags;
                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
                public string szDevice;

                public static MONITORINFOEX Create() => new() { cbSize = Marshal.SizeOf<MONITORINFOEX>(), szDevice = string.Empty };
            }

            public delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref RECT rect, IntPtr data);

            public delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

            [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
            public static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

            [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
            public static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

            [DllImport("user32.dll", SetLastError = true)]
            public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

            [DllImport("user32.dll")]
            public static extern bool GetCursorPos(out POINT point);

            [DllImport("user32.dll")]
            public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

            [DllImport("user32.dll")]
            public static extern IntPtr MonitorFromPoint(POINT pt, uint flags);

            [DllImport("user32.dll")]
            public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

            [DllImport("user32.dll", CharSet = CharSet.Unicode)]
            public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX info);

            [DllImport("user32.dll")]
            public static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc callback, IntPtr data);

            [DllImport("shcore.dll")]
            public static extern int GetDpiForMonitor(IntPtr hMonitor, int dpiType, out uint dpiX, out uint dpiY);

            [DllImport("user32.dll")]
            public static extern IntPtr GetForegroundWindow();

            [DllImport("user32.dll")]
            public static extern IntPtr GetShellWindow();

            [DllImport("user32.dll")]
            public static extern bool IsZoomed(IntPtr hWnd);

            [DllImport("user32.dll")]
            public static extern short GetAsyncKeyState(int vKey);

            [DllImport("user32.dll")]
            public static extern int GetSystemMetrics(int index);

            [DllImport("user32.dll")]
            public static extern IntPtr GetDesktopWindow();

            [DllImport("user32.dll", CharSet = CharSet.Unicode)]
            public static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder className, int maxCount);

            [DllImport("user32.dll")]
            public static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc, WinEventDelegate callback, uint idProcess, uint idThread, uint flags);

            [DllImport("user32.dll")]
            public static extern bool UnhookWinEvent(IntPtr hWinEventHook);
        }
    }
}
