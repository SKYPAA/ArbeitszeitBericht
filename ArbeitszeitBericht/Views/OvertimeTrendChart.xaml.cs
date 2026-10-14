using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.ViewModels;

namespace ArbeitszeitBericht.Views
{
    /// <summary>
    /// EXPERIMENTAL "Überstunden-Verlauf": the overtime account as a line over the days of the period (see
    /// <see cref="OvertimeTrend"/>), the area between the line and the zero line tinted with the success color
    /// above and the error color below. Drawn as a few frozen geometries (one for the line, one for the area -
    /// clipped once above and once below zero), not one element per day, with a single transparent hit area for
    /// the hover tooltip. No effects, no animation. It lives inside AnalyticsControl's page, which the window
    /// collapses while an edge is being dragged (BeginResizeSuspend/EndResizeSuspend), so a collapsed chart is
    /// not laid out and not redrawn during a resize - the same way the daily chart is handled.
    /// </summary>
    public partial class OvertimeTrendChart : UserControl
    {
        private List<OvertimeTrendPoint> _points = new();
        private readonly ToolTip _tip = new() { Placement = PlacementMode.Relative };

        public OvertimeTrendChart()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Shows the trend of a period. The series starts at the first day with entries (a period like "Alle bis
        /// heute" would otherwise open with years of one flat line) and ends at the earlier of the period end and
        /// today; with fewer than two days nothing is shown.
        /// </summary>
        public void SetData(IReadOnlyList<DayBalance> dayBalances, TimeSpan startBalance, DateTime from, DateTime to)
        {
            DateTime firstDay = OvertimeTrend.FirstDayWithEntries(from, dayBalances);
            _points = OvertimeTrend.Build(firstDay, to, DateTime.Today, dayBalances, startBalance);

            if (_points.Count < 2)
            {
                Clear();
                return;
            }

            Visibility = Visibility.Visible;
            Draw();
        }

        /// <summary>Hides the card (a period of one day, no data).</summary>
        public void Clear()
        {
            _points = new List<OvertimeTrendPoint>();
            HideHover();
            CanvasTrend.Children.Clear();
            Visibility = Visibility.Collapsed;
        }

        private void CanvasTrend_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            Draw();
        }

        private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");

        private static string Signed(TimeSpan value) =>
            (value > TimeSpan.Zero ? "+" : string.Empty) + MainViewModel.FormatTimeSpan(value);

        private static string AxisLabel(double hours) => hours.ToString("+0.##;-0.##;0", De) + " h";

        // A round step (in hours) for roughly five grid lines.
        private static double NiceStep(double raw)
        {
            double[] steps = { 0.25, 0.5, 1, 2, 2.5, 5, 10, 20, 25, 50, 100, 200, 250, 500, 1000 };
            foreach (double step in steps)
            {
                if (step >= raw) return step;
            }
            return Math.Ceiling(raw / 1000) * 1000;
        }

        private void HideHover()
        {
            _tip.IsOpen = false;
        }

        private void Draw()
        {
            var canvas = CanvasTrend;
            canvas.Children.Clear();
            HideHover();

            int n = _points.Count;
            double width = canvas.ActualWidth;
            double height = canvas.ActualHeight;
            if (n < 2 || width < 120 || height < 80) return;

            const double left = 56, top = 14, bottom = 24, right = 18;
            double plotWidth = width - left - right;
            double plotHeight = height - top - bottom;

            // The value range always contains zero; a flat line still gets some room.
            double min = Math.Min(0, _points.Min(p => p.Balance.TotalHours));
            double max = Math.Max(0, _points.Max(p => p.Balance.TotalHours));
            if (max - min < 1)
            {
                max += 0.5;
                min -= 0.5;
            }
            double padding = (max - min) * 0.1;
            max += padding;
            min -= padding;

            double Y(double hours) => top + (max - hours) / (max - min) * plotHeight;
            double X(int index) => left + index * plotWidth / (n - 1);
            double zeroY = Y(0);

            Brush textBrush = (Brush)FindResource("SecondaryTextBrush");
            Brush borderBrush = (Brush)FindResource("BorderBrush");
            Brush lineBrush = (Brush)FindResource("PrimaryBrush");
            Brush positiveBrush = (Brush)FindResource("SuccessBrush");
            Brush negativeBrush = (Brush)FindResource("ErrorBrush");

            // Grid lines with their labels (the zero line is drawn separately below)
            double step = NiceStep((max - min) / 5.0);
            for (double value = Math.Ceiling(min / step) * step; value <= max + 1e-9; value += step)
            {
                if (Math.Abs(value) < 1e-9) continue;

                double y = Y(value);
                canvas.Children.Add(new Line
                {
                    X1 = left, X2 = left + plotWidth, Y1 = y, Y2 = y,
                    Stroke = borderBrush, StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 3, 3 }, Opacity = 0.5,
                    IsHitTestVisible = false
                });
                AddText(canvas, AxisLabel(value), 0, y - 7, left - 8, TextAlignment.Right, textBrush, 10);
            }

