using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;

namespace ArbeitszeitBericht.Views
{
    /// <summary>One line of the "Einträge" tab: a block of the selected day.</summary>
    public sealed class DayEntryRow
    {
        public string Range { get; init; } = string.Empty;
        public string Project { get; init; } = string.Empty;
        public string Duration { get; init; } = string.Empty;
        public double Opacity { get; init; } = 1.0;
    }

    /// <summary>
    /// The Hauptübersicht in "Kalender" mode (see the comment in the XAML): the calendar fills the tab, what is picked in it is
    /// evaluated in a drawer. The view only shows what the host (MainWindow) hands it - the period itself lives in the host's
    /// DatePickerFrom/To, exactly as for the classic dashboard - and reports what the user asks for through events.
    /// </summary>
    public partial class CalendarHomeView : UserControl
    {
        /// <summary>The "Im Editor öffnen" button: open this day in the editor.</summary>
        public event EventHandler<DateTime>? OpenEditorRequested;

        /// <summary>The refresh button: reload the data.</summary>
        public event EventHandler? RefreshRequested;

        /// <summary>The "no database" card: go to the settings.</summary>
        public event EventHandler? SelectDatabaseRequested;

        /// <summary>The user picked the other version of the Hauptübersicht in the header switch (the host makes the switch).</summary>
        public event EventHandler<PeriodSelectionMode>? ModeRequested;

        /// <summary>The user finished dragging the lash and the drawer has a new width (the host remembers it).</summary>
        public event EventHandler<double>? DrawerWidthChanged;

        // In a window narrower than this the drawer covers the calendar instead of sitting beside it.
        // (The view width below which the calendar cannot keep its minimum width beside a minimum-width drawer.)
        private const double NarrowBelowWidth = DrawerSizing.MinWidth + DrawerSizing.CalendarMinWidth + ReservedBesideDrawer;
        // The lash (ButtonDrawerToggle.Width in the XAML), the gap between the drawer card and the right edge, and the left
        // margin of the host while it covers the calendar.
        private const double LashWidth = 30;
        private const double DrawerRightGap = 8;
        // The room kept free on the left while the drawer floats over the calendar.
        private const double NarrowLeftGap = 15;
        // Beside an open drawer (not counting the calendar itself): the calendar's own margins (15 left, 8 right), the lash and the gap.
        private const double ReservedBesideDrawer = 15 + 8 + LashWidth + DrawerRightGap;

        private bool _drawerOpen;
        private bool _closing;
        // The width the user chose by dragging the lash (0 = none yet: the default) and, while a drag is running, the width shown.
        private double _preferredWidth;
        private double? _liveWidth;
        // Lash drag: pressed, moved far enough to be a drag, where it started, how wide the drawer was then.
        private bool _lashPressed;
        private bool _lashDragging;
        private bool _lashSuppressClick;
        private bool _lashWillCollapse;
        private double _lashPressX;
        private double _lashStartWidth;
        private DoubleAnimation? _closeAnimation;
        private bool _hasDatabase = true;
        private bool _selectionIsSingleDay = true;
        private bool _pickDefaultTab = true;
        private DateTime _from = DateTime.Today;
        private DateTime _to = DateTime.Today;

        public CalendarHomeView()
        {
            InitializeComponent();
            PreviewKeyDown += CalendarHomeView_PreviewKeyDown;
            ModeSwitch.ModeRequested += (s, mode) => ModeRequested?.Invoke(this, mode);
            ApplyDrawerState(animate: false);
        }

        /// <summary>The calendar (the host reads the period from it and writes the host's period back into it).</summary>
        public PeriodCalendarPanel Calendar => CalendarPanel;

        public bool IsDrawerOpen => _drawerOpen;

        /// <summary>Shows which version of the Hauptübersicht is active in the header switch (does not raise <see cref="ModeRequested"/>).</summary>
        public PeriodSelectionMode ViewMode
        {
            get => ModeSwitch.Mode;
            set => ModeSwitch.Mode = value;
        }

        /// <summary>The remembered drawer width (0 = never set: a default share of the view). Opening the drawer uses it, as far as it fits the window.</summary>
        public double PreferredDrawerWidth
        {
            get => _preferredWidth;
            set
            {
                _preferredWidth = value > 0 ? value : 0;
                if (_drawerOpen) ApplyDrawerState(animate: false);
            }
        }

