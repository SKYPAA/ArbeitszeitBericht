namespace ArbeitszeitBericht.Models
{
  using System;
  using ArbeitszeitBericht.Helpers;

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

    /// <summary>
    /// Region (ISO 3166-2, see <see cref="HolidayCalculator.Regions"/>) whose statutory holidays have
    /// a target of 0 h. Empty = holidays are not considered (the default). Stored in AppSettings as
    /// "Holiday_Region".
    /// </summary>
    public string HolidayRegion { get; set; } = string.Empty;

    /// <summary>Bayern only: whether Mariä Himmelfahrt counts (stored as "Holiday_BY_Assumption").</summary>
    public bool HolidayAssumptionBavaria { get; set; } = true;

    /// <summary>
    /// Vacation entitlement per year in days (AppSettings "Vacation_DaysPerYear"). 0 = the vacation
    /// account is not set up.
    /// </summary>
    public double VacationDaysPerYear { get; set; } = 0.0;

    /// <summary>Entitlement of single years that differs from the default (part-time, partial year); "Vacation_Year_&lt;yyyy&gt;".</summary>
    public Dictionary<int, double> VacationDaysByYear { get; set; } = new();

    /// <summary>First year the account is tracked from ("Vacation_StartYear"); 0 = not set.</summary>
    public int VacationStartYear { get; set; } = 0;

    /// <summary>Remaining vacation brought into the start year ("Vacation_CarryOverDays").</summary>
    public double VacationCarryOverDays { get; set; } = 0.0;

    public bool VacationConfigured => this.VacationDaysPerYear > 0;

    /// <summary>The entitlement of one year: its override, otherwise the default.</summary>
    public double GetVacationEntitlement(int year) =>
      this.VacationDaysByYear.TryGetValue(year, out double days) ? days : this.VacationDaysPerYear;

    /// <summary>A copy, so a caller can edit it without touching DatabaseService's cached instance (the dictionary is copied too).</summary>
    public TargetHoursConfig Clone()
    {
      var clone = (TargetHoursConfig)MemberwiseClone();
      clone.VacationDaysByYear = new Dictionary<int, double>(this.VacationDaysByYear);
      return clone;
    }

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

    public bool HolidaysEnabled => !string.IsNullOrEmpty(this.HolidayRegion);

    /// <summary>The name of the holiday on that date in the configured region, or null (also when holidays are off).</summary>
    public string? GetHolidayName(DateTime date) =>
      this.HolidaysEnabled ? HolidayCalculator.GetHolidayName(this.HolidayRegion, date, this.HolidayAssumptionBavaria) : null;

    public bool IsHoliday(DateTime date) => this.GetHolidayName(date) != null;

    /// <summary>The target hours of one concrete date: 0 on a holiday, otherwise the weekday's target.</summary>
    public double GetTargetHoursForDate(DateTime date) =>
      this.IsHoliday(date) ? 0.0 : this.GetTargetHoursForDay(date.DayOfWeek);

    /// <summary>The holidays between two dates (inclusive), date -> name. Empty when holidays are off.</summary>
    public Dictionary<DateTime, string> GetHolidayNames(DateTime from, DateTime to)
    {
      var names = new Dictionary<DateTime, string>();
      if (!this.HolidaysEnabled) return names;

      for (DateTime dt = from.Date; dt <= to.Date; dt = dt.AddDays(1))
      {
        string? name = this.GetHolidayName(dt);
        if (name != null) names[dt] = name;
      }
      return names;
    }
  }
}
