using System;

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

    public string TotalTimeDisplay => $"{(int)this.TotalDuration.TotalHours:D2}:{this.TotalDuration.Minutes:D2}";

    public string FirstUsedDisplay => this.FirstUsedDate?.ToString("dd.MM.yyyy") ?? "-";

    public string LastUsedDisplay => this.LastUsedDate?.ToString("dd.MM.yyyy") ?? "-";
  }
}
