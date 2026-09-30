namespace ArbeitszeitBericht.Models
{
  // 'date' is the actual calendar date a "daily" row (Header="Tag"/"Datum" in the various
  // overview DataGrids) represents. It's optional/last because SummaryObject is also used for
  // rows that aren't day rows at all (per-project totals, "Gesamt") - those simply leave it
  // null. Kept separate from FilePath, which some call sites already (ab)use to smuggle a
  // "yyyyMMdd" string for a different purpose (re-opening that day - see
  // OverviewsControl.xaml.cs's DataGridDaily_MouseDoubleClick) - Date is for sorting/display,
  // FilePath for navigation, so they don't need to agree on encoding.
  public class SummaryObject(string name, TimeSpan totalTime, string? filePath = null, int? tfsId = null, string? primaryProject = null, bool hasWarning = false, string? warningMessage = null, DateTime? date = null)
  {
    public string Name { get; set; } = name;
    public TimeSpan Duration { get; set; } = totalTime;
    public string? FilePath { get; set; } = filePath;
    public int? TfsId { get; set; } = tfsId;
    public string? PrimaryProject { get; set; } = primaryProject;
    public bool HasWarning { get; set; } = hasWarning;
    public string? WarningMessage { get; set; } = warningMessage;
    public DateTime? Date { get; set; } = date;
    public string Dauer => $"{(int)this.Duration.TotalHours}:{this.Duration.Minutes:D2}";
  }
}
