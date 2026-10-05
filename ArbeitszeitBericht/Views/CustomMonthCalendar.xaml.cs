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

        public DateTime DisplayDate
        {
            get => _displayDate;
            set
            {
                _displayDate = value;
                UpdateMonthYearText();
                BuildCalendarGrid();
                DisplayDateChanged?.Invoke(this, EventArgs.Empty);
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
            var culture = new CultureInfo("de-DE");
            bool isNarrow = ActualWidth > 0 && ActualWidth < 250;
            TextMonthYear.Text = isNarrow
                ? _displayDate.ToString("MMM yyyy", culture)
                : _displayDate.ToString("MMMM yyyy", culture);
        }

        public void SetRange(DateTime start, DateTime end)
        {
            _selectedStartDate = start.Date;
            _selectedEndDate = end.Date;
            BuildCalendarGrid();
            SelectedRangeChanged?.Invoke(this, EventArgs.Empty);
        }

        public void BuildCalendarGrid()
        {
            if (GridDays == null) return;

            GridDays.Children.Clear();

            DateTime firstOfMonth = new DateTime(DisplayDate.Year, DisplayDate.Month, 1);
            int offset = (7 + ((int)firstOfMonth.DayOfWeek - (int)DayOfWeek.Monday)) % 7;
            DateTime startDate = firstOfMonth.AddDays(-offset);

            DateTime? minSelected = null;
            DateTime? maxSelected = null;

            if (_selectedStartDate.HasValue && _selectedEndDate.HasValue)
            {
                minSelected = _selectedStartDate.Value < _selectedEndDate.Value ? _selectedStartDate.Value : _selectedEndDate.Value;
                maxSelected = _selectedStartDate.Value > _selectedEndDate.Value ? _selectedStartDate.Value : _selectedEndDate.Value;
            }

            bool showKw = Properties.Settings.Default.ShowCalendarWeeks;
            if (TextKwHeader != null && ColKwHeader != null && ColKwDays != null)
            {
                TextKwHeader.Visibility = showKw ? Visibility.Visible : Visibility.Collapsed;
                ColKwHeader.Width = showKw ? GridLength.Auto : new GridLength(0);
                ColKwDays.Width = showKw ? GridLength.Auto : new GridLength(0);
            }

            var culture = new CultureInfo("de-DE");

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

                    Border cellBorder = new Border
                    {
                        Margin = new Thickness(2),
                        CornerRadius = new CornerRadius(6),
                        BorderThickness = new Thickness(isSelected ? 2 : (isToday ? 1.5 : 1)),
                        BorderBrush = isSelected ? (Brush)FindResource("PrimaryBrush") : (isToday ? (Brush)FindResource("PrimaryBrush") : (Brush)FindResource("BorderBrush")),
                        Background = isSelected ? (Brush)FindResource("ControlHoverBrush") : (Brush)FindResource("ControlBackgroundBrush"),
                        Opacity = isCurrentMonth ? 1.0 : 0.4,
                        Tag = cellDate
                    };
                    // Softer cells in the Liquid Glass material (0 = off in Solid, see Helpers/SoftCorners)
                    cellBorder.SetResourceReference(Helpers.SoftCorners.GlassMaxProperty, "GlassFieldRadius");

                    Grid cellGrid = new Grid();

                    // Check DayDetails for absence badge or work heatmap fill
                    Brush? statusFill = null;
                    string badgeText = string.Empty;

                    if (DayDetails != null && DayDetails.TryGetValue(cellDate, out var details))
                    {
                        if (details.IsAbsence)
                        {
                            string lower = details.PrimaryAbsence.Trim().ToLowerInvariant();
                            badgeText = lower switch
                            {
                                "urlaub" => "🌴",
                                "berufsschule" or "schule" => "🏫",
                                "krankheit" or "krank" => "🏥",
                                "freizeitausgleich" or "zeitausgleich" => "🏖️",
                                "feiertag" => "🎉",
                                _ => string.Empty
                            };

                            if (!string.IsNullOrEmpty(badgeText))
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

                    if (statusFill != null)
                    {
                        Border fillOverlay = new Border
                        {
                            Background = statusFill,
                            Opacity = isSelected ? 0.85 : 0.65,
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
                        FontWeight = isSelected || isToday ? FontWeights.Bold : FontWeights.Normal,
                        FontSize = 13,
                        Foreground = (Brush)FindResource("TextBrush")
                    };
                    DockPanel.SetDock(textDay, Dock.Left);
                    topHeader.Children.Add(textDay);

                    if (!string.IsNullOrEmpty(badgeText))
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
                    cellGrid.Children.Add(contentPanel);

                    cellBorder.Child = cellGrid;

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
                        ((UIElement)s).CaptureMouse();
                        BuildCalendarGrid();
                        SelectedRangeChanged?.Invoke(this, EventArgs.Empty);
                    };

                    cellBorder.MouseEnter += (s, e) =>
                    {
                        if (_isDragging && e.LeftButton == MouseButtonState.Pressed && _selectedStartDate.HasValue)
                        {
                            DateTime hoveredDate = (DateTime)((Border)s!).Tag;
                            _selectedEndDate = hoveredDate;
                            BuildCalendarGrid();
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
                        Header = "✏️ Im Editor öffnen",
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
                        Header = "🗑️ Abwesenheit entfernen",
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
                        if (!minSelected.HasValue || !maxSelected.HasValue || rightClickedDate < minSelected.Value || rightClickedDate > maxSelected.Value)
                        {
                            _selectedStartDate = rightClickedDate;
                            _selectedEndDate = rightClickedDate;
                            BuildCalendarGrid();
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
