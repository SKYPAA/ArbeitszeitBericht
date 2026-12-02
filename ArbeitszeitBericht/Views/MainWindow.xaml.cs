using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;
using ArbeitszeitBericht.ViewModels;
using Serilog;
using Serilog.Events;

namespace ArbeitszeitBericht.Views
{
  public class EditorTabItem : INotifyPropertyChanged
  {
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ShortTitle { get; set; } = string.Empty;
    public string DayText { get; set; } = string.Empty;
    public string MonthText { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public TextEditorControl Control { get; set; } = null!;

    private bool _isSelected;
    public bool IsSelected
    {
      get => _isSelected;
      set
      {
        if (_isSelected != value)
        {
          _isSelected = value;
          OnPropertyChanged(nameof(IsSelected));
        }
      }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged(string propertyName)
    {
      PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
  }

  // One tab in the middle tab group (between the standard nav tabs and the text-editor
  // tabs) - one instance per project searched via "Alle Vorkommen suchen" in Project
  // Management. Deliberately as small/plain as EditorTabItem: Control holds the actual
  // ProjectSearchView instance so switching tabs is just re-parenting it into
  // ProjectSearchHostGrid, exactly like EditorTabItem.Control / EditorHostGrid.
  public class ProjectSearchTabItem : INotifyPropertyChanged
  {
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    // A ProjectSearchView, or the developer SqlConsoleView (the tab group holds every "tool" tab).
    public UserControl Control { get; set; } = null!;
    public Helpers.IconKind Icon { get; set; } = Helpers.IconKind.Search;

    private bool _isSelected;
    public bool IsSelected
    {
      get => _isSelected;
      set
      {
        if (_isSelected != value)
        {
          _isSelected = value;
          OnPropertyChanged(nameof(IsSelected));
        }
      }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged(string propertyName)
    {
      PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
  }

  public partial class MainWindow : Window, INotifyPropertyChanged, IEdgeTrackerHost
  {
    public ObservableCollection<EditorTabItem> EditorTabs { get; } = new();
    public ObservableCollection<ProjectSearchTabItem> ProjectSearchTabs { get; } = new();
    // Developer SQL tabs (SqlConsoleView): same item type as the project-search tabs, but their own
    // sidebar group (SqlTabsItemsControl) and their own nav kind "Sql"; they share ProjectSearchHostGrid.
    public ObservableCollection<ProjectSearchTabItem> SqlTabs { get; } = new();

    public static readonly DependencyProperty IsSidebarCollapsedProperty =
        DependencyProperty.Register(nameof(IsSidebarCollapsed), typeof(bool), typeof(MainWindow),
            new PropertyMetadata(false, OnIsSidebarCollapsedChanged));

    public bool IsSidebarCollapsed
    {
      get => (bool)GetValue(IsSidebarCollapsedProperty);
      set => SetValue(IsSidebarCollapsedProperty, value);
    }

    // Performance mode: sidebar collapse/expand width is animated (or snapped instantly)
    // entirely from here, not from a XAML Storyboard trigger - see the comment on
    // SidebarBorder in MainWindow.xaml for why the earlier trigger-based version produced a
    // stuck/incorrect width. Both the animated and instant cases go through the exact same
    // BeginAnimation call, just with a different Duration, so there is only ever one
    // mechanism writing to Width. The sidebar slide is a quick, frequently-triggered ONE-SHOT
    // transition (not continuous), so it stays animated at every AnimationLevel stage above
    // the bottom (Off) one, and only becomes instant at Off (see PERFORMANCE_SETTINGS_PLAN.md
    // and Helpers/PerformanceStages.cs).
    private static void OnIsSidebarCollapsedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
      if (d is MainWindow window)
      {
        window.AnimateSidebarWidth(collapsed: (bool)e.NewValue);
      }
    }

    private void AnimateSidebarWidth(bool collapsed)
    {
      if (SidebarBorder == null) return;

      // Widths come from the active layout (Themes/Layout/*.xaml): the floating sidebar has a
      // rim and a larger inner margin, so its collapsed rail is a little wider.
      double expandedWidth = TryFindResource("SidebarExpandedWidth") is double ew ? ew : 190;
      double collapsedWidth = TryFindResource("SidebarCollapsedWidth") is double cw ? cw : 42;
      double targetWidth = collapsed ? collapsedWidth : expandedWidth;
      bool animate = App.AnimationLevel > 0;
      var duration = animate ? TimeSpan.FromSeconds(0.25) : TimeSpan.Zero;
      var anim = new System.Windows.Media.Animation.DoubleAnimation(targetWidth, duration);
      if (animate)
      {
        anim.EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
      }
      SidebarBorder.BeginAnimation(WidthProperty, anim);
    }

    public static readonly DependencyProperty ActiveNavViewProperty =
        DependencyProperty.Register(nameof(ActiveNavView), typeof(string), typeof(MainWindow), new PropertyMetadata("Dashboard"));

    public string ActiveNavView
    {
      get => (string)GetValue(ActiveNavViewProperty);
      set => SetValue(ActiveNavViewProperty, value);
    }

    private bool _isUpdatingDates = false;
    private bool _suppressAutoRefresh = false;

    // "Kalender" mode (Einstellungen > Darstellung > "Darstellung der Hauptübersicht"): the Hauptübersicht shows the
    // calendar view (CalendarHome) instead of the classic dashboard (DashboardMainGrid). DatePickerFrom/To stay THE
    // state of the period in both modes (hidden in calendar mode); the calendar reads and writes them.
    private bool _calendarMode = App.PeriodSelectionMode == Helpers.PeriodSelectionMode.Calendar;
    // True while the title update is the echo of a selection the user just made in the calendar itself, so
    // the calendar does not scroll to another month under the mouse.
    private bool _calendarCommitting;
    private int _periodCalendarLoadVersion;

    // The calendar of the calendar view (it lives inside CalendarHome).
    private PeriodCalendarPanel PeriodCal => CalendarHome.Calendar;

    // Guards the background dashboard refresh (see ReadDataFromDateRangeAsync) so that a newer
    // preset/timeframe change always wins over a still-running older one.
    private CancellationTokenSource? _refreshCts;
    private const int OverviewLoadingOverlayDelayMs = 150;

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged(string name)
    {
      PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public MainWindow()
    {
      InitializeComponent();
      DataContext = this;
      EditorTabsItemsControl.ItemsSource = EditorTabs;
      ProjectSearchTabsItemsControl.ItemsSource = ProjectSearchTabs;
      SqlTabsItemsControl.ItemsSource = SqlTabs;
      SizeChanged += MainWindow_SizeChanged;
      Loaded += MainWindow_Loaded;
      PreviewMouseDown += MainWindow_PreviewMouseDown;
      PreviewKeyDown += MainWindow_PreviewKeyDown;
      ToastService.OnShowToast += ToastService_OnShowToast;
      ProjectsCtrl.ProjectMappingChanged += ProjectsCtrl_ProjectMappingChanged;

      // The calendar view (Hauptübersicht in "Kalender" mode)
      CalendarHome.Calendar.PeriodSelected += PeriodCal_PeriodSelected;
      CalendarHome.Calendar.AllRequested += PeriodCal_AllRequested;
      CalendarHome.Calendar.TodayRequested += PeriodCal_TodayRequested;
      CalendarHome.Calendar.DisplayMonthChanged += PeriodCal_DisplayMonthChanged;
      CalendarHome.Calendar.DayOpenRequested += PeriodCal_DayOpenRequested;
      CalendarHome.OpenEditorRequested += (s, date) => OpenOrSelectEditorTab(date);
      CalendarHome.RefreshRequested += (s, e) => ButtonRefresh_Click(this, new RoutedEventArgs());
      CalendarHome.SelectDatabaseRequested += (s, e) => ButtonSelectPath_Click(this, new RoutedEventArgs());
      // The width the user pulled the Auswertung drawer to is remembered (written once per drag, never while dragging).
      CalendarHome.PreferredDrawerWidth = Properties.Settings.Default.CalendarDrawerWidth;
      CalendarHome.DrawerWidthChanged += (s, width) =>
      {
        Properties.Settings.Default.CalendarDrawerWidth = width;
        Properties.Settings.Default.Save();
      };

      Init();

      // Capture whatever view Init() left us on (the default Dashboard, or the pre-selected
      // today's editor tab if StartupView=TodayEditor) as history entry 0. Without this, the
      // very first screen the user sees is never in _navHistory - it was reached without ever
      // calling a Select*View/SelectTab method that records history - so Back could never
      // return to it, only as far as the user's first manual navigation.
      RecordNavHistory();

      // Performance mode: no state to read at construction here (AnimateSidebarWidth reads
      // App.AnimationLevel fresh every time it runs), but if the user changes the animation
      // setting WHILE the sidebar is already collapsed or expanded, nothing naturally
      // re-triggers IsSidebarCollapsed's change callback - so re-apply the current state
      // explicitly on every PerformanceSettingsChanged, which is a no-op width-wise but picks
      // up the new animate/instant choice for the NEXT collapse/expand. MainWindow exists
      // once for the whole app, so this is what makes the setting apply regardless of which
      // tab/view is currently showing.
      App.PerformanceSettingsChanged += (s, e) => Dispatcher.Invoke(() => { AnimateSidebarWidth(IsSidebarCollapsed); ApplyDashboardTopLayout(); });
      ApplyDashboardTopLayout();

      App.EdgeTrackerSettingsChanged += (s, e) => Dispatcher.Invoke(ApplyEdgeTrackerSetting);

      App.PeriodSelectionModeChanged += (s, e) => Dispatcher.Invoke(ApplyPeriodSelectionMode);
      ApplyPeriodSelectionMode();
    }

    #region Native window hook (work-area clamping, min size, resize suspend)

    // The window's rounded corners, border and shadow, and the squaring of those corners when
    // maximized or snapped, are all drawn by Windows (DWM) - see WindowBackdropService - so no
    // XAML Border needs its own CornerRadius or a maximized/snapped flag any more.
    protected override void OnSourceInitialized(EventArgs e)
    {
      base.OnSourceInitialized(e);

      if (PresentationSource.FromVisual(this) is HwndSource hwndSource)
      {
        hwndSource.AddHook(WndProc);
      }

      // Applied here (not only from App's Loaded class handler) so the very first frame
      // already has the right backdrop/corners instead of flashing an opaque rectangle.
      WindowBackdropService.Apply(this);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
      const int WM_GETMINMAXINFO = 0x0024;
      const int WM_SIZING = 0x0214;
      const int WM_ENTERSIZEMOVE = 0x0231;
      const int WM_EXITSIZEMOVE = 0x0232;

      // WM_ENTERSIZEMOVE/WM_EXITSIZEMOVE bracket every modal move OR size loop, so a plain drag
      // of the title bar used to suspend (and afterwards rebuild) the timeline, the Visuell page
      // and every live blur layer although moving needs no layout at all. WM_SIZING is only sent
      // while an edge or corner is dragged, before each size step, so the suspend starts there.
      if (msg == WM_ENTERSIZEMOVE)
      {
        _inSizeMoveLoop = true;
      }
      else if (msg == WM_SIZING)
      {
        if (_inSizeMoveLoop && !_resizeSuspended)
        {
          BeginResizeSuspend();
        }
      }
      else if (msg == WM_EXITSIZEMOVE)
      {
        _inSizeMoveLoop = false;
        if (_resizeSuspended)
        {
          EndResizeSuspend();
        }
      }

      if (msg == WM_GETMINMAXINFO)
      {
        // Because this window uses WindowStyle="None" with WindowChrome instead of the
        // native frame, Windows has no border metrics to fall
        // back on when maximizing: left unhandled, it maximizes the window to the full
        // monitor bounds (including the area under the taskbar and, on multi-monitor setups,
        // past the actual screen edges), so content gets clipped on every side. Handling
        // WM_GETMINMAXINFO ourselves and constraining the maximized size/position to the
        // correct monitor's work area is the standard fix for borderless WindowChrome windows.
        ApplyWorkAreaToMinMaxInfo(hwnd, lParam);
        handled = true;
      }

      return IntPtr.Zero;
    }

    private bool _inSizeMoveLoop;
    private bool _resizeSuspended;

    private void BeginResizeSuspend()
    {
      _resizeSuspended = true;

      // Runs once per drag of a window edge/corner (as opposed to
      // WM_SIZE/WM_WINDOWPOSCHANGED, which fire continuously - dozens of times per
      // second - for every intermediate size during the drag). A profiler trace showed the
      // resize lag isn't any single expensive element in the timeline; it's WPF running a
      // full measure/arrange pass on the whole (still fairly heavy, ~12+ elements per row)
      // timeline list on every one of those many messages. Hiding the timeline's content
      // for the duration of the drag means those WM_SIZE messages have nothing expensive
      // to lay out, so the drag itself stays smooth; EndResizeSuspend below restores it the
      // moment the drag ends.
      GetActiveEditorControl()?.BeginResizeSuspend();

      // AnalyticsCtrl (the "Visuell" tab's daily-hours chart) has the same per-WM_SIZE
      // full-rebuild cost as the timeline above, but it isn't hosted in EditorHostGrid -
      // it's a single always-present control on the Overview/Analytics TabControl, not
      // swapped per open tab - so it's reached directly by name here instead of through
      // GetActiveEditorControl(). Safe to call even when the "Listen" tab is the one
      // actually visible: BeginResizeSuspend no-ops when its own chart isn't currently
      // shown, and hiding it while off-screen costs nothing either way.
      AnalyticsCtrl?.BeginResizeSuspend();

      // Live blur (LiveBlurLayer) re-renders its source on every layout pass, which a drag
      // triggers dozens of times per second: it steps aside until the drag ends. (The bars'
      // masked-out shape stays, so no sharp content leaks through while the blur is off.)
      Helpers.PerformanceState.Instance.IsResizing = true;
    }

    private void EndResizeSuspend()
    {
      _resizeSuspended = false;
      GetActiveEditorControl()?.EndResizeSuspend();
      AnalyticsCtrl?.EndResizeSuspend();
      Helpers.PerformanceState.Instance.IsResizing = false;
    }

    private TextEditorControl? GetActiveEditorControl()
    {
      // EditorHostGrid only ever hosts the single currently-selected editor tab's control
      // (see SelectTab: Children.Clear() + Children.Add(tab.Control)), so this is always
      // exactly the tab the user is looking at, with no need to separately track "the
      // active tab" here.
      return EditorHostGrid.Children.OfType<TextEditorControl>().FirstOrDefault();
    }

    private void ApplyWorkAreaToMinMaxInfo(IntPtr hwnd, IntPtr lParam)
    {
      IntPtr monitor = NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
      if (monitor == IntPtr.Zero)
      {
        return;
      }

      var monitorInfo = NativeMethods.MONITORINFO.Create();
      if (!NativeMethods.GetMonitorInfo(monitor, ref monitorInfo))
      {
        return;
      }

      NativeMethods.RECT workArea = monitorInfo.rcWorkArea;
      NativeMethods.RECT monitorArea = monitorInfo.rcMonitor;

      var mmi = (NativeMethods.MINMAXINFO)Marshal.PtrToStructure(lParam, typeof(NativeMethods.MINMAXINFO))!;

      // ptMaxPosition/ptMaxSize are relative to the monitor's own origin, not the virtual
      // desktop, so offset by how far the work area is inset from the monitor's edges
      // (this is what excludes the taskbar and any other docked bars).
      mmi.ptMaxPosition.X = workArea.Left - monitorArea.Left;
      mmi.ptMaxPosition.Y = workArea.Top - monitorArea.Top;
      mmi.ptMaxSize.X = workArea.Right - workArea.Left;
      mmi.ptMaxSize.Y = workArea.Bottom - workArea.Top;

      // Handling WM_GETMINMAXINFO ourselves replaces WPF's own default handling of this
      // message, which is what normally enforces Window.MinWidth/MinHeight/MaxWidth/MaxHeight
      // (declared on this window as MinHeight="550" MinWidth="600"). Without reapplying them
      // here too, the window could be resized to any size - including down to nothing - since
      // nothing else clamps it once we take over this message. Values are in device-independent
      // units, so convert to physical pixels using this window's current DPI scale.
      double dpiScaleX = 1.0;
      double dpiScaleY = 1.0;
      if (PresentationSource.FromVisual(this) is HwndSource source && source.CompositionTarget != null)
      {
        dpiScaleX = source.CompositionTarget.TransformToDevice.M11;
        dpiScaleY = source.CompositionTarget.TransformToDevice.M22;
      }

      if (MinWidth > 0 && !double.IsNaN(MinWidth))
      {
        mmi.ptMinTrackSize.X = (int)Math.Ceiling(MinWidth * dpiScaleX);
      }

      if (MinHeight > 0 && !double.IsNaN(MinHeight))
      {
        mmi.ptMinTrackSize.Y = (int)Math.Ceiling(MinHeight * dpiScaleY);
      }

      if (!double.IsNaN(MaxWidth) && !double.IsPositiveInfinity(MaxWidth))
      {
        mmi.ptMaxTrackSize.X = (int)Math.Floor(MaxWidth * dpiScaleX);
      }

      if (!double.IsNaN(MaxHeight) && !double.IsPositiveInfinity(MaxHeight))
      {
        mmi.ptMaxTrackSize.Y = (int)Math.Floor(MaxHeight * dpiScaleY);
      }

      Marshal.StructureToPtr(mmi, lParam, true);
    }

    private static class NativeMethods
    {
      public const uint MONITOR_DEFAULTTONEAREST = 2;

      [StructLayout(LayoutKind.Sequential)]
      public struct RECT
      {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
      }

      [StructLayout(LayoutKind.Sequential)]
      public struct POINT
      {
        public int X;
        public int Y;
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

      [StructLayout(LayoutKind.Sequential)]
      public struct MONITORINFO
      {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWorkArea;
        public uint dwFlags;

        public static MONITORINFO Create()
        {
          return new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
        }
      }

      [DllImport("user32.dll")]
      public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

      [DllImport("user32.dll", CharSet = CharSet.Auto)]
      public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);
    }

    #endregion

    private void ToastService_OnShowToast(ToastRequest request)
    {
      // BeginInvoke, not Invoke: a toast never has to block its caller (a background save), and a caller must
      // never wait on this window's thread - a MainWindow whose thread has ended (the XAML smoke test) made
      // every later toast hang forever.
      Dispatcher.BeginInvoke(() =>
      {
        ToastControl?.ShowToast(request);
      });
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
      UpdateNavSlidingIndicatorForCurrentView(animate: false);
      UpdatePresetSlidingIndicator(animate: false);
      ApplyEdgeTrackerSetting();
    }

    #region Live tracker at the screen edge (EdgeTrackerWindow)

    private EdgeTrackerWindow? _edgeTracker;

    // Shows, moves or closes the tracker after the setting changed (and once at startup). The tracker
    // has no Owner on purpose: an owned window would be minimized together with this one.
    private void ApplyEdgeTrackerSetting()
    {
      if (App.EdgeTrackerEnabled)
      {
        if (_edgeTracker == null)
        {
          var tracker = new EdgeTrackerWindow(this);
          tracker.Closed += (s, e) => { if (ReferenceEquals(_edgeTracker, s)) _edgeTracker = null; };
          _edgeTracker = tracker;
          tracker.ShowTracker();
        }
        else
        {
          _edgeTracker.ReloadPlacement();
        }
      }
      else
      {
        CloseEdgeTracker();
      }
    }

    private void CloseEdgeTracker()
    {
      _edgeTracker?.Close();
      _edgeTracker = null;
    }

    string IEdgeTrackerHost.DatabasePath
    {
      get
      {
        string path = TextBoxDataPath.Text;
        return string.IsNullOrEmpty(path) ? Properties.Settings.Default.FolderPath ?? string.Empty : path;
      }
    }

    TextEditorControl? IEdgeTrackerHost.FindEditor(DateTime date) =>
      EditorTabs.FirstOrDefault(t => t.Date.Date == date.Date)?.Control;

    void IEdgeTrackerHost.OpenEditorFromTracker(DateTime date)
    {
      if (WindowState == WindowState.Minimized)
      {
        WindowState = WindowState.Normal;
      }
      Activate();
      OpenOrSelectEditorTab(date);
    }

    void IEdgeTrackerHost.OnTrackerSavedDay(DateTime date)
    {
      // Like any save: a clean editor tab for that day shows the new rows, the dashboard and the
      // project caches follow (the tracker may have created a new project).
      ReloadOpenEditorTabs(date, date);
      MarkProjectsCacheStale();
      RefreshDashboardIfValid();
    }

    #endregion

    private void MainWindow_SizeChanged(object sender, SizeChangedEventArgs e)
    {
      IsSidebarCollapsed = ActualWidth < 850;
      UpdateNavSlidingIndicatorForCurrentView(animate: false);
      UpdatePresetSlidingIndicator(animate: false);
    }

    private void PanelNavContainer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
      UpdateNavSlidingIndicatorForCurrentView(animate: false);
    }

    private void PanelPresetContainer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
      UpdatePresetSlidingIndicator(animate: false);
    }

    private void PresetButton_MouseEnter(object sender, MouseEventArgs e)
    {
      if (sender is RadioButton hoveredButton)
      {
        ShowPresetHoverIndicator(hoveredButton);
      }
    }

    private void PanelPresetContainer_MouseLeave(object sender, MouseEventArgs e)
    {
      HidePresetHoverIndicator();
    }

    /// <summary>
    /// Positions the hover highlight layer (PresetHoverIndicator) behind the selection pill over the
    /// given preset button. Kept separate from PresetSlidingIndicator (the selection pill) and drawn
    /// earlier in the Grid's z-order, so hovering an already-selected preset still shows the selection
    /// pill on top instead of the hover fill covering it.
    /// </summary>
    private void ShowPresetHoverIndicator(RadioButton hoveredButton)
    {
      if (PresetHoverIndicator == null || GridPresetContainer == null) return;

      try
      {
        GeneralTransform transform = hoveredButton.TransformToAncestor(GridPresetContainer);
        Point pos = transform.Transform(new Point(0, 0));
        double width = hoveredButton.ActualWidth;
        double height = hoveredButton.ActualHeight;

        if (width <= 0 || height <= 0) return;

        PresetHoverTransform.BeginAnimation(TranslateTransform.XProperty, null);
        PresetHoverTransform.BeginAnimation(TranslateTransform.YProperty, null);
        PresetHoverIndicator.BeginAnimation(WidthProperty, null);
        PresetHoverIndicator.BeginAnimation(HeightProperty, null);

        PresetHoverTransform.X = pos.X;
        PresetHoverTransform.Y = pos.Y;
        PresetHoverIndicator.Width = width;
        PresetHoverIndicator.Height = height;

        var fadeIn = new DoubleAnimation(PresetHoverIndicator.Opacity, 1.0, TimeSpan.FromMilliseconds(120));
        PresetHoverIndicator.BeginAnimation(OpacityProperty, fadeIn);
      }
      catch (Exception ex)
      {
        Log.Warning($"Fehler beim Anzeigen des Preset-Hover-Indikators: {ex.Message}");
      }
    }

    private void HidePresetHoverIndicator()
    {
      if (PresetHoverIndicator == null) return;

      var fadeOut = new DoubleAnimation(PresetHoverIndicator.Opacity, 0, TimeSpan.FromMilliseconds(120));
      PresetHoverIndicator.BeginAnimation(OpacityProperty, fadeOut);
    }

    /// <summary>
    /// Moves/resizes the shared preset-selector sliding indicator to sit behind the currently
    /// checked preset RadioButton (Tag/Woche/Monat/Jahr/Alle), animating it the same way the left
    /// nav's sliding indicator moves between nav items: a TranslateTransform for position plus
    /// Width/Height animations, so the highlight glides to the new selection instead of jumping.
    /// The preset pill's own look (colors, corner radius, padding) is unchanged.
    /// </summary>
    // onSlideCompleted, when given, fires once the pill has finished gliding to the new preset
    // (or immediately, if we couldn't animate for some reason) - see RadioPreset_Click, which uses
    // this to defer the actual data refresh until the slide animation is done, so the click itself
    // never has to compete with a DataGrid/chart rebind for the UI thread.
    private void UpdatePresetSlidingIndicator(bool animate = true, Action? onSlideCompleted = null)
    {
      if (PresetSlidingIndicator == null || GridPresetContainer == null)
      {
        onSlideCompleted?.Invoke();
        return;
      }

      RadioButton? target = null;
      if (RadioPresetTag?.IsChecked == true) target = RadioPresetTag;
      else if (RadioPresetWoche?.IsChecked == true) target = RadioPresetWoche;
      else if (RadioPresetMonat?.IsChecked == true) target = RadioPresetMonat;
      else if (RadioPresetJahr?.IsChecked == true) target = RadioPresetJahr;
      else if (RadioPresetAlle?.IsChecked == true) target = RadioPresetAlle;

      // No button checked (a range that is none of the presets, e.g. one chosen in the calendar before switching
      // back to the buttons): the pill has nothing to mark.
      PresetSlidingIndicator.Opacity = target == null ? 0 : 1;

      if (target == null)
      {
        onSlideCompleted?.Invoke();
        return;
      }

      GridPresetContainer.UpdateLayout();

      try
      {
        GeneralTransform transform = target.TransformToAncestor(GridPresetContainer);
        Point pos = transform.Transform(new Point(0, 0));
        double width = target.ActualWidth;
        double height = target.ActualHeight;

        if (width <= 0 || height <= 0)
        {
          onSlideCompleted?.Invoke();
          return;
        }

        if (animate && IsLoaded)
        {
          var duration = TimeSpan.FromMilliseconds(220);
          var easing = new CubicEase { EasingMode = EasingMode.EaseOut };

          // Ordinary glide, or the droplet stretch in Liquid Glass at the top animation stage
          // (see Helpers/IndicatorMotion). onSlideCompleted fires when the slide is done.
          Helpers.IndicatorMotion.Slide(PresetIndicatorTransform, PresetSlidingIndicator,
            pos.X, pos.Y, width, height, duration, easing, onSlideCompleted);
        }
        else
        {
          PresetIndicatorTransform.BeginAnimation(TranslateTransform.XProperty, null);
          PresetIndicatorTransform.BeginAnimation(TranslateTransform.YProperty, null);
          PresetSlidingIndicator.BeginAnimation(WidthProperty, null);
          PresetSlidingIndicator.BeginAnimation(HeightProperty, null);

          PresetIndicatorTransform.X = pos.X;
          PresetIndicatorTransform.Y = pos.Y;
          PresetSlidingIndicator.Width = width;
          PresetSlidingIndicator.Height = height;

          onSlideCompleted?.Invoke();
        }
      }
      catch (Exception ex)
      {
        Log.Warning($"Fehler beim Animieren des Preset-Indikators: {ex.Message}");
        onSlideCompleted?.Invoke();
      }
    }

    private void Init()
    {
      LoggingService.InitializeLogger(AppendLogToTextBox);
      Log.Information("Anwendung gestartet.");

      // The "Alle bis heute" start preset looks up the earliest entry in the selected database right when it is selected,
      // so the path has to be in place before that (it used to be set later and the preset fell back to today).
      TextBoxDataPath.Text = Properties.Settings.Default.FolderPath;
      ComboBoxPresets.ItemsSource = DatePreset.Presets;
      string startupPresetName = Properties.Settings.Default.DefaultTimeframePreset;
      // The settings (and the toolbar buttons) call the last preset "Alle"; the preset itself is "Alle bis heute".
      if (string.Equals(startupPresetName, "Alle", StringComparison.OrdinalIgnoreCase)) startupPresetName = "Alle bis heute";
      var defaultPreset = DatePreset.Presets.FirstOrDefault(p => string.Equals(p.Name, startupPresetName, StringComparison.OrdinalIgnoreCase))
                          ?? DatePreset.Presets.FirstOrDefault(p => p.Name == "Tag");
      // Selecting the preset sets the dates but must not load yet: the one startup load is the
      // TriggerAutoRefresh() below, after LoadUserConfig (it used to run twice in parallel).
      _suppressAutoRefresh = true;
      try
      {
        // The segmented buttons (Tag/Woche/Monat/Jahr/Alle) must show the start preset too; they only checked
        // "Tag" by default, so the toolbar and the period title kept saying Tag. Set before the selection, whose
        // handler builds the title from them (the sliding pill is placed in MainWindow_Loaded).
        RadioButton? startRadio = defaultPreset?.Name switch
        {
          "Woche" => RadioPresetWoche,
          "Monat" => RadioPresetMonat,
          "Jahr" => RadioPresetJahr,
          "Alle bis heute" => RadioPresetAlle,
          "eEvo Monat" => null,
          _ => RadioPresetTag
        };
        RadioPresetTag.IsChecked = startRadio == RadioPresetTag;
        if (startRadio != null) startRadio.IsChecked = true;

        if (defaultPreset != null)
        {
          ComboBoxPresets.SelectedItem = defaultPreset;
        }
        else
        {
          ComboBoxPresets.SelectedIndex = 0;
        }
      }
      finally
      {
        _suppressAutoRefresh = false;
      }

      LoadUserConfig();
      OverviewsCtrl.ProjectRenamed += OverviewsCtrl_ProjectRenamed;

      // Automatically load data on startup if database exists
      TriggerAutoRefresh();

      // Automatically add today's editor tab to sidebar (select tab if configured in settings)
      string startupView = Properties.Settings.Default.StartupView;
#if DEBUG
      // Debug builds only: AZB_STARTUP=TodayEditor overrides the saved startup view for this run.
      startupView = Environment.GetEnvironmentVariable("AZB_STARTUP") ?? startupView;
#endif
      bool selectToday = string.Equals(startupView, "TodayEditor", StringComparison.OrdinalIgnoreCase);
      OpenOrSelectEditorTab(DateTime.Today, selectTab: selectToday);
    }

    private void OverviewsCtrl_ProjectRenamed(object? sender, ProjectRenamedEventArgs e)
    {
      string path = TextBoxDataPath.Text;
      if (MainViewModel.DirectoryExists(path))
      {
        _ = ReadDataFromDateRangeAsync(path);
      }
    }

    private void LoadUserConfig()
    {
      var config = Properties.Settings.Default;
      TextBoxDataPath.Text = config.FolderPath;

      Log.Information($"Datenbank: '{config.FolderPath}'");

      bool showLog = config.IsLogVisible;
#if DEBUG
      // Debug builds only: AZB_LOG=1 shows the log panel for this run without changing the setting.
      showLog |= Environment.GetEnvironmentVariable("AZB_LOG") == "1";
#endif
      BorderLog.Visibility = showLog ? Visibility.Visible : Visibility.Collapsed;
      LogSplitter.Visibility = showLog ? Visibility.Visible : Visibility.Collapsed;
      if (showLog)
      {
        LogRow.Height = new GridLength(160);
      }

      ApplyCardVisibility();
      ButtonOpenSqlConsole.Visibility = config.DeveloperOptions ? Visibility.Visible : Visibility.Collapsed;

      Log.Information($"Konfiguration geladen");
    }

    private bool _isStatCardsEditMode = false;
    private bool _hasWorkedSummaryData = false;

    private void ApplyCardVisibility()
    {
      var config = Properties.Settings.Default;
      bool totalChecked = config.ShowStatTotal;
      bool averageChecked = config.ShowStatAverage;
      bool overtimeChecked = config.ShowStatOvertime;
      bool breaksChecked = config.ShowStatBreaks;
      bool workWindowChecked = config.ShowStatWorkWindow;

      if (CardTotal != null)
      {
        CardTotal.IsCardSelected = totalChecked;
        CardTotal.IsEditMode = _isStatCardsEditMode;
        CardTotal.Visibility = (_isStatCardsEditMode || totalChecked) ? Visibility.Visible : Visibility.Collapsed;
      }
      if (CardAverage != null)
      {
        CardAverage.IsCardSelected = averageChecked;
        CardAverage.IsEditMode = _isStatCardsEditMode;
        CardAverage.Visibility = (_isStatCardsEditMode || averageChecked) ? Visibility.Visible : Visibility.Collapsed;
      }
      if (CardOvertime != null)
      {
        CardOvertime.IsCardSelected = overtimeChecked;
        CardOvertime.IsEditMode = _isStatCardsEditMode;
        CardOvertime.Visibility = (_isStatCardsEditMode || overtimeChecked) ? Visibility.Visible : Visibility.Collapsed;
      }
      if (CardBreaks != null)
      {
        CardBreaks.IsCardSelected = breaksChecked;
        CardBreaks.IsEditMode = _isStatCardsEditMode;
        CardBreaks.Visibility = (_isStatCardsEditMode || breaksChecked) ? Visibility.Visible : Visibility.Collapsed;
      }
      if (CardWorkWindow != null)
      {
        CardWorkWindow.IsCardSelected = workWindowChecked;
        CardWorkWindow.IsEditMode = _isStatCardsEditMode;
        CardWorkWindow.Visibility = (_isStatCardsEditMode || workWindowChecked) ? Visibility.Visible : Visibility.Collapsed;
      }
    }

    private void ButtonEditStatCards_Click(object sender, RoutedEventArgs e)
    {
      _isStatCardsEditMode = !_isStatCardsEditMode;

      if (_isStatCardsEditMode)
      {
        TextEditStatCards.Text = "Fertig";
        IconEditStatCards.Kind = Helpers.IconKind.Check;
        ButtonEditStatCards.Style = (Style)FindResource("PrimaryButton");
        SummaryCardsPanel.Visibility = Visibility.Visible;
      }
      else
      {
        TextEditStatCards.Text = "Karten anpassen";
        IconEditStatCards.Kind = Helpers.IconKind.Settings;
        ButtonEditStatCards.ClearValue(StyleProperty);
        if (!_hasWorkedSummaryData)
        {
          SummaryCardsPanel.Visibility = Visibility.Collapsed;
        }
      }

      ApplyCardVisibility();
    }

    private void StatCard_CardToggled(object sender, RoutedEventArgs e)
    {
      if (!IsLoaded || sender is not StatCard card) return;

      var config = Properties.Settings.Default;
      if (card == CardTotal) config.ShowStatTotal = card.IsCardSelected;
      else if (card == CardAverage) config.ShowStatAverage = card.IsCardSelected;
      else if (card == CardOvertime) config.ShowStatOvertime = card.IsCardSelected;
      else if (card == CardBreaks) config.ShowStatBreaks = card.IsCardSelected;
      else if (card == CardWorkWindow) config.ShowStatWorkWindow = card.IsCardSelected;
      config.Save();

      ApplyCardVisibility();
    }

    // Called by the Serilog sink from whatever thread logged. BeginInvoke, not Invoke: a
    // background database load that logs must not wait until the UI thread is free (Invoke
    // blocked it for as long as the UI thread was busy). Same priority for both methods, so the
    // lines keep their order.
    private void AppendLogToTextBox(string timestamp, LogEventLevel level, string message)
    {
      Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
      {
        var paragraph = new Paragraph { Margin = new Thickness(0) };

        var timeRun = new Run($"{timestamp} ") { Foreground = (Brush)FindResource("PrimaryBrush") };
        var levelRun = new Run($"[{level}] ") { Foreground = GetColorForLevel(level) };
        var messageRun = new Run(message) { Foreground = (Brush)FindResource("TextBrush") };

        paragraph.Inlines.Add(timeRun);
        paragraph.Inlines.Add(levelRun);
        paragraph.Inlines.Add(messageRun);

        bool isAtBottom = ScrollViewerLog.ScrollableHeight == 0 ||
                          ScrollViewerLog.VerticalOffset >= ScrollViewerLog.ScrollableHeight - 5.0;

        LogDocument.Blocks.Add(paragraph);
        TrimLogDocumentIfNeeded();

        if (isAtBottom)
        {
          ScrollViewerLog.ScrollToEnd();
        }
      });
    }

    // A RichTextBox re-flows its ENTIRE FlowDocument's text layout whenever its available
    // width changes - which a window resize does continuously. With no cap, every log line
    // ever written this session (this can run for hours) stays in LogDocument forever, so
    // the resize-triggered re-flow gets more expensive over the life of the session and can
    // noticeably lag the whole window, since resizing re-flows this panel regardless of
    // which tab is currently selected. Keeping only the most recent lines bounds that cost.
    private const int MaxLogBlocks = 500;

    private void TrimLogDocumentIfNeeded()
    {
      while (LogDocument.Blocks.Count > MaxLogBlocks)
      {
        LogDocument.Blocks.Remove(LogDocument.Blocks.FirstBlock);
      }
    }

    private void AppendLogSectionHeader(string title)
    {
      Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
      {
        if (LogDocument.Blocks.Count > 0)
        {
          LogDocument.Blocks.Add(new Paragraph { Margin = new Thickness(0, 4, 0, 0) });
        }

        var paragraph = new Paragraph { Margin = new Thickness(0) };
        var headerRun = new Run($"── {title} ──")
        {
          Foreground = (Brush)FindResource("SecondaryTextBrush"),
          FontWeight = FontWeights.SemiBold,
          FontSize = 11
        };
        paragraph.Inlines.Add(headerRun);

        bool isAtBottom = ScrollViewerLog.ScrollableHeight == 0 ||
                          ScrollViewerLog.VerticalOffset >= ScrollViewerLog.ScrollableHeight - 5.0;

        LogDocument.Blocks.Add(paragraph);
        TrimLogDocumentIfNeeded();

        if (isAtBottom)
          ScrollViewerLog.ScrollToEnd();
      });
    }

    private Brush GetColorForLevel(LogEventLevel level)
    {
      return level switch
      {
        LogEventLevel.Debug => Brushes.Gray,
        LogEventLevel.Information => (Brush)FindResource("SuccessBrush"),
        LogEventLevel.Warning => (Brush)FindResource("WarningBrush"),
        LogEventLevel.Error or LogEventLevel.Fatal => (Brush)FindResource("ErrorBrush"),
        _ => (Brush)FindResource("TextBrush")
      };
    }

    #region Navigation & Sidebar Tab Management

    // Browser-style Back/Forward history for the mouse side buttons (XButton1/XButton2). Each
    // entry records a system view ("Dashboard"/"Absence"/"Projects"/"TargetHours"/"Settings") or
    // an "Editor"/"ProjectSearch" tab (identified by its Id). _isNavigatingHistory guards the
    // Select*View/SelectTab calls made while replaying an entry so they don't re-record
    // themselves as brand-new history.
    private readonly List<(string Kind, string? TabId)> _navHistory = new();
    private int _navHistoryIndex = -1;
    private bool _isNavigatingHistory = false;

    private void MainWindow_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
      if (e.ChangedButton == MouseButton.XButton1)
      {
        NavigateHistoryBack();
        e.Handled = true;
      }
      else if (e.ChangedButton == MouseButton.XButton2)
      {
        NavigateHistoryForward();
        e.Handled = true;
      }
    }