            // Zero line, dashed
            canvas.Children.Add(new Line
            {
                X1 = left, X2 = left + plotWidth, Y1 = zeroY, Y2 = zeroY,
                Stroke = textBrush, StrokeThickness = 1.2, StrokeDashArray = new DoubleCollection { 4, 3 }, Opacity = 0.9,
                IsHitTestVisible = false
            });
            AddText(canvas, "0 h", 0, zeroY - 7, left - 8, TextAlignment.Right, textBrush, 10, FontWeights.SemiBold);

            // The axis
            canvas.Children.Add(new Line
            {
                X1 = left, X2 = left, Y1 = top, Y2 = top + plotHeight,
                Stroke = borderBrush, StrokeThickness = 1, Opacity = 0.8, IsHitTestVisible = false
            });

            // The area between the line and the zero line, as ONE closed polygon drawn twice: clipped to above
            // zero (success color) and to below zero (error color). Where the line crosses zero the polygon
            // touches itself, which the clip makes irrelevant.
            var area = new StreamGeometry { FillRule = FillRule.Nonzero };
            using (var context = area.Open())
            {
                context.BeginFigure(new Point(X(0), zeroY), isFilled: true, isClosed: true);
                for (int i = 0; i < n; i++)
                {
                    context.LineTo(new Point(X(i), Y(_points[i].Balance.TotalHours)), isStroked: false, isSmoothJoin: false);
                }
                context.LineTo(new Point(X(n - 1), zeroY), isStroked: false, isSmoothJoin: false);
            }
            area.Freeze();

            var aboveClip = new RectangleGeometry(new Rect(0, 0, width, Math.Max(0, zeroY)));
            aboveClip.Freeze();
            var belowClip = new RectangleGeometry(new Rect(0, zeroY, width, Math.Max(0, height - zeroY)));
            belowClip.Freeze();

            canvas.Children.Add(new Path { Data = area, Fill = positiveBrush, Opacity = 0.28, Clip = aboveClip, IsHitTestVisible = false });
            canvas.Children.Add(new Path { Data = area, Fill = negativeBrush, Opacity = 0.28, Clip = belowClip, IsHitTestVisible = false });

            // The balance line
            var line = new StreamGeometry();
            using (var context = line.Open())
            {
                context.BeginFigure(new Point(X(0), Y(_points[0].Balance.TotalHours)), isFilled: false, isClosed: false);
                for (int i = 1; i < n; i++)
                {
                    context.LineTo(new Point(X(i), Y(_points[i].Balance.TotalHours)), isStroked: true, isSmoothJoin: true);
                }
            }
            line.Freeze();
            canvas.Children.Add(new Path
            {
                Data = line, Stroke = lineBrush, StrokeThickness = 2.5, Fill = null,
                StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                IsHitTestVisible = false
            });

            // Value label at the last point
            var lastPoint = _points[n - 1];
            double lastX = X(n - 1);
            double lastY = Y(lastPoint.Balance.TotalHours);
            var dot = new Ellipse { Width = 8, Height = 8, Fill = lineBrush, IsHitTestVisible = false };
            Canvas.SetLeft(dot, lastX - 4);
            Canvas.SetTop(dot, lastY - 4);
            canvas.Children.Add(dot);

