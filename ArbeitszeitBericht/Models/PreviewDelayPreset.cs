namespace ArbeitszeitBericht.Models
{
  public class PreviewDelayPreset(string text, int delay)
  {
    public string Text { get; } = text;
    public int Delay { get; } = delay;

    public static readonly PreviewDelayPreset[] Presets =
      [
        new PreviewDelayPreset("Keine Verzögerung", 1),
        new PreviewDelayPreset("0,2 Sekunden", 200),
        new PreviewDelayPreset("0,5 Sekunden", 500),
        new PreviewDelayPreset("1 Sekunde", 1000),
        new PreviewDelayPreset("2 Sekunden", 2000),
      ];
  }
}
