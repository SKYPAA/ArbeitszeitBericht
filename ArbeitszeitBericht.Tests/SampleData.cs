using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Tests;

/// <summary>
/// The week the period-summary tests are built on (Mon 2026-03-02 .. Sat 2026-03-07; no public
/// holiday in any German state or Austria falls on these days). Default targets: 8 h Mon-Fri.
///
///   Mon  ProjA 4:00, Pause 0:30, ProjB 4:30     -> 8:30 work, 0:30 break
///   Tue  ProjA 4:00                              -> 4:00 work
///   Wed  Urlaub (booked range, 8:00)             -> 8:00 absence credit
///   Thu  Freizeitausgleich (booked range, 8:00)  -> no credit, the target still counts
///   Fri  Feiertag (booked range, 8:00)           -> 8:00 absence credit
///   Sat  ProjA 2:00                              -> 2:00 work, target 0
/// </summary>
public static class SampleData
{
    public static readonly DateTime Monday = new(2026, 3, 2);
    public static readonly DateTime Tuesday = new(2026, 3, 3);
    public static readonly DateTime Wednesday = new(2026, 3, 4);
    public static readonly DateTime Thursday = new(2026, 3, 5);
    public static readonly DateTime Friday = new(2026, 3, 6);
    public static readonly DateTime Saturday = new(2026, 3, 7);

    public static void BuildCharacterizationWeek(TestDatabase db, double initialOvertimeHours = 5.0)
    {
        db.SetTargetHours(new TargetHoursConfig { InitialOvertimeHours = initialOvertimeHours });

        db.SaveDay(Monday, ("08:00", "ProjA"), ("12:00", "Pause"), ("12:30", "ProjB"), ("17:00", "Feierabend"));
        db.SaveDay(Tuesday, ("08:00", "ProjA"), ("12:00", "Feierabend"));
        DatabaseService.SaveAbsenceRange(db.DbPath, Wednesday, Wednesday, "Urlaub", skipWeekends: true, useTargetHours: true, customHoursPerDay: 0);
        DatabaseService.SaveAbsenceRange(db.DbPath, Thursday, Thursday, "Freizeitausgleich", skipWeekends: true, useTargetHours: true, customHoursPerDay: 0);
        DatabaseService.SaveAbsenceRange(db.DbPath, Friday, Friday, "Feiertag", skipWeekends: true, useTargetHours: true, customHoursPerDay: 0);
        db.SaveDay(Saturday, ("08:00", "ProjA"), ("10:00", "Feierabend"));
    }
}
