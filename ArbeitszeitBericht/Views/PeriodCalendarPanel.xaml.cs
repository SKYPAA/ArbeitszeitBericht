using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ArbeitszeitBericht.Converters;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;

namespace ArbeitszeitBericht.Views
{
    public sealed class PeriodRangeEventArgs(DateTime from, DateTime to) : EventArgs
    {
        public DateTime From { get; } = from;
        public DateTime To { get; } = to;
    }

    /// <summary>
    /// The period picker of the dashboard in "Kalender" mode (see PeriodSelection). It looks like the Abwesenheiten
    /// calendar and zooms like the standard Windows calendar: days, then (click the title) the 12 months of a year, then
    /// (click the year) the years of a decade. A selection is only reported (<see cref="PeriodSelected"/>) when it is
    /// final - the mouse button is released, a KW number or a quick button is clicked - never per cell while dragging,
    /// because every report reloads the dashboard.
    /// </summary>
    public partial class PeriodCalendarPanel : UserControl
    {
        /// <summary>A selection was made by the user (day, week, month, year or a dragged range).</summary>
        public event EventHandler<PeriodRangeEventArgs>? PeriodSelected;

        /// <summary>The user asked for everything up to today; the host knows the earliest entry.</summary>
        public event EventHandler? AllRequested;

        /// <summary>The "Heute" button: the host jumps to the period of today (it keeps the kind of the current one).</summary>
        public event EventHandler? TodayRequested;

        /// <summary>The month shown changed; the host loads the heatmap data of <see cref="DisplayMonth"/>.</summary>
        public event EventHandler? DisplayMonthChanged;

        /// <summary>A day was double-clicked or chosen in its context menu: open it in the editor.</summary>
        public event EventHandler<DateTime>? DayOpenRequested;

        private enum ViewMode { Days, Months, Years }

        private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

        private ViewMode _mode = ViewMode.Days;
        private DateTime _display = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        private int _navYear = DateTime.Today.Year;      // the year of the month view
        private int _navDecade = DateTime.Today.Year / 10 * 10; // the first year of the year view's decade
        private DateTime _selFrom = DateTime.Today;
        private DateTime _selTo = DateTime.Today;
        private DateTime? _anchor = DateTime.Today;
        private bool _dragging;

        // How much a day cell shows, by the room it has (CalendarCellDetail): 0 = the number, 1 = + hours / absence icon,
        // 2 = + holiday name, 3 = + main project, project color strip, absence name and the weekly sums in the KW column.
        private int _detail;

        private Dictionary<DateTime, DayDetails>? _details;
        private Dictionary<DateTime, string>? _holidays;

        private sealed class DayCell(DateTime date, bool isToday, Border cell, Border? fill, TextBlock text)
        {
            public DateTime Date { get; } = date;
            public bool IsToday { get; } = isToday;
            public Border Cell { get; } = cell;
            public Border? Fill { get; } = fill;
            public TextBlock Text { get; } = text;
        }

        private sealed class WeekCell(DateTime monday, TextBlock text)
        {
            public DateTime Monday { get; } = monday;
            public TextBlock Text { get; } = text;
        }

        private readonly List<DayCell> _cells = new();
        private readonly List<WeekCell> _weekCells = new();

        // One context menu for all 42 cells (a menu per cell would be built 42 times per month); the date it
        // acts on is the one of the cell that was right-clicked last.
        private readonly ContextMenu _dayMenu = new();
        private DateTime _menuDate = DateTime.Today;

        public PeriodCalendarPanel()
        {
            InitializeComponent();

            var openEditor = new MenuItem { Header = "Im Editor öffnen", Icon = new Icon { Kind = IconKind.Edit } };
            openEditor.Click += (s, e) => DayOpenRequested?.Invoke(this, _menuDate);
            _dayMenu.Items.Add(openEditor);

            MouseLeave += (s, e) =>
            {
                // Dragged out of the panel: what is selected so far is the selection.
                if (_dragging) CommitDrag();
            };
            PreviewMouseWheel += PeriodCalendarPanel_PreviewMouseWheel;
            Root.SizeChanged += (s, e) => UpdateFooterPlacement();

            UpdateHeader();
            UpdateRangeText();
            BuildGrid();
        }

        /// <summary>The first day of the month the day grid shows.</summary>
        public DateTime DisplayMonth => _display;

