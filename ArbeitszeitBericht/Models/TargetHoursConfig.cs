namespace ArbeitszeitBericht.Models
{
  using System;

  public class TargetHoursConfig
  {
    public double Monday { get; set; } = 8.0;
    public double Tuesday { get; set; } = 8.0;
    public double Wednesday { get; set; } = 8.0;
    public double Thursday { get; set; } = 8.0;
    public double Friday { get; set; } = 8.0;
    public double Saturday { get; set; } = 0.0;
    public double Sunday { get; set; } = 0.0;

    public double InitialOvertimeHours { get; set; } = 0.0;

    public double GetTargetHoursForDay(DayOfWeek dayOfWeek) => dayOfWeek switch
    {
      DayOfWeek.Monday => this.Monday,
      DayOfWeek.Tuesday => this.Tuesday,
      DayOfWeek.Wednesday => this.Wednesday,
      DayOfWeek.Thursday => this.Thursday,
      DayOfWeek.Friday => this.Friday,
      DayOfWeek.Saturday => this.Saturday,
      DayOfWeek.Sunday => this.Sunday,
      _ => 0.0
    };
  }
}
