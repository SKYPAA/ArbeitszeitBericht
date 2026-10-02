using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using ArbeitszeitBericht.Helpers;

namespace ArbeitszeitBericht.Views
{
  // Help popup opened from the "?" button next to the Schatteneffekte / Animationen
  // sliders in the Leistung (performance) settings tab. Explains, per stage, which concrete
  // visual effects that stage turns on or off - the sliders themselves only show each
  // stage's short name, not what it does.
  //
  // Builds its cards straight from Helpers.PerformanceStages.Shadow/.Animation - the same
  // list SettingsView reads to size the slider and its tick labels - so adding a stage there
  // automatically gets a card here too, in the right place, with no separate list to update.
  public partial class PerformanceInfoDialog : Window
  {
    public PerformanceInfoDialog()
    {
      InitializeComponent();
    }

    private void ButtonClose_Click(object sender, RoutedEventArgs e)
    {
      Close();
    }

    // Fills the dialog with a heading, an intro line, and one card per stage (highest stage
    // first, i.e. the reverse of the slider's left-to-right/ascending order, so "Voll" reads
    // first as the default/best case), then shows it modally. Kept as a single entry point so
    // both sliders' popups are built the same way and only their content differs.
    private static void ShowInfo(Window? owner, string heading, string intro, IReadOnlyList<PerformanceStage> stages)
    {
      var dialog = new PerformanceInfoDialog
      {
        Title = heading
      };

      if (owner != null && owner.IsVisible)
      {
        dialog.Owner = owner;
        dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
      }
      else
      {
        dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
      }

      dialog.TextHeading.Text = heading;
      dialog.TextIntro.Text = intro;

      var geometryConverter = new GeometryConverter();
      dialog.PathIcon.Data = (Geometry)geometryConverter.ConvertFromString(
          "M11,9H13V7H11M12,20A8,8 0 0,1 4,12A8,8 0 0,1 12,4A8,8 0 0,1 20,12A8,8 0 0,1 12,20M12,2A10,10 0 0,0 2,12A10,10 0 0,0 12,22A10,10 0 0,0 22,12A10,10 0 0,0 12,2M11,17H13V11H11V17Z")!;
      dialog.IconContainer.Background = new SolidColorBrush(Color.FromArgb(40, 59, 130, 246));
      dialog.PathIcon.Fill = new SolidColorBrush(Color.FromRgb(59, 130, 246));

      for (int i = stages.Count - 1; i >= 0; i--)
      {
        dialog.StackPanelStages.Children.Add(BuildStageCard(dialog, stages[i]));
      }

      dialog.ShowDialog();
    }

    // Takes the dialog instance (not Application.Current) so FindResource also sees
    // the StageCardStyle/EffectBulletDotStyle/EffectTextStyle keys declared in this
    // window's own Window.Resources, not just app-wide resources - FrameworkElement.
    // FindResource walks up from the element that calls it, and a static
    // Application.Current.FindResource call would only see App.xaml's resources.
    private static Border BuildStageCard(FrameworkElement owner, PerformanceStage stage)
    {
      var card = new Border
      {
        Style = (Style)owner.FindResource("StageCardStyle")
      };

      var outer = new StackPanel();
      card.Child = outer;

      // Badge row: colored dot + stage name (Aus / Reduziert / Voll / ...)
      var badgeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
      var accentBrush = new SolidColorBrush(stage.AccentColor);

      var badgeDot = new Ellipse
      {
        Width = 9,
        Height = 9,
        Fill = accentBrush,
        Margin = new Thickness(0, 0, 8, 0),
        VerticalAlignment = VerticalAlignment.Center
      };
      badgeRow.Children.Add(badgeDot);

      var badgeText = new TextBlock
      {
        Text = stage.Label,
        FontSize = 13,
        FontWeight = FontWeights.SemiBold,
        Foreground = accentBrush,
        VerticalAlignment = VerticalAlignment.Center
      };
      badgeRow.Children.Add(badgeText);

      outer.Children.Add(badgeRow);

      // One line per affected feature, with a check/cross-style dot indicating
      // whether that feature is on or off at this stage. Uses a Grid (fixed-width
      // dot column + a "*" text column), NOT a horizontal StackPanel: a StackPanel
      // gives its children unconstrained width, so TextWrapping="Wrap" on the
      // TextBlock had nothing to wrap against and long bullets rendered as one
      // unbroken line spilling past the card. The Grid's "*" column gives the
      // TextBlock an actual width to wrap within.
      foreach (var effect in stage.Effects)
      {
        var row = new Grid { Margin = new Thickness(0, 0, 0, 4) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var dot = new Ellipse
        {
          Style = (Style)owner.FindResource("EffectBulletDotStyle"),
          Fill = new SolidColorBrush(effect.Enabled ? Color.FromRgb(34, 197, 94) : Color.FromRgb(148, 163, 184))
        };
        Grid.SetColumn(dot, 0);
        row.Children.Add(dot);

        var text = new TextBlock
        {
          Style = (Style)owner.FindResource("EffectTextStyle"),
          Text = effect.Text,
          Opacity = effect.Enabled ? 1.0 : 0.7
        };
        Grid.SetColumn(text, 1);
        row.Children.Add(text);

        outer.Children.Add(row);
      }

      return card;
    }

    // ── Content for the two sliders ────────────────────────────────────────────────
    //
    // Both entry points just point ShowInfo at the same PerformanceStages list SettingsView
    // uses for the slider itself (see Helpers/PerformanceStages.cs) - add a stage there and
    // it appears here too, with no wording to duplicate in this file.

    public static void ShowForShadowLevel(Window? owner)
    {
      ShowInfo(
          owner,
          "Schatteneffekte",
          "Diese Stufe legt fest, wo im Programm Schlagschatten gezeichnet werden. Änderungen wirken sofort, ohne Neustart.",
          PerformanceStages.Shadow);
    }

    public static void ShowForGlassLevel(Window? owner)
    {
      ShowInfo(
          owner,
          "Glas-Effekte",
          "Diese Stufe legt fest, ob Inhalte hinter Leisten und Benachrichtigungen live weichgezeichnet werden. Sie wirkt nur mit dem Material Liquid Glass. Änderungen wirken sofort, ohne Neustart.",
          PerformanceStages.Glass);
    }

    public static void ShowForAnimationLevel(Window? owner)
    {
      ShowInfo(
          owner,
          "Animationen",
          "Diese Stufe legt fest, welche Übergänge und Bewegungseffekte in der gesamten Anwendung laufen. Änderungen wirken sofort, ohne Neustart.",
          PerformanceStages.Animation);
    }
  }
}
