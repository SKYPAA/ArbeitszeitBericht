namespace ArbeitszeitBericht.Helpers
{
  using System;

  public record ArbZgWarning(bool HasWarning, string? Message, bool IsSevere);

  public static class ArbZgHelper
  {
    /// <summary>
    /// Prüft die geleistete Arbeitszeit und Pausenzeit auf Konformität mit dem Arbeitszeitgesetz (ArbZG §3 und §4).
    /// Die Höchstarbeitszeit (§3) hat Vorrang: wird sie überschritten, kommt nur diese Meldung (so zeigt es der Editor).
    /// Wer beide Regeln getrennt braucht, nutzt <see cref="CheckMaxWorkTime"/> und <see cref="CheckBreak"/>.
    /// </summary>
    public static ArbZgWarning CheckRules(TimeSpan workDuration, TimeSpan breakDuration)
    {
      var max = CheckMaxWorkTime(workDuration);
      return max.HasWarning ? max : CheckBreak(workDuration, breakDuration);
    }

    /// <summary>ArbZG § 3: Höchstarbeitszeit (max. 10 Stunden am Tag).</summary>
    public static ArbZgWarning CheckMaxWorkTime(TimeSpan workDuration)
    {
      if (workDuration > TimeSpan.FromHours(10))
      {
        return new ArbZgWarning(
          true,
          $"Höchstarbeitszeit überschritten (ArbZG §3): {TimeHelper.FormatTimeSpan(workDuration)} h gearbeitet (gesetzlich max. 10:00 h zulässig).",
          true
        );
      }

      return new ArbZgWarning(false, null, false);
    }

    /// <summary>ArbZG § 4: Ruhepausen (mind. 30 Minuten bei mehr als 6 Stunden, mind. 45 Minuten bei mehr als 9 Stunden Arbeit).</summary>
    public static ArbZgWarning CheckBreak(TimeSpan workDuration, TimeSpan breakDuration)
    {
      if (workDuration <= TimeSpan.Zero)
      {
        return new ArbZgWarning(false, null, false);
      }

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
