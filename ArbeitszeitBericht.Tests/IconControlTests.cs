using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Views;

namespace ArbeitszeitBericht.Tests;

/// <summary>The <see cref="Icon"/> control, loaded from XAML like the app does (no window is opened).</summary>
public class IconControlTests
{
    private const string Header =
        "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
        "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" " +
        "xmlns:local=\"clr-namespace:ArbeitszeitBericht.Views;assembly=ArbeitszeitBericht\"";

    private static void Sta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() => { try { action(); } catch (Exception ex) { error = ex; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null) throw error;
    }

    private static T Load<T>(string xaml) where T : class
    {
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xaml));
        return (T)XamlReader.Load(stream);
    }

    private static void Layout(FrameworkElement root, double width = 300, double height = 100)
    {
        root.Measure(new Size(width, height));
        root.Arrange(new Rect(0, 0, width, height));
        root.UpdateLayout();
    }

    [Fact]
    public void KindIsParsedFromXaml()
    {
        Sta(() =>
        {
            var icon = Load<Icon>($"<local:Icon {Header} Kind=\"Edit\" Width=\"18\" Height=\"18\"/>");
            Assert.Equal(IconKind.Edit, icon.Kind);
        });
    }

    [Fact]
    public void TakesTheColorOfTheSurroundingText_UnlessFillIsSet()
    {
        Sta(() =>
        {
            var panel = Load<StackPanel>(
                $"<StackPanel {Header} TextElement.Foreground=\"Red\">" +
                "<local:Icon x:Name=\"inherited\" Kind=\"Close\"/>" +
                "<local:Icon x:Name=\"explicit\" Kind=\"Close\" Fill=\"Blue\"/>" +
                "</StackPanel>");
            Layout(panel);
            var inherited = (Icon)panel.Children[0];
            var explicitFill = (Icon)panel.Children[1];
            Assert.Equal(Colors.Red, ((SolidColorBrush)inherited.ResolvedFill!).Color);
            Assert.Equal(Colors.Blue, ((SolidColorBrush)explicitFill.Fill!).Color);
        });
    }

    [Fact]
    public void FollowsAButtonsForeground()
    {
        Sta(() =>
        {
            var button = Load<Button>($"<Button {Header} Foreground=\"Green\"><local:Icon Kind=\"Add\"/></Button>");
            Layout(button);
            var icon = (Icon)button.Content;
            Assert.Equal(Colors.Green, ((SolidColorBrush)icon.ResolvedFill!).Color);

            button.Foreground = Brushes.Orange; // hover / disabled states change the foreground
            Assert.Equal(Colors.Orange, ((SolidColorBrush)icon.ResolvedFill!).Color);
        });
    }

    private static Color CenterPixel(FrameworkElement element, int size)
    {
        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(element);
        var px = new byte[4];
        bitmap.CopyPixels(new Int32Rect(size / 2, size / 2, 1, 1), px, 4, 0);
        return Color.FromRgb(px[2], px[1], px[0]);
    }

    [Fact]
    public void RedrawsInANewColor_WhenTheSurroundingForegroundChanges()
    {
        Sta(() =>
        {
            // Add is a plus: the center of the grid is always covered.
            var button = Load<Button>($"<Button {Header} Foreground=\"#FF0000\" Width=\"40\" Height=\"40\" Padding=\"0\" BorderThickness=\"0\" Background=\"White\">" +
                                      "<local:Icon Kind=\"Add\" Width=\"30\" Height=\"30\"/></Button>");
            Layout(button, 40, 40);
            Assert.Equal(Colors.Red, CenterPixel(button, 40));

            button.Foreground = new SolidColorBrush(Color.FromRgb(0, 0, 255));
            Layout(button, 40, 40);
            Assert.Equal(Color.FromRgb(0, 0, 255), CenterPixel(button, 40));
        });
    }

    [Fact]
    public void FillFromAStyleOrTemplateBeatsTheTextColor()
    {
        Sta(() =>
        {
            // Regression: a default Fill that was a local binding blocked every Fill set by a style / template (nav icons lost their color).
            var panel = Load<StackPanel>(
                $"<StackPanel {Header} TextElement.Foreground=\"Red\" Width=\"40\" Height=\"40\">" +
                "<StackPanel.Resources><Style x:Key=\"Blue\" TargetType=\"local:Icon\"><Setter Property=\"Fill\" Value=\"Blue\"/></Style></StackPanel.Resources>" +
                "<local:Icon Kind=\"Add\" Width=\"30\" Height=\"30\" Style=\"{StaticResource Blue}\"/></StackPanel>");
            Layout(panel, 40, 40);
            var icon = (Icon)panel.Children[0];
            Assert.Equal(Colors.Blue, ((SolidColorBrush)icon.ResolvedFill!).Color);
        });
    }

    [Fact]
    public void ScalesWithTheFontSize_WhenNoSizeIsSet_AndKeepsAnExplicitSize()
    {
        Sta(() =>
        {
            var panel = Load<StackPanel>(
                $"<StackPanel {Header} TextElement.FontSize=\"20\">" +
                "<local:Icon Kind=\"Info\"/>" +
                "<local:Icon Kind=\"Info\" Width=\"10\" Height=\"10\"/>" +
                "</StackPanel>");
            Layout(panel);
            var auto = (Icon)panel.Children[0];
            var fixedSize = (Icon)panel.Children[1];
            Assert.Equal(24, auto.ActualWidth, 3);   // 1.2 x the font size
            Assert.Equal(auto.ActualWidth, auto.ActualHeight, 3);
            Assert.Equal(10, fixedSize.ActualWidth, 3);
            Assert.Equal(10, fixedSize.ActualHeight, 3);
        });
    }

    [Fact]
    public void KindCanBeBoundAndChangedAtRuntime_AndNullDrawsNothing()
    {
        Sta(() =>
        {
            var icon = Load<Icon>($"<local:Icon {Header} Width=\"16\" Height=\"16\"/>");
            Assert.Null(icon.Kind);
            icon.Kind = IconKind.Check;
            icon.Kind = IconKind.Settings;
            icon.Kind = null;
            Layout(icon, 16, 16);
        });
    }
}