            var lastLabel = AddText(canvas, Signed(lastPoint.Balance) + " h", 0, 0, double.NaN, TextAlignment.Right,
                                    lastPoint.Balance >= TimeSpan.Zero ? positiveBrush : negativeBrush, 12, FontWeights.Bold);
            Canvas.SetRight(lastLabel, width - lastX - 2);
            Canvas.SetTop(lastLabel, lastY - 22 >= top ? lastY - 22 : lastY + 8);
            Canvas.SetLeft(lastLabel, double.NaN);

            // Date labels along the bottom: about six, evenly spread
            int labelCount = Math.Min(n, 6);
            bool withYear = _points[0].Date.Year != _points[n - 1].Date.Year;
            for (int k = 0; k < labelCount; k++)
            {
                int index = labelCount == 1 ? 0 : (int)Math.Round(k * (n - 1) / (double)(labelCount - 1));
                string text = _points[index].Date.ToString(withYear ? "dd.MM.yy" : "dd.MM.", De);
                AddText(canvas, text, X(index) - 25, top + plotHeight + 5, 50, TextAlignment.Center, textBrush, 10);
            }

            // Hover: one transparent hit area over the plot (instead of one element per day) finds the
            // day under the mouse; a thin line, a dot and the tooltip show it.
            var hoverLine = new Line { Y1 = top, Y2 = top + plotHeight, Stroke = textBrush, StrokeThickness = 1, Opacity = 0.7, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
            var hoverDot = new Ellipse { Width = 9, Height = 9, Fill = lineBrush, StrokeThickness = 1.5, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
            hoverDot.SetResourceReference(Shape.StrokeProperty, "GlassSurfaceStrongBrush");
            canvas.Children.Add(hoverLine);
            canvas.Children.Add(hoverDot);

            var hit = new Rectangle { Width = plotWidth, Height = plotHeight, Fill = Brushes.Transparent };
            Canvas.SetLeft(hit, left);
            Canvas.SetTop(hit, top);
            hit.MouseMove += (s, e) =>
            {
                Point onCanvas = e.GetPosition(canvas);
                int index = Math.Clamp((int)Math.Round((onCanvas.X - left) / plotWidth * (n - 1)), 0, n - 1);
                var p = _points[index];
                double x = X(index);
                double y = Y(p.Balance.TotalHours);

                hoverLine.X1 = hoverLine.X2 = x;
                hoverLine.Visibility = Visibility.Visible;
                Canvas.SetLeft(hoverDot, x - 4.5);
                Canvas.SetTop(hoverDot, y - 4.5);
                hoverDot.Visibility = Visibility.Visible;

                _tip.Content = $"{p.Date:ddd dd.MM.yyyy}: Saldo {Signed(p.Balance)} (Tag {Signed(p.DayDelta)})";
                _tip.PlacementTarget = hit;
                Point onHit = e.GetPosition(hit);
                _tip.HorizontalOffset = onHit.X + 14;
                _tip.VerticalOffset = onHit.Y + 18;
                _tip.IsOpen = true;
            };
            hit.MouseLeave += (s, e) =>
            {
                hoverLine.Visibility = Visibility.Collapsed;
                hoverDot.Visibility = Visibility.Collapsed;
                HideHover();
            };
            canvas.Children.Add(hit);
        }

        private static TextBlock AddText(Canvas canvas, string text, double left, double top, double width, TextAlignment alignment, Brush foreground, double fontSize, FontWeight? weight = null)
        {
            var textBlock = new TextBlock
            {
                Text = text,
                FontSize = fontSize,
                FontWeight = weight ?? FontWeights.Normal,
                Foreground = foreground,
                TextAlignment = alignment,
                IsHitTestVisible = false
            };
            if (!double.IsNaN(width)) textBlock.Width = width;
            Canvas.SetLeft(textBlock, left);
            Canvas.SetTop(textBlock, top);
            canvas.Children.Add(textBlock);
            return textBlock;
        }
    }
}
