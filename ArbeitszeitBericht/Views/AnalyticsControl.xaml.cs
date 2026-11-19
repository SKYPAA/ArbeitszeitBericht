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

  public partial class AnalyticsControl : UserControl
  {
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

    /// <summary>New data arrived while the control was hidden and is drawn when it is shown (the expensive part of showing it).</summary>
    public bool HasPendingRender => _pendingRender != null;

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
        // By rank, not by name: the first 10 projects of one chart never share a color (the palette repeats after that).
        var colorBrush = Helpers.ProjectColors.ForIndex(i);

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
        var barMenuItem = new MenuItem { Header = "Im Projekt-Editor öffnen", Icon = new Icon { Kind = IconKind.Edit } };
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
    //
    // Not with Liquid Glass: the legend sits inside the bitmap-cached distribution card, and in Glass
    // that card also holds the bar's blurred glow plates, lens and opacity masks - each frame of the
    // zoom re-rasterized the whole card with all of them. The rows keep the hand cursor as feedback.
    private static bool AnimationsAllowed => App.AnimationLevel > 0 && !Helpers.PerformanceState.Instance.UseGlassControls;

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