        /// <summary>
        /// Moves the selection shown, without reporting it (the host just changed the period itself: stepper
        /// key, Heute, startup). <paramref name="ensureMonthVisible"/>: also show its first day's month in the
        /// day view. The host passes false while echoing a selection the user just made here, so the grid does
        /// not jump (or leave the month view) under the mouse.
        /// </summary>
        public void SetSelection(DateTime from, DateTime to, bool ensureMonthVisible)
        {
            from = from.Date;
            to = to.Date;
            if (to < from) (from, to) = (to, from);

            // The echo of the user's own selection keeps the anchor Shift+click extends from.
            if (from != _selFrom || to != _selTo) _anchor = from;
            _selFrom = from;
            _selTo = to;

            if (ensureMonthVisible)
            {
                if (_mode != ViewMode.Days) SetMode(ViewMode.Days);
                if (from.Year != _display.Year || from.Month != _display.Month)
                {
                    SetDisplay(new DateTime(from.Year, from.Month, 1), raise: true);
                }
                else
                {
                    UpdateSelectionVisuals();
                }
            }
            else if (_mode == ViewMode.Days)
            {
                UpdateSelectionVisuals();
            }
            else
            {
                UpdatePickerVisuals();
            }
            UpdateRangeText();
        }

        /// <summary>
        /// The heatmap data of <see cref="DisplayMonth"/> and the public holidays around it. Always a fresh
        /// dictionary: this rebuilds the day grid (the cells are not touched by anything else).
        /// </summary>
        public void SetData(Dictionary<DateTime, DayDetails>? details, Dictionary<DateTime, string>? holidays)
        {
            _details = details;
            _holidays = holidays;
            if (_mode == ViewMode.Days) BuildGrid();
        }

        // The quick buttons and the range text sit under the day grid. A wide and short panel (the calendar on top of a
        // narrow dashboard, resized by the user) would leave the grid only a few rows of pixels, so there they move to a
        // column at the right. The rule uses the panel's own size, and the panel is at least as tall as its host, so
        // moving the footer cannot flip the rule back.
        private bool _footerOnSide;

        private void UpdateFooterPlacement()
        {
            bool side = Root.ActualWidth >= 500 && Root.ActualHeight < 430;
            if (side == _footerOnSide) return;
            _footerOnSide = side;

            Grid.SetRow(FooterPanel, side ? 0 : 3);
            Grid.SetRowSpan(FooterPanel, side ? 4 : 1);
            Grid.SetColumn(FooterPanel, side ? 1 : 0);
            Grid.SetColumnSpan(FooterPanel, side ? 1 : 2);
            FooterPanel.Margin = side ? new Thickness(14, 0, 0, 0) : new Thickness(0, 10, 0, 0);
            FooterPanel.Width = side ? 130 : double.NaN;

            PanelQuick.Columns = side ? 1 : 4;
            PanelQuick.Rows = side ? 4 : 1;
            foreach (var button in PanelQuick.Children.OfType<Button>())
            {
                bool last = ReferenceEquals(button, PanelQuick.Children[PanelQuick.Children.Count - 1]);
                button.Margin = side ? new Thickness(0, 0, 0, last ? 0 : 6) : new Thickness(0, 0, last ? 0 : 4, 0);
            }
        }

        // --- Header and modes ---

        private void SetMode(ViewMode mode)
        {
            _mode = mode;
            GridDays.Visibility = mode == ViewMode.Days ? Visibility.Visible : Visibility.Collapsed;
            GridWeekdays.Visibility = mode == ViewMode.Days ? Visibility.Visible : Visibility.Collapsed;
            GridPicker.Visibility = mode == ViewMode.Days ? Visibility.Collapsed : Visibility.Visible;
            UpdateHeader();

            if (mode == ViewMode.Days) BuildGrid();
            else BuildPicker();
        }

        private void UpdateHeader()
        {
            if (TextTitle == null) return;

            switch (_mode)
            {
                case ViewMode.Days:
                    TextTitle.Text = _display.ToString("MMMM yyyy", German);
                    ButtonTitle.ToolTip = "Monate dieses Jahres anzeigen";
                    ButtonTitle.IsHitTestVisible = true;
                    ButtonPrev.ToolTip = "Vorheriger Monat";
                    ButtonNext.ToolTip = "Nächster Monat";
                    break;
                case ViewMode.Months:
                    TextTitle.Text = _navYear.ToString(German);
                    ButtonTitle.ToolTip = "Jahre dieses Jahrzehnts anzeigen";
                    ButtonTitle.IsHitTestVisible = true;
                    ButtonPrev.ToolTip = "Vorheriges Jahr";
                    ButtonNext.ToolTip = "Nächstes Jahr";
                    break;
                default:
                    TextTitle.Text = $"{_navDecade} – {_navDecade + 9}";
                    ButtonTitle.ToolTip = null;
                    ButtonTitle.IsHitTestVisible = false;
                    ButtonPrev.ToolTip = "Vorheriges Jahrzehnt";
                    ButtonNext.ToolTip = "Nächstes Jahrzehnt";
                    break;
            }
        }