    // Keyboard shortcuts of the shell (the editor keeps its own: Strg+S save, Strg+J "Jetzt", Strg+Z/Y).
    // One handler on the Preview event so they work wherever the focus is - Strg+Tab in particular must
    // be seen before the TabControls of Settings and the dashboard handle it in their own KeyDown.
    // With Alt held WPF reports Key.System, the real key is in SystemKey. Modifiers are compared
    // exactly: on a German keyboard AltGr is Ctrl+Alt (AltGr+2 types "²"), which must not trigger Strg+2.
    // e.Handled is set only for the keys that were actually used.
    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
      Key key = e.Key == Key.System ? e.SystemKey : e.Key;
      ModifierKeys modifiers = Keyboard.Modifiers;
      bool handled = false;

      if (modifiers == ModifierKeys.Control)
      {
        switch (key)
        {
          case Key.D1 or Key.NumPad1: SelectDashboardView(); handled = true; break;
          case Key.D2 or Key.NumPad2: SelectAbsenceView(); handled = true; break;
          case Key.D3 or Key.NumPad3: SelectProjectsView(); handled = true; break;
          case Key.D4 or Key.NumPad4: SelectTargetHoursView(); handled = true; break;
          case Key.D5 or Key.NumPad5: SelectPlausibilityView(); handled = true; break;
          case Key.D6 or Key.NumPad6: SelectSettingsView(); handled = true; break;
          case Key.T: OpenOrSelectEditorTab(DateTime.Today); handled = true; break;
          case Key.O: DatePickerAddDay.IsDropDownOpen = true; handled = true; break;
          case Key.W: handled = CloseActiveTab(); break;
          case Key.Tab: CycleSidebarEntry(+1); handled = true; break;
          case Key.PageUp: handled = StepPeriodOrDay(-1); break;
          case Key.PageDown: handled = StepPeriodOrDay(+1); break;
        }
      }
      else if (modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && key == Key.Tab)
      {
        CycleSidebarEntry(-1);
        handled = true;
      }
      else if (modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && key == Key.Q && Properties.Settings.Default.DeveloperOptions)
      {
        OpenNewSqlTab();
        handled = true;
      }
      else if (modifiers == ModifierKeys.Alt)
      {
        if (key == Key.Left) { NavigateHistoryBack(); handled = true; }
        else if (key == Key.Right) { NavigateHistoryForward(); handled = true; }
      }
      else if (modifiers == ModifierKeys.None && key == Key.F5 && ActiveNavView == "Dashboard")
      {
        ButtonRefresh_Click(this, new RoutedEventArgs());
        handled = true;
      }

