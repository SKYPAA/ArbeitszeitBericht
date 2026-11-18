using ArbeitszeitBericht.Helpers;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ArbeitszeitBericht.Converters;
using ArbeitszeitBericht.Models;

namespace ArbeitszeitBericht.Views
{
    public partial class CustomMonthCalendar : UserControl
    {
        public event EventHandler<EventArgs>? SelectedRangeChanged;
        public event EventHandler<EventArgs>? DisplayDateChanged;
        public event EventHandler<DateTime>? DayOpenInEditorRequested;
        public event EventHandler<DateTime>? DayRemoveAbsenceRequested;

        private static readonly CultureInfo GermanCulture = CultureInfo.GetCultureInfo("de-DE");

        private DateTime _displayDate = DateTime.Today;
        private DateTime? _selectedStartDate = DateTime.Today;
        private DateTime? _selectedEndDate = DateTime.Today;
        private bool _isDragging = false;

        public static readonly DependencyProperty DayDetailsProperty =
            DependencyProperty.Register(nameof(DayDetails), typeof(Dictionary<DateTime, DayDetails>), typeof(CustomMonthCalendar), 
                new PropertyMetadata(null, (d, e) => (d as CustomMonthCalendar)?.BuildCalendarGrid()));

        public Dictionary<DateTime, DayDetails>? DayDetails
        {
            get => (Dictionary<DateTime, DayDetails>?)GetValue(DayDetailsProperty);
            set => SetValue(DayDetailsProperty, value);
        }

        // Public holidays (date -> name) of the displayed grid, set by the host BEFORE it assigns
        // DayDetails (whose change rebuilds the grid). Deliberately not part of DayDetails: those feed
        // the heatmaps, and a day without entries must not show up there as a 0 h day. A plain
        // property - setting it alone does not rebuild anything, so a month is built only once.
        public Dictionary<DateTime, string>? HolidayNames { get; set; }

        public DateTime DisplayDate
        {
            get => _displayDate;
            set
            {
                _displayDate = value;
                UpdateMonthYearText();
                // The host (AbsenceView) loads the new month's data in DisplayDateChanged, which
                // rebuilds the grid through the DayDetails property. Building before that as well
                // built all 42 cells twice per month change, once with the old month's data.
                int buildsBefore = _buildCount;
                DisplayDateChanged?.Invoke(this, EventArgs.Empty);
                if (_buildCount == buildsBefore)
                {
                    BuildCalendarGrid();
                }
            }
        }

        public DateTime? SelectedStartDate => _selectedStartDate;
        public DateTime? SelectedEndDate => _selectedEndDate;

        public CustomMonthCalendar()
        {
            InitializeComponent();
            SizeChanged += CustomMonthCalendar_SizeChanged;
            DisplayDate = DateTime.Today;
        }

        private void CustomMonthCalendar_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateMonthYearText();
        }

        private void UpdateMonthYearText()
        {
            if (TextMonthYear == null) return;
            var culture = GermanCulture;
            bool isNarrow = ActualWidth > 0 && ActualWidth < 250;
            TextMonthYear.Text = isNarrow
                ? _displayDate.ToString("MMM yyyy", culture)
                : _displayDate.ToString("MMMM yyyy", culture);
        }

        public void SetRange(DateTime start, DateTime end)
        {
            _selectedStartDate = start.Date;
            _selectedEndDate = end.Date;
            UpdateSelectionVisuals();
            SelectedRangeChanged?.Invoke(this, EventArgs.Empty);
        }

        // The cells of the current build. A selection change (click, every cell entered while
        // drag-selecting, right-click, SetRange) only updates the selection-dependent properties
        // of these; the full build (42 cells, each with its own context menu) runs only when the
        // month, the data or the week-number setting changes.
        private sealed class DayCell
        {
            public DayCell(DateTime date, bool isToday, Border cell, Border? fill, TextBlock dayText)
            {
                Date = date;
                IsToday = isToday;
                Cell = cell;
                Fill = fill;
                DayText = dayText;
            }

            public DateTime Date { get; }
            public bool IsToday { get; }
            public Border Cell { get; }
            public Border? Fill { get; }
            public TextBlock DayText { get; }
        }

        private readonly List<DayCell> _cells = new();
        private int _buildCount;

        private (DateTime? Min, DateTime? Max) GetSelectionBounds()
        {
            if (!_selectedStartDate.HasValue || !_selectedEndDate.HasValue) return (null, null);
            return _selectedStartDate.Value < _selectedEndDate.Value
                ? (_selectedStartDate.Value, _selectedEndDate.Value)
                : (_selectedEndDate.Value, _selectedStartDate.Value);
        }