        private void UpdateRangeText()
        {
            if (TextRange == null) return;
            if (_selFrom == _selTo)
            {
                TextRange.Text = _selFrom.ToString("dddd, dd.MM.yyyy", German);
            }
            else
            {
                int days = (_selTo - _selFrom).Days + 1;
                TextRange.Text = $"{_selFrom:dd.MM.yyyy} – {_selTo:dd.MM.yyyy} · {days} Tage";
            }
        }

        private void SetDisplay(DateTime month, bool raise)
        {
            _display = new DateTime(month.Year, month.Month, 1);
            // The old month's colors must not show on the new month's days while its data loads.
            _details = null;
            _holidays = null;
            UpdateHeader();
            if (_mode == ViewMode.Days) BuildGrid();
            if (raise) DisplayMonthChanged?.Invoke(this, EventArgs.Empty);
        }

        private void ButtonTitle_Click(object sender, RoutedEventArgs e)
        {
            // Zoom out, like the standard calendar: the days of a month -> the months of a year -> the years of a decade.
            if (_mode == ViewMode.Days)
            {
                _navYear = _display.Year;
                SetMode(ViewMode.Months);
            }
            else if (_mode == ViewMode.Months)
            {
                _navDecade = _navYear / 10 * 10;
                SetMode(ViewMode.Years);
            }
        }

        private void ButtonPrev_Click(object sender, RoutedEventArgs e) => Navigate(-1);

        private void ButtonNext_Click(object sender, RoutedEventArgs e) => Navigate(1);

        private void ButtonToday_Click(object sender, RoutedEventArgs e) => TodayRequested?.Invoke(this, EventArgs.Empty);

        private void Navigate(int direction)
        {
            switch (_mode)
            {
                case ViewMode.Days:
                    SetDisplay(_display.AddMonths(direction), raise: true);
                    break;
                case ViewMode.Months:
                    _navYear = Math.Clamp(_navYear + direction, 1900, 2999);
                    UpdateHeader();
                    BuildPicker();
                    break;
                default:
                    _navDecade = Math.Clamp(_navDecade + 10 * direction, 1900, 2990);
                    UpdateHeader();
                    BuildPicker();
                    break;
            }
        }

        private void PeriodCalendarPanel_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (e.Delta == 0) return;

            // In a window too short for the whole calendar the wheel scrolls it instead (its host is a ScrollViewer).
            DependencyObject? parent = VisualTreeHelper.GetParent(this);
            while (parent != null && parent is not ScrollViewer) parent = VisualTreeHelper.GetParent(parent);
            if (parent is ScrollViewer { ScrollableHeight: > 0 }) return;

            e.Handled = true;
            Navigate(e.Delta > 0 ? -1 : 1);
        }

        // --- Day grid ---

        private static string? AbsenceBrushKey(string lowerName) => lowerName switch
        {
            "urlaub" => "AbsenceUrlaubBrush",
            "berufsschule" or "schule" => "AbsenceSchuleBrush",
            "krankheit" or "krank" => "AbsenceKrankheitBrush",
            "freizeitausgleich" or "zeitausgleich" => "AbsenceFreizeitBrush",
            "feiertag" => "AbsenceFeiertagBrush",
            _ => null
        };

        private static IconKind? AbsenceIcon(string lowerName) => lowerName switch
        {
            "urlaub" => IconKind.AbsenceVacation,
            "berufsschule" or "schule" => IconKind.AbsenceSchool,
            "krankheit" or "krank" => IconKind.AbsenceSick,
            "freizeitausgleich" or "zeitausgleich" => IconKind.AbsenceTimeOff,
            "feiertag" => IconKind.AbsenceHoliday,
            _ => null
        };

        // The panel fills whatever room it gets, so the cells are anything from ~35 px (docked in a medium window)
        // to 100 px (a wide one). What a cell shows follows its size (CalendarCellDetail.Resolve holds the thresholds
        // and the band around each of them: changing the level rebuilds the 42 cells, and a vertical scroll bar of the
        // host takes ~17 px of width when it appears, so going up needs a few pixels more than staying does).
        private void GridDays_SizeChanged(object sender, SizeChangedEventArgs e) => UpdateDetailLevel();