        /// <summary>The width the open drawer card has right now (the lash and the gaps are not part of it).</summary>
        public double CurrentDrawerCardWidth => CurrentDrawerWidth(BodyGrid.ActualWidth);

        /// <summary>No database: the calendar and the drawer give way to a card that points to the settings.</summary>
        public bool HasDatabase
        {
            get => _hasDatabase;
            set
            {
                if (_hasDatabase == value) return;
                _hasDatabase = value;
                NoDatabasePanel.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
                if (!value) CloseDrawer(animate: false);
            }
        }

        // --- Drawer ---

        public void OpenDrawer()
        {
            if (_drawerOpen || !_hasDatabase) return;

            // Opened again while it is still sliding out: continue from where it is instead of jumping.
            double? resumeFrom = null;
            if (_closing)
            {
                resumeFrom = DrawerSlide.X;
                _closing = false;
                _closeAnimation = null;
                DrawerSlide.BeginAnimation(TranslateTransform.XProperty, null);
            }

            _drawerOpen = true;
            _pickDefaultTab = true;
            ApplyDrawerState(animate: true, resumeFrom);
        }

        /// <summary>
        /// A period was picked in the calendar: open the drawer - but only in a wide view, where it sits beside the calendar. In a
        /// narrow one it would cover the calendar the user is still picking in; there the lash opens it.
        /// </summary>
        public void OpenDrawerForPick()
        {
            if (IsNarrow) return;
            OpenDrawer();
        }

        public void CloseDrawer(bool animate = true)
        {
            if (!_drawerOpen) return;
            _drawerOpen = false;

            if (animate && App.AnimationLevel > 0 && IsLoaded)
            {
                // Slides back out to the right, the lash with it, until the lash sits on the edge again; only then is the layout
                // switched to "closed" (the card stays in place until then, so nothing jumps).
                _closing = true;
                ApplyDrawerState(animate: false);
                var slide = new DoubleAnimation(0, SlideDistance(), TimeSpan.FromMilliseconds(200))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
                };
                slide.Completed += (s, e) =>
                {
                    if (!_closing || !ReferenceEquals(_closeAnimation, slide)) return;
                    _closing = false;
                    _closeAnimation = null;
                    DrawerSlide.BeginAnimation(TranslateTransform.XProperty, null);
                    ApplyDrawerState(animate: false);
                };
                _closeAnimation = slide;
                DrawerSlide.BeginAnimation(TranslateTransform.XProperty, slide);
            }
            else
            {
                _closing = false;
                _closeAnimation = null;
                DrawerSlide.BeginAnimation(TranslateTransform.XProperty, null);
                ApplyDrawerState(animate: false);
            }
        }

        private bool IsNarrow => BodyGrid.ActualWidth > 0 && BodyGrid.ActualWidth < NarrowBelowWidth;

        // The widest the drawer card may be: beside the calendar it leaves the calendar its minimum width, in a narrow view
        // (the drawer floats over the calendar) it may cover everything but a strip on the left.
        private double MaxDrawerWidth(double bodyWidth) =>
            bodyWidth > 0 && bodyWidth < NarrowBelowWidth
                ? Math.Max(1, bodyWidth - NarrowLeftGap - LashWidth - DrawerRightGap)
                : DrawerSizing.MaxWidth(bodyWidth, ReservedBesideDrawer);

        // The narrowest: the minimum width - or less, in a view too small for even that.
        private double MinDrawerWidth(double bodyWidth) => Math.Min(DrawerSizing.MinWidth, MaxDrawerWidth(bodyWidth));

        // The drawer's width in a view of this width: the one being dragged, else the remembered one, else the default (a share
        // of the view; in a narrow view as wide as possible) - never below the minimum, never wider than the window leaves room for.
        private double CurrentDrawerWidth(double bodyWidth)
        {
            double max = MaxDrawerWidth(bodyWidth);
            double min = MinDrawerWidth(bodyWidth);
            if (_liveWidth is double live) return Math.Clamp(live, min, max);
            if (_preferredWidth > 0) return Math.Clamp(_preferredWidth, min, max);
            return bodyWidth > 0 && bodyWidth < NarrowBelowWidth ? max : DrawerSizing.Resolve(0, bodyWidth, max, min);
        }

