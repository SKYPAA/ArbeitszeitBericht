namespace ArbeitszeitBericht.Models
{
  /// <summary>
  /// The overtime arithmetic of one day that has entries: work (everything that is not an absence,
  /// Pause or Feierabend), the absence credit (Urlaub, Krankheit, Feiertag, ... but not
  /// Freizeitausgleich) and the target. On a public holiday the target is 0 and the credit is
  /// ignored, so work there counts fully as overtime and a manually booked "Feiertag" is neutral.
  /// </summary>
  public record DayBalance(DateTime Date, TimeSpan Work, TimeSpan AbsenceCredit, TimeSpan Target)
  {
    /// <summary>What this day adds to the overtime balance: (work + credit) - target.</summary>
    public TimeSpan Delta => Work + AbsenceCredit - Target;
  }
}