        private void UpdateDetailLevel()
        {
            if (GridDays.ActualWidth <= 0 || GridDays.ActualHeight <= 0) return;

            double cellWidth = (GridDays.ActualWidth - CalendarCellDetail.KwColumnWidthFor(_detail)) / 7;
            double cellHeight = GridDays.ActualHeight / 6;

            int level = CalendarCellDetail.Resolve(_detail, cellWidth, cellHeight);
            if (level == _detail) return;

            _detail = level;
            ApplyKwColumnWidth();
            if (_mode == ViewMode.Days) BuildGrid();
        }

        // The KW column is wider while it shows the weekly sums (level 3); the weekday header must stay above the cells.
        private void ApplyKwColumnWidth()
        {
            var width = new GridLength(CalendarCellDetail.KwColumnWidthFor(_detail));
            GridDays.ColumnDefinitions[0].Width = width;
            GridWeekdays.ColumnDefinitions[0].Width = width;
        }

        private void BuildGrid()
        {
            if (GridDays == null) return;

            GridDays.Children.Clear();
            _cells.Clear();
            _weekCells.Clear();

            int offset = (7 + ((int)_display.DayOfWeek - (int)DayOfWeek.Monday)) % 7;
            DateTime start = _display.AddDays(-offset);

            for (int r = 0; r < 6; r++)
            {
                // KW cell: a click selects the whole week.
                DateTime monday = start.AddDays(r * 7);
                int kw = ISOWeek.GetWeekOfYear(monday.AddDays(3));
                var kwText = new TextBlock
                {
                    Text = kw.ToString(),
                    FontSize = 10,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Opacity = 0.8
                };
                kwText.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");

                string kwTooltip = $"KW {kw} auswählen";
                UIElement kwContent = kwText;
                var week = _detail >= 3 ? CalendarCellDetail.WeekSum(_details, monday) : null;
                if (week != null)
                {
                    // The number, and under it what the week added up to (worked hours, difference to the target).
                    var sums = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                    sums.Children.Add(kwText);

                    var hours = new TextBlock
                    {
                        Text = $"{week.Value.Work.TotalHours:F1}h",
                        FontSize = 10,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Margin = new Thickness(0, 3, 0, 0)
                    };
                    hours.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
                    sums.Children.Add(hours);

                    bool zero = week.Value.Delta.Duration() < TimeSpan.FromMinutes(1);
                    var delta = new TextBlock
                    {
                        Text = zero ? "±0:00" : LiveTracker.FormatDuration(week.Value.Delta, signed: true),
                        FontSize = 10,
                        HorizontalAlignment = HorizontalAlignment.Center
                    };
                    delta.SetResourceReference(TextBlock.ForegroundProperty, !zero && week.Value.Delta < TimeSpan.Zero ? "ErrorBrush" : "SecondaryTextBrush");
                    sums.Children.Add(delta);

                    kwContent = sums;
                    kwTooltip += $"\n{TimeHelper.FormatTimeSpan(week.Value.Work)} h gearbeitet, {(zero ? "±0:00" : LiveTracker.FormatDuration(week.Value.Delta, signed: true))} zum Soll";
                }

                var kwCell = new Border
                {
                    Margin = new Thickness(2, 2, 6, 2),
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    Tag = monday,
                    ToolTip = kwTooltip,
                    Child = kwContent
                };
                kwCell.MouseLeftButtonDown += KwCell_MouseLeftButtonDown;
                Grid.SetRow(kwCell, r);
                Grid.SetColumn(kwCell, 0);
                GridDays.Children.Add(kwCell);
                _weekCells.Add(new WeekCell(monday, kwText));

                for (int c = 0; c < 7; c++)
                {
                    DateTime date = start.AddDays(r * 7 + c).Date;
                    GridDays.Children.Add(BuildDayCell(date, r, c));
                }
            }

            UpdateSelectionVisuals();
        }

