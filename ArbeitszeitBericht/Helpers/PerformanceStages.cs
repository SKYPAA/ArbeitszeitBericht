using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace ArbeitszeitBericht.Helpers
{
    // One bullet line in a stage's "what does this switch on/off" card in the Leistung
    // (performance) help dialog (see Views/PerformanceInfoDialog).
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

    // One stage of a performance slider (Schatteneffekte / Animationen), in ascending order:
    // Value 0 is the slider's Minimum, and the last entry in the owning list (PerformanceStages
    // .Shadow / .Animation below) is its Maximum.
    //
    // This is the single source of truth for both sliders. To add a fourth (or fifth, ...)
    // stage to either one, add exactly one more PerformanceStage entry to the relevant list
    // below, with the next Value and its wording - nothing else needs to change:
    //   - SettingsView.xaml.cs reads the list's length for the slider's Minimum/Maximum and
    //     builds the tick labels underneath it from each stage's Label, entirely in code
    //     (no XAML edits needed).
    //   - App.xaml.cs's MaxShadowLevel/MaxAnimationLevel (used wherever code needs to ask
    //     "is this the top stage?") are computed from the list's length, not a hardcoded
    //     number.
    //   - Views/PerformanceInfoDialog builds its "?" help cards from the same list, so the
    //     new stage automatically gets its own card.
    // If a new stage is inserted BETWEEN existing ones (rather than appended at the top),
    // just renumber the Value of the stages after it so they stay 0, 1, 2, 3, ... in order.
    public sealed class PerformanceStage
    {
        public int Value { get; }
        public string Label { get; }
        public Color AccentColor { get; }
        public IReadOnlyList<PerformanceStageEffect> Effects { get; }

        public PerformanceStage(int value, string label, Color accentColor, params PerformanceStageEffect[] effects)
        {
            Value = value;
            Label = label;
            AccentColor = accentColor;
            Effects = effects;
        }
    }

    public static class PerformanceStages
    {
        // Same three accent colors used elsewhere in the app for this kind of "level"
        // semantics (see CustomMessageBox: red = off/error, amber = reduced/warning,
        // green = full/success). Pick a color that fits between two existing ones (e.g.
        // somewhere between amber and green) when inserting a stage between them.
        private static readonly Color OffColor = Color.FromRgb(239, 68, 68);
        private static readonly Color ReducedColor = Color.FromRgb(245, 158, 11);
        private static readonly Color FullColor = Color.FromRgb(34, 197, 94);

        // "Schatteneffekte" slider stages.
        public static readonly IReadOnlyList<PerformanceStage> Shadow = new[]
        {
            new PerformanceStage(0, "Aus", OffColor,
                new PerformanceStageEffect("Keine Schatten mehr - weder an Eingabefeldern, Karten und Buttons noch am Zeitstrahl-Knoten.", true)),
            new PerformanceStage(1, "Reduziert", ReducedColor,
                new PerformanceStageEffect("Schatten an Eingabefeldern, Karten und dem Zeitstrahl-Knoten sind aktiv.", true),
                new PerformanceStageEffect("Speichern/OK/Ja-Buttons und Benachrichtigungen (Toasts) bleiben ohne Schatten.", false)),
            new PerformanceStage(2, "Voll", FullColor,
                new PerformanceStageEffect("Alle Schatteneffekte sind aktiv, einschließlich Speichern/OK/Ja-Buttons und Benachrichtigungen.", true)),
        };

        // "Animationen" slider stages.
        public static readonly IReadOnlyList<PerformanceStage> Animation = new[]
        {
            new PerformanceStage(0, "Aus", OffColor,
                new PerformanceStageEffect("Keine Übergänge mehr: Seitenleiste, Reiterwechsel und Auswahl-Markierungen springen direkt an ihre Zielposition.", true),
                new PerformanceStageEffect("Diagramm-Hover- und Eintritts-Effekte in der Auswertung entfallen.", true)),
            new PerformanceStage(1, "Reduziert", ReducedColor,
                new PerformanceStageEffect("Kurze, einmalige Übergänge bleiben erhalten: Seitenleiste ein-/ausklappen, Reiterwechsel, Diagramm-Hover in der Auswertung (die Legende vergrößert sich nur mit dem Material „Solid“).", true)),
            new PerformanceStage(2, "Voll", FullColor,
                new PerformanceStageEffect("Alle Übergänge und Bewegungseffekte sind aktiv: Seitenleiste ein-/ausklappen, Reiterwechsel, Diagramm-Hover in der Auswertung (die Legende vergrößert sich nur mit dem Material „Solid“).", true)),
        };

        // "Glas-Effekte" slider stages (only meaningful with the Liquid Glass material).
        //
        // Stage 1 is the first stage with live blur and stage 2 adds the refraction shader -
        // everything that costs graphics power beyond what Windows does for free lives at or
        // above these (see App.ApplyTheme, which derives PerformanceState.UseGlassLive and
        // UseLiquidLens from them). To add a stage, add one more entry to the list.
        public const int GlassLiveStage = 1;
        public const int GlassLensStage = 2;

        public static readonly IReadOnlyList<PerformanceStage> Glass = new[]
        {
            new PerformanceStage(0, "Aus", OffColor,
                new PerformanceStageEffect("Tönung, Glanzkante und der Windows-Hintergrund bleiben aktiv. Die Unschärfe hinter dem Fenster übernimmt Windows selbst und kostet praktisch nichts.", true),
                new PerformanceStageEffect("Keine Live-Unschärfe: Kopf- und Fußleisten bleiben in ihrer eigenen Zeile und überdecken keinen Inhalt.", false),
                new PerformanceStageEffect("Keine Lichtbrechung an den Auswahl-Markierungen.", false)),
            new PerformanceStage(1, "Reduziert", ReducedColor,
                new PerformanceStageEffect("Im Layout Schwebend liegen Kopf- und Fußleisten über dem Inhalt und zeigen ihn live weichgezeichnet, z. B. beim Scrollen in Abwesenheiten oder Soll-Zeiten.", true),
                new PerformanceStageEffect("Benachrichtigungen (Toasts) zeigen den Inhalt dahinter weichgezeichnet.", true),
                new PerformanceStageEffect("Schwächere Unschärfe als bei „Voll“: spart Grafikleistung bei jedem Scroll-Schritt, wirkt aber weniger milchig.", false),
                new PerformanceStageEffect("Keine Lichtbrechung an den Auswahl-Markierungen.", false),
                new PerformanceStageEffect("Kostet etwas Grafikleistung. Während Sie die Fenstergröße ändern, pausiert die Live-Unschärfe.", false)),
            new PerformanceStage(2, "Voll", FullColor,
                new PerformanceStageEffect("Wie „Reduziert“, aber mit voller Unschärfe hinter Kopf-/Fußleisten und Benachrichtigungen.", true),
                new PerformanceStageEffect("Die Auswahl-Markierungen (Seitenleiste, Zeitraum, Reiter) wirken wie eine Glaslinse: der Inhalt darunter wird am Rand gebrochen und vergrößert, mit feinem Farbsaum und Lichtkante. Setzt eine Grafikkarte voraus (nicht bei Remotedesktop).", true),
                new PerformanceStageEffect("Kostet am meisten Grafikleistung, solange sich eine Markierung bewegt.", false)),
        };

        // The highest valid Value for a stage list - i.e. what the owning slider's Maximum
        // should be. The Minimum is always 0 (the first/bottom stage), regardless of list
        // length, so there's no matching MinValue helper.
        public static int MaxValue(IReadOnlyList<PerformanceStage> stages) => stages.Count - 1;

        // Clamps a stored/incoming value into [0, MaxValue(stages)] - defends against a
        // corrupted/out-of-range stored setting (e.g. hand-edited user.config), or a value
        // left over from before a stage was added or removed from the list.
        public static int Clamp(IReadOnlyList<PerformanceStage> stages, int value) =>
            Math.Clamp(value, 0, MaxValue(stages));
    }
}
