namespace ArbeitszeitBericht.Daten
{
  public class DatePreset(string name, DateTime fromDate, DateTime toDate)
  {
    public string Name { get; } = name;
    public DateTime FromDate { get; } = fromDate;
    public DateTime ToDate { get; } = toDate;

    private static DateTime eEvoMonthStart = DateTime.Today.Day >= 20
            ? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 20)
            : new DateTime(DateTime.Today.Year, DateTime.Today.Month, 20).AddMonths(-1);

    private static DateTime currentWeekStart = DateTime.Today.AddDays(-(int)(DateTime.Today.DayOfWeek == DayOfWeek.Sunday ? 6 : DateTime.Today.DayOfWeek - DayOfWeek.Monday));

    public static readonly List<DatePreset> Presets =
    [
      new DatePreset("Tag", DateTime.Today, DateTime.Today),
      //new DatePreset("Heute", DateTime.Today, DateTime.Today),
      //new DatePreset("Gestern", DateTime.Today.AddDays(-1), DateTime.Today.AddDays(-1)),

      new DatePreset("Woche", currentWeekStart, currentWeekStart.AddDays(6)),
      //new DatePreset("Diese Woche", currentWeekStart, DateTime.Today.AddDays(-1)),
      //new DatePreset("Letzte Woche", lastWeekStart, lastWeekStart.AddDays(6)),

      new DatePreset("Monat", new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), new DateTime(DateTime.Today.Year, DateTime.Today.Month, DateTime.DaysInMonth(DateTime.Today.Year, DateTime.Today.Month))),
      //new DatePreset("Dieser Monat", new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), DateTime.Today.AddDays(-1)),
      //new DatePreset("Letzter Monat", new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-1), new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddDays(-1)),

      new DatePreset("eEvo Monat", eEvoMonthStart, eEvoMonthStart.AddMonths(1).AddDays(-1)),
      //new DatePreset("Dieser eEvo Monat", eEvoMonthStart, DateTime.Today.AddDays(-1)),
      //new DatePreset("Letzter eEvo Monat", eEvoMonthStart.AddMonths(-1), eEvoMonthStart.AddDays(-1)),

      new DatePreset("Jahr", new DateTime(DateTime.Today.Year, 1, 1), new DateTime(DateTime.Today.Year, 12, 31)),
      //new DatePreset("Dieses Jahr", new DateTime(DateTime.Today.Year, 1, 1), DateTime.Today.AddDays(-1)),
      //new DatePreset("Letztes Jahr", new DateTime(DateTime.Today.Year - 1, 1, 1), new DateTime(DateTime.Today.Year - 1, 12, 31)),

      new DatePreset("Alle bis heute", new DateTime(1970, 1, 1), DateTime.Today)
    ];
  }
}
