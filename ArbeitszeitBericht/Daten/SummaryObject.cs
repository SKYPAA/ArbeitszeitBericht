namespace ArbeitszeitBericht.Daten
{
  public class SummaryObject
  {
    public string Name { get; set; }
    public TimeSpan Duration { get; set; }
    public string Dauer => $"{(int)this.Duration.TotalHours:D2}:{this.Duration.Minutes:D2}";
    public SummaryObject(string name, TimeSpan totalTime)
    {
      this.Name = name;
      this.Duration = totalTime;
    }
  }
}
