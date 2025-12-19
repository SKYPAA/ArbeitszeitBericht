namespace ArbeitszeitBericht.Models
{
  public class SummaryObject(string name, TimeSpan totalTime)
  {
    public string Name { get; set; } = name;
    public TimeSpan Duration { get; set; } = totalTime;
    public string Dauer => $"{(int)this.Duration.TotalHours:D2}:{this.Duration.Minutes:D2}";
  }
}
