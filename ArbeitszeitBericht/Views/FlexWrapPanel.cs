using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace ArbeitszeitBericht.Views
{
    public class FlexWrapPanel : Panel
    {
        public static readonly DependencyProperty HorizontalSpacingProperty =
            DependencyProperty.Register(nameof(HorizontalSpacing), typeof(double), typeof(FlexWrapPanel), 
                new FrameworkPropertyMetadata(8.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

        public static readonly DependencyProperty VerticalSpacingProperty =
            DependencyProperty.Register(nameof(VerticalSpacing), typeof(double), typeof(FlexWrapPanel), 
                new FrameworkPropertyMetadata(8.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

        public double HorizontalSpacing
        {
            get => (double)GetValue(HorizontalSpacingProperty);
            set => SetValue(HorizontalSpacingProperty, value);
        }

        public double VerticalSpacing
        {
            get => (double)GetValue(VerticalSpacingProperty);
            set => SetValue(VerticalSpacingProperty, value);
        }

        private struct RowDistribution
        {
            public int RowCount { get; }
            public List<int> ItemsPerRow { get; }

            public RowDistribution(int rowCount, List<int> itemsPerRow)
            {
                RowCount = rowCount;
                ItemsPerRow = itemsPerRow;
            }
        }

        private RowDistribution GetDistribution(int itemCount, int rowCount)
        {
            List<int> itemsPerRow = new List<int>();
            int baseItems = itemCount / rowCount;
            int remainder = itemCount % rowCount;

            for (int r = 0; r < rowCount; r++)
            {
                itemsPerRow.Add(baseItems + (r < remainder ? 1 : 0));
            }

            return new RowDistribution(rowCount, itemsPerRow);
        }

        private List<double> AllocateWidths(List<double> minWidths, double availableWidth)
        {
            int n = minWidths.Count;
            double[] allocated = new double[n];
            bool[] fixedWidth = new bool[n];
            int activeCount = n;
            double remainingWidth = availableWidth;

            for (int iter = 0; iter < n; iter++)
            {
                if (activeCount == 0)
                    break;

                double target = remainingWidth / activeCount;
                bool anyFixed = false;

                for (int i = 0; i < n; i++)
                {
                    if (!fixedWidth[i] && minWidths[i] > target)
                    {
                        allocated[i] = minWidths[i];
                        fixedWidth[i] = true;
                        remainingWidth -= minWidths[i];
                        activeCount--;
                        anyFixed = true;
                    }
                }

                if (!anyFixed)
                {
                    for (int i = 0; i < n; i++)
                    {
                        if (!fixedWidth[i])
                        {
                            allocated[i] = target;
                        }
                    }
                    break;
                }
            }

            return allocated.ToList();
        }

        private RowDistribution CalculateOptimalDistribution(List<UIElement> children, double availableWidth)
        {
            int n = children.Count;
            if (n == 0)
                return new RowDistribution(0, new List<int>());

            List<double> minWidths = new List<double>();
            foreach (var child in children)
            {
                child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                minWidths.Add(child.DesiredSize.Width);
            }

            for (int r = 1; r <= n; r++)
            {
                RowDistribution dist = GetDistribution(n, r);
                bool fits = true;
                int childIndex = 0;

                for (int rowIdx = 0; rowIdx < dist.RowCount; rowIdx++)
                {
                    int countInRow = dist.ItemsPerRow[rowIdx];
                    double sumMinWidthInRow = 0;

                    for (int i = 0; i < countInRow; i++)
                    {
                        if (childIndex < n)
                        {
                            sumMinWidthInRow += minWidths[childIndex++];
                        }
                    }

                    double requiredRowWidth = sumMinWidthInRow + ((countInRow - 1) * HorizontalSpacing);
                    if (requiredRowWidth > availableWidth && r < n)
                    {
                        fits = false;
                        break;
                    }
                }

                if (fits)
                {
                    return dist;
                }
            }

            return GetDistribution(n, n);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            var visibleChildren = InternalChildren.Cast<UIElement>().Where(c => c.Visibility != Visibility.Collapsed).ToList();
            if (visibleChildren.Count == 0)
                return new Size(0, 0);

            double width = availableSize.Width;
            if (double.IsInfinity(width))
            {
                double totalWidth = 0;
                double maxHeight = 0;
                foreach (var child in visibleChildren)
                {
                    child.Measure(new Size(double.PositiveInfinity, availableSize.Height));
                    totalWidth += child.DesiredSize.Width;
                    maxHeight = Math.Max(maxHeight, child.DesiredSize.Height);
                }
                totalWidth += (visibleChildren.Count - 1) * HorizontalSpacing;
                return new Size(totalWidth, maxHeight);
            }

            RowDistribution dist = CalculateOptimalDistribution(visibleChildren, width);

            int childIndex = 0;
            double totalHeight = 0;

            for (int r = 0; r < dist.RowCount; r++)
            {
                int itemsInRow = dist.ItemsPerRow[r];

                var rowChildren = new List<UIElement>();
                for (int i = 0; i < itemsInRow; i++)
                {
                    if (childIndex < visibleChildren.Count)
                    {
                        rowChildren.Add(visibleChildren[childIndex++]);
                    }
                }

                var rowMinWidths = rowChildren.Select(c => c.DesiredSize.Width).ToList();
                double rowWidthLimit = width - (itemsInRow - 1) * HorizontalSpacing;
                var allocatedWidths = AllocateWidths(rowMinWidths, rowWidthLimit);

                double maxRowHeight = 0;
                for (int i = 0; i < rowChildren.Count; i++)
                {
                    rowChildren[i].Measure(new Size(allocatedWidths[i], availableSize.Height));
                    maxRowHeight = Math.Max(maxRowHeight, rowChildren[i].DesiredSize.Height);
                }

                totalHeight += maxRowHeight;
                if (r < dist.RowCount - 1)
                    totalHeight += VerticalSpacing;
            }

            return new Size(width, totalHeight);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var visibleChildren = InternalChildren.Cast<UIElement>().Where(c => c.Visibility != Visibility.Collapsed).ToList();
            if (visibleChildren.Count == 0)
                return finalSize;

            double width = finalSize.Width;
            RowDistribution dist = CalculateOptimalDistribution(visibleChildren, width);

            int childIndex = 0;
            double currentY = 0;

            for (int r = 0; r < dist.RowCount; r++)
            {
                int itemsInRow = dist.ItemsPerRow[r];

                var rowChildren = new List<UIElement>();
                for (int i = 0; i < itemsInRow; i++)
                {
                    if (childIndex < visibleChildren.Count)
                    {
                        rowChildren.Add(visibleChildren[childIndex++]);
                    }
                }

                var rowMinWidths = rowChildren.Select(c => c.DesiredSize.Width).ToList();
                double rowWidthLimit = width - (itemsInRow - 1) * HorizontalSpacing;
                var allocatedWidths = AllocateWidths(rowMinWidths, rowWidthLimit);

                double rowHeight = 0;
                foreach (var child in rowChildren)
                {
                    rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
                }

                double currentX = 0;
                for (int i = 0; i < rowChildren.Count; i++)
                {
                    rowChildren[i].Arrange(new Rect(currentX, currentY, allocatedWidths[i], rowHeight));
                    currentX += allocatedWidths[i] + HorizontalSpacing;
                }

                currentY += rowHeight + VerticalSpacing;
            }

            return finalSize;
        }
    }
}