      if (handled)
      {
        e.Handled = true;
      }
    }

    // Strg+W: closes the active editor, project-search or SQL tab (the editor asks to save first).
    private bool CloseActiveTab()
    {
      if (ActiveNavView == "Editor" && EditorTabs.FirstOrDefault(t => t.IsSelected) is { } editorTab)
      {
        CloseTab(editorTab);
        return true;
      }
      if (ActiveNavView == "ProjectSearch" && ProjectSearchTabs.FirstOrDefault(t => t.IsSelected) is { } searchTab)
      {
        CloseProjectSearchTab(searchTab);
        return true;
      }
      if (ActiveNavView == "Sql" && SqlTabs.FirstOrDefault(t => t.IsSelected) is { } sqlTab)
      {
        CloseSqlTab(sqlTab);
        return true;
      }
      return false;
    }

    // Strg+Tab / Strg+Umschalt+Tab: the next/previous entry of the sidebar in the order it is shown - the
    // four views, the project-search tabs, the editor tabs, then Einstellungen - wrapping around.
    private void CycleSidebarEntry(int direction)
    {
      var entries = new List<(string Kind, string? TabId)>
      {
        ("Dashboard", null), ("Absence", null), ("Projects", null), ("TargetHours", null), ("Plausibility", null)
      };
      entries.AddRange(ProjectSearchTabs.Select(t => ("ProjectSearch", (string?)t.Id)));
      entries.AddRange(EditorTabs.Select(t => ("Editor", (string?)t.Id)));
      entries.AddRange(SqlTabs.Select(t => ("Sql", (string?)t.Id)));
      entries.Add(("Settings", null));

      string? currentTabId = ActiveNavView switch
      {
        "Editor" => EditorTabs.FirstOrDefault(t => t.IsSelected)?.Id,
        "ProjectSearch" => ProjectSearchTabs.FirstOrDefault(t => t.IsSelected)?.Id,
        "Sql" => SqlTabs.FirstOrDefault(t => t.IsSelected)?.Id,
        _ => null
      };
      int current = entries.FindIndex(entry => entry.Kind == ActiveNavView && entry.TabId == currentTabId);
      int next = ((current < 0 ? 0 : current) + direction + entries.Count) % entries.Count;

      ActivateEntry(entries[next]);
    }

    // Strg+Bild hoch/runter: on the dashboard the previous/next period (the arrow buttons), in an editor
    // the previous/next working day (the "Tag" stepper, which skips days without target hours - weekends
    // and public holidays), opened like every other "open day" action. Elsewhere the key is left alone
    // (the TabControl of Settings uses it).
    private bool StepPeriodOrDay(int direction)
    {
      if (ActiveNavView == "Dashboard")
      {
        if (direction < 0) ButtonPreviousPeriod_Click(this, new RoutedEventArgs());
        else ButtonNextPeriod_Click(this, new RoutedEventArgs());
        return true;
      }

      if (ActiveNavView == "Editor" && EditorTabs.FirstOrDefault(t => t.IsSelected) is { } tab)
      {
        TargetHoursConfig? config = null;
        try
        {
          config = DatabaseService.GetTargetHoursConfig(TextBoxDataPath.Text);
        }
        catch (Exception ex)
        {
          Log.Warning($"Sollzeiten für die Tageswahl nicht lesbar: {ex.Message}");
        }

        var (day, _) = MainViewModel.ChangePeriod(new DatePreset("Tag", tab.Date, tab.Date), tab.Date, direction, config);
        OpenOrSelectEditorTab(day);
        return true;
      }

      return false;
    }

    private void RecordNavHistory()
    {
      if (_isNavigatingHistory) return;

      string kind = ActiveNavView;
      string? tabId = kind switch
      {
        "Editor" => EditorTabs.FirstOrDefault(t => t.IsSelected)?.Id,
        "ProjectSearch" => ProjectSearchTabs.FirstOrDefault(t => t.IsSelected)?.Id,
        "Sql" => SqlTabs.FirstOrDefault(t => t.IsSelected)?.Id,
        _ => null
      };

      // Don't push a duplicate of the entry we're already sitting on (e.g. re-clicking the
      // same nav button, or InitializeData side effects re-selecting the same tab).
      if (_navHistoryIndex >= 0 && _navHistoryIndex < _navHistory.Count)
      {
        var current = _navHistory[_navHistoryIndex];
        if (current.Kind == kind && current.TabId == tabId) return;
      }

      // Navigating to a new place discards any forward history, same as a browser.
      if (_navHistoryIndex < _navHistory.Count - 1)
      {
        _navHistory.RemoveRange(_navHistoryIndex + 1, _navHistory.Count - _navHistoryIndex - 1);
      }

      _navHistory.Add((kind, tabId));
      _navHistoryIndex = _navHistory.Count - 1;
    }

    private bool IsNavHistoryEntryValid((string Kind, string? TabId) entry)
    {
      return entry.Kind switch
      {
        "Editor" => EditorTabs.Any(t => t.Id == entry.TabId),
        "ProjectSearch" => ProjectSearchTabs.Any(t => t.Id == entry.TabId),
        "Sql" => SqlTabs.Any(t => t.Id == entry.TabId),
        _ => true
      };
    }

    private void ApplyNavHistoryEntry((string Kind, string? TabId) entry)
    {
      _isNavigatingHistory = true;
      try
      {
        ActivateEntry(entry);
      }
      finally
      {
        _isNavigatingHistory = false;
      }
    }

