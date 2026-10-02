namespace ArbeitszeitBericht.Models
{
  using System;

  public record DayStat(TimeSpan WorkDuration, TimeSpan BreakDuration, TimeSpan StartTime, TimeSpan EndTime);
}
