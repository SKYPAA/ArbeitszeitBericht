using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ArbeitszeitBericht.Views
{
  // Help popup opened from the "?" button next to the Schatteneffekte / Animationen
  // sliders in the Leistung (performance) settings tab. Explains, per stage
  // (Aus / Reduziert / Voll), which concrete visual effects that stage turns on or off -
  // the sliders themselves only show the three stage names, not what they do.
  //
  // One stage's content, for one bullet line in its card.
  public sealed class PerformanceStageEffect
  {
    public string Text { get; }
    public bool Enabled { get; }

    public PerformanceStageEffect(string text, bool enabled)
    {
      Text = text;
      Enabled = enabled;
    }
  }

  // One card in the dialog (one row of the slider: Aus, Reduziert, or Voll).
  public sealed class PerformanceStageInfo
  {
    public string Name { get; }
    public Color AccentColor { get; }
    public IReadOnlyList<PerformanceStageEffect> Effects { get; }

    public PerformanceStageInfo(string name, Color accentColor, IReadOnlyList<PerformanceStageEffect> effects)
    {
      Name = name;
      AccentColor = accentColor;
      Effects = effects;
    }
  }

  public partial class PerformanceInfoDialog : Window
  {
    // Same three accent colors as elsewhere in the app for this kind of "level"
    // semantics (see CustomMessageBox: red = off/error, amber = reduced/warning,
    // green = full/success), so the dialog reads consistently with the rest of the UI
    // rather than inventing a fourth color language.
    private static readonly Color OffColor = Color.FromRgb(239, 68, 68);
    private static readonly Color ReducedColor = Color.FromRgb(245, 158, 11);
    private static readonly Color FullColor = Color.FromRgb(34, 197, 94);

    public PerformanceInfoDialog()
    {
      InitializeComponent();
    }

    private void ButtonClose_Click(object sender, RoutedEventArgs e)
    {
      Close();
    }

    // Fills the dialog with a heading, an intro line, and one card per stage, then
    // shows it modally. Kept as a single entry point so both sliders' popups are built
    // the same way and only their content (Content()) differs.
    private static void ShowInfo(Window? owner, string heading, string intro, IReadOnlyList<PerformanceStageInfo> stages)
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

      foreach (var stage in stages)
      {
        dialog.StackPanelStages.Children.Add(BuildStageCard(dialog, stage));
      }

      dialog.ShowDialog();
    }

    // Takes the dialog instance (not Application.Current) so FindResource also sees
    // the StageCardStyle/EffectBulletDotStyle/EffectTextStyle keys declared in this
    // window's own Window.Resources, not just app-wide resources - FrameworkElement.
    // FindResource walks up from the element that calls it, and a static
    // Application.Current.FindResource call would only see App.xaml's resources.
    private static Border BuildStageCard(FrameworkElement owner, PerformanceStageInfo stage)
    {
      var card = new Border
      {
        Style = (Style)owner.FindResource("StageCardStyle")
      };

      var outer = new StackPanel();
      card.Child = outer;

      // Badge row: colored dot + stage name (Aus / Reduziert / Voll)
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
        Text = stage.Name,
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
    // Kept in this file (rather than SettingsView.xaml.cs) so the dialog is
    // self-contained: the button handler in SettingsView just calls
    // PerformanceInfoDialog.ShowForShadowLevel/ShowForAnimationLevel. The wording
    // mirrors the actual gating in the code (see PerformanceState.cs for shadows,
    // and App.AnimationLevel usage in MainWindow/CustomTitleBar/AnalyticsControl for
    // animations) so this stays accurate if the thresholds ever move.

    public static void ShowForShadowLevel(Window? owner)
    {
      var stages = new List<PerformanceStageInfo>
            {
              new PerformanceStageInfo("Voll", FullColor, new List<PerformanceStageEffect>
              {
                new PerformanceStageEffect("Alle Schatteneffekte sind aktiv, einschließlich Speichern/OK/Ja-Buttons, Benachrichtigungen und dem Schatten rund um das Programmfenster.", true),
              }),
              new PerformanceStageInfo("Reduziert", ReducedColor, new List<PerformanceStageEffect>
              {
                new PerformanceStageEffect("Schatten an Eingabefeldern, Karten, dem Zeitstrahl-Knoten und rund um das Programmfenster sind aktiv.", true),
                new PerformanceStageEffect("Speichern/OK/Ja-Buttons und Benachrichtigungen (Toasts) bleiben ohne Schatten.", false),
              }),
              new PerformanceStageInfo("Aus", OffColor, new List<PerformanceStageEffect>
              {
                  new PerformanceStageEffect("Keine Schatten mehr - weder an Eingabefeldern, Karten und Buttons noch am Zeitstrahl-Knoten oder rund um das Programmfenster.", true),
              })
            };

      ShowInfo(
          owner,
          "Schatteneffekte",
          "Diese Stufe legt fest, wo im Programm Schlagschatten gezeichnet werden. Änderungen wirken sofort, ohne Neustart.",
          stages);
    }

    public static void ShowForAnimationLevel(Window? owner)
    {
      var stages = new List<PerformanceStageInfo>
            {
              new PerformanceStageInfo("Voll", FullColor, new List<PerformanceStageEffect>
              {
                new PerformanceStageEffect("Alle Übergänge und Bewegungseffekte sind aktiv: Seitenleiste ein-/ausklappen, Reiterwechsel, Diagramm-Hover in der Auswertung.", true),
              }),
              new PerformanceStageInfo("Reduziert", ReducedColor, new List<PerformanceStageEffect>
              {
                  new PerformanceStageEffect("Kurze, einmalige Übergänge bleiben erhalten: Seitenleiste ein-/ausklappen, Reiterwechsel, Diagramm-Hover in der Auswertung.", true),
              }),
              new PerformanceStageInfo("Aus", OffColor, new List<PerformanceStageEffect>
              {
                new PerformanceStageEffect("Keine Übergänge mehr: Seitenleiste, Reiterwechsel und Auswahl-Markierungen springen direkt an ihre Zielposition.", true),
                new PerformanceStageEffect("Diagramm-Hover- und Eintritts-Effekte in der Auswertung entfallen.", true),
              }),
            };

      ShowInfo(
          owner,
          "Animationen",
          "Diese Stufe legt fest, welche Übergänge und Bewegungseffekte in der gesamten Anwendung laufen. Änderungen wirken sofort, ohne Neustart.",
          stages);
    }
  }
}
