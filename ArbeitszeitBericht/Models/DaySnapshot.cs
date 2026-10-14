namespace ArbeitszeitBericht.Models
{
  /// <summary>One stored time-entry row of a day, exactly as it is in the database (start/end text, duration, project name).</summary>
  public sealed record DayRow(string StartTime, string EndTime, long DurationTicks, string Project);

  /// <summary>
  /// What was stored for one date at the moment a snapshot was taken (see DatabaseService.SnapshotDays).
  /// No rows = the day had no entries, so restoring it deletes whatever was booked there since.
  /// </summary>
  public sealed record DaySnapshot(DateTime Date, IReadOnlyList<DayRow> Rows);
}