        private Border BuildDayCell(DateTime date, int row, int column)
        {
            bool inMonth = date.Month == _display.Month;

            var cell = new Border
            {
                Margin = new Thickness(2),
                CornerRadius = new CornerRadius(6),
                Opacity = inMonth ? 1.0 : 0.4,
                Cursor = Cursors.Hand,
                Tag = date,
                ContextMenu = _dayMenu
            };
            cell.SetResourceReference(Helpers.SoftCorners.GlassMaxProperty, "GlassFieldRadius");

            var content = new Grid();

            // Heat color (work hours), an absence color or the public-holiday color; the day number sits on it.
            Brush? fillBrush = null;
            IconKind? badgeIcon = null;
            string badgeText = string.Empty;
            string tooltip = date.ToString("ddd, dd.MM.yyyy", German);
            string? holiday = null;
            _holidays?.TryGetValue(date, out holiday);
            DayDetails? dayDetails = null;

            if (_details != null && _details.TryGetValue(date, out var details))
            {
                dayDetails = details;
                if (details.IsAbsence)
                {
                    string lower = details.PrimaryAbsence.Trim().ToLowerInvariant();
                    badgeIcon = AbsenceIcon(lower);
                    string? key = AbsenceBrushKey(lower);
                    if (key != null && TryFindResource(key) is Brush absenceBrush) fillBrush = absenceBrush;
                    tooltip += $" – {details.PrimaryAbsence}";
                }

                if (fillBrush == null && details.Duration > TimeSpan.Zero)
                {
                    fillBrush = DayColorConverter.GetBrushForHours(details.Duration.TotalHours, details.TargetHours);
                    badgeText = $"{details.Duration.TotalHours:F1}h";
                    tooltip += $" – {TimeHelper.FormatTimeSpan(details.Duration)} h";
                }

                // What the day was spent on, and how it stands against the target (whatever the cell has room for).
                foreach (var project in details.Projects.Take(6))
                {
                    tooltip += $"\n{project.Name}: {TimeHelper.FormatTimeSpan(project.Duration)} h";
                }
                if (details.Projects.Count > 6) tooltip += $"\n… und {details.Projects.Count - 6} weitere";
                if (details.Duration > TimeSpan.Zero)
                {
                    tooltip += $"\nZum Soll: {LiveTracker.FormatDuration(details.Delta, signed: true)} h";
                }
            }

            if (holiday != null)
            {
                tooltip += $" – Feiertag: {holiday}";
                if (fillBrush == null && TryFindResource("AbsenceFeiertagBrush") is Brush holidayBrush)
                {
                    fillBrush = holidayBrush;
                    badgeIcon = IconKind.AbsenceHoliday;
                }
            }

            Border? fill = null;
            if (fillBrush != null)
            {
                fill = new Border { Background = fillBrush, CornerRadius = new CornerRadius(5), IsHitTestVisible = false };
                fill.SetResourceReference(Helpers.SoftCorners.GlassMaxProperty, "GlassFieldRadius");
                content.Children.Add(fill);
            }

            var stack = new StackPanel { Margin = new Thickness(4), VerticalAlignment = VerticalAlignment.Stretch, IsHitTestVisible = false };
            var header = new DockPanel();

            var text = new TextBlock { Text = date.Day.ToString(), FontSize = 13 };
            text.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            DockPanel.SetDock(text, Dock.Left);
            header.Children.Add(text);

            if (_detail >= 1)
            {
                if (badgeIcon != null)
                {
                    var icon = new Icon { Kind = badgeIcon, Width = 13, Height = 13, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                    icon.SetResourceReference(Icon.FillProperty, "TextBrush");
                    DockPanel.SetDock(icon, Dock.Right);
                    header.Children.Add(icon);
                }
                else if (badgeText.Length > 0)
                {
                    var hours = new TextBlock { Text = badgeText, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Right };
                    hours.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
                    DockPanel.SetDock(hours, Dock.Right);
                    header.Children.Add(hours);
                }
            }
            stack.Children.Add(header);

            // One line under the number: the holiday name, else (level 3) the day's main project, else the absence's name.
            bool hasProjects = _detail >= 3 && dayDetails != null && dayDetails.Projects.Count > 0;
            if (holiday != null && _detail >= 2)
            {
                var name = new TextBlock { Text = holiday, FontSize = 9.5, Margin = new Thickness(0, 2, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
                name.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
                stack.Children.Add(name);
            }
            else if (hasProjects)
            {
                stack.Children.Add(BuildProjectLine(dayDetails!));
            }
            else if (_detail >= 3 && dayDetails is { IsAbsence: true })
            {
                var label = new TextBlock { Text = dayDetails.PrimaryAbsence, FontSize = 10, Margin = new Thickness(0, 3, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
                label.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
                stack.Children.Add(label);
            }

            content.Children.Add(stack);
            if (hasProjects) content.Children.Add(BuildProjectStrip(dayDetails!));
            cell.Child = content;
            cell.ToolTip = tooltip;

            cell.MouseLeftButtonDown += DayCell_MouseLeftButtonDown;
            cell.MouseEnter += DayCell_MouseEnter;
            cell.MouseLeftButtonUp += (s, e) => { if (_dragging) CommitDrag(); };
            cell.MouseRightButtonDown += (s, e) => _menuDate = (DateTime)((Border)s).Tag;

            Grid.SetRow(cell, row);
            Grid.SetColumn(cell, column + 1);

            var dayCell = new DayCell(date, date == DateTime.Today, cell, fill, text);
            _cells.Add(dayCell);
            return cell;
        }

        // "Reporting +2": the project with the most time of the day, and how many others there were (the count keeps
        // its place when a long name is cut off, so it is a TextBlock of its own).
        private static UIElement BuildProjectLine(DayDetails details)
        {
            var line = new DockPanel { Margin = new Thickness(0, 3, 0, 0) };

            if (details.Projects.Count > 1)
            {
                var more = new TextBlock { Text = $"+{details.Projects.Count - 1}", FontSize = 10, Margin = new Thickness(3, 0, 0, 0) };
                more.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
                DockPanel.SetDock(more, Dock.Right);
                line.Children.Add(more);
            }

            var name = new TextBlock { Text = details.Projects[0].Name, FontSize = 10, TextTrimming = TextTrimming.CharacterEllipsis };
            name.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            line.Children.Add(name);
            return line;
        }

        // A thin bar along the bottom of the cell, one segment per project in its chart color, as wide as its share of the
        // day's work. The five largest projects get a segment each, the rest share the neutral "other" color.
        private static UIElement BuildProjectStrip(DayDetails details)
        {
            const int Segments = 5;
            var shares = new List<(Brush Brush, double Weight)>();
            double rest = 0;
            for (int i = 0; i < details.Projects.Count; i++)
            {
                var project = details.Projects[i];
                if (project.Duration <= TimeSpan.Zero) continue;
                if (i < Segments || details.Projects.Count == Segments + 1) shares.Add((ProjectColors.ForName(project.Name), project.Duration.TotalHours));
                else rest += project.Duration.TotalHours;
            }
            if (rest > 0) shares.Add((ProjectColors.Other, rest));

            var strip = new Grid { Height = 5, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(5, 0, 5, 5), IsHitTestVisible = false };
            for (int i = 0; i < shares.Count; i++)
            {
                strip.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(shares[i].Weight, GridUnitType.Star) });
                bool first = i == 0, last = i == shares.Count - 1;
                var segment = new Border
                {
                    Background = shares[i].Brush,
                    Margin = new Thickness(first ? 0 : 1, 0, 0, 0),
                    CornerRadius = new CornerRadius(first ? 2.5 : 0, last ? 2.5 : 0, last ? 2.5 : 0, first ? 2.5 : 0)
                };
                Grid.SetColumn(segment, i);
                strip.Children.Add(segment);
            }
            return strip;
        }

        // Only these properties depend on the selection, so a click or a drag step does not rebuild the grid.
        private void UpdateSelectionVisuals()
        {
            foreach (var c in _cells)
            {
                bool selected = c.Date >= _selFrom && c.Date <= _selTo;

                c.Cell.BorderThickness = new Thickness(selected ? 2 : (c.IsToday ? 1.5 : 1));
                c.Cell.SetResourceReference(Border.BorderBrushProperty, selected || c.IsToday ? "PrimaryBrush" : "BorderBrush");
                c.Cell.SetResourceReference(Border.BackgroundProperty, selected ? "ControlHoverBrush" : "ControlBackgroundBrush");
                if (c.Fill != null) c.Fill.Opacity = selected ? 0.85 : 0.65;
                c.Text.FontWeight = selected || c.IsToday ? FontWeights.Bold : FontWeights.Normal;
            }

            foreach (var w in _weekCells)
            {
                bool wholeWeek = _selFrom == w.Monday && _selTo == w.Monday.AddDays(6);
                w.Text.FontWeight = wholeWeek ? FontWeights.ExtraBold : FontWeights.Bold;
                w.Text.Opacity = wholeWeek ? 1 : 0.8;
                w.Text.SetResourceReference(TextBlock.ForegroundProperty, wholeWeek ? "PrimaryBrush" : "SecondaryTextBrush");
            }
        }

        // --- Month and year view ---

        // One tile of the month view (a month of _navYear) or of the year view (the 10 years of the decade plus the last
        // one before and the first one after it, dimmed - like the standard calendar), with the days it stands for.
        private sealed class PickTile(DateTime start, DateTime end, bool isToday, Border border, TextBlock text)
        {
            public DateTime Start { get; } = start;
            public DateTime End { get; } = end;
            public bool IsToday { get; } = isToday;
            public Border Border { get; } = border;
            public TextBlock Text { get; } = text;
            public bool Hover { get; set; }
        }

        private readonly List<PickTile> _tiles = new();
        private PickTile? _pickAnchor;

        private void BuildPicker()
        {
            if (GridPicker == null) return;
            GridPicker.Children.Clear();
            _tiles.Clear();
            _pickAnchor = null;

            for (int i = 0; i < 12; i++)
            {
                DateTime start, end;
                string label;
                bool dimmed = false;

                if (_mode == ViewMode.Months)
                {
                    (start, end) = PeriodSelection.MonthContaining(new DateTime(_navYear, i + 1, 1));
                    label = German.DateTimeFormat.AbbreviatedMonthNames[i].TrimEnd('.');
                }
                else
                {
                    int year = _navDecade - 1 + i;
                    (start, end) = PeriodSelection.YearContaining(new DateTime(year, 1, 1));
                    label = year.ToString(German);
                    dimmed = i == 0 || i == 11;
                }

                var tile = new Border
                {
                    Margin = new Thickness(3),
                    CornerRadius = new CornerRadius(8),
                    Cursor = Cursors.Hand,
                    Opacity = dimmed ? 0.45 : 1.0,
                    Background = Brushes.Transparent, // hit-testable; the visuals below replace it with the theme brush
                    ToolTip = _mode == ViewMode.Months
                        ? "Klick oder ziehen: Monate auswählen · Doppelklick: Tage anzeigen"
                        : "Klick oder ziehen: Jahre auswählen · Doppelklick: Monate anzeigen"
                };
                tile.SetResourceReference(Helpers.SoftCorners.GlassMaxProperty, "GlassFieldRadius");

                var text = new TextBlock
                {
                    Text = label,
                    FontSize = 14,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    IsHitTestVisible = false
                };
                text.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
                tile.Child = text;

                var pick = new PickTile(start, end, DateTime.Today >= start && DateTime.Today <= end, tile, text);
                tile.Tag = pick;
                tile.MouseLeftButtonDown += PickTile_MouseLeftButtonDown;
                tile.MouseEnter += PickTile_MouseEnter;
                tile.MouseLeave += (s, e) => { pick.Hover = false; ApplyTileVisual(pick); };
                tile.MouseLeftButtonUp += (s, e) => { if (_dragging) CommitDrag(); };

                Grid.SetRow(tile, i / 3);
                Grid.SetColumn(tile, i % 3);
                GridPicker.Children.Add(tile);
                _tiles.Add(pick);
            }

            UpdatePickerVisuals();
        }

        // Like a day cell: selected = completely inside the selection (2 px border + hover fill), a thin border when the
        // selection only touches the tile or it holds today.
        private void ApplyTileVisual(PickTile t)
        {
            bool selected = t.Start >= _selFrom && t.End <= _selTo;
            bool touched = !selected && t.Start <= _selTo && t.End >= _selFrom;

            t.Border.BorderThickness = new Thickness(selected ? 2 : (touched || t.IsToday ? 1.5 : 1));
            t.Border.SetResourceReference(Border.BorderBrushProperty, selected || touched || t.IsToday ? "PrimaryBrush" : "BorderBrush");
            t.Border.SetResourceReference(Border.BackgroundProperty, selected || t.Hover ? "ControlHoverBrush" : "ControlBackgroundBrush");
            t.Text.FontWeight = selected || t.IsToday ? FontWeights.Bold : FontWeights.SemiBold;
        }

        private void UpdatePickerVisuals()
        {
            foreach (var t in _tiles) ApplyTileVisual(t);
        }

        private void PickTile_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var tile = (PickTile)((Border)sender).Tag;

            if (e.ClickCount >= 2)
            {
                // The first click already selected it: zoom in (a month -> its days, a year -> its months).
                e.Handled = true;
                _dragging = false;
                if (_mode == ViewMode.Months)
                {
                    _mode = ViewMode.Days;
                    GridDays.Visibility = Visibility.Visible;
                    GridWeekdays.Visibility = Visibility.Visible;
                    GridPicker.Visibility = Visibility.Collapsed;
                    SetDisplay(tile.Start, raise: true);
                }
                else
                {
                    _navYear = tile.Start.Year;
                    SetMode(ViewMode.Months);
                }
                return;
            }

            _pickAnchor = tile;
            if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift && _anchor.HasValue)
            {
                SetOrdered(Earlier(_anchor.Value, tile.Start), Later(_anchor.Value, tile.End));
            }
            else
            {
                _anchor = tile.Start;
                SetOrdered(tile.Start, tile.End);
            }

            _dragging = true;
            UpdatePickerVisuals();
            UpdateRangeText();
        }

        private void PickTile_MouseEnter(object sender, MouseEventArgs e)
        {
            var tile = (PickTile)((Border)sender).Tag;

            if (_dragging && _pickAnchor != null)
            {
                if (e.LeftButton != MouseButtonState.Pressed)
                {
                    // The button was released somewhere we did not see (outside the window).
                    CommitDrag();
                    return;
                }

                // From the tile the drag started on to this one: every month / year in between.
                var before = (_selFrom, _selTo);
                SetOrdered(Earlier(_pickAnchor.Start, tile.Start), Later(_pickAnchor.End, tile.End));
                if (before != (_selFrom, _selTo))
                {
                    UpdatePickerVisuals();
                    UpdateRangeText();
                }
            }

            tile.Hover = true;
            ApplyTileVisual(tile);
        }

        private static DateTime Earlier(DateTime a, DateTime b) => a < b ? a : b;

        private static DateTime Later(DateTime a, DateTime b) => a > b ? a : b;

        // --- Selecting days ---

        private void SetOrdered(DateTime a, DateTime b)
        {
            if (b < a) (a, b) = (b, a);
            _selFrom = a.Date;
            _selTo = b.Date;
        }

        private void DayCell_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            DateTime date = (DateTime)((Border)sender).Tag;

            if (e.ClickCount >= 2)
            {
                // The first click already selected the day.
                e.Handled = true;
                DayOpenRequested?.Invoke(this, date);
                return;
            }

            if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift && _anchor.HasValue)
            {
                SetOrdered(_anchor.Value, date);
            }
            else
            {
                _anchor = date;
                SetOrdered(date, date);
            }