    // Switches to a view or tab. Records history through the Select* methods unless the caller
    // (ApplyNavHistoryEntry) is replaying history.
    private void ActivateEntry((string Kind, string? TabId) entry)
    {
      switch (entry.Kind)
      {
        case "Dashboard": SelectDashboardView(); break;
        case "Absence": SelectAbsenceView(); break;
        case "Projects": SelectProjectsView(); break;
        case "TargetHours": SelectTargetHoursView(); break;
        case "Plausibility": SelectPlausibilityView(); break;
        case "Settings": SelectSettingsView(); break;
        case "Editor":
          var editorTab = EditorTabs.FirstOrDefault(t => t.Id == entry.TabId);
          if (editorTab != null) SelectTab(editorTab);
          break;
        case "ProjectSearch":
          var searchTab = ProjectSearchTabs.FirstOrDefault(t => t.Id == entry.TabId);
          if (searchTab != null) SelectProjectSearchTab(searchTab);
          break;
        case "Sql":
          var sqlTab = SqlTabs.FirstOrDefault(t => t.Id == entry.TabId);
          if (sqlTab != null) SelectSqlTab(sqlTab);
          break;
      }
    }

    private void NavigateHistoryBack()
    {
      while (_navHistoryIndex > 0)
      {
        int candidateIndex = _navHistoryIndex - 1;
        var entry = _navHistory[candidateIndex];
        if (!IsNavHistoryEntryValid(entry))
        {
          _navHistory.RemoveAt(candidateIndex);
          _navHistoryIndex--;
          continue;
        }
        _navHistoryIndex = candidateIndex;
        ApplyNavHistoryEntry(entry);
        return;
      }
    }

    private void NavigateHistoryForward()
    {
      while (_navHistoryIndex < _navHistory.Count - 1)
      {
        int candidateIndex = _navHistoryIndex + 1;
        var entry = _navHistory[candidateIndex];
        if (!IsNavHistoryEntryValid(entry))
        {
          _navHistory.RemoveAt(candidateIndex);
          continue;
        }
        _navHistoryIndex = candidateIndex;
        ApplyNavHistoryEntry(entry);
        return;
      }
    }

    public void SelectDashboardView()
    {
      DeselectAllTabs();
      ActiveNavView = "Dashboard";
      GridDashboard.Visibility = Visibility.Visible;
      AbsenceCtrl.Visibility = Visibility.Collapsed;
      ProjectsCtrl.Visibility = Visibility.Collapsed;
      TargetHoursCtrl.Visibility = Visibility.Collapsed;
      PlausibilityCtrl.Visibility = Visibility.Collapsed;
      if (SettingsCtrl != null) SettingsCtrl.Visibility = Visibility.Collapsed;
      EditorHostGrid.Visibility = Visibility.Collapsed;
      ProjectSearchHostGrid.Visibility = Visibility.Collapsed;
      if (_dashboardStale)
      {
        RefreshDashboardIfValid();
      }
      UpdateNavSlidingIndicator(NavButtonDashboard, animate: true);
      RecordNavHistory();
    }

    public void SelectAbsenceView()
    {
      DeselectAllTabs();
      ActiveNavView = "Absence";
      GridDashboard.Visibility = Visibility.Collapsed;
      AbsenceCtrl.Visibility = Visibility.Visible;
      ProjectsCtrl.Visibility = Visibility.Collapsed;
      TargetHoursCtrl.Visibility = Visibility.Collapsed;
      PlausibilityCtrl.Visibility = Visibility.Collapsed;
      if (SettingsCtrl != null) SettingsCtrl.Visibility = Visibility.Collapsed;
      EditorHostGrid.Visibility = Visibility.Collapsed;
      ProjectSearchHostGrid.Visibility = Visibility.Collapsed;

      AbsenceCtrl.InitializeData(TextBoxDataPath.Text);
      UpdateNavSlidingIndicator(NavButtonAbsence, animate: true);
      RecordNavHistory();
    }

    public void SelectProjectsView()
    {
      DeselectAllTabs();
      ActiveNavView = "Projects";
      GridDashboard.Visibility = Visibility.Collapsed;
      AbsenceCtrl.Visibility = Visibility.Collapsed;
      ProjectsCtrl.Visibility = Visibility.Visible;
      TargetHoursCtrl.Visibility = Visibility.Collapsed;
      PlausibilityCtrl.Visibility = Visibility.Collapsed;
      if (SettingsCtrl != null) SettingsCtrl.Visibility = Visibility.Collapsed;
      EditorHostGrid.Visibility = Visibility.Collapsed;
      ProjectSearchHostGrid.Visibility = Visibility.Collapsed;

      if (_projectsCacheStale)
      {
        _projectsCacheStale = false;
        ProjectsCtrl.LoadProjects();
      }
      else
      {
        ProjectsCtrl.InitializeData(TextBoxDataPath.Text);
      }

      UpdateNavSlidingIndicator(NavButtonProjects, animate: true);
      RecordNavHistory();
    }

    // Set whenever a day's entries are saved, since saving can create a brand-new
    // project on the fly (see DatabaseService.GetOrCreateProjectId). ProjectsCtrl is a
    // single long-lived instance that otherwise only reloads on folder-path changes, so
    // without this a newly typed project silently never appears in Project Management
    // until an unrelated forced reload happens to occur.
    private bool _projectsCacheStale = false;

    private void MarkProjectsCacheStale()
    {
      _projectsCacheStale = true;
    }

    public void SelectTargetHoursView()
    {
      DeselectAllTabs();
      ActiveNavView = "TargetHours";
      GridDashboard.Visibility = Visibility.Collapsed;
      AbsenceCtrl.Visibility = Visibility.Collapsed;
      ProjectsCtrl.Visibility = Visibility.Collapsed;
      TargetHoursCtrl.Visibility = Visibility.Visible;
      PlausibilityCtrl.Visibility = Visibility.Collapsed;
      if (SettingsCtrl != null) SettingsCtrl.Visibility = Visibility.Collapsed;
      EditorHostGrid.Visibility = Visibility.Collapsed;
      ProjectSearchHostGrid.Visibility = Visibility.Collapsed;

      TargetHoursCtrl.InitializeData(TextBoxDataPath.Text);
      UpdateNavSlidingIndicator(NavButtonTargetHours, animate: true);
      RecordNavHistory();
    }

    public void SelectPlausibilityView()
    {
      DeselectAllTabs();
      ActiveNavView = "Plausibility";
      GridDashboard.Visibility = Visibility.Collapsed;
      AbsenceCtrl.Visibility = Visibility.Collapsed;
      ProjectsCtrl.Visibility = Visibility.Collapsed;
      TargetHoursCtrl.Visibility = Visibility.Collapsed;
      PlausibilityCtrl.Visibility = Visibility.Visible;
      if (SettingsCtrl != null) SettingsCtrl.Visibility = Visibility.Collapsed;
      EditorHostGrid.Visibility = Visibility.Collapsed;
      ProjectSearchHostGrid.Visibility = Visibility.Collapsed;

      // Checks (in the background) when the data, the database or the rule settings changed since the last check.
      PlausibilityCtrl.InitializeData(TextBoxDataPath.Text);
      UpdateNavSlidingIndicator(NavButtonPlausibility, animate: true);
      RecordNavHistory();
    }

    // Double click / "Im Editor öffnen" in the data check.
    private void PlausibilityCtrl_OpenEditorRequested(object? sender, DateTime date)
    {
      OpenOrSelectEditorTab(date);
    }

    public void SelectSettingsView()
    {
      DeselectAllTabs();
      ActiveNavView = "Settings";
      GridDashboard.Visibility = Visibility.Collapsed;
      AbsenceCtrl.Visibility = Visibility.Collapsed;
      ProjectsCtrl.Visibility = Visibility.Collapsed;
      TargetHoursCtrl.Visibility = Visibility.Collapsed;
      PlausibilityCtrl.Visibility = Visibility.Collapsed;
      if (SettingsCtrl != null)
      {
        SettingsCtrl.Visibility = Visibility.Visible;
        SettingsCtrl.UpdateSettingsUI();
      }
      EditorHostGrid.Visibility = Visibility.Collapsed;
      ProjectSearchHostGrid.Visibility = Visibility.Collapsed;
      UpdateNavSlidingIndicator(null, animate: true);
      RecordNavHistory();
    }

    private void UpdateNavSlidingIndicatorForCurrentView(bool animate = false)
    {
      if (ActiveNavView == "Editor")
      {
        var selectedTab = EditorTabs.FirstOrDefault(t => t.IsSelected);
        if (selectedTab != null)
        {
          UpdateNavSlidingIndicatorForEditorTab(selectedTab, animate: animate);
          return;
        }
      }

      if (ActiveNavView == "ProjectSearch")
      {
        var selectedSearchTab = ProjectSearchTabs.FirstOrDefault(t => t.IsSelected);
        if (selectedSearchTab != null)
        {
          UpdateNavSlidingIndicatorForProjectSearchTab(selectedSearchTab, animate: animate);
          return;
        }
      }

      if (ActiveNavView == "Sql")
      {
        var selectedSqlTab = SqlTabs.FirstOrDefault(t => t.IsSelected);
        if (selectedSqlTab != null)
        {
          UpdateNavSlidingIndicatorForSqlTab(selectedSqlTab, animate: animate);
          return;
        }
      }

      Button? target = ActiveNavView switch
      {
        "Dashboard" => NavButtonDashboard,
        "Absence" => NavButtonAbsence,
        "Projects" => NavButtonProjects,
        "TargetHours" => NavButtonTargetHours,
        "Plausibility" => NavButtonPlausibility,
        _ => null
      };

      UpdateNavSlidingIndicator(target, animate);
    }

    private void UpdateNavSlidingIndicatorForEditorTab(EditorTabItem tab, bool animate = true, Button? targetButton = null)
    {
      Button? resolvedBtn = targetButton;
      if (resolvedBtn == null && EditorTabsItemsControl != null)
      {
        var container = EditorTabsItemsControl.ItemContainerGenerator.ContainerFromItem(tab) as FrameworkElement;
        if (container != null)
        {
          resolvedBtn = container as Button ?? FindVisualChild<Button>(container);
        }
        if (resolvedBtn == null)
        {
          resolvedBtn = FindVisualChildMatching<Button>(EditorTabsItemsControl, b => ReferenceEquals(b.Tag, tab) || ReferenceEquals(b.DataContext, tab));
        }
      }

      if (resolvedBtn != null && resolvedBtn.ActualWidth > 0 && resolvedBtn.ActualHeight > 0)
      {
        UpdateNavSlidingIndicator(resolvedBtn, animate);
      }
      else
      {
        Dispatcher.BeginInvoke(new Action(() =>
        {
          if (EditorTabsItemsControl == null || GridNavContainer == null) return;
          if (ActiveNavView != "Editor") return;

          Button? btn = targetButton;
          if (btn == null)
          {
            var container = EditorTabsItemsControl.ItemContainerGenerator.ContainerFromItem(tab) as FrameworkElement;
            if (container != null)
            {
              btn = container as Button ?? FindVisualChild<Button>(container);
            }
            if (btn == null)
            {
              btn = FindVisualChildMatching<Button>(EditorTabsItemsControl, b => ReferenceEquals(b.Tag, tab) || ReferenceEquals(b.DataContext, tab));
            }
          }

          if (btn != null)
          {
            UpdateNavSlidingIndicator(btn, animate);
          }
        }), System.Windows.Threading.DispatcherPriority.Loaded);
      }
    }

    // Exact mirror of UpdateNavSlidingIndicatorForEditorTab, for the project-search tab group.
    private void UpdateNavSlidingIndicatorForProjectSearchTab(ProjectSearchTabItem tab, bool animate = true, Button? targetButton = null)
    {
      Button? resolvedBtn = targetButton;
      if (resolvedBtn == null && ProjectSearchTabsItemsControl != null)
      {
        var container = ProjectSearchTabsItemsControl.ItemContainerGenerator.ContainerFromItem(tab) as FrameworkElement;
        if (container != null)
        {
          resolvedBtn = container as Button ?? FindVisualChild<Button>(container);
        }
        if (resolvedBtn == null)
        {
          resolvedBtn = FindVisualChildMatching<Button>(ProjectSearchTabsItemsControl, b => ReferenceEquals(b.Tag, tab) || ReferenceEquals(b.DataContext, tab));
        }
      }

      if (resolvedBtn != null && resolvedBtn.ActualWidth > 0 && resolvedBtn.ActualHeight > 0)
      {
        UpdateNavSlidingIndicator(resolvedBtn, animate);
      }
      else
      {
        Dispatcher.BeginInvoke(new Action(() =>
        {
          if (ProjectSearchTabsItemsControl == null || GridNavContainer == null) return;
          if (ActiveNavView != "ProjectSearch") return;

          Button? btn = targetButton;
          if (btn == null)
          {
            var container = ProjectSearchTabsItemsControl.ItemContainerGenerator.ContainerFromItem(tab) as FrameworkElement;
            if (container != null)
            {
              btn = container as Button ?? FindVisualChild<Button>(container);
            }
            if (btn == null)
            {
              btn = FindVisualChildMatching<Button>(ProjectSearchTabsItemsControl, b => ReferenceEquals(b.Tag, tab) || ReferenceEquals(b.DataContext, tab));
            }
          }

          if (btn != null)
          {
            UpdateNavSlidingIndicator(btn, animate);
          }
        }), System.Windows.Threading.DispatcherPriority.Loaded);
      }
    }

    private void UpdateNavSlidingIndicator(Button? targetButton, bool animate = true)
    {
      if (NavSlidingIndicator == null || GridNavContainer == null) return;

      if (targetButton == null)
      {
        if (animate && IsLoaded)
        {
          var fadeOut = new DoubleAnimation(NavSlidingIndicator.Opacity, 0, TimeSpan.FromMilliseconds(180))
          {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
          };
          fadeOut.Completed += (s, e) =>
          {
            if (ActiveNavView != "Dashboard" && ActiveNavView != "Absence" && ActiveNavView != "Projects" && ActiveNavView != "TargetHours" && ActiveNavView != "Plausibility" && ActiveNavView != "Editor" && ActiveNavView != "ProjectSearch" && ActiveNavView != "Sql")
            {
              NavSlidingIndicator.Visibility = Visibility.Collapsed;
            }
          };
          NavSlidingIndicator.BeginAnimation(OpacityProperty, fadeOut);
        }
        else
        {
          NavSlidingIndicator.BeginAnimation(OpacityProperty, null);
          NavSlidingIndicator.Opacity = 0;
          NavSlidingIndicator.Visibility = Visibility.Collapsed;
        }
        return;
      }

      NavSlidingIndicator.Visibility = Visibility.Visible;
      GridNavContainer.UpdateLayout();

      try
      {
        GeneralTransform transform = targetButton.TransformToAncestor(GridNavContainer);
        Point pos = transform.Transform(new Point(0, 0));
        double width = targetButton.ActualWidth;
        double height = targetButton.ActualHeight;

        if (width <= 0 || height <= 0) return;

        // A resource reference, not FindResource: a fixed brush replaced the XAML's DynamicResource,
        // so after a theme change the pill kept the old color until the next navigation.
        NavSlidingIndicator.SetResourceReference(Border.BorderBrushProperty, "NavIndicatorBorderBrush");

        if (animate && IsLoaded)
        {
          var duration = TimeSpan.FromMilliseconds(220);
          var easing = new CubicEase { EasingMode = EasingMode.EaseOut };

          var animOpacity = new DoubleAnimation(NavSlidingIndicator.Opacity, 1.0, duration) { EasingFunction = easing };

          Helpers.IndicatorMotion.Slide(NavIndicatorTransform, NavSlidingIndicator,
            pos.X, pos.Y, width, height, duration, easing);
          NavSlidingIndicator.BeginAnimation(OpacityProperty, animOpacity);
        }
        else
        {
          NavIndicatorTransform.BeginAnimation(TranslateTransform.XProperty, null);
          NavIndicatorTransform.BeginAnimation(TranslateTransform.YProperty, null);
          NavSlidingIndicator.BeginAnimation(WidthProperty, null);
          NavSlidingIndicator.BeginAnimation(HeightProperty, null);
          NavSlidingIndicator.BeginAnimation(OpacityProperty, null);

          NavIndicatorTransform.X = pos.X;
          NavIndicatorTransform.Y = pos.Y;
          NavSlidingIndicator.Width = width;
          NavSlidingIndicator.Height = height;
          NavSlidingIndicator.Opacity = 1.0;
        }
      }
      catch (Exception ex)
      {
        Log.Warning($"Fehler beim Animieren des Navigations-Indikators: {ex.Message}");
      }
    }

