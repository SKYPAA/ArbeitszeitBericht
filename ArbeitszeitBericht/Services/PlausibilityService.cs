using ArbeitszeitBericht.Helpers;

namespace ArbeitszeitBericht.Services
{
    /// <summary>
    /// Runs the plausibility check on a database: the settings, the target configuration (cached by
    /// <see cref="DatabaseService"/>), the first entry date and ONE range read, then the pure
    /// <see cref="PlausibilityCheck"/>. Meant for a background thread; checks the token while it reads.
    /// </summary>
    public static class PlausibilityService
    {
        /// <summary>The options the user chose in Einstellungen > Zeiterfassung.</summary>
        public static PlausibilityOptions OptionsFromSettings() =>
            PlausibilityOptions.FromStored(Properties.Settings.Default.PlausibilityDisabledRules, Properties.Settings.Default.PlausibilityLongBlockHours);

        public static List<PlausibilityFinding> Check(string databasePath, DateTime from, DateTime to, DateTime today, PlausibilityOptions options, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(databasePath) || !DatabaseService.DatabaseExists(databasePath)) return [];

            from = from.Date;
            to = to.Date;
            if (to < from) (from, to) = (to, from);

            var config = DatabaseService.GetTargetHoursConfig(databasePath);
            DateTime? earliest = DatabaseService.GetEarliestEntryDate(databasePath);
            cancellationToken.ThrowIfCancellationRequested();

            // One day more at the start: the rest-period rule compares the first day with the one before it.
            DateTime readFrom = from > DateTime.MinValue.AddDays(1) ? from.AddDays(-1) : from;
            var days = DatabaseService.LoadDayRows(databasePath, readFrom, to, cancellationToken);

            var context = new PlausibilityContext(days, from, to, today, earliest, config, options);
            return PlausibilityCheck.Run(context, cancellationToken);
        }
    }
}
