namespace ArbeitszeitBericht.Helpers
{
  using System;

  public record ArbZgWarning(bool HasWarning, string? Message, bool IsSevere);

  public static class ArbZgHelper
  {
    /// <summary>
    /// Prüft die geleistete Arbeitszeit und Pausenzeit auf Konformität mit dem Arbeitszeitgesetz (ArbZG §3 und §4).
    /// </summary>
    public static ArbZgWarning CheckRules(TimeSpan workDuration, TimeSpan breakDuration)
    {
      if (workDuration <= TimeSpan.Zero)
      {
        return new ArbZgWarning(false, null, false);
      }

      // 1. Höchstarbeitszeit-Prüfung (ArbZG § 3: Max. 10 Stunden)
      if (workDuration > TimeSpan.FromHours(10))
      {
        return new ArbZgWarning(
          true,
          $"Höchstarbeitszeit überschritten (ArbZG §3): {TimeHelper.FormatTimeSpan(workDuration)} h gearbeitet (gesetzlich max. 10:00 h zulässig).",
          true
        );
      }

      // 2. Pausen-Prüfung bei > 9 Stunden (ArbZG § 4: Mindestens 45 Minuten)
      if (workDuration > TimeSpan.FromHours(9))
      {
        if (breakDuration < TimeSpan.FromMinutes(45))
        {
          int missingMinutes = (int)Math.Ceiling((TimeSpan.FromMinutes(45) - breakDuration).TotalMinutes);
          return new ArbZgWarning(
            true,
            $"Pausenzeit unzureichend (ArbZG §4): Bei > 9 Std. Arbeitszeit ({TimeHelper.FormatTimeSpan(workDuration)} h) sind mind. 45 Min. Pause vorgeschrieben (erfasst: {TimeHelper.FormatTimeSpan(breakDuration)} h, fehlend: {missingMinutes} Min.).",
            false
          );
        }
      }
      // 3. Pausen-Prüfung bei > 6 bis 9 Stunden (ArbZG § 4: Mindestens 30 Minuten)
      else if (workDuration > TimeSpan.FromHours(6))
      {
        if (breakDuration < TimeSpan.FromMinutes(30))
        {
          int missingMinutes = (int)Math.Ceiling((TimeSpan.FromMinutes(30) - breakDuration).TotalMinutes);
          return new ArbZgWarning(
            true,
            $"Pausenzeit unzureichend (ArbZG §4): Bei > 6 Std. Arbeitszeit ({TimeHelper.FormatTimeSpan(workDuration)} h) sind mind. 30 Min. Pause vorgeschrieben (erfasst: {TimeHelper.FormatTimeSpan(breakDuration)} h, fehlend: {missingMinutes} Min.).",
            false
          );
        }
      }

      return new ArbZgWarning(false, null, false);
    }
  }
}
