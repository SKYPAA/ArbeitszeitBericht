namespace ArbeitszeitBericht.Models
{
  public class DatePreset(string name, DateTime fromDate, DateTime toDate)
  {
    public string Name { get; } = name;
    public DateTime FromDate { get; } = fromDate;
    public DateTime ToDate { get; } = toDate;

    private static readonly DateTime eEvoMonthStart = DateTime.Today.Day >= 20
            ? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 20)
            : new DateTime(DateTime.Today.Year, DateTime.Today.Month, 20).AddMonths(-1);

    private static readonly DateTime currentWeekStart = DateTime.Today.AddDays(-(int)(DateTime.Today.DayOfWeek == DayOfWeek.Sunday ? 6 : DateTime.Today.DayOfWeek - DayOfWeek.Monday));

    public static readonly List<DatePreset> Presets =
    [
      new DatePreset("Tag", DateTime.Today, DateTime.Today),

      new DatePreset("Woche", currentWeekStart, currentWeekStart.AddDays(6)),

      new DatePreset("Monat", new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), new DateTime(DateTime.Today.Year, DateTime.Today.Month, DateTime.DaysInMonth(DateTime.Today.Year, DateTime.Today.Month))),

      new DatePreset("eEvo Monat", eEvoMonthStart, eEvoMonthStart.AddMonths(1).AddDays(-1)),

      new DatePreset("Jahr", new DateTime(DateTime.Today.Year, 1, 1), new DateTime(DateTime.Today.Year, 12, 31)),

      new DatePreset("Alle bis heute", new DateTime(1970, 1, 1), DateTime.Today)
    ];
  }
}
