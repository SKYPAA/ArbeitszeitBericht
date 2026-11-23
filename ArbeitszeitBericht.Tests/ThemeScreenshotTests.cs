using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ArbeitszeitBericht.Services;
using ArbeitszeitBericht.Views;

namespace ArbeitszeitBericht.Tests;

/// <summary>
/// Not a check: with AZB_THEME_SHOTS set to a folder, renders the main window (every system view and an
/// editor tab) and a gallery of the shared controls in the theme named by AZB_THEME_SHOTS_THEME (default
/// Light) into PNG files, so a human can look at a theme without starting the app. The window is shown
/// DWM-CLOAKED (never visible, never focused - like EdgeTrackerSizeTests); if cloaking fails nothing is
/// rendered. A synthetic database with a few weeks of entries is used, the user's settings are only changed
/// in memory (never saved).
/// </summary>
public class ThemeScreenshotTests
{
    private const int DWMWA_CLOAK = 13;
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [Fact]
    public void RenderThemeScreenshots_WhenAsked()
    {
        string? folder = Environment.GetEnvironmentVariable("AZB_THEME_SHOTS");
        if (string.IsNullOrEmpty(folder)) return;
        Directory.CreateDirectory(folder);
        string themeName = Environment.GetEnvironmentVariable("AZB_THEME_SHOTS_THEME") ?? "Light";

        Exception? error = null;
        var thread = new Thread(() =>
        {
            TestDatabase? db = null;
            try
            {
                // The first dispatcher pump runs App.OnStartup (an Application starts itself once its dispatcher
                // runs): in a test host it does nothing (App.IsAppProcess). Let it run first, so its own ApplyTheme (the
                // test host's default settings) does not override the theme set below.
                // Like a real UI thread: await continuations (dashboard and project loads) come back to this thread.
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                if (Application.Current == null) { var app = new App(); app.InitializeComponent(); }
                Application.Current!.ShutdownMode = ShutdownMode.OnExplicitShutdown; // closing a rendered window must not end the app
                Pump(50);

                db = new TestDatabase();
                BuildSampleMonth(db);
                // Properties.Settings is internal: set the values in memory through the public indexer (never saved).
                var settingsType = typeof(App).Assembly.GetType("ArbeitszeitBericht.Properties.Settings")!;
                var settings = (System.Configuration.ApplicationSettingsBase)settingsType.GetProperty("Default", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
                settings["FolderPath"] = db.DbPath;
                settings["DefaultTimeframePreset"] = "Monat";

                var mode = Enum.Parse<AppThemeMode>(themeName, true);
                typeof(App).GetProperty(nameof(App.CurrentThemeMode))!.SetValue(null, mode);
                App.ApplyTheme();

                RenderGallery(Path.Combine(folder, $"{themeName}-gallery.png"));
                RenderMessageBox(Path.Combine(folder, $"{themeName}-messagebox.png"));

                var window = new MainWindow { Width = 1280, Height = 820, WindowStartupLocation = WindowStartupLocation.Manual, Left = 0, Top = 0, ShowActivated = false };
                if (!Cloak(window)) { window.Close(); return; }
                window.Show();
                Pump(3500);
                Render(window, Path.Combine(folder, $"{themeName}-1-dashboard.png"));

                var pages = window.FindName("TabsDashboardOverviews") as TabControl;
                if (pages != null)
                {
                    pages.SelectedIndex = pages.SelectedIndex == 0 ? 1 : 0;
                    Pump(900);
                    Render(window, Path.Combine(folder, $"{themeName}-2-dashboard-other-page.png"));
                }

                window.SelectAbsenceView(); Pump(900);
                Render(window, Path.Combine(folder, $"{themeName}-3-absence.png"));
                window.SelectProjectsView(); Pump(1200);
                Render(window, Path.Combine(folder, $"{themeName}-4-projects.png"));
                window.SelectTargetHoursView(); Pump(900);
                // The first equalizer slider gets the keyboard focus, so its focus look is in the picture.
                FindFirst<Slider>(window)?.Focus(); Pump(200);
                Render(window, Path.Combine(folder, $"{themeName}-5-targethours.png"));
                window.SelectSettingsView(); Pump(900);
                Render(window, Path.Combine(folder, $"{themeName}-6-settings.png"));
                window.OpenOrSelectEditorTab(DateTime.Today.AddDays(-1)); Pump(1200);
                Render(window, Path.Combine(folder, $"{themeName}-7-editor.png"));

                ToastService.Success("Einträge vom 19.11.2026 gespeichert");
                Pump(700);
                Render(window, Path.Combine(folder, $"{themeName}-8-toast.png"));

                window.Close();
            }
            catch (Exception ex) { error = ex; }
            finally { db?.Dispose(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
    }

    private static void BuildSampleMonth(TestDatabase db)
    {
        db.SetTargetHours(new Models.TargetHoursConfig { InitialOvertimeHours = 3.5 });
        string[] projects = { "Kunde A - Migration", "Kunde B - Support", "Intern - Meeting", "Kunde C - Schnittstelle" };
        var start = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        int i = 0;
        for (var d = start; d < DateTime.Today; d = d.AddDays(1))
        {
            if (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
            i++;
            if (i == 6)
            {
                DatabaseService.SaveAbsenceRange(db.DbPath, d, d, "Urlaub", skipWeekends: true, useTargetHours: true, customHoursPerDay: 0);
                continue;
            }
            db.SaveDay(d,
                ("07:45", projects[i % 4]), ("10:15", projects[(i + 1) % 4]), ("12:00", "Pause"),
                ("12:30", projects[(i + 2) % 4]), (i % 3 == 0 ? "17:10" : "16:20", "Feierabend"));
        }
    }

    private static void RenderGallery(string file)
    {
        var grid = new DataGrid { AutoGenerateColumns = true, Height = 120, ItemsSource = new[] { new { Projekt = "Kunde A", Dauer = "04:30" }, new { Projekt = "Kunde B", Dauer = "02:15" } } };
        var tabs = new TabControl { Height = 90 };
        tabs.Items.Add(new TabItem { Header = "Allgemein", Content = new TextBlock { Text = "Seite 1" }, IsSelected = true });
        tabs.Items.Add(new TabItem { Header = "Zeiterfassung", Content = new TextBlock { Text = "Seite 2" } });
        var menu = new Menu();
        var file1 = new MenuItem { Header = "_Datei" };
        file1.Items.Add(new MenuItem { Header = "Öffnen" });
        menu.Items.Add(file1);
        menu.Items.Add(new MenuItem { Header = "_Bearbeiten" });
        var combo = new ComboBox { Width = 160 };
        combo.Items.Add("Kunde A"); combo.Items.Add("Kunde B"); combo.SelectedIndex = 0;

        var left = new StackPanel { Margin = new Thickness(10) };
        left.Children.Add(menu);
        left.Children.Add(new Button { Content = "Normaler Button", Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left });
        left.Children.Add(new Button { Content = "Speichern", Style = (Style)Application.Current.FindResource("PrimaryButton"), Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left });
        left.Children.Add(new Button { Content = "Sekundär", Style = (Style)Application.Current.FindResource("SecondaryButtonStyle"), Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left });
        left.Children.Add(new Button { Content = "Deaktiviert", IsEnabled = false, Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left });
        left.Children.Add(new TextBox { Text = "Eingabefeld", Width = 200, Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left });
        left.Children.Add(combo);
        left.Children.Add(new CheckBox { Content = "Kontrollkästchen", IsChecked = true, Margin = new Thickness(0, 8, 0, 0) });
        left.Children.Add(new CheckBox { Content = "Nicht gesetzt", Margin = new Thickness(0, 4, 0, 0) });
        left.Children.Add(new RadioButton { Content = "Option 1", IsChecked = true, GroupName = "g", Margin = new Thickness(0, 8, 0, 0) });
        left.Children.Add(new RadioButton { Content = "Option 2", GroupName = "g", Margin = new Thickness(0, 4, 0, 0) });
        left.Children.Add(new Slider { Width = 200, Minimum = 0, Maximum = 2, Value = 1, Style = (Style)Application.Current.FindResource("ModernHorizontalSliderStyle"), Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left });
        left.Children.Add(new ProgressBar { Width = 200, Height = 18, Value = 60, Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left });
        left.Children.Add(new DatePicker { Width = 160, SelectedDate = DateTime.Today, Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left });

        var right = new StackPanel { Margin = new Thickness(10) };
        right.Children.Add(new GroupBox { Header = "Gruppe", Content = new TextBlock { Text = "Inhalt einer GroupBox" }, Margin = new Thickness(0, 0, 0, 8) });
        right.Children.Add(tabs);
        right.Children.Add(grid);
        right.Children.Add(new ScrollBar { Orientation = Orientation.Horizontal, Width = 220, Minimum = 0, Maximum = 100, ViewportSize = 30, Value = 20, Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left });
        right.Children.Add(new Border { Style = (Style)Application.Current.FindResource("CardBorderStyle"), Padding = new Thickness(10), Margin = new Thickness(0, 8, 0, 0), Child = new TextBlock { Text = "Karte (CardBorderStyle)" } });
        right.Children.Add(new Calendar { Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left });

        var root = new Grid();
        root.ColumnDefinitions.Add(new ColumnDefinition());
        root.ColumnDefinitions.Add(new ColumnDefinition());
        root.Children.Add(left);
        Grid.SetColumn(right, 1);
        root.Children.Add(right);

        var window = new Window { Width = 760, Height = 760, Content = root, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = 0, Top = 0 };
        window.SetResourceReference(Window.BackgroundProperty, "WindowBackgroundBrush");
        window.SetResourceReference(Window.ForegroundProperty, "TextBrush");
        if (!Cloak(window)) { window.Close(); return; }
        window.Show();
        Pump(500);
        Render(window, file);

        // Popups are windows of their own: open them and render their roots.
        var contextMenu = new ContextMenu { PlacementTarget = left, Placement = PlacementMode.Relative, HorizontalOffset = 0, VerticalOffset = 0 };
        contextMenu.Items.Add(new MenuItem { Header = "Im Projekt-Editor öffnen", Icon = new Views.Icon { Kind = Helpers.IconKind.Edit } });
        contextMenu.Items.Add(new MenuItem { Header = "TFS ID kopieren", InputGestureText = "Strg+C" });
        contextMenu.Items.Add(new Separator());
        contextMenu.Items.Add(new MenuItem { Header = "Deaktiviert", IsEnabled = false });
        contextMenu.IsOpen = true;
        Pump(300);
        RenderPopup(contextMenu, Path.ChangeExtension(file, null) + "-contextmenu.png");
        contextMenu.IsOpen = false;

        combo.IsDropDownOpen = true;
        Pump(300);
        if (combo.Template.FindName("PART_Popup", combo) is Popup popup && popup.Child != null)
            RenderPopup(popup.Child, Path.ChangeExtension(file, null) + "-dropdown.png");
        combo.IsDropDownOpen = false;
        window.Close();
    }

    private static void RenderPopup(Visual visual, string file)
    {
        if (PresentationSource.FromVisual(visual)?.RootVisual is not FrameworkElement root) return;
        root.UpdateLayout();
        var bmp = new RenderTargetBitmap((int)Math.Max(1, Math.Ceiling(root.ActualWidth)), (int)Math.Max(1, Math.Ceiling(root.ActualHeight)), 96, 96, PixelFormats.Pbgra32);
        bmp.Render(root);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        using var stream = File.Create(file);
        encoder.Save(stream);
    }

    private static void RenderMessageBox(string file)
    {
        var window = new CustomMessageBox { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = 0, Top = 0, Title = "Ungespeicherte Änderungen" };
        ((TextBlock)window.FindName("TextMessage")).Text = "Möchten Sie die Änderungen am 19.11.2026 speichern?";
        var flags = BindingFlags.NonPublic | BindingFlags.Static;
        typeof(CustomMessageBox).GetMethod("ConfigureIcon", flags)?.Invoke(null, new object[] { window, MessageBoxImage.Question });
        typeof(CustomMessageBox).GetMethod("ConfigureButtons", flags)?.Invoke(null, new object[] { window, MessageBoxButton.YesNoCancel });
        if (!Cloak(window)) { window.Close(); return; }
        window.Show();
        Pump(400);
        Render(window, file);
        window.Close();
    }

    private static T? FindFirst<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T found && (child is not UIElement e || e.IsVisible)) return found;
            if (FindFirst<T>(child) is T deeper) return deeper;
        }
        return null;
    }

    private static bool Cloak(Window window)
    {
        IntPtr hwnd = new WindowInteropHelper(window).EnsureHandle();
        int cloak = 1;
        return DwmSetWindowAttribute(hwnd, DWMWA_CLOAK, ref cloak, sizeof(int)) == 0;
    }

    private static void Pump(int ms)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(ms) };
        timer.Tick += (s, e) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private static void Render(Window window, string file)
    {
        window.UpdateLayout();
        var root = (FrameworkElement)VisualTreeHelper.GetChild(window, 0);
        var dpi = VisualTreeHelper.GetDpi(window);
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth * dpi.DpiScaleX), (int)Math.Ceiling(root.ActualHeight * dpi.DpiScaleY),
            96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(window.Background ?? Brushes.White, null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
            dc.DrawRectangle(new VisualBrush(root) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
        }
        bmp.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        using var stream = File.Create(file);
        encoder.Save(stream);
    }
}
