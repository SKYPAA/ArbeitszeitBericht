using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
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

    public AnalyticsControl()
    {
      InitializeComponent();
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

        string currentProjName = proj.Name;
        string projDurationStr = MainViewModel.FormatTimeSpan(proj.Duration);
        string badgeText = $"{proj.Name} ({projDurationStr} h - {pct * 100:F1}%)";

        var rect = new Rectangle
        {
          Fill = colorBrush,
          Cursor = System.Windows.Input.Cursors.Hand,
          Opacity = 1.0
        };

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

          var rect = new Border
          {
            Width = barWidth,
            Height = barH,
            Background = barBrush,
            CornerRadius = new CornerRadius(3, 3, 0, 0),
            ToolTip = toolTipText,
            RenderTransformOrigin = new Point(0.5, 1.0)
          };

          var scaleTransform = new ScaleTransform(1.0, 0.0);
          rect.RenderTransform = scaleTransform;

          // Grow-up animation for bar
          var growAnimation = new System.Windows.Media.Animation.DoubleAnimation
          {
            From = 0.0,
            To = 1.0,
            Duration = TimeSpan.FromMilliseconds(450 + (idx * 25)),
            EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
          };
          scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, growAnimation);

          // Hover zoom animation
          rect.MouseEnter += (s, e) =>
          {
            scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, new System.Windows.Media.Animation.DoubleAnimation(1.15, TimeSpan.FromMilliseconds(120)));
          };
          rect.MouseLeave += (s, e) =>
          {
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

    private void MenuItemOpenInProjectEditor_Click(object sender, RoutedEventArgs e)
    {
      if (sender is FrameworkElement element && element.DataContext is ProjectLegendItem item)
      {
        (Window.GetWindow(this) as MainWindow)?.OpenProjectEditorAndSelect(item.ProjectName);
      }
    }
  }
}