    private void NavButtonDashboard_Click(object sender, RoutedEventArgs e)
    {
      SelectDashboardView();
    }

    private void NavButtonAbsence_Click(object sender, RoutedEventArgs e)
    {
      SelectAbsenceView();
    }

    private void NavButtonProjects_Click(object sender, RoutedEventArgs e)
    {
      SelectProjectsView();
    }

    private void NavButtonTargetHours_Click(object sender, RoutedEventArgs e)
    {
      SelectTargetHoursView();
    }

    private void NavButtonPlausibility_Click(object sender, RoutedEventArgs e)
    {
      SelectPlausibilityView();
    }

    private void NavButtonSettings_Click(object sender, RoutedEventArgs e)
    {
      SelectSettingsView();
    }

    private void SettingsCtrl_LogVisibilityChanged(object? sender, bool isVisible)
    {
      if (BorderLog != null)
      {
        BorderLog.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
        LogSplitter.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
        if (isVisible)
          LogRow.Height = new GridLength(160);
        else
          LogRow.Height = new GridLength(0);
      }
    }

    private void ButtonClearLog_Click(object sender, RoutedEventArgs e)
    {
      LogDocument.Blocks.Clear();
    }

    public static readonly DependencyProperty DayDurationsProperty =
        DependencyProperty.Register(nameof(DayDurations), typeof(Dictionary<DateTime, TimeSpan>), typeof(MainWindow), new PropertyMetadata(null));

    public Dictionary<DateTime, TimeSpan> DayDurations
    {
        get => (Dictionary<DateTime, TimeSpan>)GetValue(DayDurationsProperty);
        set => SetValue(DayDurationsProperty, value);
    }

    private void DatePicker_CalendarOpened(object sender, RoutedEventArgs e)
    {
      if (sender is DatePicker dp)
      {
        var popup = dp.Template.FindName("PART_Popup", dp) as System.Windows.Controls.Primitives.Popup;
        if (popup != null && popup.Child is System.Windows.Controls.Calendar calendar)
        {
          calendar.DisplayDateChanged -= DatePickerCalendar_DisplayDateChanged;
          calendar.DisplayDateChanged += DatePickerCalendar_DisplayDateChanged;
          UpdateDatePickerHeatmap(dp, calendar, calendar.DisplayDate);
        }
        else
        {
          UpdateDatePickerHeatmap(dp, null, dp.DisplayDate);
        }
      }
    }

    private void DatePickerCalendar_DisplayDateChanged(object? sender, CalendarDateChangedEventArgs e)
    {
      if (sender is System.Windows.Controls.Calendar calendar)
      {
        DatePicker? dp = FindAncestor<DatePicker>(calendar);
        UpdateDatePickerHeatmap(dp, calendar, calendar.DisplayDate);
      }
    }

    private void UpdateDatePickerHeatmap(DatePicker? dp, System.Windows.Controls.Calendar? calendar, DateTime displayDate)
    {
      string path = TextBoxDataPath.Text;
      if (string.IsNullOrEmpty(path))
      {
        path = Properties.Settings.Default.FolderPath;
      }
      if (!string.IsNullOrEmpty(path) && MainViewModel.DirectoryExists(path))
      {
        var durations = DatabaseService.LoadMonthDurations(path, displayDate);
        DayDurations = durations;
        if (dp != null) dp.Tag = durations;
        if (calendar != null) calendar.Tag = durations;
      }
    }

    private static T? FindAncestor<T>(DependencyObject current) where T : DependencyObject
    {
      while (current != null)
      {
        if (current is T ancestor) return ancestor;
        if (current is System.Windows.Controls.Primitives.Popup popup)
        {
          current = popup.PlacementTarget;
        }
        else
        {
          current = VisualTreeHelper.GetParent(current) ?? LogicalTreeHelper.GetParent(current);
        }
      }
      return null;
    }

