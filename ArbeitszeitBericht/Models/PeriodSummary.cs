namespace ArbeitszeitBericht.Models
{
  public class PeriodSummary
  {
    public TimeSpan TotalActualDuration { get; set; }
    public TimeSpan TotalAbsenceDuration { get; set; }
    public TimeSpan TotalTargetDuration { get; set; }
    public TimeSpan RawTargetDuration { get; set; }
    public TimeSpan OvertimeDelta { get; set; }
    public TimeSpan TotalOvertimeBalance { get; set; }
    public int WorkedDays { get; set; }
    public TimeSpan AverageWorkdayDuration { get; set; }
    public TimeSpan TotalBreaks { get; set; }
    public TimeSpan AverageBreaks { get; set; }
    public List<SummaryObject> DailySummaries { get; set; } = new();
    public List<SummaryObject> ProjectSummaries { get; set; } = new();
    public List<DayStat> DayStats { get; set; } = new();

    /// <summary>One record per day with entries, in date order (the sums of these are the totals above).</summary>
    public List<DayBalance> DayBalances { get; set; } = new();

    public TimeSpan? AverageStartTime
    {
      get
      {
        var validStats = DayStats?.Where(s => s.StartTime > TimeSpan.Zero).ToList();
        if (validStats == null || validStats.Count == 0) return null;
        double avgTicks = validStats.Average(s => s.StartTime.Ticks);
        return TimeSpan.FromTicks((long)avgTicks);
      }
    }

    public TimeSpan? AverageEndTime
    {
      get
      {
        var validStats = DayStats?.Where(s => s.EndTime > TimeSpan.Zero).ToList();
        if (validStats == null || validStats.Count == 0) return null;
        double avgTicks = validStats.Average(s => s.EndTime.Ticks);
        return TimeSpan.FromTicks((long)avgTicks);
      }
    }
  }
}
