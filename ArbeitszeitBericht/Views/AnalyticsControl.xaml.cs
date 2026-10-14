using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;
using ArbeitszeitBericht.ViewModels;

namespace ArbeitszeitBericht.Views
{
  public class ProjectLegendItem
  {
    public string ProjectName { get; set; } = string.Empty;
    public string FormattedDuration { get; set; } = string.Empty;
    public string PercentageText { get; set; } = string.Empty;
    public SolidColorBrush ColorBrush { get; set; } = Brushes.Gray;
    public GridLength PercentageGridLength { get; set; }
    public GridLength RemainingGridLength { get; set; }
  }

  public class DailyChartLegendItem : System.ComponentModel.INotifyPropertyChanged
  {
    public string Label { get; set; } = string.Empty;
    public Brush ColorBrush { get; set; } = Brushes.Gray;
    public bool IsDashedLine { get; set; } = false;

    // The Soll-Zeit entry switches the target line on and off; IsActive dims it while off.
    public bool IsToggle { get; set; } = false;

    private bool _isActive = true;
    public bool IsActive
    {
      get => _isActive;
      set
      {
        if (_isActive == value) return;
        _isActive = value;
        PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(IsActive)));
      }
    }

    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
  }

  public partial class AnalyticsControl : UserControl
  {
    private static readonly List<string> ColorPaletteHex = new()
    {
      "#4F46E5", "#10B981", "#F59E0B", "#EF4444", "#8B5CF6",
      "#EC4899", "#06B6D4", "#14B8A6", "#F97316", "#3B82F6"
    };

    // Tracks AnalyticsContent's own scroll offset (see AnalyticsContent_ScrollChanged) so
    // AnalyticsContent_IsVisibleChanged can tell "the user had scrolled to the very top" apart
    // from "the user had scrolled partway down" once this tab is reselected - only the former
    // gets re-snapped to exactly 0, the latter is left exactly where the user left it.
    private double _lastKnownVerticalOffset;

    // Space the dashboard's floating top block takes over this page (0 when docked): the page's own
    // scroller then reaches up under the block and its content starts below it (see MainWindow).
    public static readonly DependencyProperty TopInsetProperty =
      DependencyProperty.Register(nameof(TopInset), typeof(double), typeof(AnalyticsControl),
        new PropertyMetadata(0.0, (d, e) => ((AnalyticsControl)d).ApplyTopInset((double)e.NewValue)));

    // The content starts below the floating block, and so does the scroll bar: it must not slide behind the block.
    private void ApplyTopInset(double inset)
    {
      AnalyticsStack.Margin = new Thickness(2, 2 + inset, 2, 10);
      ResizePlaceholder.Margin = new Thickness(0, inset, 0, 0);
      AnalyticsContent.ApplyTemplate();
      if (AnalyticsContent.Template.FindName("PART_VerticalScrollBar", AnalyticsContent) is ScrollBar bar)
      {
        bar.Margin = new Thickness(0, inset, 0, 0);
      }
    }

    public double TopInset
    {
      get => (double)GetValue(TopInsetProperty);
      set => SetValue(TopInsetProperty, value);
    }

    public AnalyticsControl()
    {
      InitializeComponent();
      AnalyticsContent.ScrollChanged += AnalyticsContent_ScrollChanged;
      AnalyticsContent.IsVisibleChanged += AnalyticsContent_IsVisibleChanged;
      IsVisibleChanged += AnalyticsControl_IsVisibleChanged;
    }

    // RenderData while this control is not on screen (the Listen page is selected, or another
    // view is shown) only remembers the data: building the bars, legend and daily chart then would
    // be wasted - and the chart would be drawn at a fallback width of 500 px and drawn again as
    // soon as it is shown. The latest pending data is drawn when the control becomes visible.
    private Action? _pendingRender;

    private void AnalyticsControl_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
      if (e.NewValue is not true || _pendingRender == null) return;

      // Not inside the handler itself: IsVisibleChanged can be raised during WPF's walk over the
      // tree. Normal priority still runs before the next layout/render pass, so the stale chart is
      // never drawn.
      Dispatcher.BeginInvoke(new Action(() =>
      {
        if (!IsVisible || _pendingRender == null) return;
        var render = _pendingRender;
        _pendingRender = null;
        render();
      }), System.Windows.Threading.DispatcherPriority.Normal);
    }

    private void AnalyticsContent_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
      _lastKnownVerticalOffset = e.VerticalOffset;
    }

    // The "Visuell" TabItem's content is never torn down when the "Listen" tab is selected
    // instead (standard WPF TabControl behavior - only Visibility flips), so nothing here
    // needs to run on every tab switch on its own; this only reacts when AnalyticsContent
    // itself becomes visible again. While hidden, WPF stops running layout passes on it, so
    // its ScrollViewer can come back slightly offset from where it was (a known WPF quirk:
    // ExtentHeight/ScrollableHeight are stale until the next layout pass, and the very next
    // measure/arrange after becoming visible can settle a few pixels below 0 instead of
    // exactly at it - reported as landing about 40px down). Re-forcing exactly 0 only when
    // the user had scrolled to the top (not merely near it - this only corrects that WPF
    // rounding-ish drift, it must never override a deliberate small scroll) fixes that
    // specific case without disturbing any other scroll position. Runs at Background
    // DispatcherPriority so it executes after WPF's own layout pass for becoming visible
    // has already run, rather than fighting it.
    private void AnalyticsContent_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
      if (e.NewValue is not true) return;
      if (_lastKnownVerticalOffset > 0.5) return;

      Dispatcher.BeginInvoke(new Action(() =>
      {
        if (AnalyticsContent.VerticalOffset > 0.5)
        {
          AnalyticsContent.ScrollToVerticalOffset(0);
        }
      }), System.Windows.Threading.DispatcherPriority.Background);
    }

    // dayBalances / overtimeStartBalance feed the experimental overtime trend card (the balance before the
    // period and every day's delta in it); null = no trend (a period of one day).
    public void RenderData(IEnumerable<SummaryObject> projectSummaries, IEnumerable<SummaryObject> dailySummaries, TargetHoursConfig targetConfig, DateTime fromDate, DateTime toDate,
                           IReadOnlyList<DayBalance>? dayBalances = null, TimeSpan? overtimeStartBalance = null)
    {
      if (!IsVisible)
      {
        _pendingRender = () => RenderDataNow(projectSummaries, dailySummaries, targetConfig, fromDate, toDate, dayBalances, overtimeStartBalance);
        return;
      }

      _pendingRender = null;
      RenderDataNow(projectSummaries, dailySummaries, targetConfig, fromDate, toDate, dayBalances, overtimeStartBalance);
    }

    private void RenderDataNow(IEnumerable<SummaryObject> projectSummaries, IEnumerable<SummaryObject> dailySummaries, TargetHoursConfig targetConfig, DateTime fromDate, DateTime toDate,
                               IReadOnlyList<DayBalance>? dayBalances, TimeSpan? overtimeStartBalance)
    {
      var validProjects = projectSummaries
          .Where(p => !string.IsNullOrWhiteSpace(p.Name) && p.Name != "Gesamt" && p.Duration > TimeSpan.Zero && !DatabaseService.IsAbsenceProject(p.Name))
          .OrderByDescending(p => p.Duration)
          .ToList();

      if (!validProjects.Any())
      {
        AnalyticsPlaceholder.Visibility = Visibility.Visible;
        AnalyticsContent.Visibility = Visibility.Collapsed;
        return;
      }

      AnalyticsPlaceholder.Visibility = Visibility.Collapsed;
      AnalyticsContent.Visibility = Visibility.Visible;

      // 1. Render Project Distribution Stacked Bar & Legend
      double totalTicks = validProjects.Sum(p => p.Duration.Ticks);
      double maxTicks = validProjects.Count > 0 ? validProjects.Max(p => p.Duration.Ticks) : 0;
      GridDistributionBar.ColumnDefinitions.Clear();
      GridDistributionBar.Children.Clear();
      GridDistributionGlow.ColumnDefinitions.Clear();
      GridDistributionGlow.Children.Clear();

      var legendItems = new List<ProjectLegendItem>();

      for (int i = 0; i < validProjects.Count; i++)
      {
        var proj = validProjects[i];
        double pct = totalTicks > 0 ? (double)proj.Duration.Ticks / totalTicks : 0;
        double relativeToMax = maxTicks > 0 ? (double)proj.Duration.Ticks / maxTicks : 0;
        double remaining = Math.Max(0.0001, 1.0 - relativeToMax);
        string hexColor = ColorPaletteHex[i % ColorPaletteHex.Count];
        var colorBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hexColor));
        colorBrush.Freeze();

        GridDistributionBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(pct, GridUnitType.Star) });
        GridDistributionGlow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(pct, GridUnitType.Star) });

        // Liquid Glass: the light this segment gives off (invisible in Solid, see BarGlow* tokens).
        var segmentGlow = new Border { Background = colorBrush, Margin = new Thickness(0, 5, 0, -5) };
        segmentGlow.SetResourceReference(UIElement.OpacityProperty, "BarGlowOpacity");
        segmentGlow.SetResourceReference(UIElement.EffectProperty, "BarGlowEffect");
        Grid.SetColumn(segmentGlow, i);
        GridDistributionGlow.Children.Add(segmentGlow);

        string currentProjName = proj.Name;
        string projDurationStr = MainViewModel.FormatTimeSpan(proj.Duration);
        string badgeText = $"{proj.Name} ({projDurationStr} h - {pct * 100:F1}%)";

        var rect = new Rectangle
        {
          Fill = colorBrush,
          Cursor = System.Windows.Input.Cursors.Hand
        };
        // Liquid Glass: a segment is clearer in the middle than at its edges (no mask in Solid).
        rect.SetResourceReference(UIElement.OpacityMaskProperty, "BarBodyMaskVerticalBrush");

        // Hover animation for bar segment: display Popup tooltip precisely centered over active segment
        rect.MouseEnter += (s, e) =>
        {
          TxtBarHoverBadge.Text = badgeText;
          RectBarHoverColor.Fill = colorBrush;
          PopupBarHover.PlacementTarget = rect;
          PopupBarHover.CustomPopupPlacementCallback = (popupSize, targetSize, offset) =>
          {
            // Center the popup horizontally above the segment accounting for Grid Margin="5" drop shadow padding
            double x = ((targetSize.Width - popupSize.Width) / 2.0) - 5;
            double y = -popupSize.Height - 7;
            return new CustomPopupPlacement[] { new CustomPopupPlacement(new Point(x, y), PopupPrimaryAxis.Horizontal) };
          };
          PopupBarHover.IsOpen = true;
        };
        rect.MouseLeave += (s, e) =>
        {
          PopupBarHover.IsOpen = false;
        };

        var barContextMenu = new ContextMenu();
        var barMenuItem = new MenuItem { Header = "✏️ Im Projekt-Editor öffnen" };
        barMenuItem.Click += (s, e) => (Window.GetWindow(this) as MainWindow)?.OpenProjectEditorAndSelect(currentProjName);
        barContextMenu.Items.Add(barMenuItem);
        rect.ContextMenu = barContextMenu;
        rect.MouseLeftButtonDown += (s, e) =>
        {
          if (e.ClickCount == 2)
          {
            (Window.GetWindow(this) as MainWindow)?.OpenProjectEditorAndSelect(currentProjName);
          }
        };
        Grid.SetColumn(rect, i);
        GridDistributionBar.Children.Add(rect);

        // Liquid Glass: a lit hairline between two segments (transparent in Solid).
        if (i < validProjects.Count - 1)
        {
          var divider = new Rectangle { Width = 1, HorizontalAlignment = HorizontalAlignment.Right, IsHitTestVisible = false };
          divider.SetResourceReference(Shape.FillProperty, "BarSeparatorBrush");
          Grid.SetColumn(divider, i);
          GridDistributionBar.Children.Add(divider);
        }

        // Legend Item
        legendItems.Add(new ProjectLegendItem
        {
          ProjectName = proj.Name,
          FormattedDuration = $"{MainViewModel.FormatTimeSpan(proj.Duration)} h",
          PercentageText = $"{pct * 100:F1}%",
          ColorBrush = colorBrush,
          PercentageGridLength = new GridLength(Math.Max(0.0001, relativeToMax), GridUnitType.Star),
          RemainingGridLength = new GridLength(remaining, GridUnitType.Star)
        });
      }

      // Liquid Glass: one gloss layer over the whole bar, so it reads as a single glass tube
      // (transparent in Solid).
      var barGloss = new Rectangle { IsHitTestVisible = false };
      barGloss.SetResourceReference(Shape.FillProperty, "BarGlossVerticalBrush");
      Grid.SetColumn(barGloss, 0);
      Grid.SetColumnSpan(barGloss, validProjects.Count);
      GridDistributionBar.Children.Add(barGloss);

      ItemsProjectLegend.ItemsSource = legendItems;

      // 2. Render Daily Histogram vs Target Line Chart (only for multi-day periods with target > 0)
      var validDays = new List<DateTime>();
      for (DateTime dt = fromDate.Date; dt <= toDate.Date; dt = dt.AddDays(1))
      {
        if (targetConfig.GetTargetHoursForDate(dt) > 0)
        {
          validDays.Add(dt);
        }
      }

      if (validDays.Count <= 1)
      {
        GroupDailyChart.Visibility = Visibility.Collapsed;
      }
      else
      {
        GroupDailyChart.Visibility = Visibility.Visible;
        RenderDailyChart(dailySummaries, targetConfig, validDays);
      }

      // 3. Experimental overtime trend (account balance per day)
      if (dayBalances != null && overtimeStartBalance.HasValue && fromDate.Date < toDate.Date)
      {
        OvertimeChart.SetData(dayBalances, overtimeStartBalance.Value, fromDate, toDate);
      }
      else
      {
        OvertimeChart.Clear();
      }
    }

    private void RenderDailyChart(IEnumerable<SummaryObject> dailySummaries, TargetHoursConfig targetConfig, List<DateTime> validDays)
    {
      GridDailyChartContainer.Children.Clear();
      GridDailyChartContainer.RowDefinitions.Clear();
      GridDailyChartContainer.ColumnDefinitions.Clear();

      if (!validDays.Any()) return;

      // Create map of date -> daily SummaryObject
      var dailyMap = new Dictionary<DateTime, SummaryObject>();
      foreach (var item in dailySummaries)
      {
        if (!string.IsNullOrEmpty(item.FilePath) &&
            DateTime.TryParseExact(item.FilePath, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime d))
        {
          dailyMap[d] = item;
        }
      }

      // Build dynamic legend items based ONLY on present categories in validDays
      BuildDailyChartLegend(validDays, dailyMap);

      double maxHours = 10.0;
      foreach (DateTime dt in validDays)
      {
        if (dailyMap.TryGetValue(dt, out SummaryObject? item) && item.Duration.TotalHours > maxHours)
        {
          maxHours = Math.Ceiling(item.Duration.TotalHours + 1.0);
        }
        double target = targetConfig.GetTargetHoursForDate(dt);
        if (target > maxHours) maxHours = Math.Ceiling(target + 1.0);
      }

      // Main Canvas layout
      var canvas = new Canvas
      {
        HorizontalAlignment = HorizontalAlignment.Stretch,
        VerticalAlignment = VerticalAlignment.Stretch,
        MinHeight = 180
      };
      GridDailyChartContainer.Children.Add(canvas);

      canvas.SizeChanged += (s, e) =>
      {
        DrawChartCanvas(canvas, dailyMap, targetConfig, validDays, maxHours);
      };

      DrawChartCanvas(canvas, dailyMap, targetConfig, validDays, maxHours);
    }

    /// <summary>
    /// Called by MainWindow when the user starts dragging a window edge/corner (WM_ENTERSIZEMOVE).
    /// The chart canvas rebuilds itself from scratch (DrawChartCanvas) on every SizeChanged and the
    /// cards carry blur/lens effects, so a live resize would redraw all of it on every WM_SIZE message.
    /// The whole analytics page is therefore swapped for a static placeholder until the drag ends.
    /// No-op while there is no page shown (no data placeholder).
    /// </summary>
    public void BeginResizeSuspend()
    {
      if (AnalyticsContent.Visibility != Visibility.Visible) return;
      AnalyticsContent.Visibility = Visibility.Collapsed;
      ResizePlaceholder.Visibility = Visibility.Visible;
    }

    /// <summary>Called by MainWindow when the drag ends (WM_EXITSIZEMOVE): the page is laid out and drawn once, at the final size.</summary>
    public void EndResizeSuspend()
    {
      if (ResizePlaceholder.Visibility != Visibility.Visible) return;
      ResizePlaceholder.Visibility = Visibility.Collapsed;
      AnalyticsContent.Visibility = Visibility.Visible;
    }

    private void BuildDailyChartLegend(List<DateTime> validDays, Dictionary<DateTime, SummaryObject> dailyMap)
    {
      var presentCategories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

      foreach (DateTime dt in validDays)
      {
        if (dailyMap.TryGetValue(dt, out var summaryObj) && summaryObj.Duration > TimeSpan.Zero)
        {
          if (!string.IsNullOrEmpty(summaryObj.PrimaryProject) && DatabaseService.IsAbsenceProject(summaryObj.PrimaryProject))
          {
            presentCategories.Add(summaryObj.PrimaryProject);
          }
          else
          {
            presentCategories.Add("Arbeit");
          }
        }
      }

      Brush workBrush = FrozenBrush("#3B82F6");
      Brush primaryBrush = (Brush)FindResource("PrimaryBrush");
      Brush accentLineBrush = FrozenBrush("#EF4444");

      var legendList = new List<DailyChartLegendItem>();

      if (presentCategories.Contains("Arbeit"))
      {
        legendList.Add(new DailyChartLegendItem { Label = "Arbeit", ColorBrush = workBrush });
      }

      if (presentCategories.Contains("urlaub"))
      {
        legendList.Add(new DailyChartLegendItem { Label = "Urlaub", ColorBrush = GetResourceBrush("AbsenceUrlaubBrush", primaryBrush) });
      }

      if (presentCategories.Contains("berufsschule") || presentCategories.Contains("schule"))
      {
        legendList.Add(new DailyChartLegendItem { Label = "Berufsschule", ColorBrush = GetResourceBrush("AbsenceSchuleBrush", primaryBrush) });
      }

      if (presentCategories.Contains("krankheit") || presentCategories.Contains("krank"))
      {
        legendList.Add(new DailyChartLegendItem { Label = "Krankheit", ColorBrush = GetResourceBrush("AbsenceKrankheitBrush", primaryBrush) });
      }

      if (presentCategories.Contains("freizeitausgleich") || presentCategories.Contains("zeitausgleich"))
      {
        legendList.Add(new DailyChartLegendItem { Label = "Freizeitausgleich", ColorBrush = GetResourceBrush("AbsenceFreizeitBrush", primaryBrush) });
      }

      if (presentCategories.Contains("feiertag"))
      {
        legendList.Add(new DailyChartLegendItem { Label = "Feiertag", ColorBrush = GetResourceBrush("AbsenceFeiertagBrush", primaryBrush) });
      }

      // Always include Target Line legend item
      legendList.Add(new DailyChartLegendItem
      {
        Label = "Soll-Zeit",
        ColorBrush = accentLineBrush,
        IsDashedLine = true,
        IsToggle = true,
        IsActive = Properties.Settings.Default.ShowTargetLine
      });

      ItemsDailyChartLegend.ItemsSource = legendList;
    }

    // Frozen: brushes created per render are never changed afterwards, and a frozen brush needs no
    // change tracking (the daily chart creates one or more per day).
    private static SolidColorBrush FrozenBrush(string hex)
    {
      var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
      brush.Freeze();
      return brush;
    }

    private Brush GetResourceBrush(string resourceKey, Brush fallback)
    {
      if (Application.Current?.TryFindResource(resourceKey) is Brush b)
      {
        return b;
      }
      return fallback;
    }

    private void DrawChartCanvas(Canvas canvas, Dictionary<DateTime, SummaryObject> dailyMap, TargetHoursConfig targetConfig, List<DateTime> validDays, double maxHours)
    {
      canvas.Children.Clear();

      double width = canvas.ActualWidth > 0 ? canvas.ActualWidth : 500;
      double height = canvas.ActualHeight > 0 ? canvas.ActualHeight : 180;
      double chartTopMargin = 10;
      double chartBottomMargin = 25;
      double chartHeight = height - chartTopMargin - chartBottomMargin;

      Brush textBrush = (Brush)FindResource("SecondaryTextBrush");
      Brush borderBrush = (Brush)FindResource("BorderBrush");
      Brush workBrush = FrozenBrush("#3B82F6");
      Brush primaryBrush = (Brush)FindResource("PrimaryBrush");
      Brush accentLineBrush = FrozenBrush("#EF4444"); // Target hours line color (Red/Orange)

      // Vertical hour axis on the left: a small tick for every hour, a longer tick (and a faint
      // grid line across the chart) for every second hour, labels next to the ticks. When the
      // chart is too short for a label per hour, only the even hours are labeled.
      const double chartLeft = 38;
      int maxHourInt = (int)Math.Floor(maxHours + 0.0001);
      bool labelEveryHour = chartHeight / maxHours >= 13;
      for (int h = 0; h <= maxHourInt; h++)
      {
        bool even = h % 2 == 0;
        double y = chartTopMargin + chartHeight - (h / maxHours * chartHeight);

        if (even)
        {
          canvas.Children.Add(new Line
          {
            X1 = chartLeft, X2 = width, Y1 = y, Y2 = y,
            Stroke = borderBrush,
            StrokeThickness = 1,
            StrokeDashArray = h > 0 ? new DoubleCollection { 3, 3 } : null,
            Opacity = 0.5
          });
        }

        double tickLength = even ? 8 : 4;
        canvas.Children.Add(new Line
        {
          X1 = chartLeft - tickLength, X2 = chartLeft, Y1 = y, Y2 = y,
          Stroke = textBrush,
          StrokeThickness = even ? 1.5 : 1,
          Opacity = even ? 0.9 : 0.55
        });

        if (even || labelEveryHour)
        {
          var label = new TextBlock
          {
            Text = $"{h} h",
            FontSize = 10,
            FontWeight = even ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = textBrush,
            Opacity = even ? 1.0 : 0.65,
            Width = chartLeft - 12,
            TextAlignment = TextAlignment.Right
          };
          Canvas.SetLeft(label, 0);
          Canvas.SetTop(label, y - 7);
          canvas.Children.Add(label);
        }
      }
      // The axis itself
      canvas.Children.Add(new Line
      {
        X1 = chartLeft, X2 = chartLeft, Y1 = chartTopMargin, Y2 = chartTopMargin + chartHeight,
        Stroke = borderBrush, StrokeThickness = 1, Opacity = 0.8
      });

      int daysCount = validDays.Count;
      double slotWidth = (width - chartLeft) / daysCount;
      double markerSize = slotWidth >= 16 ? 9 : slotWidth >= 8 ? 6 : 0;

      // Work line: one segment per pair of consecutive days with entries, colored by the two
      // days' categories (a gradient where they differ, so work -> Urlaub blends).
      var markers = new List<Ellipse>();
      var currentRun = new List<(Point Pos, Brush Color)>();
      void FlushRun()
      {
        for (int k = 1; k < currentRun.Count; k++)
        {
          var (from, fromBrush) = currentRun[k - 1];
          var (to, toBrush) = currentRun[k];

          Brush stroke = fromBrush;
          if (fromBrush is SolidColorBrush f && toBrush is SolidColorBrush t && f.Color != t.Color)
          {
            var gradient = new LinearGradientBrush(f.Color, t.Color, from, to) { MappingMode = BrushMappingMode.Absolute };
            gradient.Freeze();
            stroke = gradient;
          }

          canvas.Children.Add(new Line
          {
            X1 = from.X, Y1 = from.Y, X2 = to.X, Y2 = to.Y,
            Stroke = stroke,
            StrokeThickness = 2.5,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            IsHitTestVisible = false
          });
        }
        currentRun.Clear();
      }

      Polyline targetLine = new Polyline
      {
        Visibility = Properties.Settings.Default.ShowTargetLine ? Visibility.Visible : Visibility.Collapsed,
        Stroke = accentLineBrush,
        StrokeThickness = 2,
        StrokeDashArray = new DoubleCollection { 4, 2 }
      };

      for (int idx = 0; idx < validDays.Count; idx++)
      {
        DateTime dt = validDays[idx];
        double xCenter = chartLeft + (idx + 0.5) * slotWidth;
        double targetVal = targetConfig.GetTargetHoursForDate(dt);
        double targetY = chartTopMargin + chartHeight - (targetVal / maxHours * chartHeight);

        targetLine.Points.Add(new Point(xCenter, targetY));

        // Logged time: one point per day with entries, joined to the previous/next day by the
        // work line. A day without entries ends the current line (no drop to 0 h for days that
        // are simply not booked yet).
        bool hasData = dailyMap.TryGetValue(dt, out SummaryObject? summaryObj) && summaryObj.Duration > TimeSpan.Zero;
        string toolTipText = string.Empty;
        if (hasData)
        {
          TimeSpan loggedDur = summaryObj!.Duration;
          double pointY = chartTopMargin + chartHeight - (loggedDur.TotalHours / maxHours) * chartHeight;

          Brush pointBrush = workBrush;
          string projName = summaryObj.PrimaryProject ?? string.Empty;
          if (!string.IsNullOrEmpty(projName))
          {
            string lower = projName.Trim().ToLowerInvariant();
            string resourceKey = lower switch
            {
              "urlaub" => "AbsenceUrlaubBrush",
              "berufsschule" or "schule" => "AbsenceSchuleBrush",
              "krankheit" or "krank" => "AbsenceKrankheitBrush",
              "freizeitausgleich" or "zeitausgleich" => "AbsenceFreizeitBrush",
              "feiertag" => "AbsenceFeiertagBrush",
              _ => string.Empty
            };

            if (!string.IsNullOrEmpty(resourceKey) && Application.Current?.TryFindResource(resourceKey) is Brush absenceBrush)
            {
              pointBrush = absenceBrush;
            }
          }

          toolTipText = !string.IsNullOrEmpty(projName)
            ? $"{dt:ddd dd.MM.yyyy}\nIst: {MainViewModel.FormatTimeSpan(loggedDur)} h ({projName})\nSoll: {targetVal:F1} h"
            : $"{dt:ddd dd.MM.yyyy}\nIst: {MainViewModel.FormatTimeSpan(loggedDur)} h\nSoll: {targetVal:F1} h";

          currentRun.Add((new Point(xCenter, pointY), pointBrush));

          // A dot per day (colored by category) while the days are wide enough to tell apart.
          if (markerSize > 0)
          {
            var marker = new Ellipse { Width = markerSize, Height = markerSize, Fill = pointBrush, StrokeThickness = 1.5, IsHitTestVisible = false };
            marker.SetResourceReference(Shape.StrokeProperty, "GlassSurfaceStrongBrush");
            Canvas.SetLeft(marker, xCenter - markerSize / 2);
            Canvas.SetTop(marker, pointY - markerSize / 2);
            markers.Add(marker);
          }

          // The whole day's column is the hover target, so the tooltip is easy to hit even for a thin line.
          var hit = new Rectangle { Width = slotWidth, Height = chartHeight, Fill = Brushes.Transparent, ToolTip = toolTipText };
          Canvas.SetLeft(hit, chartLeft + idx * slotWidth);
          Canvas.SetTop(hit, chartTopMargin);
          canvas.Children.Add(hit);
        }
        else
        {
          FlushRun();
        }

        // Draw Day label if there's enough space
        if (daysCount <= 31 || idx % Math.Max(1, daysCount / 10) == 0)
        {
          string labelText;
          if (daysCount <= 14)
          {
            labelText = $"{dt:ddd}\n{dt:dd.MM}";
          }
          else if (daysCount <= 31)
          {
            labelText = dt.ToString("ddd", CultureInfo.CurrentCulture).Replace(".", "");
          }
          else
          {
            labelText = $"{dt:dd.MM}";
          }

          var textBlock = new TextBlock
          {
            Text = labelText,
            FontSize = 10,
            Foreground = textBrush,
            TextAlignment = TextAlignment.Center
          };
          Canvas.SetLeft(textBlock, xCenter - 20);
          Canvas.SetTop(textBlock, height - chartBottomMargin + 2);
          textBlock.Width = 40;
          canvas.Children.Add(textBlock);
        }
      }

      FlushRun();
      _targetLine = targetLine;
      canvas.Children.Add(targetLine);
      foreach (var marker in markers) canvas.Children.Add(marker);
    }

    // The dashed target line of the chart currently shown (see DailyLegendItem_MouseDown).
    private Polyline? _targetLine;

    // Click on the Soll-Zeit legend entry: show or hide the target line (saved, so it stays that way).
    private void DailyLegendItem_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
      if (sender is not FrameworkElement element || element.DataContext is not DailyChartLegendItem item || !item.IsToggle) return;

      bool show = !Properties.Settings.Default.ShowTargetLine;
      Properties.Settings.Default.ShowTargetLine = show;
      Properties.Settings.Default.Save();
      item.IsActive = show;
      if (_targetLine != null) _targetLine.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
      e.Handled = true;
    }

    private void LegendItem_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
      if (sender is FrameworkElement element && element.DataContext is ProjectLegendItem item)
      {
        if (e.ClickCount == 2)
        {
          (Window.GetWindow(this) as MainWindow)?.OpenProjectEditorAndSelect(item.ProjectName);
        }
      }
    }

    // Performance mode: hover scale, a quick one-shot transition (not continuous), runs at any
    // AnimationLevel above the bottom (Off) stage and skips
    // entirely at Off - same bucket as the sidebar slide, distinct from the title bar's
    // continuous pulse which needs the top stage (see PERFORMANCE_SETTINGS_PLAN.md and
    // Helpers/PerformanceStages.cs). Moved from declarative Grid.Triggers/Border.Triggers
    // EventTriggers to these handlers (wired in AnalyticsControl.xaml) so the level can be
    // checked before an animation ever starts.
    //
    // These animate the ScaleTransform directly via Freezable.BeginAnimation(), NOT a
    // Storyboard - a Storyboard targeting a bare Transform (not a FrameworkElement) via
    // Storyboard.SetTarget + a parameterless Begin() turned out unreliable here (hover never
    // visibly enlarged the legend row). BeginAnimation is the same simple,
    // direct mechanism MainWindow.AnimateSidebarWidth already uses successfully
    // (SidebarBorder.BeginAnimation(WidthProperty, anim)) - ScaleTransform, like any
    // Freezable/DependencyObject, supports it the same way, with no Storyboard/target
    // resolution involved at all.
    private static bool AnimationsAllowed => App.AnimationLevel > 0;

    private void LegendItem_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
      if (!AnimationsAllowed) return;
      if (sender is not FrameworkElement element) return;
      if (element.RenderTransform is not ScaleTransform scale) return;

      var animX = new DoubleAnimation(1.015, TimeSpan.FromSeconds(0.15)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
      var animY = new DoubleAnimation(1.015, TimeSpan.FromSeconds(0.15)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
      scale.BeginAnimation(ScaleTransform.ScaleXProperty, animX);
      scale.BeginAnimation(ScaleTransform.ScaleYProperty, animY);
    }

    private void LegendItem_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
      if (sender is not FrameworkElement element) return;
      if (element.RenderTransform is not ScaleTransform scale) return;

      if (!AnimationsAllowed)
      {
        // MouseEnter never started an animation (AnimationsAllowed was already false then,
        // or the setting just changed), so snap back to resting scale directly instead of
        // animating. Clear any still-active/held animation first - a plain property
        // assignment is ignored while an animation clock holds the property (animations
        // take precedence over local values), so without this a leftover hover-in
        // animation could keep the row visually enlarged forever.
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        scale.ScaleX = 1;
        scale.ScaleY = 1;
        return;
      }

      var animX = new DoubleAnimation(1, TimeSpan.FromSeconds(0.15)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
      var animY = new DoubleAnimation(1, TimeSpan.FromSeconds(0.15)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
      scale.BeginAnimation(ScaleTransform.ScaleXProperty, animX);
      scale.BeginAnimation(ScaleTransform.ScaleYProperty, animY);
    }

    private void MenuItemOpenInProjectEditor_Click(object sender, RoutedEventArgs e)
    {
      if (sender is FrameworkElement element && element.DataContext is ProjectLegendItem item)
      {
        (Window.GetWindow(this) as MainWindow)?.OpenProjectEditorAndSelect(item.ProjectName);
      }
    }
  }
}
