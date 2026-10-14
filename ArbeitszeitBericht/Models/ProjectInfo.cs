namespace ArbeitszeitBericht.Models
{
  public class ProjectInfo
  {
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int? TfsId { get; set; }
    public int UsageCount { get; set; }
    public TimeSpan TotalDuration { get; set; }
    public DateTime? FirstUsedDate { get; set; }
    public DateTime? LastUsedDate { get; set; }

    /// <summary>Archived projects are hidden from the editor's autocomplete only; everything else still shows them.</summary>
    public bool IsArchived { get; set; }

    /// <summary>False for Pause, Feierabend, the absence names and "Gelöscht" (see DatabaseService.CanArchiveProject).</summary>
    public bool CanBeArchived { get; set; } = true;

    public string TotalTimeDisplay => $"{(int)this.TotalDuration.TotalHours}:{this.TotalDuration.Minutes:D2}";

    public string FirstUsedDisplay => this.FirstUsedDate?.ToString("dd.MM.yyyy") ?? "-";

    public string LastUsedDisplay => this.LastUsedDate?.ToString("dd.MM.yyyy") ?? "-";
  }
}
