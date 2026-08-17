namespace ArbeitszeitBericht.Models
{
  public class SummaryObject(string name, TimeSpan totalTime, string? filePath = null, int? tfsId = null, string? primaryProject = null, bool hasWarning = false, string? warningMessage = null)
  {
    public string Name { get; set; } = name;
    public TimeSpan Duration { get; set; } = totalTime;
    public string? FilePath { get; set; } = filePath;
    public int? TfsId { get; set; } = tfsId;
    public string? PrimaryProject { get; set; } = primaryProject;
    public bool HasWarning { get; set; } = hasWarning;
    public string? WarningMessage { get; set; } = warningMessage;
    public string Dauer => $"{(int)this.Duration.TotalHours:D2}:{this.Duration.Minutes:D2}";
  }
}
