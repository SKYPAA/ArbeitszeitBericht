using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;
using ArbeitszeitBericht.ViewModels;
using Serilog;
using Serilog.Events;

namespace ArbeitszeitBericht.Views
{
  public class EditorTabItem : INotifyPropertyChanged
  {
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ShortTitle { get; set; } = string.Empty;
    public string DayText { get; set; } = string.Empty;
    public string MonthText { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public TextEditorControl Control { get; set; } = null!;

    private bool _isSelected;
    public bool IsSelected
    {
      get => _isSelected;
      set
      {
        if (_isSelected != value)
        {
          _isSelected = value;
          OnPropertyChanged(nameof(IsSelected));
        }
      }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged(string propertyName)
    {
      PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
  }

  public partial class MainWindow : Window, INotifyPropertyChanged
  {
    public ObservableCollection<EditorTabItem> EditorTabs { get; } = new();

    public static readonly DependencyProperty IsSidebarCollapsedProperty =
        DependencyProperty.Register(nameof(IsSidebarCollapsed), typeof(bool), typeof(MainWindow), new PropertyMetadata(false));

    public bool IsSidebarCollapsed
    {
      get => (bool)GetValue(IsSidebarCollapsedProperty);
      set => SetValue(IsSidebarCollapsedProperty, value);
    }

    public static readonly DependencyProperty ActiveNavViewProperty =
        DependencyProperty.Register(nameof(ActiveNavView), typeof(string), typeof(MainWindow), new PropertyMetadata("Dashboard"));

    public string ActiveNavView
    {
      get => (string)GetValue(ActiveNavViewProperty);
      set => SetValue(ActiveNavViewProperty, value);
    }

    private bool _isUpdatingDates = false;

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged(string name)
    {
      PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public MainWindow()
    {
      InitializeComponent();
      DataContext = this;
      EditorTabsItemsControl.ItemsSource = EditorTabs;
      SizeChanged += MainWindow_SizeChanged;
      Init();
    }

    private void MainWindow_SizeChanged(object sender, SizeChangedEventArgs e)
    {
      IsSidebarCollapsed = ActualWidth < 850;
    }

    private void Init()
    {
      LoggingService.InitializeLogger(AppendLogToTextBox);
      Log.Information("Anwendung gestartet.");

      ComboBoxPresets.ItemsSource = DatePreset.Presets;
      var tagPreset = DatePreset.Presets.FirstOrDefault(p => p.Name == "Tag");
      if (tagPreset != null)
      {
        ComboBoxPresets.SelectedItem = tagPreset;
      }
      else
      {
        ComboBoxPresets.SelectedIndex = 0;
      }

      LoadUserConfig();
      OverviewsCtrl.ProjectRenamed += OverviewsCtrl_ProjectRenamed;

      // Automatically load data on startup if database exists
      TriggerAutoRefresh();

      // Automatically add today's editor tab to sidebar (select tab if configured in settings)
      bool selectToday = string.Equals(Properties.Settings.Default.StartupView, "TodayEditor", StringComparison.OrdinalIgnoreCase);
      OpenOrSelectEditorTab(DateTime.Today, selectTab: selectToday);
    }

    private void OverviewsCtrl_ProjectRenamed(object? sender, ProjectRenamedEventArgs e)
    {
      string path = TextBoxDataPath.Text;
      if (MainViewModel.DirectoryExists(path))
      {
        ReadDataFromDateRange(path);
      }
    }

    private void LoadUserConfig()
    {
      var config = Properties.Settings.Default;
      TextBoxDataPath.Text = config.FolderPath;

      Log.Information($"Datenbank: '{config.FolderPath}'");

      BorderLog.Visibility = config.IsLogVisible ? Visibility.Visible : Visibility.Collapsed;
      LogSplitter.Visibility = config.IsLogVisible ? Visibility.Visible : Visibility.Collapsed;
      if (config.IsLogVisible)
      {
        LogRow.Height = new GridLength(160);
      }

      ApplyCardVisibility();

      Log.Information($"Konfiguration geladen");
    }

    private bool _isStatCardsEditMode = false;
    private bool _hasWorkedSummaryData = false;

    private void ApplyCardVisibility()
    {
      var config = Properties.Settings.Default;
      bool totalChecked = config.ShowStatTotal;
      bool averageChecked = config.ShowStatAverage;
      bool overtimeChecked = config.ShowStatOvertime;
      bool breaksChecked = config.ShowStatBreaks;
      bool workWindowChecked = config.ShowStatWorkWindow;

      if (CardTotal != null)
      {
        CardTotal.IsCardSelected = totalChecked;
        CardTotal.IsEditMode = _isStatCardsEditMode;
        CardTotal.Visibility = (_isStatCardsEditMode || totalChecked) ? Visibility.Visible : Visibility.Collapsed;
      }
      if (CardAverage != null)
      {
        CardAverage.IsCardSelected = averageChecked;
        CardAverage.IsEditMode = _isStatCardsEditMode;
        CardAverage.Visibility = (_isStatCardsEditMode || averageChecked) ? Visibility.Visible : Visibility.Collapsed;
      }
      if (CardOvertime != null)
      {
        CardOvertime.IsCardSelected = overtimeChecked;
        CardOvertime.IsEditMode = _isStatCardsEditMode;
        CardOvertime.Visibility = (_isStatCardsEditMode || overtimeChecked) ? Visibility.Visible : Visibility.Collapsed;
      }
      if (CardBreaks != null)
      {
        CardBreaks.IsCardSelected = breaksChecked;
        CardBreaks.IsEditMode = _isStatCardsEditMode;
        CardBreaks.Visibility = (_isStatCardsEditMode || breaksChecked) ? Visibility.Visible : Visibility.Collapsed;
      }
      if (CardWorkWindow != null)
      {
        CardWorkWindow.IsCardSelected = workWindowChecked;
        CardWorkWindow.IsEditMode = _isStatCardsEditMode;
        CardWorkWindow.Visibility = (_isStatCardsEditMode || workWindowChecked) ? Visibility.Visible : Visibility.Collapsed;
      }
    }

    private void ButtonEditStatCards_Click(object sender, RoutedEventArgs e)
    {
      _isStatCardsEditMode = !_isStatCardsEditMode;

      if (_isStatCardsEditMode)
      {
        TextEditStatCards.Text = "Fertig";
        IconEditStatCards.Data = Geometry.Parse("M21,7L9,19L3.5,13.5L4.91,12.09L9,16.17L19.59,5.59L21,7Z");
        ButtonEditStatCards.Style = (Style)FindResource("PrimaryButton");
        SummaryPlaceholder.Visibility = Visibility.Collapsed;
        SummaryCardsPanel.Visibility = Visibility.Visible;
      }
      else
      {
        TextEditStatCards.Text = "Karten anpassen";
        IconEditStatCards.Data = Geometry.Parse("M12,15.5A3.5,3.5 0 0,1 8.5,12A3.5,3.5 0 0,1 12,8.5A3.5,3.5 0 0,1 15.5,12A3.5,3.5 0 0,1 12,15.5M19.43,12.97C19.47,12.65 19.5,12.33 19.5,12C19.5,11.67 19.47,11.34 19.43,11L21.54,9.37C21.73,9.22 21.78,8.95 21.66,8.73L19.66,5.27C19.54,5.05 19.27,4.96 19.05,5.05L16.56,6.05C16.04,5.66 15.5,5.32 14.87,5.07L14.5,2.42C14.46,2.18 14.25,2 14,2H10C9.75,2 9.54,2.18 9.5,2.42L9.13,5.07C8.5,5.32 7.96,5.66 7.44,6.05L4.95,5.05C4.73,4.96 4.46,5.05 4.34,5.27L2.34,8.73C2.21,8.95 2.27,9.22 2.46,9.37L4.57,11C4.53,11.34 4.5,11.67 4.5,12C4.5,12.33 4.53,12.65 4.57,12.97L2.46,14.63C2.27,14.78 2.21,15.05 2.34,15.27L4.34,18.73C4.46,18.95 4.73,19.03 4.95,18.95L7.44,17.94C7.96,18.34 8.5,18.68 9.13,18.93L9.5,21.58C9.54,21.82 9.75,22 10,22H14C14.25,22 14.46,21.82 14.5,21.58L14.87,18.93C15.5,18.68 16.04,18.34 16.56,17.94L19.05,18.95C19.27,19.03 19.54,18.95 19.66,18.73L21.66,15.27C21.78,15.05 21.73,14.78 21.54,14.63L19.43,12.97Z");
        ButtonEditStatCards.ClearValue(Button.StyleProperty);
        if (!_hasWorkedSummaryData)
        {
          SummaryPlaceholder.Visibility = Visibility.Visible;
          SummaryCardsPanel.Visibility = Visibility.Collapsed;
        }
      }

      ApplyCardVisibility();
    }

    private void StatCard_CardToggled(object sender, RoutedEventArgs e)
    {
      if (!IsLoaded || sender is not StatCard card) return;

      var config = Properties.Settings.Default;
      if (card == CardTotal) config.ShowStatTotal = card.IsCardSelected;
      else if (card == CardAverage) config.ShowStatAverage = card.IsCardSelected;
      else if (card == CardOvertime) config.ShowStatOvertime = card.IsCardSelected;
      else if (card == CardBreaks) config.ShowStatBreaks = card.IsCardSelected;
      else if (card == CardWorkWindow) config.ShowStatWorkWindow = card.IsCardSelected;
      config.Save();

      ApplyCardVisibility();
    }

    private void AppendLogToTextBox(string timestamp, LogEventLevel level, string message)
    {
      Dispatcher.Invoke(() =>
      {
        var paragraph = new Paragraph { Margin = new Thickness(0) };

        var timeRun = new Run($"{timestamp} ") { Foreground = (Brush)FindResource("PrimaryBrush") };
        var levelRun = new Run($"[{level}] ") { Foreground = GetColorForLevel(level) };
        var messageRun = new Run(message) { Foreground = (Brush)FindResource("TextBrush") };

        paragraph.Inlines.Add(timeRun);
        paragraph.Inlines.Add(levelRun);
        paragraph.Inlines.Add(messageRun);

        bool isAtBottom = ScrollViewerLog.ScrollableHeight == 0 ||
                          ScrollViewerLog.VerticalOffset >= ScrollViewerLog.ScrollableHeight - 5.0;

        LogDocument.Blocks.Add(paragraph);

        if (isAtBottom)
        {
          ScrollViewerLog.ScrollToEnd();
        }
      });
    }

    private void AppendLogSectionHeader(string title)
    {
      Dispatcher.Invoke(() =>
      {
        if (LogDocument.Blocks.Count > 0)
        {
          LogDocument.Blocks.Add(new Paragraph { Margin = new Thickness(0, 4, 0, 0) });
        }

        var paragraph = new Paragraph { Margin = new Thickness(0) };
        var headerRun = new Run($"── {title} ──")
        {
          Foreground = (Brush)FindResource("SecondaryTextBrush"),
          FontWeight = FontWeights.SemiBold,
          FontSize = 11
        };
        paragraph.Inlines.Add(headerRun);

        bool isAtBottom = ScrollViewerLog.ScrollableHeight == 0 ||
                          ScrollViewerLog.VerticalOffset >= ScrollViewerLog.ScrollableHeight - 5.0;

        LogDocument.Blocks.Add(paragraph);

        if (isAtBottom)
          ScrollViewerLog.ScrollToEnd();
      });
    }

    private Brush GetColorForLevel(LogEventLevel level)
    {
      return level switch
      {
        LogEventLevel.Debug => Brushes.Gray,
        LogEventLevel.Information => (Brush)FindResource("SuccessBrush"),
        LogEventLevel.Warning => (Brush)FindResource("WarningBrush"),
        LogEventLevel.Error or LogEventLevel.Fatal => (Brush)FindResource("ErrorBrush"),
        _ => (Brush)FindResource("TextBrush")
      };
    }

    #region Navigation & Sidebar Tab Management

    public void SelectDashboardView()
    {
      DeselectAllTabs();
      ActiveNavView = "Dashboard";
      GridDashboard.Visibility = Visibility.Visible;
      AbsenceCtrl.Visibility = Visibility.Collapsed;
      ProjectsCtrl.Visibility = Visibility.Collapsed;
      TargetHoursCtrl.Visibility = Visibility.Collapsed;
      if (SettingsCtrl != null) SettingsCtrl.Visibility = Visibility.Collapsed;
      EditorHostGrid.Visibility = Visibility.Collapsed;
    }

    public void SelectAbsenceView()
    {
      DeselectAllTabs();
      ActiveNavView = "Absence";
      GridDashboard.Visibility = Visibility.Collapsed;
      AbsenceCtrl.Visibility = Visibility.Visible;
      ProjectsCtrl.Visibility = Visibility.Collapsed;
      TargetHoursCtrl.Visibility = Visibility.Collapsed;
      if (SettingsCtrl != null) SettingsCtrl.Visibility = Visibility.Collapsed;
      EditorHostGrid.Visibility = Visibility.Collapsed;

      AbsenceCtrl.InitializeData(TextBoxDataPath.Text);
    }

    public void SelectProjectsView()
    {
      DeselectAllTabs();
      ActiveNavView = "Projects";
      GridDashboard.Visibility = Visibility.Collapsed;
      AbsenceCtrl.Visibility = Visibility.Collapsed;
      ProjectsCtrl.Visibility = Visibility.Visible;
      TargetHoursCtrl.Visibility = Visibility.Collapsed;
      if (SettingsCtrl != null) SettingsCtrl.Visibility = Visibility.Collapsed;
      EditorHostGrid.Visibility = Visibility.Collapsed;

      ProjectsCtrl.InitializeData(TextBoxDataPath.Text);
    }

    public void SelectTargetHoursView()
    {
      DeselectAllTabs();
      ActiveNavView = "TargetHours";
      GridDashboard.Visibility = Visibility.Collapsed;
      AbsenceCtrl.Visibility = Visibility.Collapsed;
      ProjectsCtrl.Visibility = Visibility.Collapsed;
      TargetHoursCtrl.Visibility = Visibility.Visible;
      if (SettingsCtrl != null) SettingsCtrl.Visibility = Visibility.Collapsed;
      EditorHostGrid.Visibility = Visibility.Collapsed;

      TargetHoursCtrl.InitializeData(TextBoxDataPath.Text);
    }

    public void SelectSettingsView()
    {
      DeselectAllTabs();
      ActiveNavView = "Settings";
      GridDashboard.Visibility = Visibility.Collapsed;
      AbsenceCtrl.Visibility = Visibility.Collapsed;
      ProjectsCtrl.Visibility = Visibility.Collapsed;
      TargetHoursCtrl.Visibility = Visibility.Collapsed;
      if (SettingsCtrl != null)
      {
        SettingsCtrl.Visibility = Visibility.Visible;
        SettingsCtrl.UpdateSettingsUI();
      }
      EditorHostGrid.Visibility = Visibility.Collapsed;
    }

    private void NavButtonDashboard_Click(object sender, RoutedEventArgs e)
    {
      SelectDashboardView();
    }

    private void NavButtonAbsence_Click(object sender, RoutedEventArgs e)
    {
      SelectAbsenceView();
    }

    private void NavButtonProjects_Click(object sender, RoutedEventArgs e)
    {
      SelectProjectsView();
    }

    private void NavButtonTargetHours_Click(object sender, RoutedEventArgs e)
    {
      SelectTargetHoursView();
    }

    private void NavButtonSettings_Click(object sender, RoutedEventArgs e)
    {
      SelectSettingsView();
    }

    private void SettingsCtrl_LogVisibilityChanged(object? sender, bool isVisible)
    {
      if (BorderLog != null)
      {
        BorderLog.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
        LogSplitter.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
        if (isVisible)
          LogRow.Height = new GridLength(160);
        else
          LogRow.Height = new GridLength(0);
      }
    }

    private void ButtonClearLog_Click(object sender, RoutedEventArgs e)
    {
      LogDocument.Blocks.Clear();
    }

    public static readonly DependencyProperty DayDurationsProperty =
        DependencyProperty.Register(nameof(DayDurations), typeof(Dictionary<DateTime, TimeSpan>), typeof(MainWindow), new PropertyMetadata(null));

    public Dictionary<DateTime, TimeSpan> DayDurations
    {
        get => (Dictionary<DateTime, TimeSpan>)GetValue(DayDurationsProperty);
        set => SetValue(DayDurationsProperty, value);
    }

    private void DatePicker_CalendarOpened(object sender, RoutedEventArgs e)
    {
      if (sender is DatePicker dp)
      {
        var popup = dp.Template.FindName("PART_Popup", dp) as System.Windows.Controls.Primitives.Popup;
        if (popup != null && popup.Child is System.Windows.Controls.Calendar calendar)
        {
          calendar.DisplayDateChanged -= DatePickerCalendar_DisplayDateChanged;
          calendar.DisplayDateChanged += DatePickerCalendar_DisplayDateChanged;
          UpdateDatePickerHeatmap(dp, calendar, calendar.DisplayDate);
        }
        else
        {
          UpdateDatePickerHeatmap(dp, null, dp.DisplayDate);
        }
      }
    }

    private void DatePickerCalendar_DisplayDateChanged(object? sender, CalendarDateChangedEventArgs e)
    {
      if (sender is System.Windows.Controls.Calendar calendar)
      {
        DatePicker? dp = FindAncestor<DatePicker>(calendar);
        UpdateDatePickerHeatmap(dp, calendar, calendar.DisplayDate);
      }
    }

    private void UpdateDatePickerHeatmap(DatePicker? dp, System.Windows.Controls.Calendar? calendar, DateTime displayDate)
    {
      string path = TextBoxDataPath.Text;
      if (string.IsNullOrEmpty(path))
      {
        path = Properties.Settings.Default.FolderPath;
      }
      if (!string.IsNullOrEmpty(path) && MainViewModel.DirectoryExists(path))
      {
        var durations = DatabaseService.LoadMonthDurations(path, displayDate);
        DayDurations = durations;
        if (dp != null) dp.Tag = durations;
        if (calendar != null) calendar.Tag = durations;
      }
    }

    private static T? FindAncestor<T>(DependencyObject current) where T : DependencyObject
    {
      while (current != null)
      {
        if (current is T ancestor) return ancestor;
        if (current is System.Windows.Controls.Primitives.Popup popup)
        {
          current = popup.PlacementTarget;
        }
        else
        {
          current = VisualTreeHelper.GetParent(current) ?? LogicalTreeHelper.GetParent(current);
        }
      }
      return null;
    }

    public void OpenOrSelectEditorTab(DateTime date, bool selectTab = true)
    {
      string path = TextBoxDataPath.Text;
      if (string.IsNullOrEmpty(path))
      {
        path = Properties.Settings.Default.FolderPath;
      }

      if (!MainViewModel.DirectoryExists(path))
      {
        if (selectTab)
        {
          MessageBox.Show(this, "Ungültiger Dateipfad. Bitte wählen Sie zuerst einen gültigen Ordner aus.", "Fehler", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        return;
      }

      var existingTab = EditorTabs.FirstOrDefault(t => t.Date.Date == date.Date);
      if (existingTab != null)
      {
        if (selectTab)
        {
          SelectTab(existingTab);
        }
        return;
      }

      var control = new TextEditorControl(path, date);
      control.Saved += (s, e) => RefreshDashboardIfValid();

      var tab = new EditorTabItem
      {
        Id = date.ToString("yyyy-MM-dd"),
        Title = date.Date == DateTime.Today ? $"Heute ({date:dd.MM.yy})" : date.ToString("dd.MM.yyyy"),
        ShortTitle = date.ToString("dd.MM"),
        DayText = date.ToString("dd"),
        MonthText = date.ToString("MM"),
        Date = date.Date,
        Control = control
      };

      EditorTabs.Add(tab);
      if (selectTab)
      {
        SelectTab(tab);
      }
    }

    public void SelectTab(EditorTabItem? tab)
    {
      if (tab == null) return;

      DeselectAllTabs();
      ActiveNavView = "Editor";
      tab.IsSelected = true;

      GridDashboard.Visibility = Visibility.Collapsed;
      AbsenceCtrl.Visibility = Visibility.Collapsed;
      ProjectsCtrl.Visibility = Visibility.Collapsed;
      TargetHoursCtrl.Visibility = Visibility.Collapsed;
      if (SettingsCtrl != null) SettingsCtrl.Visibility = Visibility.Collapsed;

      EditorHostGrid.Children.Clear();
      EditorHostGrid.Children.Add(tab.Control);
      EditorHostGrid.Visibility = Visibility.Visible;
    }

    public void CloseTab(EditorTabItem tab)
    {
      if (tab == null) return;

      if (!tab.Control.PromptToSaveIfDirty())
      {
        return;
      }

      int index = EditorTabs.IndexOf(tab);
      EditorTabs.Remove(tab);

      if (tab.IsSelected)
      {
        EditorHostGrid.Children.Clear();
        if (EditorTabs.Count > 0)
        {
          int nextIndex = Math.Min(index, EditorTabs.Count - 1);
          SelectTab(EditorTabs[nextIndex]);
        }
        else
        {
          SelectDashboardView();
        }
      }
    }

    private void DeselectAllTabs()
    {
      foreach (var t in EditorTabs)
      {
        t.IsSelected = false;
      }
    }

    private void ButtonSelectTab_Click(object sender, RoutedEventArgs e)
    {
      if (sender is Button btn && btn.Tag is EditorTabItem tab)
      {
        SelectTab(tab);
      }
    }

    private void ButtonCloseTab_Click(object sender, RoutedEventArgs e)
    {
      e.Handled = true;
      if (sender is Button btn && btn.Tag is EditorTabItem tab)
      {
        CloseTab(tab);
      }
    }

    private void AbsenceCtrl_AbsenceSaved(object? sender, EventArgs e)
    {
      RefreshDashboardIfValid();
    }

    private void ProjectsCtrl_ProjectsChanged(object? sender, EventArgs e)
    {
      RefreshDashboardIfValid();
    }

    private void TargetHoursCtrl_TargetHoursSaved(object? sender, EventArgs e)
    {
      RefreshDashboardIfValid();
    }

    private void RefreshDashboardIfValid()
    {
      string path = TextBoxDataPath.Text;
      if (MainViewModel.DirectoryExists(path))
      {
        ReadDataFromDateRange(path);
      }
    }

    #endregion

    private void DatePickerAddDay_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
    {
      if (sender is DatePicker datePicker && datePicker.SelectedDate.HasValue)
      {
        DateTime selectedDate = datePicker.SelectedDate.Value.Date;
        datePicker.SelectedDate = null;
        Log.Information($"Tag im Editor geöffnet über Sidebar-Button: {selectedDate:yyyy-MM-dd}");
        OpenOrSelectEditorTab(selectedDate);
      }
    }

    private void RadioPreset_Click(object sender, RoutedEventArgs e)
    {
      if (sender is RadioButton radio && radio.Tag is string presetTag)
      {
        string searchName = presetTag switch
        {
          "Tag" => "Tag",
          "Woche" => "Woche",
          "Monat" => "Monat",
          "Jahr" => "Jahr",
          "Alle" => "Alle bis heute",
          _ => "Monat"
        };

        var preset = DatePreset.Presets.FirstOrDefault(p => p.Name == searchName);
        if (preset != null)
        {
          ComboBoxPresets.SelectedItem = preset;
        }
      }
    }

    private void ComboBoxPresets_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
      if (_isUpdatingDates) return;
      _isUpdatingDates = true;
      try
      {
        if (ComboBoxPresets.SelectedItem is DatePreset selectedPreset)
        {
          if (selectedPreset.Name == "Alle bis heute")
          {
            ButtonNextPeriod.IsEnabled = false;
            ButtonPreviousPeriod.IsEnabled = false;

            DateTime earliest = DatabaseService.GetEarliestEntryDate(TextBoxDataPath.Text) ?? DateTime.Today;
            if (earliest > DateTime.Today) earliest = DateTime.Today;

            DatePickerFrom.SelectedDate = earliest;
            DatePickerTo.SelectedDate = DateTime.Today;
          }
          else
          {
            ButtonNextPeriod.IsEnabled = true;
            ButtonPreviousPeriod.IsEnabled = true;

            DatePickerFrom.SelectedDate = selectedPreset.FromDate;
            DatePickerTo.SelectedDate = selectedPreset.ToDate;
          }

          UpdatePeriodTitleText();
          TriggerAutoRefresh();
        }
      }
      finally
      {
        _isUpdatingDates = false;
      }
    }

    private void UpdatePeriodTitleText()
    {
      if (TextPeriodTitle == null || !DatePickerFrom.SelectedDate.HasValue || !DatePickerTo.SelectedDate.HasValue)
      {
        return;
      }

      TextPeriodTitle.Width = 100;
      DateTime fromDate = DatePickerFrom.SelectedDate.Value.Date;
      DateTime toDate = DatePickerTo.SelectedDate.Value.Date;

      if (RadioPresetTag?.IsChecked == true || fromDate == toDate)
      {
        TextPeriodTitle.FontSize = 13;
        TextPeriodTitle.Text = fromDate.ToString("dd.MM.yyyy (ddd)");
      }
      else if (RadioPresetWoche?.IsChecked == true || (fromDate.DayOfWeek == DayOfWeek.Monday && toDate == fromDate.AddDays(6)))
      {
        TextPeriodTitle.FontSize = 13;
        int kw = System.Globalization.ISOWeek.GetWeekOfYear(fromDate);
        TextPeriodTitle.Text = $"{fromDate.Year} KW {kw}";
      }
      else if (RadioPresetMonat?.IsChecked == true || (fromDate.Day == 1 && toDate == fromDate.AddMonths(1).AddDays(-1)))
      {
        TextPeriodTitle.FontSize = 13;
        TextPeriodTitle.Text = fromDate.ToString("MMMM yyyy");
      }
      else if (RadioPresetJahr?.IsChecked == true || (fromDate.Day == 1 && fromDate.Month == 1 && toDate == new DateTime(fromDate.Year, 12, 31)))
      {
        TextPeriodTitle.FontSize = 13;
        TextPeriodTitle.Text = $"Jahr {fromDate.Year}";
      }
      else
      {
        TextPeriodTitle.FontSize = 10.5;
        TextPeriodTitle.Text = $"{fromDate:dd.MM.yyyy}\n{toDate:dd.MM.yyyy}";
      }
    }

    private void DatePicker_SelectedDateChanged(object? sender, SelectionChangedEventArgs e)
    {
      if (_isUpdatingDates) return;
      UpdatePeriodTitleText();
      TriggerAutoRefresh();
    }

    private void ButtonTodayPeriod_Click(object sender, RoutedEventArgs e)
    {
      _isUpdatingDates = true;
      try
      {
        DateTime today = DateTime.Today;
        if (RadioPresetTag.IsChecked == true)
        {
          DatePickerFrom.SelectedDate = today;
          DatePickerTo.SelectedDate = today;
        }
        else if (RadioPresetWoche.IsChecked == true)
        {
          int delta = DayOfWeek.Monday - today.DayOfWeek;
          if (delta > 0) delta -= 7;
          DateTime monday = today.AddDays(delta);
          DatePickerFrom.SelectedDate = monday;
          DatePickerTo.SelectedDate = monday.AddDays(6);
        }
        else if (RadioPresetJahr.IsChecked == true)
        {
          DatePickerFrom.SelectedDate = new DateTime(today.Year, 1, 1);
          DatePickerTo.SelectedDate = new DateTime(today.Year, 12, 31);
        }
        else
        {
          DatePickerFrom.SelectedDate = new DateTime(today.Year, today.Month, 1);
          DatePickerTo.SelectedDate = new DateTime(today.Year, today.Month, DateTime.DaysInMonth(today.Year, today.Month));
        }
      }
      finally
      {
        _isUpdatingDates = false;
      }
      UpdatePeriodTitleText();
      TriggerAutoRefresh();
    }

    private void ButtonPreviousPeriod_Click(object sender, RoutedEventArgs e)
    {
      if (ComboBoxPresets.SelectedItem is DatePreset selectedPreset && DatePickerFrom.SelectedDate.HasValue)
      {
        _isUpdatingDates = true;
        try
        {
          var targetConfig = DatabaseService.GetTargetHoursConfig(TextBoxDataPath.Text);
          var (fromDate, toDate) = MainViewModel.ChangePeriod(selectedPreset, DatePickerFrom.SelectedDate.Value, -1, targetConfig);
          DatePickerFrom.SelectedDate = fromDate;
          DatePickerTo.SelectedDate = toDate;
        }
        finally
        {
          _isUpdatingDates = false;
        }
        UpdatePeriodTitleText();
        TriggerAutoRefresh();
      }
    }

    private void ButtonNextPeriod_Click(object sender, RoutedEventArgs e)
    {
      if (ComboBoxPresets.SelectedItem is DatePreset selectedPreset && DatePickerFrom.SelectedDate.HasValue)
      {
        _isUpdatingDates = true;
        try
        {
          var targetConfig = DatabaseService.GetTargetHoursConfig(TextBoxDataPath.Text);
          var (fromDate, toDate) = MainViewModel.ChangePeriod(selectedPreset, DatePickerFrom.SelectedDate.Value, 1, targetConfig);
          DatePickerFrom.SelectedDate = fromDate;
          DatePickerTo.SelectedDate = toDate;
        }
        finally
        {
          _isUpdatingDates = false;
        }
        UpdatePeriodTitleText();
        TriggerAutoRefresh();
      }
    }

    private void ButtonRefresh_Click(object sender, RoutedEventArgs e)
    {
      TriggerAutoRefresh();
    }

    private void ButtonSelectPath_Click(object sender, RoutedEventArgs e)
    {
      SelectSettingsView();
    }

    private void SettingsCtrl_DatabasePathChanged(object? sender, string newPath)
    {
      TextBoxDataPath.Text = newPath;
      TriggerAutoRefresh();
    }

    private void SettingsCtrl_BreakWarningsSettingChanged(object? sender, bool isEnabled)
    {
      TriggerAutoRefresh();
    }

    private void TextBoxDataPath_TextChanged(object sender, TextChangedEventArgs e)
    {
      if (OverviewsCtrl != null)
      {
        OverviewsCtrl.DirectoryPath = TextBoxDataPath.Text;
      }
      UpdateDbChipVisuals(TextBoxDataPath.Text);
    }

    private void ButtonCreateOverview_Click(object sender, RoutedEventArgs e)
    {
      TriggerAutoRefresh();
    }

    private void ButtonOpenEditorForSelectedDate_Click(object sender, RoutedEventArgs e)
    {
      DateTime dateToOpen = DatePickerFrom.SelectedDate ?? DateTime.Today;
      OpenOrSelectEditorTab(dateToOpen);
    }

    private void TriggerAutoRefresh()
    {
      string path = TextBoxDataPath.Text;
      bool hasValidDb = !string.IsNullOrWhiteSpace(path) && System.IO.File.Exists(path);

      if (BannerNoDatabase != null)
      {
        BannerNoDatabase.Visibility = hasValidDb ? Visibility.Collapsed : Visibility.Visible;
      }

      if (!hasValidDb)
      {
        if (BannerNoEntries != null) BannerNoEntries.Visibility = Visibility.Collapsed;
        UpdateDbChipVisuals(path);
        return;
      }

      FileService.MigrateToSqlite(path);
      ReadDataFromDateRange(path);
      UpdateDbChipVisuals(path);

      Properties.Settings.Default.FolderPath = path;
      Properties.Settings.Default.Save();
    }

    private void UpdateDbChipVisuals(string path)
    {
      if (TextDbName != null)
      {
        string filename = System.IO.Path.GetFileName(path);
        TextDbName.Text = string.IsNullOrEmpty(filename) ? "Keine Datenbank" : filename;
      }
      if (ButtonDbChip != null)
      {
        ButtonDbChip.ToolTip = string.IsNullOrEmpty(path) ? "Keine Datenbank ausgewählt (Klick -> Einstellungen)" : $"Datenbank: {path} (Klick -> Einstellungen)";
      }
    }

    private void ReadDataFromDateRange(string path)
    {
      if (!DatePickerFrom.SelectedDate.HasValue || !DatePickerTo.SelectedDate.HasValue) return;

      DateTime fromDate = DatePickerFrom.SelectedDate.Value.Date;
      DateTime toDate = DatePickerTo.SelectedDate.Value.Date;

      if (fromDate > toDate)
      {
        MessageBox.Show("Das Startdatum muss vor dem Enddatum liegen.", "Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
        return;
      }

      Log.Information($"Lese Arbeitszeit-Daten aus '{path}' für den Zeitraum {fromDate:dd.MM.yyyy} bis {toDate:dd.MM.yyyy}.");

      Stopwatch stopwatch = new Stopwatch();
      stopwatch.Start();

      var summary = DatabaseService.CalculatePeriodSummary(path, fromDate, toDate);

      stopwatch.Stop();
      Log.Information($"Übersicht erzeugt ({stopwatch.ElapsedMilliseconds} ms). {summary.DailySummaries.Count} Arbeitstage verarbeitet. Gesamtdauer: {MainViewModel.FormatTimeSpan(summary.TotalActualDuration)} h.");

      bool hasEntries = summary.DailySummaries.Count > 0;
      if (BannerNoEntries != null)
      {
        BannerNoEntries.Visibility = hasEntries ? Visibility.Collapsed : Visibility.Visible;
        if (!hasEntries && TextNoEntriesSubtitle != null)
        {
          TextNoEntriesSubtitle.Text = $"Für den Zeitraum '{TextPeriodTitle.Text.Replace("\n", " – ")}' wurden keine Arbeitszeiteinträge in der Datenbank gefunden.";
        }
      }

      UpdateSummaryLabels(summary);

      OverviewsCtrl.IsDailySummaryVisible = (fromDate.Date != toDate.Date) && (summary.DailySummaries.Count > 1);
      OverviewsCtrl.BindDailySummaries(summary.DailySummaries);
      OverviewsCtrl.BindProjectSummaries(summary.ProjectSummaries);

      var targetConfig = DatabaseService.GetTargetHoursConfig(path);
      AnalyticsCtrl.RenderData(summary.ProjectSummaries, summary.DailySummaries, targetConfig, fromDate, toDate);
    }

    private void UpdateSummaryLabels(PeriodSummary summary)
    {
      _hasWorkedSummaryData = summary.WorkedDays > 0;
      if (_hasWorkedSummaryData || _isStatCardsEditMode)
      {
        SummaryPlaceholder.Visibility = Visibility.Collapsed;
        SummaryCardsPanel.Visibility = Visibility.Visible;

        CardTotal.Value = $"{MainViewModel.FormatTimeSpan(summary.TotalActualDuration)} h";
        CardTotal.Subtitle = $"an {summary.WorkedDays} Tagen";

        CardAverage.Value = $"{MainViewModel.FormatTimeSpan(summary.AverageWorkdayDuration)} h";
        CardAverage.Subtitle = $"pro Arbeitstag";

        string totalBalanceFormatted = MainViewModel.FormatTimeSpan(summary.TotalOvertimeBalance);
        string sign = summary.TotalOvertimeBalance > TimeSpan.Zero ? "+" : "";
        CardOvertime.Value = $"{sign}{totalBalanceFormatted} h";
        CardOvertime.Subtitle = $"Soll: {MainViewModel.FormatTimeSpan(summary.TotalTargetDuration)} h";

        CardOvertime.AccentBrush = summary.TotalOvertimeBalance >= TimeSpan.Zero
            ? (Brush)FindResource("SummaryPositiveBrush")
            : (Brush)FindResource("SummaryNegativeBrush");

        CardBreaks.Value = $"{MainViewModel.FormatTimeSpan(summary.TotalBreaks)} h";
        CardBreaks.Subtitle = $"∅ {MainViewModel.FormatTimeSpan(summary.AverageBreaks)} h / Tag";

        CardWorkWindow.Value = summary.AverageStartTime.HasValue && summary.AverageEndTime.HasValue
            ? $"{TimeSpan.FromTicks(summary.AverageStartTime.Value.Ticks):hh\\:mm} – {TimeSpan.FromTicks(summary.AverageEndTime.Value.Ticks):hh\\:mm}"
            : "08:00 – 17:00";
        CardWorkWindow.Subtitle = "∅ Start – Ende";
      }
      else
      {
        SummaryPlaceholder.Visibility = Visibility.Visible;
        SummaryCardsPanel.Visibility = Visibility.Collapsed;
      }
    }

    private void Window_Closing(object sender, CancelEventArgs e)
    {
      Log.Information("Anwendung beendet.");
    }
  }
}