            _dragging = true;
            UpdateSelectionVisuals();
            UpdateRangeText();
        }

        private void DayCell_MouseEnter(object sender, MouseEventArgs e)
        {
            if (!_dragging) return;

            if (e.LeftButton != MouseButtonState.Pressed)
            {
                // The button was released somewhere we did not see (outside the window).
                CommitDrag();
                return;
            }

            if (!_anchor.HasValue) return;
            DateTime date = (DateTime)((Border)sender).Tag;
            var before = (_selFrom, _selTo);
            SetOrdered(_anchor.Value, date);
            if (before == (_selFrom, _selTo)) return;

            UpdateSelectionVisuals();
            UpdateRangeText();
        }

        private void CommitDrag()
        {
            _dragging = false;
            PeriodSelected?.Invoke(this, new PeriodRangeEventArgs(_selFrom, _selTo));
        }

        private void Select(DateTime from, DateTime to)
        {
            _anchor = from;
            SetOrdered(from, to);
            if (_mode == ViewMode.Days) UpdateSelectionVisuals();
            UpdateRangeText();
            PeriodSelected?.Invoke(this, new PeriodRangeEventArgs(_selFrom, _selTo));
        }

        private void KwCell_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            DateTime monday = (DateTime)((Border)sender).Tag;
            var (from, to) = PeriodSelection.WeekContaining(monday);
            Select(from, to);
        }

        private void ButtonQuickWeek_Click(object sender, RoutedEventArgs e)
        {
            var (from, to) = PeriodSelection.WeekContaining(_selFrom);
            // Woche shows the days of the month the selection is in (the week's other days are the grid's neighbours).
            if (_selFrom.Year != _display.Year || _selFrom.Month != _display.Month) SetDisplay(_selFrom, raise: true);
            if (_mode != ViewMode.Days) SetMode(ViewMode.Days);
            Select(from, to);
        }

        // The quick buttons also zoom the calendar to the kind of period they pick: Woche and Monat = the days of that month,
        // Jahr = the months of that year, Alle = the years of today's decade (where "Alle" ends). The host's echo of
        // the selection (SetSelection with ensureMonthVisible = false) leaves the zoom alone.
        private void ButtonQuickMonth_Click(object sender, RoutedEventArgs e)
        {
            var (from, to) = PeriodSelection.MonthContaining(_selFrom);
            if (from.Year != _display.Year || from.Month != _display.Month) SetDisplay(from, raise: true);
            if (_mode != ViewMode.Days) SetMode(ViewMode.Days);
            Select(from, to);
        }

        private void ButtonQuickYear_Click(object sender, RoutedEventArgs e)
        {
            var (from, to) = PeriodSelection.YearContaining(_selFrom);
            _navYear = Math.Clamp(from.Year, 1900, 2999);
            SetMode(ViewMode.Months);
            Select(from, to);
        }

        private void ButtonQuickAll_Click(object sender, RoutedEventArgs e)
        {
            _navDecade = Math.Clamp(DateTime.Today.Year / 10 * 10, 1900, 2990);
            SetMode(ViewMode.Years);
            AllRequested?.Invoke(this, EventArgs.Empty);
        }
    }
}