        private void ApplyCellSelection(DayCell cell, bool isSelected)
        {
            cell.Cell.BorderThickness = new Thickness(isSelected ? 2 : (cell.IsToday ? 1.5 : 1));
            cell.Cell.BorderBrush = isSelected || cell.IsToday ? (Brush)FindResource("PrimaryBrush") : (Brush)FindResource("BorderBrush");
            cell.Cell.Background = isSelected ? (Brush)FindResource("ControlHoverBrush") : (Brush)FindResource("ControlBackgroundBrush");
            if (cell.Fill != null)
            {
                cell.Fill.Opacity = isSelected ? 0.85 : 0.65;
            }
            cell.DayText.FontWeight = isSelected || cell.IsToday ? FontWeights.Bold : FontWeights.Normal;
        }

        private void UpdateSelectionVisuals()
        {
            if (_cells.Count == 0)
            {
                BuildCalendarGrid();
                return;
            }

            var (minSelected, maxSelected) = GetSelectionBounds();
            foreach (var cell in _cells)
            {
                bool isSelected = minSelected.HasValue && maxSelected.HasValue && cell.Date >= minSelected.Value && cell.Date <= maxSelected.Value;
                ApplyCellSelection(cell, isSelected);
            }
        }

        public void BuildCalendarGrid()
        {
            if (GridDays == null) return;

            _buildCount++;
            GridDays.Children.Clear();
            _cells.Clear();

            DateTime firstOfMonth = new DateTime(DisplayDate.Year, DisplayDate.Month, 1);
            int offset = (7 + ((int)firstOfMonth.DayOfWeek - (int)DayOfWeek.Monday)) % 7;
            DateTime startDate = firstOfMonth.AddDays(-offset);

            var (minSelected, maxSelected) = GetSelectionBounds();

            bool showKw = Properties.Settings.Default.ShowCalendarWeeks;
            if (TextKwHeader != null && ColKwHeader != null && ColKwDays != null)
            {
                TextKwHeader.Visibility = showKw ? Visibility.Visible : Visibility.Collapsed;
                ColKwHeader.Width = showKw ? GridLength.Auto : new GridLength(0);
                ColKwDays.Width = showKw ? GridLength.Auto : new GridLength(0);
            }

            for (int r = 0; r < 6; r++)
            {
                if (showKw)
                {
                    DateTime thursdayDate = startDate.AddDays(r * 7 + 3);
                    int kwNumber = ISOWeek.GetWeekOfYear(thursdayDate);
                    TextBlock textKw = new TextBlock
                    {
                        Text = $"{kwNumber}",
                        FontSize = 10,
                        FontWeight = FontWeights.Bold,
                        Foreground = (Brush)FindResource("SecondaryTextBrush"),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(2, 0, 6, 0),
                        Opacity = 0.7
                    };
                    Grid.SetRow(textKw, r);
                    Grid.SetColumn(textKw, 0);
                    GridDays.Children.Add(textKw);
                }

                for (int c = 0; c < 7; c++)
                {
                    int dayIndex = r * 7 + c;
                    DateTime cellDate = startDate.AddDays(dayIndex).Date;
                    bool isCurrentMonth = cellDate.Month == DisplayDate.Month;
                    bool isSelected = minSelected.HasValue && maxSelected.HasValue && cellDate >= minSelected.Value && cellDate <= maxSelected.Value;
                    bool isToday = cellDate == DateTime.Today;

                    // BorderThickness/BorderBrush/Background depend on the selection: ApplyCellSelection.
                    Border cellBorder = new Border
                    {
                        Margin = new Thickness(2),
                        CornerRadius = new CornerRadius(6),
                        Opacity = isCurrentMonth ? 1.0 : 0.4,
                        Tag = cellDate
                    };
                    // Softer cells in the Liquid Glass material (0 = off in Solid, see Helpers/SoftCorners)
                    cellBorder.SetResourceReference(Helpers.SoftCorners.GlassMaxProperty, "GlassFieldRadius");

                    Grid cellGrid = new Grid();

                    // Check DayDetails for absence badge or work heatmap fill
                    Brush? statusFill = null;
                    string badgeText = string.Empty;
                    IconKind? badgeIcon = null;
                    string? holidayName = null;
                    HolidayNames?.TryGetValue(cellDate, out holidayName);

                    if (DayDetails != null && DayDetails.TryGetValue(cellDate, out var details))
                    {
                        if (details.IsAbsence)
                        {
                            string lower = details.PrimaryAbsence.Trim().ToLowerInvariant();
                            badgeIcon = lower switch
                            {
                                "urlaub" => IconKind.AbsenceVacation,
                                "berufsschule" or "schule" => IconKind.AbsenceSchool,
                                "krankheit" or "krank" => IconKind.AbsenceSick,
                                "freizeitausgleich" or "zeitausgleich" => IconKind.AbsenceTimeOff,
                                "feiertag" => IconKind.AbsenceHoliday,
                                _ => null
                            };

                            if (badgeIcon != null)
                            {
                                string resourceKey = lower switch
                                {
                                    "urlaub" => "AbsenceUrlaubBrush",
                                    "berufsschule" or "schule" => "AbsenceSchuleBrush",
                                    "krankheit" or "krank" => "AbsenceKrankheitBrush",
                                    "freizeitausgleich" or "zeitausgleich" => "AbsenceFreizeitBrush",
                                    "feiertag" => "AbsenceFeiertagBrush",
                                    _ => string.Empty
                                };

                                if (!string.IsNullOrEmpty(resourceKey) && TryFindResource(resourceKey) is Brush b)
                                {
                                    statusFill = b;
                                }
                            }
                        }

                        if (statusFill == null && details.Duration > TimeSpan.Zero)
                        {
                            // Work duration heatmap
                            badgeText = $"{details.Duration.TotalHours:F1}h";
                            statusFill = DayColorConverter.GetBrushForHours(details.Duration.TotalHours, details.TargetHours);
                        }
                    }

                    // A public holiday without any other status gets the "Feiertag" look of a booked one.
                    if (holidayName != null && statusFill == null && TryFindResource("AbsenceFeiertagBrush") is Brush holidayBrush)
                    {
                        statusFill = holidayBrush;
                        badgeIcon = IconKind.AbsenceHoliday;
                    }

                    Border? fillOverlay = null;
                    if (statusFill != null)
                    {
                        fillOverlay = new Border
                        {
                            Background = statusFill,
                            CornerRadius = new CornerRadius(5)
                        };
                        fillOverlay.SetResourceReference(Helpers.SoftCorners.GlassMaxProperty, "GlassFieldRadius");
                        cellGrid.Children.Add(fillOverlay);
                    }

                    // Content Stack (Day number + Badge)
                    StackPanel contentPanel = new StackPanel
                    {
                        Margin = new Thickness(4),
                        VerticalAlignment = VerticalAlignment.Stretch
                    };

                    DockPanel topHeader = new DockPanel();
                    TextBlock textDay = new TextBlock
                    {
                        Text = cellDate.Day.ToString(),
                        FontSize = 13,
                        Foreground = (Brush)FindResource("TextBrush")
                    };
                    DockPanel.SetDock(textDay, Dock.Left);
                    topHeader.Children.Add(textDay);

                    if (badgeIcon != null)
                    {
                        var iconBadge = new Icon
                        {
                            Kind = badgeIcon,
                            Width = 13,
                            Height = 13,
                            HorizontalAlignment = HorizontalAlignment.Right,
                            VerticalAlignment = VerticalAlignment.Center
                        };
                        iconBadge.SetResourceReference(Icon.FillProperty, "TextBrush");
                        DockPanel.SetDock(iconBadge, Dock.Right);
                        topHeader.Children.Add(iconBadge);
                    }
                    else if (!string.IsNullOrEmpty(badgeText))
                    {
                        TextBlock textBadge = new TextBlock
                        {
                            Text = badgeText,
                            FontSize = 11,
                            HorizontalAlignment = HorizontalAlignment.Right
                        };
                        DockPanel.SetDock(textBadge, Dock.Right);
                        topHeader.Children.Add(textBadge);
                    }

                    contentPanel.Children.Add(topHeader);

                    if (holidayName != null)
                    {
                        contentPanel.Children.Add(new TextBlock
                        {
                            Text = holidayName,
                            FontSize = 9.5,
                            Margin = new Thickness(0, 2, 0, 0),
                            TextTrimming = TextTrimming.CharacterEllipsis,
                            Foreground = (Brush)FindResource("TextBrush")
                        });
                        cellBorder.ToolTip = $"Feiertag: {holidayName}";
                    }

                    cellGrid.Children.Add(contentPanel);

                    cellBorder.Child = cellGrid;

                    var dayCell = new DayCell(cellDate, isToday, cellBorder, fillOverlay, textDay);
                    ApplyCellSelection(dayCell, isSelected);
                    _cells.Add(dayCell);

                    // Mouse Interaction
                    cellBorder.Cursor = Cursors.Hand;
                    cellBorder.MouseLeftButtonDown += (s, e) =>
                    {
                        DateTime clickedDate = (DateTime)((Border)s!).Tag;
                        if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift && _selectedStartDate.HasValue)
                        {
                            _selectedEndDate = clickedDate;
                        }
                        else
                        {
                            _selectedStartDate = clickedDate;
                            _selectedEndDate = clickedDate;
                        }
                        _isDragging = true;
                        // No CaptureMouse here: the cells now survive a selection change, and a cell
                        // holding the capture would keep MouseEnter from reaching the others, so
                        // drag-selecting would stop working. (The old full rebuild removed the
                        // captured cell at once, so there was never a capture in practice either.)
                        UpdateSelectionVisuals();
                        SelectedRangeChanged?.Invoke(this, EventArgs.Empty);
                    };

                    cellBorder.MouseEnter += (s, e) =>
                    {
                        if (_isDragging && e.LeftButton == MouseButtonState.Pressed && _selectedStartDate.HasValue)
                        {
                            DateTime hoveredDate = (DateTime)((Border)s!).Tag;
                            if (_selectedEndDate == hoveredDate) return;
                            _selectedEndDate = hoveredDate;
                            UpdateSelectionVisuals();
                            SelectedRangeChanged?.Invoke(this, EventArgs.Empty);
                        }
                    };

                    cellBorder.MouseLeftButtonUp += (s, e) =>
                    {
                        if (_isDragging)
                        {
                            _isDragging = false;
                            ((UIElement)s).ReleaseMouseCapture();
                        }
                    };

                    // Context Menu for Day Actions
                    var dayContextMenu = new ContextMenu();
                    var menuOpenEditor = new MenuItem
                    {
                        Header = "Im Editor öffnen",
                        Icon = new Icon { Kind = IconKind.Edit },
                        Tag = cellDate
                    };
                    menuOpenEditor.Click += (s, e) =>
                    {
                        if (s is MenuItem mi && mi.Tag is DateTime dt)
                        {
                            DayOpenInEditorRequested?.Invoke(this, dt);
                        }
                    };
                    dayContextMenu.Items.Add(menuOpenEditor);
                    dayContextMenu.Items.Add(new Separator());

                    var menuRemoveAbsence = new MenuItem
                    {
                        Header = "Abwesenheit entfernen",
                        Icon = new Icon { Kind = IconKind.Delete },
                        Tag = cellDate
                    };
                    menuRemoveAbsence.Click += (s, e) =>
                    {
                        if (s is MenuItem mi && mi.Tag is DateTime dt)
                        {
                            DayRemoveAbsenceRequested?.Invoke(this, dt);
                        }
                    };
                    dayContextMenu.Items.Add(menuRemoveAbsence);

                    cellBorder.ContextMenu = dayContextMenu;
                    cellBorder.MouseRightButtonDown += (s, e) =>
                    {
                        DateTime rightClickedDate = (DateTime)((Border)s!).Tag;
                        // If the right-clicked date is not already inside the active selection, select it
                        // (the selection as it is now - the cells outlive selection changes).
                        var (selMin, selMax) = GetSelectionBounds();
                        if (!selMin.HasValue || !selMax.HasValue || rightClickedDate < selMin.Value || rightClickedDate > selMax.Value)
                        {
                            _selectedStartDate = rightClickedDate;
                            _selectedEndDate = rightClickedDate;
                            UpdateSelectionVisuals();
                            SelectedRangeChanged?.Invoke(this, EventArgs.Empty);
                        }
                    };

                    Grid.SetRow(cellBorder, r);
                    Grid.SetColumn(cellBorder, c + 1);
                    GridDays.Children.Add(cellBorder);
                }
            }
        }

        private void ButtonPrevMonth_Click(object sender, RoutedEventArgs e)
        {
            DisplayDate = DisplayDate.AddMonths(-1);
        }

        private void ButtonNextMonth_Click(object sender, RoutedEventArgs e)
        {
            DisplayDate = DisplayDate.AddMonths(1);
        }

        private void ButtonToday_Click(object sender, RoutedEventArgs e)
        {
            DisplayDate = DateTime.Today;
            SetRange(DateTime.Today, DateTime.Today);
        }
    }
}
