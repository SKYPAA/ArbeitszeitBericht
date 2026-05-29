using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;
using ArbeitszeitBericht.ViewModels;
using Microsoft.Win32;
using Serilog;
using Serilog.Events;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace ArbeitszeitBericht.Views
{
  public partial class MainWindow : Window
  {
    public MainWindow()
    {
      this.InitializeComponent();
      this.Init();
    }

    private void Init()
    {
      LoggingService.InitializeLogger(this.AppendLogToTextBox);
      Log.Information("Anwendung gestartet.");

      this.ComboBoxPresets.ItemsSource = DatePreset.Presets;
      this.ComboBoxPresets.SelectedIndex = 0;
      this.LoadUserConfig();
    }

    private void LoadUserConfig()
    {
      var config = Properties.Settings.Default;
      this.TextBoxDataPath.Text = config.FolderPath;
      this.MenuItemLog.IsChecked = config.IsLogVisible;
      this.BorderLog.Visibility = config.IsLogVisible ? Visibility.Visible : Visibility.Collapsed;
    }

    private void AppendLogToTextBox(string timestamp, LogEventLevel level, string message)
    {
      this.Dispatcher.Invoke(() =>
      {
        var paragraph = new Paragraph();
        paragraph.Margin = new Thickness(0);

        var timeRun = new Run($"{timestamp} ") { Foreground = (Brush)this.FindResource("PrimaryBrush") };
        var levelRun = new Run($"[{level}] ") { Foreground = this.GetColorForLevel(level) };
        var messageRun = new Run(message) { Foreground = (Brush)this.FindResource("TextBrush") };

        paragraph.Inlines.Add(timeRun);
        paragraph.Inlines.Add(levelRun);
        paragraph.Inlines.Add(messageRun);

        this.LogDocument.Blocks.Add(paragraph);
        this.RichTextBoxLog.ScrollToEnd();
      });
    }

    private Brush GetColorForLevel(LogEventLevel level)
    {
      return level switch
      {
        LogEventLevel.Debug => Brushes.Gray,
        LogEventLevel.Information => (Brush)this.FindResource("SuccessBrush"),
        LogEventLevel.Warning => (Brush)this.FindResource("WarningBrush"),
        LogEventLevel.Error or LogEventLevel.Fatal => (Brush)this.FindResource("ErrorBrush"),
        _ => (Brush)this.FindResource("TextBrush")
      };
    }

    private void MenuItemNew_Click(object sender, RoutedEventArgs e)
    {
      new TextEditorWindow().Show();
    }

    private void MenuItemOpen_Click(object sender, RoutedEventArgs e)
    {
      var openFileDialog = new OpenFileDialog { Filter = "Textdateien (*.txt)|*.txt|Alle Dateien (*.*)|*.*" };
      if (openFileDialog.ShowDialog() == true)
      {
        new TextEditorWindow(openFileDialog.FileName).Show();
      }
    }

    private void MenuItemExit_Click(object sender, RoutedEventArgs e)
    {
      this.Close();
    }

    private void MenuItemLog_CheckedChanged(object sender, RoutedEventArgs e)
    {
      if (this.BorderLog != null)
      {
        bool isChecked = this.MenuItemLog.IsChecked;
        this.BorderLog.Visibility = isChecked ? Visibility.Visible : Visibility.Collapsed;
        Properties.Settings.Default.IsLogVisible = isChecked;
        Properties.Settings.Default.Save();
      }
    }

    private void MenuItemDarkMode_CheckedChanged(object sender, RoutedEventArgs e)
    {
      if (this.MenuItemDarkMode.IsChecked != App.IsDarkMode)
      {
        App.ToggleTheme();
      }
    }

    private void MenuItemAbout_Click(object sender, RoutedEventArgs e)
    {
      MessageBox.Show(this,
          $"Version: 1.0\n" +
          $"Datum: {File.GetLastWriteTime(System.Reflection.Assembly.GetExecutingAssembly().Location)}\n\n" +
          $"Umgebung: {RuntimeInformation.FrameworkDescription}\n" +
          $"OS: {RuntimeInformation.OSDescription}",
          "Über ArbeitszeitBericht");
    }

    private void ComboBoxPresets_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
      if (this.ComboBoxPresets.SelectedItem is DatePreset selectedPreset)
      {
        if (selectedPreset.Name == "Alle bis heute")
        {
          this.ButtonNextPeriod.IsEnabled = false;
          this.ButtonPreviousPeriod.IsEnabled = false;
        }
        else
        {
          this.ButtonNextPeriod.IsEnabled = true;
          this.ButtonPreviousPeriod.IsEnabled = true;
        }

        this.DatePickerFrom.SelectedDate = selectedPreset.FromDate;
        this.DatePickerTo.SelectedDate = selectedPreset.ToDate;
      }
    }

    private void ButtonPreviousPeriod_Click(object sender, RoutedEventArgs e)
    {
      if (this.ComboBoxPresets.SelectedItem is DatePreset selectedPreset && this.DatePickerFrom.SelectedDate.HasValue)
      {
        var (fromDate, toDate) = MainViewModel.ChangePeriod(selectedPreset, this.DatePickerFrom.SelectedDate.Value, -1);
        this.DatePickerFrom.SelectedDate = fromDate;
        this.DatePickerTo.SelectedDate = toDate;
      }
    }

    private void ButtonNextPeriod_Click(object sender, RoutedEventArgs e)
    {
      if (this.ComboBoxPresets.SelectedItem is DatePreset selectedPreset && this.DatePickerFrom.SelectedDate.HasValue)
      {
        var (fromDate, toDate) = MainViewModel.ChangePeriod(selectedPreset, this.DatePickerFrom.SelectedDate.Value, 1);
        this.DatePickerFrom.SelectedDate = fromDate;
        this.DatePickerTo.SelectedDate = toDate;
      }
    }

    private void ButtonSelectPath_Click(object sender, RoutedEventArgs e)
    {
      var folderDialog = new OpenFolderDialog();
      if (folderDialog.ShowDialog() == true)
      {
        this.TextBoxDataPath.Text = folderDialog.FolderName;
      }
    }

    private void TextBoxDataPath_TextChanged(object sender, TextChangedEventArgs e)
    {
      if (this.OverviewsCtrl != null)
      {
        this.OverviewsCtrl.DirectoryPath = this.TextBoxDataPath.Text;
      }
    }

    private void ButtonCreateOverview_Click(object sender, RoutedEventArgs e)
    {
      this.ButtonCreateOverview.IsEnabled = false;
      string path = this.TextBoxDataPath.Text;

      if (!MainViewModel.DirectoryExists(path))
      {
        MessageBox.Show("Ungültiger Dateipfad", "Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
        this.ButtonCreateOverview.IsEnabled = true;
        return;
      }

      this.ReadDataFromDateRange(path);

      Properties.Settings.Default.FolderPath = this.TextBoxDataPath.Text;
      Properties.Settings.Default.Save();
      this.ButtonCreateOverview.IsEnabled = true;
    }

    private void ReadDataFromDateRange(string path)
    {
      if (!this.DatePickerFrom.SelectedDate.HasValue || !this.DatePickerTo.SelectedDate.HasValue) return;

      DateTime fromDate = this.DatePickerFrom.SelectedDate.Value.Date;
      DateTime toDate = this.DatePickerTo.SelectedDate.Value.Date;

      if (fromDate > toDate)
      {
        MessageBox.Show("Das Startdatum muss vor dem Enddatum liegen.", "Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
        return;
      }

      Stopwatch stopwatch = new Stopwatch();
      stopwatch.Start();

      var (dailySummaries, projectSummaries) = FileService.ReadFilesInRange(path, fromDate, toDate);

      TimeSpan totalTime = dailySummaries.Aggregate(TimeSpan.Zero, (sum, day) => sum + day.Duration);

      if (dailySummaries.Count == 0)
      {
        MessageBox.Show("Keine Arbeitszeiten im ausgewählten Zeitraum gefunden.", "Information", MessageBoxButton.OK, MessageBoxImage.Information);
        return;
      }

      stopwatch.Stop();
      Log.Information($"Übersicht erzeugen dauerte {stopwatch.ElapsedMilliseconds} ms");

      this.UpdateSummaryLabels(totalTime, dailySummaries.Count);

      this.OverviewsCtrl.BindDailySummaries(dailySummaries);
      this.OverviewsCtrl.BindProjectSummaries(projectSummaries);
    }

    private void UpdateSummaryLabels(TimeSpan totalTime, int workedDays)
    {
      this.LabelAdditionalInfo.Text = string.Empty;

      if (workedDays > 0)
      {
        var averageTime = new TimeSpan(totalTime.Ticks / workedDays);
        var overtime = totalTime - TimeSpan.FromHours(8 * workedDays);

        this.LabelAdditionalInfo.Text = $"Σ  {MainViewModel.FormatTimeSpan(totalTime)} h an {workedDays} Tagen\n" +
                                 $"∅ {MainViewModel.FormatTimeSpan(averageTime)} h pro Tag\n" +
                                 $"Σ  {MainViewModel.FormatTimeSpan(overtime)} h Überstunden";
      }
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
      Log.Information("Anwendung beendet.");
    }

    private void ButtonMinimize_Click(object sender, RoutedEventArgs e)
    {
      this.WindowState = WindowState.Minimized;
    }

    private void ButtonMaximize_Click(object sender, RoutedEventArgs e)
    {
      if (this.WindowState == WindowState.Maximized)
      {
        this.WindowState = WindowState.Normal;
      }
      else
      {
        this.WindowState = WindowState.Maximized;
      }
    }

    private void ButtonClose_Click(object sender, RoutedEventArgs e)
    {
      this.Close();
    }
  }
}
