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

  public class DailyChartLegendItem
  {
    public string Label { get; set; } = string.Empty;
    public Brush ColorBrush { get; set; } = Brushes.Gray;
    public bool IsDashedLine { get; set; } = false;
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

    public AnalyticsControl()
    {
      InitializeComponent();
      AnalyticsContent.ScrollChanged += AnalyticsContent_ScrollChanged;
      AnalyticsContent.IsVisibleChanged += AnalyticsContent_IsVisibleChanged;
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

    public void RenderData(IEnumerable<SummaryObject> projectSummaries, IEnumerable<SummaryObject> dailySummaries, TargetHoursConfig targetConfig, DateTime fromDate, DateTime toDate)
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
        if (targetConfig.GetTargetHoursForDay(dt.DayOfWeek) > 0)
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
        double target = targetConfig.GetTargetHoursForDay(dt.DayOfWeek);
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
    /// Called by MainWindow when the user starts dragging a window edge/corner
    /// (WM_ENTERSIZEMOVE). GridDailyChartContainer's Canvas rebuilds itself from scratch
    /// (DrawChartCanvas) on every SizeChanged, so a live resize means a full chart redraw on
    /// every WM_SIZE message - the same class of lag TextEditorControl.BeginResizeSuspend
    /// fixes for the timeline. Swapping the scroll viewer for a static placeholder here means
    /// those WM_SIZE messages have no chart to rebuild, so the drag itself stays smooth. Only
    /// the chart area is hidden, not the whole Visuell tab - the project legend and mini-bars
    /// above have nothing expensive to redraw on resize, so they're left alone.
    /// No-op when there's no chart currently shown (GroupDailyChart collapsed - e.g. a
    /// single-day or no-target period), since there's nothing to hide in that case.
    /// </summary>
    public void BeginResizeSuspend()
    {
      if (GroupDailyChart.Visibility != Visibility.Visible) return;
      DailyChartScrollViewer.Visibility = Visibility.Collapsed;
      DailyChartResizePlaceholder.Visibility = Visibility.Visible;
    }

    /// <summary>
    /// Called by MainWindow when the drag ends (WM_EXITSIZEMOVE). Restoring visibility lets
    /// the chart's Canvas lay out and draw once, at the final size, instead of on every
    /// intermediate size during the drag.
    /// </summary>
    public void EndResizeSuspend()
    {
      DailyChartResizePlaceholder.Visibility = Visibility.Collapsed;
      DailyChartScrollViewer.Visibility = Visibility.Visible;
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

      Brush workBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#3B82F6"));
      Brush primaryBrush = (Brush)FindResource("PrimaryBrush");
      Brush accentLineBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#EF4444"));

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
      legendList.Add(new DailyChartLegendItem { Label = "Soll-Zeit", ColorBrush = accentLineBrush, IsDashedLine = true });

      ItemsDailyChartLegend.ItemsSource = legendList;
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
      Brush workBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#3B82F6"));
      Brush primaryBrush = (Brush)FindResource("PrimaryBrush");
      Brush accentLineBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#EF4444")); // Target hours line color (Red/Orange)

      // Draw Grid Lines (0h, half, maxHours)
      int gridSteps = 4;
      for (int i = 0; i <= gridSteps; i++)
      {
        double val = maxHours * (i / (double)gridSteps);
        double y = chartTopMargin + chartHeight - (val / maxHours * chartHeight);

        var line = new Line
        {
          X1 = 0,
          X2 = width,
          Y1 = y,
          Y2 = y,
          Stroke = borderBrush,
          StrokeThickness = 1,
          StrokeDashArray = i > 0 && i < gridSteps ? new DoubleCollection { 3, 3 } : null,
          Opacity = 0.5
        };
        canvas.Children.Add(line);
      }

      int daysCount = validDays.Count;
      double slotWidth = width / daysCount;
      double barWidth = Math.Max(4, Math.Min(30, slotWidth * 0.6));

      Polyline targetLine = new Polyline
      {
        Stroke = accentLineBrush,
        StrokeThickness = 2,
        StrokeDashArray = new DoubleCollection { 4, 2 }
      };

      for (int idx = 0; idx < validDays.Count; idx++)
      {
        DateTime dt = validDays[idx];
        double xCenter = (idx + 0.5) * slotWidth;
        double targetVal = targetConfig.GetTargetHoursForDay(dt.DayOfWeek);
        double targetY = chartTopMargin + chartHeight - (targetVal / maxHours * chartHeight);

        targetLine.Points.Add(new Point(xCenter, targetY));

        // Draw Bar for logged time
        if (dailyMap.TryGetValue(dt, out SummaryObject? summaryObj) && summaryObj.Duration > TimeSpan.Zero)
        {
          TimeSpan loggedDur = summaryObj.Duration;
          double barH = (loggedDur.TotalHours / maxHours) * chartHeight;
          double barY = chartTopMargin + chartHeight - barH;

          Brush barBrush = workBrush;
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
              barBrush = absenceBrush;
            }
          }

          string toolTipText = !string.IsNullOrEmpty(projName)
            ? $"{dt:ddd dd.MM.yyyy}\nIst: {MainViewModel.FormatTimeSpan(loggedDur)} h ({projName})\nSoll: {targetVal:F1} h"
            : $"{dt:ddd dd.MM.yyyy}\nIst: {MainViewModel.FormatTimeSpan(loggedDur)} h\nSoll: {targetVal:F1} h";

          var rect = GlassBars.Create(barBrush, barWidth, barH, new CornerRadius(3, 3, 0, 0), vertical: true, lens: true);
          rect.ToolTip = toolTipText;
          rect.RenderTransformOrigin = new Point(0.5, 1.0);

          var scaleTransform = new ScaleTransform(1.0, 0.0);
          rect.RenderTransform = scaleTransform;

          // Grow-up animation for bar - was never gated by AnimationLevel (unlike every
          // other animation in this file), which is why it kept playing with animations
          // set to Off. Skip straight to the final ScaleY=1 in that case, same pattern
          // as MiniBar_Loaded/LegendItem_MouseEnter below.
          if (AnimationsAllowed)
          {
            var growAnimation = new System.Windows.Media.Animation.DoubleAnimation
            {
              From = 0.0,
              To = 1.0,
              Duration = TimeSpan.FromMilliseconds(450 + (idx * 25)),
              EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
            };
            scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, growAnimation);
          }
          else
          {
            scaleTransform.ScaleY = 1.0;
          }

          // Hover zoom animation
          rect.MouseEnter += (s, e) =>
          {
            if (!AnimationsAllowed) return;
            scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, new System.Windows.Media.Animation.DoubleAnimation(1.15, TimeSpan.FromMilliseconds(120)));
          };
          rect.MouseLeave += (s, e) =>
          {
            if (!AnimationsAllowed)
            {
              scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, null);
              scaleTransform.ScaleX = 1.0;
              return;
            }
            scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, new System.Windows.Media.Animation.DoubleAnimation(1.0, TimeSpan.FromMilliseconds(120)));
          };

          Canvas.SetLeft(rect, xCenter - (barWidth / 2));
          Canvas.SetTop(rect, barY);
          canvas.Children.Add(rect);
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

      canvas.Children.Add(targetLine);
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

    // Performance mode: hover scale and entrance grow, both quick one-shot transitions (not
    // continuous), so both run at any AnimationLevel above the bottom (Off) stage and skip
    // entirely at Off - same bucket as the sidebar slide, distinct from the title bar's
    // continuous pulse which needs the top stage (see PERFORMANCE_SETTINGS_PLAN.md and
    // Helpers/PerformanceStages.cs). Moved from declarative Grid.Triggers/Border.Triggers
    // EventTriggers to these handlers (wired in AnalyticsControl.xaml) so the level can be
    // checked before an animation ever starts.
    //
    // These animate the ScaleTransform directly via Freezable.BeginAnimation(), NOT a
    // Storyboard - a Storyboard targeting a bare Transform (not a FrameworkElement) via
    // Storyboard.SetTarget + a parameterless Begin() turned out unreliable here (hover never
    // visibly enlarged the legend row, and the mini-bar's entrance grow could silently fail to
    // apply, leaving it stuck at its XAML-authored ScaleX="0" - invisible - with nothing to
    // ever retrigger it since Loaded only fires once). BeginAnimation is the same simple,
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

    private void MiniBar_Loaded(object sender, RoutedEventArgs e)
    {
      if (sender is not FrameworkElement element) return;
      if (element.RenderTransform is not ScaleTransform scale) return;

      if (!AnimationsAllowed)
      {
        // Skip the grow-in entirely, but still land on the correct final width - the bar
        // starts at ScaleX="0" in XAML specifically so this animation can grow it in, so
        // skipping without setting ScaleX=1 would leave it permanently invisible.
        scale.ScaleX = 1;
        return;
      }

      var anim = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.6)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
      scale.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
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