        // How far the drawer host is moved to the right while sliding: exactly so that the lash (the host's left edge) ends up on
        // the right edge of the view - the drawer card's width plus the gap on its right.
        private double SlideDistance() => CurrentDrawerWidth(BodyGrid.ActualWidth) + DrawerRightGap;

        // One place decides where the drawer host is and how wide: beside the calendar (its column is the lash + the drawer
        // (CurrentDrawerWidth) + the gap on the right) or, in a narrow view, floating over the calendar (the host spans the
        // body, is as wide as the drawer and sits on the right edge). Closed, the column is just the lash wide. Only the
        // open/closed state, the dragged / remembered width and the view width can change that.
        private void ApplyDrawerState(bool animate, double? resumeFrom = null)
        {
            bool layoutOpen = _drawerOpen || _closing;
            bool narrow = IsNarrow;
            double width = BodyGrid.ActualWidth;

            DrawerCard.Visibility = layoutOpen ? Visibility.Visible : Visibility.Collapsed;
            IconDrawerToggle.Kind = _drawerOpen ? IconKind.ChevronRight : IconKind.ChevronLeft;
            ButtonDrawerToggle.ToolTip = _drawerOpen
                ? "Auswertung ausblenden (Esc) \u2013 ziehen, um die Breite zu \u00e4ndern"
                : "Auswertung einblenden \u2013 ziehen, um die Breite zu w\u00e4hlen";

            if (!layoutOpen)
            {
                ColDrawer.Width = new GridLength(LashWidth);
                Grid.SetColumn(DrawerHost, 1);
                Grid.SetColumnSpan(DrawerHost, 1);
                DrawerHost.HorizontalAlignment = HorizontalAlignment.Stretch;
                DrawerHost.Width = double.NaN;
            }
            else if (narrow)
            {
                ColDrawer.Width = new GridLength(LashWidth);
                Grid.SetColumn(DrawerHost, 0);
                Grid.SetColumnSpan(DrawerHost, 2);
                DrawerHost.HorizontalAlignment = HorizontalAlignment.Right;
                DrawerHost.Width = LashWidth + CurrentDrawerWidth(width) + DrawerRightGap;
            }
            else
            {
                ColDrawer.Width = new GridLength(LashWidth + CurrentDrawerWidth(width) + DrawerRightGap);
                Grid.SetColumn(DrawerHost, 1);
                Grid.SetColumnSpan(DrawerHost, 1);
                DrawerHost.HorizontalAlignment = HorizontalAlignment.Stretch;
                DrawerHost.Width = double.NaN;
            }

            if (!_drawerOpen || !animate) return;

            // Slides out from the right, lash and card as one piece (a one-shot, not a running animation; skipped when
            // animations are off).
            double from = resumeFrom ?? SlideDistance();
            if (App.AnimationLevel > 0 && from > 0)
            {
                var slide = new DoubleAnimation(from, 0, TimeSpan.FromMilliseconds(220))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                slide.Completed += (s, e) => DrawerSlide.BeginAnimation(TranslateTransform.XProperty, null);
                DrawerSlide.BeginAnimation(TranslateTransform.XProperty, slide);
            }
        }