    public void OpenOrSelectEditorTab(DateTime date, bool selectTab = true)
    {
      string path = TextBoxDataPath.Text;
      if (string.IsNullOrEmpty(path))
      {
        path = Properties.Settings.Default.FolderPath;
      }

      if (!MainViewModel.DirectoryExists(path))
      {
        if (selectTab)
        {
          CustomMessageBox.Show(this, "Ungültiger Dateipfad. Bitte wählen Sie zuerst einen gültigen Ordner aus.", "Fehler", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        return;
      }

      var existingTab = EditorTabs.FirstOrDefault(t => t.Date.Date == date.Date);
      if (existingTab != null)
      {
        if (selectTab)
        {
          SelectTab(existingTab);
        }
        return;
      }

      var control = new TextEditorControl(path, date);
      control.Saved += (s, e) => RefreshDashboardIfValid();
      control.Saved += (s, e) => MarkProjectsCacheStale();

      var tab = new EditorTabItem
      {
        Id = date.ToString("yyyy-MM-dd"),
        Title = date.Date == DateTime.Today ? $"Heute ({date:dd.MM.yy})" : date.ToString("dd.MM.yyyy"),
        ShortTitle = date.ToString("dd.MM"),
        DayText = date.ToString("dd"),
        MonthText = date.ToString("MM"),
        Date = date.Date,
        Control = control
      };

      EditorTabs.Add(tab);
      if (selectTab)
      {
        SelectTab(tab);
      }
    }

    public void OpenProjectEditorAndSelect(string projectName)
    {
      if (string.IsNullOrWhiteSpace(projectName) || projectName == "Gesamt") return;

      // Bypass SelectProjectsView's own (possibly stale-cache) load and go straight to an
      // awaited forced reload, so a project created moments ago is guaranteed to be found.
      _projectsCacheStale = false;

      DeselectAllTabs();
      ActiveNavView = "Projects";
      GridDashboard.Visibility = Visibility.Collapsed;
      AbsenceCtrl.Visibility = Visibility.Collapsed;
      ProjectsCtrl.Visibility = Visibility.Visible;
      TargetHoursCtrl.Visibility = Visibility.Collapsed;
      PlausibilityCtrl.Visibility = Visibility.Collapsed;
      if (SettingsCtrl != null) SettingsCtrl.Visibility = Visibility.Collapsed;
      EditorHostGrid.Visibility = Visibility.Collapsed;
      ProjectSearchHostGrid.Visibility = Visibility.Collapsed;
      UpdateNavSlidingIndicator(NavButtonProjects, animate: true);
      RecordNavHistory();

      _ = ProjectsCtrl.RefreshAndSelectProjectAsync(projectName);
    }

    public void SelectTab(EditorTabItem? tab, Button? targetButton = null)
    {
      if (tab == null) return;

      DeselectAllTabs();
      ActiveNavView = "Editor";
      tab.IsSelected = true;

      GridDashboard.Visibility = Visibility.Collapsed;
      AbsenceCtrl.Visibility = Visibility.Collapsed;
      ProjectsCtrl.Visibility = Visibility.Collapsed;
      TargetHoursCtrl.Visibility = Visibility.Collapsed;
      PlausibilityCtrl.Visibility = Visibility.Collapsed;
      if (SettingsCtrl != null) SettingsCtrl.Visibility = Visibility.Collapsed;
      ProjectSearchHostGrid.Visibility = Visibility.Collapsed;

      EditorHostGrid.Children.Clear();
      EditorHostGrid.Children.Add(tab.Control);
      EditorHostGrid.Visibility = Visibility.Visible;
      UpdateNavSlidingIndicatorForEditorTab(tab, animate: true, targetButton: targetButton);
      RecordNavHistory();
    }

    public void CloseTab(EditorTabItem tab)
    {
      if (tab == null) return;

      if (!tab.Control.PromptToSaveIfDirty())
      {
        return;
      }

      int index = EditorTabs.IndexOf(tab);
      EditorTabs.Remove(tab);
      tab.Control.Detach();

      if (tab.IsSelected)
      {
        EditorHostGrid.Children.Clear();
        if (EditorTabs.Count > 0)
        {
          int nextIndex = Math.Min(index, EditorTabs.Count - 1);
          SelectTab(EditorTabs[nextIndex]);
        }
        else
        {
          SelectDashboardView();
        }
      }
      else
      {
        UpdateNavSlidingIndicatorForCurrentView(animate: false);
      }
    }

    // Opens (or, if already open, selects) the dedicated search tab for one project - see
    // ProjectManagementView.MenuItemSearchProjectOccurrences_Click. One tab per project,
    // mirroring OpenOrSelectEditorTab's "one tab per date" behavior.
    public void OpenOrSelectProjectSearchTab(string projectName)
    {
      if (string.IsNullOrWhiteSpace(projectName)) return;

      var existingTab = ProjectSearchTabs.FirstOrDefault(t => t.Id == projectName);
      if (existingTab != null)
      {
        SelectProjectSearchTab(existingTab);
        return;
      }

      string path = TextBoxDataPath.Text;
      if (string.IsNullOrEmpty(path))
      {
        path = Properties.Settings.Default.FolderPath;
      }

      if (!MainViewModel.DirectoryExists(path))
      {
        CustomMessageBox.Show(this, "Ungültiger Dateipfad. Bitte wählen Sie zuerst einen gültigen Ordner aus.", "Fehler", MessageBoxButton.OK, MessageBoxImage.Warning);
        return;
      }

      var control = new ProjectSearchView(path, projectName);
      control.DayActivated += (s, date) => OpenOrSelectEditorTab(date);

      var tab = new ProjectSearchTabItem
      {
        Id = projectName,
        Title = $"Vorkommen: {projectName}",
        Control = control
      };

      ProjectSearchTabs.Add(tab);
      SelectProjectSearchTab(tab);
    }

    // Developer option: opens a NEW SQL tab ("SQL 1", "SQL 2", ...). Only with "Entwickleroptionen" on.
    // Strg+Umschalt+Q and the sidebar button both end up here.
    public void OpenNewSqlTab()
    {
      if (!Properties.Settings.Default.DeveloperOptions) return;

      int number = 1;
      while (SqlTabs.Any(t => t.Id == $"sql-{number}")) number++;

      var control = new SqlConsoleView(() =>
      {
        string path = TextBoxDataPath.Text;
        return string.IsNullOrEmpty(path) ? Properties.Settings.Default.FolderPath : path;
      });
      control.DatabaseModified += (s, e) =>
      {
        MarkProjectsCacheStale();
        RefreshDashboardIfValid();
      };

      var tab = new ProjectSearchTabItem
      {
        Id = $"sql-{number}",
        Title = $"SQL {number}",
        Icon = Helpers.IconKind.Database,
        Control = control
      };
      SqlTabs.Add(tab);
      SelectSqlTab(tab);
    }

    private void ButtonOpenSqlConsole_Click(object sender, RoutedEventArgs e) => OpenNewSqlTab();

    private void SettingsCtrl_DeveloperOptionsChanged(object? sender, bool enabled)
    {
      ButtonOpenSqlConsole.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
      if (!enabled)
      {
        foreach (var tab in SqlTabs.ToList()) CloseSqlTab(tab);
      }
    }

    public void SelectSqlTab(ProjectSearchTabItem? tab, Button? targetButton = null)
    {
      if (tab == null) return;

      DeselectAllTabs();
      ActiveNavView = "Sql";
      tab.IsSelected = true;

      GridDashboard.Visibility = Visibility.Collapsed;
      AbsenceCtrl.Visibility = Visibility.Collapsed;
      ProjectsCtrl.Visibility = Visibility.Collapsed;
      TargetHoursCtrl.Visibility = Visibility.Collapsed;
      PlausibilityCtrl.Visibility = Visibility.Collapsed;
      if (SettingsCtrl != null) SettingsCtrl.Visibility = Visibility.Collapsed;
      EditorHostGrid.Visibility = Visibility.Collapsed;

      ProjectSearchHostGrid.Children.Clear();
      ProjectSearchHostGrid.Children.Add(tab.Control);
      ProjectSearchHostGrid.Visibility = Visibility.Visible;
      UpdateNavSlidingIndicatorForSqlTab(tab, animate: true, targetButton: targetButton);
      RecordNavHistory();
    }

    public void CloseSqlTab(ProjectSearchTabItem tab)
    {
      if (tab == null) return;

      int index = SqlTabs.IndexOf(tab);
      bool wasSelected = tab.IsSelected;
      SqlTabs.Remove(tab);

      if (wasSelected)
      {
        ProjectSearchHostGrid.Children.Clear();
        if (SqlTabs.Count > 0)
        {
          SelectSqlTab(SqlTabs[Math.Min(index, SqlTabs.Count - 1)]);
        }
        else
        {
          SelectDashboardView();
        }
      }
      else
      {
        UpdateNavSlidingIndicatorForCurrentView(animate: false);
      }
    }

    // Mirror of UpdateNavSlidingIndicatorForProjectSearchTab, for the SQL tab group.
    private void UpdateNavSlidingIndicatorForSqlTab(ProjectSearchTabItem tab, bool animate = true, Button? targetButton = null)
    {
      Button? FindButton() => targetButton
        ?? (SqlTabsItemsControl.ItemContainerGenerator.ContainerFromItem(tab) is FrameworkElement container
            ? (container as Button ?? FindVisualChild<Button>(container))
            : null)
        ?? FindVisualChildMatching<Button>(SqlTabsItemsControl, b => ReferenceEquals(b.Tag, tab) || ReferenceEquals(b.DataContext, tab));

      var btn = FindButton();
      if (btn != null && btn.ActualWidth > 0 && btn.ActualHeight > 0)
      {
        UpdateNavSlidingIndicator(btn, animate);
        return;
      }

      // The new item's container is not generated/measured yet: try again once layout has run.
      Dispatcher.BeginInvoke(new Action(() =>
      {
        if (ActiveNavView != "Sql" || !tab.IsSelected) return;
        var late = FindButton();
        if (late != null) UpdateNavSlidingIndicator(late, animate);
      }), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void ButtonSelectSqlTab_Click(object sender, RoutedEventArgs e)
    {
      if (sender is Button btn && btn.Tag is ProjectSearchTabItem tab)
      {
        SelectSqlTab(tab, btn);
      }
    }

    private void ButtonCloseSqlTab_Click(object sender, RoutedEventArgs e)
    {
      e.Handled = true;
      if (sender is Button btn && btn.Tag is ProjectSearchTabItem tab)
      {
        CloseSqlTab(tab);
      }
    }

    public void SelectProjectSearchTab(ProjectSearchTabItem? tab, Button? targetButton = null)
    {
      if (tab == null) return;

      DeselectAllTabs();
      ActiveNavView = "ProjectSearch";
      tab.IsSelected = true;

      GridDashboard.Visibility = Visibility.Collapsed;
      AbsenceCtrl.Visibility = Visibility.Collapsed;
      ProjectsCtrl.Visibility = Visibility.Collapsed;
      TargetHoursCtrl.Visibility = Visibility.Collapsed;
      PlausibilityCtrl.Visibility = Visibility.Collapsed;
      if (SettingsCtrl != null) SettingsCtrl.Visibility = Visibility.Collapsed;
      EditorHostGrid.Visibility = Visibility.Collapsed;

      ProjectSearchHostGrid.Children.Clear();
      ProjectSearchHostGrid.Children.Add(tab.Control);
      ProjectSearchHostGrid.Visibility = Visibility.Visible;
      UpdateNavSlidingIndicatorForProjectSearchTab(tab, animate: true, targetButton: targetButton);
      RecordNavHistory();
    }

    public void CloseProjectSearchTab(ProjectSearchTabItem tab)
    {
      if (tab == null) return;

      int index = ProjectSearchTabs.IndexOf(tab);
      ProjectSearchTabs.Remove(tab);

      if (tab.IsSelected)
      {
        ProjectSearchHostGrid.Children.Clear();
        if (ProjectSearchTabs.Count > 0)
        {
          int nextIndex = Math.Min(index, ProjectSearchTabs.Count - 1);
          SelectProjectSearchTab(ProjectSearchTabs[nextIndex]);
        }
        else
        {
          SelectDashboardView();
        }
      }
      else
      {
        UpdateNavSlidingIndicatorForCurrentView(animate: false);
      }
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
      for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
      {
        DependencyObject child = VisualTreeHelper.GetChild(parent, i);
        if (child is T typedChild)
        {
          return typedChild;
        }
        T? childOfChild = FindVisualChild<T>(child);
        if (childOfChild != null)
        {
          return childOfChild;
        }
      }
      return null;
    }

    private static T? FindVisualChildMatching<T>(DependencyObject parent, Func<T, bool> predicate) where T : DependencyObject
    {
      for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
      {
        DependencyObject child = VisualTreeHelper.GetChild(parent, i);
        if (child is T typedChild && predicate(typedChild))
        {
          return typedChild;
        }
        T? childOfChild = FindVisualChildMatching<T>(child, predicate);
        if (childOfChild != null)
        {
          return childOfChild;
        }
      }
      return null;
    }

    private void DeselectAllTabs()
    {
      foreach (var t in EditorTabs)
      {
        t.IsSelected = false;
      }
      foreach (var t in ProjectSearchTabs)
      {
        t.IsSelected = false;
      }
      foreach (var t in SqlTabs)
      {
        t.IsSelected = false;
      }
    }

    private void ButtonSelectTab_Click(object sender, RoutedEventArgs e)
    {
      if (sender is Button btn && btn.Tag is EditorTabItem tab)
      {
        SelectTab(tab, btn);
      }
    }

    private void ButtonCloseTab_Click(object sender, RoutedEventArgs e)
    {
      e.Handled = true;
      if (sender is Button btn && btn.Tag is EditorTabItem tab)
      {
        CloseTab(tab);
      }
    }

    private void ButtonSelectProjectSearchTab_Click(object sender, RoutedEventArgs e)
    {
      if (sender is Button btn && btn.Tag is ProjectSearchTabItem tab)
      {
        SelectProjectSearchTab(tab, btn);
      }
    }

    private void ButtonCloseProjectSearchTab_Click(object sender, RoutedEventArgs e)
    {
      e.Handled = true;
      if (sender is Button btn && btn.Tag is ProjectSearchTabItem tab)
      {
        CloseProjectSearchTab(tab);
      }
    }

    private void AbsenceCtrl_AbsenceSaved(object? sender, AbsenceSavedEventArgs e)
    {
      ReloadOpenEditorTabs(e.From, e.To);
      RefreshDashboardIfValid();
    }

    // Absence bookings, removals and their undo change the stored entries of whole date ranges
    // underneath any editor tab that is open for one of those days. A tab without unsaved changes
    // reloads, so it never shows (and later saves back) stale rows; a tab with unsaved changes is left
    // alone - the user's edits win until they save or discard them.
    private void ReloadOpenEditorTabs(DateTime from, DateTime to)
    {
      foreach (var tab in EditorTabs)
      {
        if (tab.Date.Date >= from.Date && tab.Date.Date <= to.Date && !tab.Control.IsDirty)
        {
          tab.Control.Reload();
        }
      }
    }

    private void ProjectsCtrl_ProjectsChanged(object? sender, EventArgs e)
    {
      // Archiving/restoring a project changes the editor's autocomplete list.
      foreach (var tab in EditorTabs)
      {
        tab.Control?.RefreshAvailableProjects();
      }
      RefreshDashboardIfValid();
    }

    private void ProjectsCtrl_ProjectMappingChanged(object? sender, ProjectMappingChangedEventArgs e)
    {
      // Propagate a delete/rename/merge from Project Management into every currently open
      // day-editor tab, so none of them keep showing a project name that no longer exists
      // in the database until the tab happens to be closed and reopened.
      foreach (var tab in EditorTabs)
      {
        tab.Control?.ReconcileProjectRename(e.OldName, e.NewName, e.WasDeleted);
      }
    }

    private void TargetHoursCtrl_TargetHoursSaved(object? sender, EventArgs e)
    {
      // The holiday region may have changed: open editor tabs show a "Feiertag" chip.
      foreach (var tab in EditorTabs)
      {
        tab.Control?.RefreshHoliday();
      }
      RefreshDashboardIfValid();
    }

    // Saves in the editor, Abwesenheiten, Projekte and Soll-Zeiten all change what the dashboard
    // shows. While the dashboard is not on screen it is only marked stale and reloaded when it is
    // shown again (SelectDashboardView), instead of recalculating and rebinding lists and chart
    // behind the view the user is working in - on every Ctrl+S.
    private bool _dashboardStale;

    private void RefreshDashboardIfValid()
    {
      // Every save in the app passes here: the edge tracker reads today's rows again.
      _edgeTracker?.Invalidate();

      // The data check lists problems of the stored data: it re-checks the next time it is shown
      // (immediately when it is on screen).
      PlausibilityCtrl.MarkStale();

      if (GridDashboard.Visibility != Visibility.Visible)
      {
        _dashboardStale = true;
        return;
      }

      _dashboardStale = false;
      string path = TextBoxDataPath.Text;
      if (MainViewModel.DirectoryExists(path))
      {
        _ = ReadDataFromDateRangeAsync(path);
      }
    }

    #endregion

    private void DatePickerAddDay_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
    {
      if (sender is DatePicker datePicker && datePicker.SelectedDate.HasValue)
      {
        DateTime selectedDate = datePicker.SelectedDate.Value.Date;
        datePicker.SelectedDate = null;
        Log.Information($"Tag im Editor geöffnet über Sidebar-Button: {selectedDate:yyyy-MM-dd}");
        OpenOrSelectEditorTab(selectedDate);
      }
    }

    private void RadioPreset_Click(object sender, RoutedEventArgs e)
    {
      if (sender is RadioButton radio && radio.Tag is string presetTag)
      {
        string searchName = presetTag switch
        {
          "Tag" => "Tag",
          "Woche" => "Woche",
          "Monat" => "Monat",
          "Jahr" => "Jahr",
          "Alle" => "Alle bis heute",
          _ => "Monat"
        };

        var preset = DatePreset.Presets.FirstOrDefault(p => p.Name == searchName);

        // Only an actual preset change will end up reloading anything (re-clicking the already
        // active preset is a no-op further down), so only then show the spinner right away -
        // covering the whole slide, so it's already visible instead of popping in only once the
        // (usually much shorter) background data fetch itself starts.
        if (preset != null && !ReferenceEquals(preset, ComboBoxPresets.SelectedItem))
        {
          CancelDashboardRefresh();
          ShowOverviewLoadingOverlayImmediately();
        }

        // Slide the selector pill to the new preset right away. Selecting it in the ComboBox -
        // which drives the actual date-range/data refresh, including the DB lookup for "Alle" -
        // only happens once the slide animation has finished, so clicking a preset is never
        // slowed down by a DataGrid/chart rebind competing with the animation for the UI thread.
        UpdatePresetSlidingIndicator(animate: true, onSlideCompleted: () =>
        {
          if (preset != null)
          {
            ComboBoxPresets.SelectedItem = preset;
          }
        });
      }
    }

    // The stat cards, the Listen/Visuell strip and the pages are hidden while a banner ("no database",
    // "no entries") covers the dashboard, so nothing shows through it (Glass translucency). Collapsed, not
    // Hidden: the top block shrinks to the toolbar and the banner gets the whole area below it.
    private void SetDashboardContentShown(bool shown)
    {
      Visibility v = shown ? Visibility.Visible : Visibility.Collapsed;
      DashboardStatsHost.Visibility = v;
      DashboardTabStrip.Visibility = v;
      DashboardContentHost.Visibility = v;
    }

    // --- Dashboard overlay: the top block (toolbar, stat cards, tab strip) floats over the Visuell page ---

    private bool _dashboardOverlay;

    // Only the Visuell page scrolls under the block; Listen (DataGrids that scroll inside themselves) stays docked.
    private void TabsDashboardOverviews_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
      if (e.OriginalSource != TabsDashboardOverviews) return;
      Helpers.OverlayBars.SetEnabled(DashboardContentHost, TabsDashboardOverviews.SelectedIndex == 1);
      if (IsLoaded) ShowTabSwitchSpinner();
    }

    // Switching the dashboard page (Listen or Visuell) freezes the window for a moment (layout of the cards plus the graphics card drawing
    // blur, lens, glow and shadows). Doing it right inside the click means the spinner never gets drawn before the
    // freeze, so the page is first kept hidden, the spinner is rendered, and only then is the page revealed.
    private DispatcherTimer? _tabSwitchSpinnerTimer;

    // The freeze starts inside the click itself, before any selection handler could draw anything. The mouse
    // button going DOWN comes earlier than the click (the release), so the spinner is shown and rendered then.
    private void DashboardTabStrip_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
      DependencyObject? d = e.OriginalSource as DependencyObject;
      while (d != null && d is not TabItem) d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
      if (d is not TabItem item || item.IsSelected) return;
      if (OverviewLoadingOverlay == null || DashboardStatsHost.Visibility != Visibility.Visible) return;

      OverviewLoadingOverlay.Visibility = Visibility.Visible;
      Dispatcher.Invoke(DispatcherPriority.Render, new Action(() => { }));

      // Safety net: if the click never turns into a selection (mouse moved away), do not leave the spinner up.
      _tabSwitchSpinnerTimer?.Stop();
      _tabSwitchSpinnerTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
      _tabSwitchSpinnerTimer.Tick += (s, a) =>
      {
        _tabSwitchSpinnerTimer?.Stop();
        OverviewLoadingOverlay.Visibility = Visibility.Collapsed;
      };
      _tabSwitchSpinnerTimer.Start();
    }

    private void ShowTabSwitchSpinner()
    {
      if (OverviewLoadingOverlay == null || DashboardStatsHost.Visibility != Visibility.Visible) return;

      DashboardContentHost.Visibility = Visibility.Collapsed;
      OverviewLoadingOverlay.Visibility = Visibility.Visible;

      // ContextIdle runs after the render pass that draws the spinner.
      Dispatcher.BeginInvoke(new Action(() =>
      {
        if (DashboardStatsHost.Visibility == Visibility.Visible) DashboardContentHost.Visibility = Visibility.Visible;

        _tabSwitchSpinnerTimer?.Stop();
        _tabSwitchSpinnerTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _tabSwitchSpinnerTimer.Tick += (s, e) =>
        {
          _tabSwitchSpinnerTimer?.Stop();
          OverviewLoadingOverlay.Visibility = Visibility.Collapsed;
        };
        _tabSwitchSpinnerTimer.Start();
      }), DispatcherPriority.ContextIdle);
    }

    private void DashboardContentHost_InsetsChanged(object sender, RoutedEventArgs e)
    {
      bool on = Helpers.OverlayBars.GetIsActive(DashboardContentHost);
      if (on != _dashboardOverlay)
      {
        _dashboardOverlay = on;
        ApplyDashboardOverlayLayout(on);
      }
      AnalyticsCtrl.TopInset = on ? Helpers.OverlayBars.GetTopInset(DashboardContentHost) : 0;
    }

    // The block is always ONE island (DashboardSlab carries it; the toolbar, stat cards and strip sit inside, see the
    // Dashboard* keys of the layout dictionaries), so the top looks the same on Listen and Visuell. Overlay on only adds
    // the live blur behind the slab and lets the Visuell page start under it.
    // Schwebend: the toolbar, the stat cards and the strip share ONE island (DashboardSlab). Klassisch: as before, the
    // toolbar is the docked bar and the stat cards and the strip sit separately below it. Re-applied when the layout
    // changes (App.PerformanceSettingsChanged).
    private void ApplyDashboardTopLayout()
    {
      bool floating = App.EffectiveLayoutMode == AppLayoutMode.Floating;
      DashboardSlab.Visibility = floating ? Visibility.Visible : Visibility.Collapsed;
      if (floating)
      {
        DashboardToolbar.Background = Brushes.Transparent;
        DashboardToolbar.BorderThickness = new Thickness(0);
        DashboardToolbar.Effect = null;
        DashboardToolbar.SetResourceReference(FrameworkElement.MarginProperty, "DashboardToolbarMargin");
      }
      else
      {
        DashboardToolbar.ClearValue(Border.BackgroundProperty);
        DashboardToolbar.ClearValue(Border.BorderThicknessProperty);
        DashboardToolbar.ClearValue(UIElement.EffectProperty);
        DashboardToolbar.ClearValue(FrameworkElement.MarginProperty);
      }
    }

    private void ApplyDashboardOverlayLayout(bool on)
    {
      DashboardBlurLayer.Source = on ? DashboardMirrorSource : null;
      AnalyticsCtrl.Margin = on ? new Thickness(0) : new Thickness(0, 10, 0, 0);
    }

    private void ComboBoxPresets_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
      if (_isUpdatingDates) return;
      _isUpdatingDates = true;
      try
      {
        if (ComboBoxPresets.SelectedItem is DatePreset selectedPreset)
        {
          if (selectedPreset.Name == "Alle bis heute")
          {
            ButtonNextPeriod.IsEnabled = false;
            ButtonPreviousPeriod.IsEnabled = false;

            DateTime earliest = DatabaseService.GetEarliestEntryDate(TextBoxDataPath.Text) ?? DateTime.Today;
            if (earliest > DateTime.Today) earliest = DateTime.Today;

            DatePickerFrom.SelectedDate = earliest;
            DatePickerTo.SelectedDate = DateTime.Today;
          }
          else
          {
            ButtonNextPeriod.IsEnabled = true;
            ButtonPreviousPeriod.IsEnabled = true;

            DatePickerFrom.SelectedDate = selectedPreset.FromDate;
            DatePickerTo.SelectedDate = selectedPreset.ToDate;
          }

          UpdatePeriodTitleText();
          TriggerAutoRefresh();
        }
      }
      finally
      {
        _isUpdatingDates = false;
      }
    }

    private void UpdatePeriodTitleText()
    {
      if (TextPeriodTitle == null || !DatePickerFrom.SelectedDate.HasValue || !DatePickerTo.SelectedDate.HasValue)
      {
        return;
      }

      TextPeriodTitle.Width = 100;
      DateTime fromDate = DatePickerFrom.SelectedDate.Value.Date;
      DateTime toDate = DatePickerTo.SelectedDate.Value.Date;

      if (_calendarMode)
      {
        // No preset buttons to read the kind from: it is inferred from the dates alone.
        string title = Helpers.PeriodSelection.Title(fromDate, toDate);
        TextPeriodTitle.FontSize = title.Contains('\n') ? 10.5 : 13;
        TextPeriodTitle.Text = title;
        PeriodCal.SetSelection(fromDate, toDate, ensureMonthVisible: !_calendarCommitting);
        return;
      }

      if (RadioPresetTag?.IsChecked == true || fromDate == toDate)
      {
        TextPeriodTitle.FontSize = 13;
        TextPeriodTitle.Text = fromDate.ToString("dd.MM.yyyy (ddd)");
      }
      else if (RadioPresetWoche?.IsChecked == true || (fromDate.DayOfWeek == DayOfWeek.Monday && toDate == fromDate.AddDays(6)))
      {
        TextPeriodTitle.FontSize = 13;
        int kw = ISOWeek.GetWeekOfYear(fromDate);
        TextPeriodTitle.Text = $"{fromDate.Year} KW {kw}";
      }
      else if (RadioPresetMonat?.IsChecked == true || (fromDate.Day == 1 && toDate == fromDate.AddMonths(1).AddDays(-1)))
      {
        TextPeriodTitle.FontSize = 13;
        TextPeriodTitle.Text = fromDate.ToString("MMMM yyyy");
      }
      else if (RadioPresetJahr?.IsChecked == true || (fromDate.Day == 1 && fromDate.Month == 1 && toDate == new DateTime(fromDate.Year, 12, 31)))
      {
        TextPeriodTitle.FontSize = 13;
        TextPeriodTitle.Text = $"Jahr {fromDate.Year}";
      }
      else
      {
        TextPeriodTitle.FontSize = 10.5;
        TextPeriodTitle.Text = $"{fromDate:dd.MM.yyyy}\n{toDate:dd.MM.yyyy}";
      }
    }

    // Shows the loading spinner immediately (rather than only after the usual
    // OverviewLoadingOverlayDelayMs delay used inside ReadDataFromDateRangeAsync) for actions
    // that are unambiguously about to trigger a reload - manual date-range edits, the period
    // stepper arrows, and the reload button - so the spinner covers the whole click-to-result
    // gap instead of popping in only once the background fetch has already been running a
    // while. ReadDataFromDateRangeAsync (and TriggerAutoRefresh's no-database branch) are what
    // reliably hide it again on every exit path.
    private void ShowOverviewLoadingOverlayImmediately()
    {
      if (OverviewLoadingOverlay != null) OverviewLoadingOverlay.Visibility = Visibility.Visible;
    }

    private void DatePicker_SelectedDateChanged(object? sender, SelectionChangedEventArgs e)
    {
      if (_isUpdatingDates) return;
      ShowOverviewLoadingOverlayImmediately();
      UpdatePeriodTitleText();
      TriggerAutoRefresh();
    }

    // Sets the period from code in calendar mode (Heute, the stepper keys): the same steps as every other
    // period change - dates under the guard, title (which also moves the calendar), one refresh.
    private void ApplyCalendarPeriod(DateTime from, DateTime to)
    {
      CalendarHome.ShowLoading(from, to);
      CancelDashboardRefresh();
      ShowOverviewLoadingOverlayImmediately();
      _isUpdatingDates = true;
      try
      {
        DatePickerFrom.SelectedDate = from;
        DatePickerTo.SelectedDate = to;
      }
      finally
      {
        _isUpdatingDates = false;
      }
      UpdatePeriodTitleText();
      TriggerAutoRefresh();
    }

    private void ButtonTodayPeriod_Click(object sender, RoutedEventArgs e)
    {
      if (_calendarMode)
      {
        // Always the day preset: only today is selected (and the calendar returns to the day view).
        ApplyCalendarPeriod(DateTime.Today, DateTime.Today);
        return;
      }

      ShowOverviewLoadingOverlayImmediately();
      _isUpdatingDates = true;
      try
      {
        DateTime today = DateTime.Today;
        if (RadioPresetTag.IsChecked == true)
        {
          DatePickerFrom.SelectedDate = today;
          DatePickerTo.SelectedDate = today;
        }
        else if (RadioPresetWoche.IsChecked == true)
        {
          int delta = DayOfWeek.Monday - today.DayOfWeek;
          if (delta > 0) delta -= 7;
          DateTime monday = today.AddDays(delta);
          DatePickerFrom.SelectedDate = monday;
          DatePickerTo.SelectedDate = monday.AddDays(6);
        }
        else if (RadioPresetJahr.IsChecked == true)
        {
          DatePickerFrom.SelectedDate = new DateTime(today.Year, 1, 1);
          DatePickerTo.SelectedDate = new DateTime(today.Year, 12, 31);
        }
        else
        {
          DatePickerFrom.SelectedDate = new DateTime(today.Year, today.Month, 1);
          DatePickerTo.SelectedDate = new DateTime(today.Year, today.Month, DateTime.DaysInMonth(today.Year, today.Month));
        }
      }
      finally
      {
        _isUpdatingDates = false;
      }
      UpdatePeriodTitleText();
      TriggerAutoRefresh();
    }

    // Strg+Bild hoch/runter in calendar mode (there are no arrow buttons): the previous/next period of the
    // kind the current range is (a day skips days without target hours, a week/month/year steps by one unit,
    // any other range by its own length).
    private void StepCalendarPeriod(int direction)
    {
      if (!DatePickerFrom.SelectedDate.HasValue || !DatePickerTo.SelectedDate.HasValue) return;
      var targetConfig = DatabaseService.GetTargetHoursConfig(TextBoxDataPath.Text);
      var (from, to) = Helpers.PeriodSelection.Step(DatePickerFrom.SelectedDate.Value, DatePickerTo.SelectedDate.Value, direction, targetConfig);
      ApplyCalendarPeriod(from, to);
    }

    private void ButtonPreviousPeriod_Click(object sender, RoutedEventArgs e)
    {
      if (_calendarMode)
      {
        StepCalendarPeriod(-1);
        return;
      }

      if (ComboBoxPresets.SelectedItem is DatePreset selectedPreset && DatePickerFrom.SelectedDate.HasValue)
      {
        ShowOverviewLoadingOverlayImmediately();
        _isUpdatingDates = true;
        try
        {
          var targetConfig = DatabaseService.GetTargetHoursConfig(TextBoxDataPath.Text);
          var (fromDate, toDate) = MainViewModel.ChangePeriod(selectedPreset, DatePickerFrom.SelectedDate.Value, -1, targetConfig);
          DatePickerFrom.SelectedDate = fromDate;
          DatePickerTo.SelectedDate = toDate;
        }
        finally
        {
          _isUpdatingDates = false;
        }
        UpdatePeriodTitleText();
        TriggerAutoRefresh();
      }
    }

    private void ButtonNextPeriod_Click(object sender, RoutedEventArgs e)
    {
      if (_calendarMode)
      {
        StepCalendarPeriod(1);
        return;
      }

      if (ComboBoxPresets.SelectedItem is DatePreset selectedPreset && DatePickerFrom.SelectedDate.HasValue)
      {
        ShowOverviewLoadingOverlayImmediately();
        _isUpdatingDates = true;
        try
        {
          var targetConfig = DatabaseService.GetTargetHoursConfig(TextBoxDataPath.Text);
          var (fromDate, toDate) = MainViewModel.ChangePeriod(selectedPreset, DatePickerFrom.SelectedDate.Value, 1, targetConfig);
          DatePickerFrom.SelectedDate = fromDate;
          DatePickerTo.SelectedDate = toDate;
        }
        finally
        {
          _isUpdatingDates = false;
        }
        UpdatePeriodTitleText();
        TriggerAutoRefresh();
      }
    }

    #region Period calendar ("Kalender" mode)

    // Switches what the Hauptübersicht shows (live, from the settings): the classic dashboard or the calendar view.
    // Both are fed from the same period (DatePickerFrom/To), so the one that comes to the front is refilled.
    private void ApplyPeriodSelectionMode()
    {
      bool calendar = App.PeriodSelectionMode == Helpers.PeriodSelectionMode.Calendar;
      bool changed = calendar != _calendarMode;

      // The switch in the header of each version shows which one is active (the settings combo box can change it too).
      ClassicModeSwitch.Mode = App.PeriodSelectionMode;
      CalendarHome.ViewMode = App.PeriodSelectionMode;

      // The swap and the first fill of the other version take a moment: the spinner is drawn first (only when the
      // Hauptübersicht is what the user is looking at - from the settings there is nothing to cover).
      if (changed && IsLoaded && GridDashboard.Visibility == Visibility.Visible) ShowViewSwitchSpinner();

      _calendarMode = calendar;

      DashboardMainGrid.Visibility = calendar ? Visibility.Collapsed : Visibility.Visible;
      CalendarHome.Visibility = calendar ? Visibility.Visible : Visibility.Collapsed;
      if (!changed) return;

      if (calendar)
      {
        UpdatePeriodTitleText(); // puts the calendar on the period
        _ = LoadPeriodCalendarDataAsync(TextBoxDataPath.Text);
      }
      else
      {
        CalendarHome.CloseDrawer();
        SyncPresetButtonsFromDates();
        // The pill is positioned from the buttons' layout, which they only have once they are visible again.
        Dispatcher.BeginInvoke(new Action(() => UpdatePresetSlidingIndicator(animate: false)), DispatcherPriority.Loaded);
      }

      TriggerAutoRefresh();
    }

    // A click on the switch in the header of either version: the same settings change as the combo box in the
    // settings (App.SetPeriodSelectionMode saves it and raises PeriodSelectionModeChanged -> ApplyPeriodSelectionMode,
    // which shows the spinner and swaps the views).
    private void ViewModeSwitch_ModeRequested(object? sender, Helpers.PeriodSelectionMode mode)
    {
      App.SetPeriodSelectionMode(mode);
    }

    private DispatcherTimer? _viewSwitchSpinnerTimer;

    // The spinner over the Hauptübersicht while it swaps its two versions. It is hidden when the refresh that follows the swap
    // has filled the new version (ReadDataFromDateRangeAsync, every way out of it); the timer is only the safety net for a
    // refresh that never runs (e.g. the period is invalid).
    private void ShowViewSwitchSpinner()
    {
      ViewSwitchOverlay.Visibility = Visibility.Visible;
      // Draw it now: the swap that follows blocks the UI thread for a moment.
      Dispatcher.Invoke(DispatcherPriority.Render, new Action(() => { }));

      _viewSwitchSpinnerTimer?.Stop();
      _viewSwitchSpinnerTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
      _viewSwitchSpinnerTimer.Tick += (s, e) => HideViewSwitchSpinner();
      _viewSwitchSpinnerTimer.Start();
    }

    private void HideViewSwitchSpinner()
    {
      _viewSwitchSpinnerTimer?.Stop();
      _viewSwitchSpinnerTimer = null;
      if (ViewSwitchOverlay != null) ViewSwitchOverlay.Visibility = Visibility.Collapsed;
    }

    // Back to the buttons: show the preset that matches the range chosen meanwhile (a day, week, month or year);
    // any other range leaves no button checked (and the stepper keeps its last preset), like typed-in dates did.
    private void SyncPresetButtonsFromDates()
    {
      if (!DatePickerFrom.SelectedDate.HasValue || !DatePickerTo.SelectedDate.HasValue) return;

      var kind = Helpers.PeriodSelection.Infer(DatePickerFrom.SelectedDate.Value, DatePickerTo.SelectedDate.Value);
      RadioButton? radio = kind switch
      {
        Helpers.PeriodKind.Day => RadioPresetTag,
        Helpers.PeriodKind.Week => RadioPresetWoche,
        Helpers.PeriodKind.Month => RadioPresetMonat,
        Helpers.PeriodKind.Year => RadioPresetJahr,
        _ => null
      };

      if (radio != null)
      {
        radio.IsChecked = true;
        var preset = DatePreset.Presets.FirstOrDefault(p => p.Name == (string)radio.Tag);
        if (preset != null)
        {
          // The selection handler would reset the dates to the preset's own period; the dates stay.
          _isUpdatingDates = true;
          try
          {
            ComboBoxPresets.SelectedItem = preset;
          }
          finally
          {
            _isUpdatingDates = false;
          }
        }
      }
      else
      {
        RadioPresetTag.IsChecked = false;
        RadioPresetWoche.IsChecked = false;
        RadioPresetMonat.IsChecked = false;
        RadioPresetJahr.IsChecked = false;
        RadioPresetAlle.IsChecked = false;
      }

      UpdatePeriodTitleText();
    }

    private void PeriodCal_TodayRequested(object? sender, EventArgs e) => ButtonTodayPeriod_Click(this, new RoutedEventArgs());

    // The heatmap of the month the calendar shows: the same cached read the Abwesenheiten calendar uses, on a
    // background thread; the newest request wins.
    private async Task LoadPeriodCalendarDataAsync(string path)
    {
      if (!_calendarMode || string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;

      DateTime month = PeriodCal.DisplayMonth;
      int version = ++_periodCalendarLoadVersion;
      try
      {
        var (details, holidays) = await Task.Run(() =>
        {
          var days = DatabaseService.LoadMonthDayDetails(path, month);
          var names = DatabaseService.GetTargetHoursConfig(path).GetHolidayNames(month.AddDays(-10), month.AddMonths(1).AddDays(14));
          return (days, names);
        });

        // Superseded, or the month changed while reading (that change started its own load).
        if (version != _periodCalendarLoadVersion || !_calendarMode || PeriodCal.DisplayMonth != month) return;
        PeriodCal.SetData(details, holidays);
      }
      catch (Exception ex)
      {
        Log.Warning($"Kalenderdaten für den Zeitraum-Kalender nicht lesbar: {ex.Message}");
      }
    }

    private void PeriodCal_DisplayMonthChanged(object? sender, EventArgs e)
    {
      _ = LoadPeriodCalendarDataAsync(TextBoxDataPath.Text);
    }

    // A final selection from the calendar (mouse released, KW, month or quick button): the dashboard shows it.
    private void PeriodCal_PeriodSelected(object? sender, PeriodRangeEventArgs e)
    {
      CommitCalendarPeriod(e.From, e.To);
    }

    private void CommitCalendarPeriod(DateTime from, DateTime to)
    {
      CalendarHome.OpenDrawerForPick();
      if (DatePickerFrom.SelectedDate?.Date == from && DatePickerTo.SelectedDate?.Date == to) return;

      _calendarCommitting = true;
      try
      {
        ApplyCalendarPeriod(from, to);
      }
      finally
      {
        _calendarCommitting = false;
      }
    }

    // "Alle": from the earliest entry of the database up to today, like the "Alle" preset.
    private async void PeriodCal_AllRequested(object? sender, EventArgs e)
    {
      string path = TextBoxDataPath.Text;
      DateTime today = DateTime.Today;
      DateTime earliest = today;
      try
      {
        earliest = await Task.Run(() => DatabaseService.GetEarliestEntryDate(path)) ?? today;
      }
      catch (Exception ex)
      {
        Log.Warning($"Frühester Eintrag nicht lesbar: {ex.Message}");
      }

      if (earliest > today) earliest = today;
      CommitCalendarPeriod(earliest, today);
    }

    private void PeriodCal_DayOpenRequested(object? sender, DateTime date)
    {
      OpenOrSelectEditorTab(date);
    }

    #endregion

    private void ButtonRefresh_Click(object sender, RoutedEventArgs e)
    {
      ShowOverviewLoadingOverlayImmediately();
      TriggerAutoRefresh();
    }

    private void ButtonSelectPath_Click(object sender, RoutedEventArgs e)
    {
      SelectSettingsView();
      SettingsCtrl?.ShowDatabaseTab();
    }

    /// <summary>Opens Einstellungen &gt; Info &amp; Diagnose (the update toast leads here).</summary>
    public void ShowUpdateInfo()
    {
      if (WindowState == WindowState.Minimized)
      {
        WindowState = WindowState.Normal;
      }
      Activate();
      SelectSettingsView();
      SettingsCtrl?.ShowInfoTab();
    }

    private void SettingsCtrl_DatabasePathChanged(object? sender, string newPath)
    {
      TextBoxDataPath.Text = newPath;
      TriggerAutoRefresh();
      // The edge tracker reads the new database at once (its own ticks do not check the path every second).
      _edgeTracker?.Invalidate();
    }

    private void SettingsCtrl_BreakWarningsSettingChanged(object? sender, bool isEnabled)
    {
      TriggerAutoRefresh();
    }

    private void SettingsCtrl_HeatMapConfigChanged(object? sender, EventArgs e)
    {
      // Nothing to reload: the heatmap colors are used only by the Abwesenheiten calendar (hidden
      // while Settings is shown; it is re-initialized on every switch to it) and by the DatePicker
      // calendars (re-colored each time one opens). The dashboard does not use them, so the full
      // dashboard recalculation and the Absence reload that used to run here were wasted.
    }

    // Only the Visuell card's split changes: no database read, it re-splits the projects it already has
    // (and waits until the page is shown again - Settings is on screen while this fires).
    private void SettingsCtrl_DistributionLimitChanged(object? sender, EventArgs e) => AnalyticsCtrl.ApplyDistributionLimit();

    private void TextBoxDataPath_TextChanged(object sender, TextChangedEventArgs e)
    {
      if (OverviewsCtrl != null)
      {
        OverviewsCtrl.DirectoryPath = TextBoxDataPath.Text;
      }
      UpdateDbChipVisuals(TextBoxDataPath.Text);
    }

    private void ButtonCreateOverview_Click(object sender, RoutedEventArgs e)
    {
      TriggerAutoRefresh();
    }

    private void ButtonOpenEditorForSelectedDate_Click(object sender, RoutedEventArgs e)
    {
      DateTime dateToOpen = DatePickerFrom.SelectedDate ?? DateTime.Today;
      OpenOrSelectEditorTab(dateToOpen);
    }

    private void TriggerAutoRefresh()
    {
      if (_suppressAutoRefresh) return;

      string path = TextBoxDataPath.Text;
      bool hasValidDb = !string.IsNullOrWhiteSpace(path) && File.Exists(path);

      // The calendar view has nothing to show without a database.
      CalendarHome.HasDatabase = hasValidDb;

      if (BannerNoDatabase != null)
      {
        BannerNoDatabase.Visibility = hasValidDb ? Visibility.Collapsed : Visibility.Visible;
      }

      if (!hasValidDb)
      {
        if (BannerNoEntries != null) BannerNoEntries.Visibility = Visibility.Collapsed;
        SetDashboardContentShown(false);
        _refreshCts?.Cancel();
        if (OverviewLoadingOverlay != null) OverviewLoadingOverlay.Visibility = Visibility.Collapsed;
        HideViewSwitchSpinner();
        UpdateDbChipVisuals(path);
        return;
      }

      _ = ReadDataFromDateRangeAsync(path);
      UpdateDbChipVisuals(path);

      // Settings.Save() rewrites user.config on disk, so only when the path really changed -
      // not on every timeframe click.
      if (!string.Equals(Properties.Settings.Default.FolderPath, path, StringComparison.Ordinal))
      {
        Properties.Settings.Default.FolderPath = path;
        Properties.Settings.Default.Save();
      }
    }

    private void UpdateDbChipVisuals(string path)
    {
      if (TextDbName != null)
      {
        string filename = Path.GetFileName(path);
        TextDbName.Text = string.IsNullOrEmpty(filename) ? "Keine Datenbank" : filename;
      }
      if (ButtonDbChip != null)
      {
        ButtonDbChip.ToolTip = string.IsNullOrEmpty(path) ? "Keine Datenbank ausgewählt (Klick -> Einstellungen)" : $"Datenbank: {path} (Klick -> Einstellungen)";
      }
    }

    // Recalculating the period summary hits the SQLite database and can take a noticeable
    // moment on larger databases/timeframes. Everything that touches the database runs on a
    // background thread so switching timeframe presets never blocks the UI; a spinner overlay
    // only appears if that background work is still running after OverviewLoadingOverlayDelayMs,
    // so quick refreshes stay instant and silent. A newer call always cancels an older one still
    // in flight, so results can never arrive out of order.
    private async Task ReadDataFromDateRangeAsync(string path)
    {
      if (!DatePickerFrom.SelectedDate.HasValue || !DatePickerTo.SelectedDate.HasValue)
      {
        // Nothing will run to hide it otherwise - guards against the overlay some caller
        // (e.g. RadioPreset_Click, showing it immediately for the slide) already made visible.
        if (OverviewLoadingOverlay != null) OverviewLoadingOverlay.Visibility = Visibility.Collapsed;
        HideViewSwitchSpinner();
        return;
      }

      DateTime fromDate = DatePickerFrom.SelectedDate.Value.Date;
      DateTime toDate = DatePickerTo.SelectedDate.Value.Date;

      // Every dashboard load passes here, so the calendar's heatmap follows saves too (a cached read).
      if (_calendarMode) _ = LoadPeriodCalendarDataAsync(path);

      if (fromDate > toDate)
      {
        CustomMessageBox.Show("Das Startdatum muss vor dem Enddatum liegen.", "Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
        if (OverviewLoadingOverlay != null) OverviewLoadingOverlay.Visibility = Visibility.Collapsed;
        HideViewSwitchSpinner();
        return;
      }

      _refreshCts?.Cancel();
      var cts = new CancellationTokenSource();
      _refreshCts = cts;

      var overlayTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(OverviewLoadingOverlayDelayMs) };
      overlayTimer.Tick += (s, e) =>
      {
        overlayTimer.Stop();
        if (_refreshCts == cts && OverviewLoadingOverlay != null)
        {
          OverviewLoadingOverlay.Visibility = Visibility.Visible;
        }
      };
      overlayTimer.Start();

      try
      {
        Log.Information($"Lese Arbeitszeit-Daten aus '{path}' für den Zeitraum {fromDate:dd.MM.yyyy} bis {toDate:dd.MM.yyyy}.");

        Stopwatch stopwatch = new Stopwatch();
        stopwatch.Start();

        // The token also reaches the row loop of the read, so a refresh superseded by a newer one
        // (quick clicks on the period arrows in Jahr/Alle) stops instead of finishing for nothing.
        var token = cts.Token;
        bool forCalendar = _calendarMode;
        var (summary, targetConfig, trendStartBalance, dayEntries) = await Task.Run(() =>
        {
          DatabaseService.InitializeDatabase(path);
          FileService.MigrateToSqlite(path);
          var periodSummary = DatabaseService.CalculatePeriodSummary(path, fromDate, toDate, token);
          var config = DatabaseService.GetTargetHoursConfig(path);

          // Experimental overtime trend card: the balance before the period (only needed, and only read,
          // for a period of two days or more). Cancellable like the rest of the refresh.
          TimeSpan? startBalance = fromDate < toDate ? DatabaseService.GetOvertimeBalanceBefore(path, fromDate, token) : null;

          // The calendar view lists the entries of a single day too.
          IReadOnlyList<TimeEntryItem>? entries = forCalendar && fromDate == toDate ? DatabaseService.GetEntriesForDate(path, fromDate) : null;
          return (periodSummary, config, startBalance, entries);
        }, cts.Token);

        if (!ShouldContinueDashboardFill(cts)) return;

        stopwatch.Stop();
        Log.Information($"Übersicht erzeugt ({stopwatch.ElapsedMilliseconds} ms). {summary.DailySummaries.Count} Arbeitstage verarbeitet. Gesamtdauer: {MainViewModel.FormatTimeSpan(summary.TotalActualDuration)} h.");

        // Hauptübersicht in "Kalender" mode: the calendar view shows the result (its drawer), not the classic dashboard.
        if (_calendarMode)
        {
          CalendarHome.ShowSummary(summary, targetConfig, fromDate, toDate, trendStartBalance, dayEntries, path);
          return;
        }

        bool hasEntries = summary.DailySummaries.Count > 0;
        if (BannerNoEntries != null)
        {
          BannerNoEntries.Visibility = hasEntries ? Visibility.Collapsed : Visibility.Visible;
          // Hide the content under the placeholder so nothing shows through it (Glass translucency).
          SetDashboardContentShown(hasEntries);
          if (!hasEntries && TextNoEntriesSubtitle != null)
          {
            // A single day that is a public holiday of the configured region: say so instead of
            // reporting missing entries (there is nothing to book there).
            string? holidayName = fromDate == toDate ? targetConfig.GetHolidayName(fromDate) : null;
            if (TextNoEntriesTitle != null)
            {
              TextNoEntriesTitle.Text = holidayName != null ? $"Feiertag – {holidayName}" : "Keine Arbeitszeiten im ausgewählten Zeitraum";
            }
            TextNoEntriesSubtitle.Text = holidayName != null
              ? $"Der {fromDate:dd.MM.yyyy} ist ein gesetzlicher Feiertag (Sollzeit 0 Std.). Es wurden keine Arbeitszeiteinträge erfasst."
              : $"Für den Zeitraum '{TextPeriodTitle.Text.Replace("\n", " – ")}' wurden keine Arbeitszeiteinträge in der Datenbank gefunden.";
          }
        }

        UpdateSummaryLabels(summary);

        // The page is filled in steps, each laid out and drawn in its own frame: between them the
        // dispatcher handles input and renders (the spinner turns), so a click on another preset or
        // sidebar entry is taken at once and stops the rest of this fill instead of waiting for it.
        await Dispatcher.Yield(DispatcherPriority.Background);
        if (!ShouldContinueDashboardFill(cts)) return;

        OverviewsCtrl.IsDailySummaryVisible = (fromDate.Date != toDate.Date) && (summary.DailySummaries.Count > 1);
        OverviewsCtrl.BindDailySummaries(summary.DailySummaries);
        OverviewsCtrl.BindProjectSummaries(summary.ProjectSummaries);

        await Dispatcher.Yield(DispatcherPriority.Background);
        if (!ShouldContinueDashboardFill(cts)) return;

        AnalyticsCtrl.RenderData(summary.ProjectSummaries, summary.DailySummaries, targetConfig, fromDate, toDate, summary.DayBalances, trendStartBalance);
      }
      catch (OperationCanceledException)
      {
        // Superseded by a newer refresh request - its own call will update the UI instead.
      }
      finally
      {
        overlayTimer.Stop();
        // Not when this refresh was cancelled: a preset click cancels it at once (CancelDashboardRefresh)
        // and keeps the spinner up for the refresh that follows after the pill slide.
        if (_refreshCts == cts && !cts.IsCancellationRequested && OverviewLoadingOverlay != null)
        {
          OverviewLoadingOverlay.Visibility = Visibility.Collapsed;
        }

        // The spinner of a version switch goes with the refresh that followed it (not a cancelled one: its successor hides it).
        if (_refreshCts == cts && !cts.IsCancellationRequested) HideViewSwitchSpinner();
      }
    }

    // Between the steps of a dashboard fill: stop when a newer refresh (or a preset click) cancelled this
    // one, or when the user left the dashboard meanwhile - then the rest is not drawn behind the view they
    // went to, and the dashboard is reloaded when it is shown again (SelectDashboardView).
    private bool ShouldContinueDashboardFill(CancellationTokenSource cts)
    {
      if (cts.IsCancellationRequested) return false;
      if (GridDashboard.Visibility != Visibility.Visible)
      {
        _dashboardStale = true;
        return false;
      }
      return true;
    }

    // A click on another preset: the running refresh is stale already, so its remaining steps are dropped
    // now rather than when the new refresh starts (after the 220 ms pill slide). The spinner stays up.
    private void CancelDashboardRefresh() => _refreshCts?.Cancel();

    private void UpdateSummaryLabels(PeriodSummary summary)
    {
      _hasWorkedSummaryData = summary.WorkedDays > 0;
      if (_hasWorkedSummaryData || _isStatCardsEditMode)
      {
        SummaryCardsPanel.Visibility = Visibility.Visible;

        CardTotal.Value = $"{MainViewModel.FormatTimeSpan(summary.TotalActualDuration)} h";
        CardTotal.Subtitle = $"an {summary.WorkedDays} Tagen";

        CardAverage.Value = $"{MainViewModel.FormatTimeSpan(summary.AverageWorkdayDuration)} h";
        CardAverage.Subtitle = $"pro Arbeitstag";

        string totalBalanceFormatted = MainViewModel.FormatTimeSpan(summary.TotalOvertimeBalance);
        string sign = summary.TotalOvertimeBalance > TimeSpan.Zero ? "+" : "";
        CardOvertime.Value = $"{sign}{totalBalanceFormatted} h";

        bool isOvertimeWarningEnabled = Properties.Settings.Default.EnableOvertimeWarning;
        double warningThreshold = Properties.Settings.Default.OvertimeWarningHours;
        bool isWarningExceeded = isOvertimeWarningEnabled && summary.TotalOvertimeBalance.TotalHours >= warningThreshold;

        if (isWarningExceeded)
        {
          CardOvertime.Subtitle = $"Soll: {MainViewModel.FormatTimeSpan(summary.TotalTargetDuration)} h (>{warningThreshold:0}h Saldo)";
          CardOvertime.SubtitleIcon = Helpers.IconKind.Warning;
          CardOvertime.ToolTip = $"Warnung: Ihr Überstundensaldo ({sign}{totalBalanceFormatted} h) überschreitet die Warnschwelle von {warningThreshold:0} Stunden.";
        }
        else
        {
          CardOvertime.Subtitle = $"Soll: {MainViewModel.FormatTimeSpan(summary.TotalTargetDuration)} h";
          CardOvertime.SubtitleIcon = null;
          CardOvertime.ToolTip = null;
        }

        CardOvertime.AccentBrush = summary.TotalOvertimeBalance >= TimeSpan.Zero
            ? (Brush)FindResource("SummaryPositiveBrush")
            : (Brush)FindResource("SummaryNegativeBrush");

        CardBreaks.Value = $"{MainViewModel.FormatTimeSpan(summary.TotalBreaks)} h";
        CardBreaks.Subtitle = $"∅ {MainViewModel.FormatTimeSpan(summary.AverageBreaks)} h / Tag";

        CardWorkWindow.Value = summary.AverageStartTime.HasValue && summary.AverageEndTime.HasValue
            ? $"{TimeSpan.FromTicks(summary.AverageStartTime.Value.Ticks):hh\\:mm} – {TimeSpan.FromTicks(summary.AverageEndTime.Value.Ticks):hh\\:mm}"
            : "08:00 – 17:00";
        CardWorkWindow.Subtitle = "∅ Start – Ende";
      }
      else
      {
        SummaryCardsPanel.Visibility = Visibility.Collapsed;
      }
    }

    // Set once every dirty editor tab was answered with "Ja"/"Nein", so a second close request
    // (the Shutdown() that follows a confirmed Windows logoff) does not prompt again.
    private bool _editorTabsCloseConfirmed;

    public bool HasDirtyEditorTabs => EditorTabs.Any(t => t.Control.IsDirty);

    /// <summary>
    /// Asks, tab by tab, whether unsaved editor changes should be saved before the app closes.
    /// Each dirty tab is brought to the front first so the user sees which day the question is
    /// about. Returns false when the user cancelled (or a save failed): the app must stay open.
    /// </summary>
    public bool ConfirmCloseEditorTabs()
    {
      if (_editorTabsCloseConfirmed) return true;

      foreach (var tab in EditorTabs.Where(t => t.Control.IsDirty).ToList())
      {
        SelectTab(tab);
        if (!tab.Control.PromptToSaveIfDirty())
        {
          return false;
        }
      }

      _editorTabsCloseConfirmed = true;
      return true;
    }

    /// <summary>Brings the window to the front so a prompt raised during Windows logoff is seen.</summary>
    public void ActivateForPrompt()
    {
      if (WindowState == WindowState.Minimized)
      {
        WindowState = WindowState.Normal;
      }
      Activate();
    }

    private void Window_Closing(object sender, CancelEventArgs e)
    {
      if (!ConfirmCloseEditorTabs())
      {
        e.Cancel = true;
        return;
      }

      ToastService.OnShowToast -= ToastService_OnShowToast;
      // Otherwise the tracker would be the last open window and keep the app running.
      CloseEdgeTracker();
      foreach (var tab in EditorTabs)
      {
        tab.Control.Detach();
      }
      Log.Information("Anwendung beendet.");
    }
  }
}