        private void BodyGrid_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            ApplyDrawerState(animate: false);
        }

        private void CalendarHomeView_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && _drawerOpen)
            {
                e.Handled = true;
                CloseDrawer();
            }
        }

        // --- The lash: a click toggles the drawer, dragging it to the left / right sets the drawer's width ---
        // (The move handler is wired to PreviewMouseMove: ButtonBase marks MouseMove handled while the button is pressed, so a
        // plain MouseMove handler would never be called and the lash could only be clicked - the bug of 1.18.2.0/1.18.3.0 before this.)
        // The mouse handlers only pass the x position (relative to the body, which does not move while the lash does) on to
        // LashPress / LashMove / LashRelease, which hold the logic (and are what the tests drive).

        private void Lash_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e) => LashPress(e.GetPosition(BodyGrid).X);

        private void Lash_MouseMove(object sender, MouseEventArgs e) =>
            LashMove(e.GetPosition(BodyGrid).X, e.LeftButton == MouseButtonState.Pressed);

        private void Lash_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e) => LashRelease(e.GetPosition(BodyGrid).X);

        /// <summary>The primary button went down on the lash at this x (in the body's coordinates).</summary>
        public void LashPress(double x)
        {
            _lashPressed = true;
            _lashDragging = false;
            _lashSuppressClick = false;
            _lashPressX = x;
        }

        /// <summary>The mouse moved to this x while a press on the lash may be running.</summary>
        public void LashMove(double x, bool buttonStillDown)
        {
            if (!_lashPressed) return;
            if (!buttonStillDown)
            {
                _lashPressed = false;
                return;
            }

            double pulledLeft = _lashPressX - x;
            if (!_lashDragging)
            {
                if (Math.Abs(pulledLeft) < DrawerSizing.DragThreshold) return;
                BeginLashDrag();
            }

            // The drawer follows the lash live (at once, from the first pixel: snapped up to the minimum width, limited by the
            // window); whether it stays is decided on release - pulled back less than the collapse limit it closes again.
            double width = BodyGrid.ActualWidth;
            var state = DrawerSizing.Drag(_lashStartWidth, pulledLeft, MaxDrawerWidth(width), MinDrawerWidth(width));
            _liveWidth = state.Width;
            _lashWillCollapse = state.WillCollapse;
            // A drawer that will close again on release is shown dimmed.
            DrawerHost.Opacity = state.WillCollapse ? 0.55 : 1.0;
            ApplyDrawerState(animate: false);
        }

        private void BeginLashDrag()
        {
            _lashDragging = true;
            _lashSuppressClick = true;
            _lashWillCollapse = false;

            // Whatever slide is running stops where the drag takes over.
            _closing = false;
            _closeAnimation = null;
            DrawerSlide.BeginAnimation(TranslateTransform.XProperty, null);

            _lashStartWidth = _drawerOpen ? CurrentDrawerWidth(BodyGrid.ActualWidth) : 0;
            if (!_drawerOpen)
            {
                _drawerOpen = true;
                _pickDefaultTab = true;
            }
        }

        /// <summary>The primary button was released at this x.</summary>
        public void LashRelease(double x)
        {
            if (!_lashPressed) return;
            _lashPressed = false;
            if (!_lashDragging) return;   // a click: the Click event toggles
            _lashDragging = false;
            DrawerHost.Opacity = 1.0;

            double? live = _liveWidth;
            _liveWidth = null;
            if (_lashWillCollapse || live is not double width)
            {
                // Not pulled far enough: a closed drawer stays closed, an open one closes (the remembered width stays).
                _drawerOpen = false;
                ApplyDrawerState(animate: false);
                return;
            }

            // Remember the width the drawer ended up at (once per drag).
            width = Math.Round(width);
            if (Math.Abs(width - _preferredWidth) >= 0.5)
            {
                _preferredWidth = width;
                DrawerWidthChanged?.Invoke(this, width);
            }
            ApplyDrawerState(animate: false);
        }

        private void Lash_LostMouseCapture(object sender, MouseEventArgs e)
        {
            // The capture was taken away mid-drag (another window, Alt+Tab): end it where it is, as a release.
            if (_lashDragging) LashRelease(_lashPressX);
            _lashPressed = false;
        }

        private void ButtonDrawerToggle_Click(object sender, RoutedEventArgs e)
        {
            if (_lashSuppressClick)
            {
                _lashSuppressClick = false;
                return;
            }

            if (_drawerOpen) CloseDrawer();
            else OpenDrawer();
        }

        private void ButtonDrawerClose_Click(object sender, RoutedEventArgs e) => CloseDrawer();

        private void ButtonRefresh_Click(object sender, RoutedEventArgs e) => RefreshRequested?.Invoke(this, EventArgs.Empty);

        private void ButtonSelectDatabase_Click(object sender, RoutedEventArgs e) => SelectDatabaseRequested?.Invoke(this, EventArgs.Empty);

        private void ButtonOpenEditor_Click(object sender, RoutedEventArgs e) => OpenEditorRequested?.Invoke(this, _from);

        // --- Content ---

        private static string TitleOf(DateTime from, DateTime to) => PeriodSelection.Title(from, to).Replace("\n", " – ");

        /// <summary>A new period was picked and its numbers are on their way.</summary>
        public void ShowLoading(DateTime from, DateTime to)
        {
            _from = from.Date;
            _to = to.Date;
            TextDrawerTitle.Text = TitleOf(from, to);
            TextDrawerSubtitle.Text = "Daten werden geladen …";
        }

        /// <summary>The numbers of the period (the same read the classic dashboard does).</summary>
        public void ShowSummary(PeriodSummary summary, TargetHoursConfig targetConfig, DateTime from, DateTime to, TimeSpan? trendStartBalance,
                                IReadOnlyList<TimeEntryItem>? dayEntries, string databasePath)
        {
            _from = from.Date;
            _to = to.Date;
            bool single = _from == _to;

            TextDrawerTitle.Text = TitleOf(from, to);
            TextDrawerSubtitle.Text = SubtitleOf(summary);

            Overviews.DirectoryPath = databasePath;
            Overviews.IsDailySummaryVisible = !single && summary.DailySummaries.Count > 1;
            Overviews.BindDailySummaries(summary.DailySummaries);
            Overviews.BindProjectSummaries(summary.ProjectSummaries);

            // Drawn when the Auswertung tab is shown (the control keeps the data until it is visible).
            Analytics.RenderData(summary.ProjectSummaries, summary.DailySummaries, targetConfig, from, to, summary.DayBalances, trendStartBalance);

            ShowEntries(single, dayEntries);

            // The tab that fits what was picked: a single day -> its entries, anything longer -> the evaluation. Only when the
            // drawer was just opened or the kind of selection changed, so a tab the user chose is not taken away on every pick.
            if (_pickDefaultTab || single != _selectionIsSingleDay)
            {
                DrawerTabs.SelectedItem = single ? TabEntries : TabAnalysis;
                _pickDefaultTab = false;
            }
            _selectionIsSingleDay = single;
        }

        private static string SubtitleOf(PeriodSummary summary)
        {
            if (summary.DailySummaries.Count == 0 && summary.TotalActualDuration == TimeSpan.Zero && summary.TotalAbsenceDuration == TimeSpan.Zero)
            {
                return "Keine Arbeitszeiten in diesem Zeitraum";
            }

            string days = summary.WorkedDays == 1 ? "1 Arbeitstag" : $"{summary.WorkedDays} Arbeitstage";
            string overtime = $"{(summary.OvertimeDelta < TimeSpan.Zero ? "" : "+")}{TimeHelper.FormatTimeSpan(summary.OvertimeDelta)}";
            return $"{days} · {TimeHelper.FormatTimeSpan(summary.TotalActualDuration)} h · Pausen {TimeHelper.FormatTimeSpan(summary.TotalBreaks)} h · Überstunden {overtime} h";
        }

        // The blocks of one day: each entry runs to the start of the next one (the last row is Feierabend, the end).
        private void ShowEntries(bool single, IReadOnlyList<TimeEntryItem>? entries)
        {
            var rows = new List<DayEntryRow>();

            if (single && entries != null)
            {
                for (int i = 0; i + 1 < entries.Count; i++)
                {
                    if (!TimeSpan.TryParse(entries[i].Time, out var start) || !TimeSpan.TryParse(entries[i + 1].Time, out var end)) continue;

                    string project = entries[i].Project ?? string.Empty;
                    bool isBreak = string.Equals(project, "Pause", StringComparison.OrdinalIgnoreCase);
                    rows.Add(new DayEntryRow
                    {
                        Range = $"{start:hh\\:mm} – {end:hh\\:mm}",
                        Project = project,
                        Duration = $"{TimeHelper.FormatTimeSpan(end - start)} h",
                        Opacity = isBreak ? 0.55 : 1.0
                    });
                }
            }

            EntriesList.ItemsSource = rows;
            ButtonOpenEditor.Visibility = single ? Visibility.Visible : Visibility.Collapsed;

            if (!single)
            {
                TextEntriesHint.Text = "Wählen Sie im Kalender einen einzelnen Tag, um seine Einträge zu sehen.";
                TextEntriesHint.Visibility = Visibility.Visible;
            }
            else if (rows.Count == 0)
            {
                TextEntriesHint.Text = "An diesem Tag gibt es noch keine Einträge.";
                TextEntriesHint.Visibility = Visibility.Visible;
            }
            else
            {
                TextEntriesHint.Visibility = Visibility.Collapsed;
            }
        }
    }
}
