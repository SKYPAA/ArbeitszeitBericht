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
        /// <summary>
        /// Every rule runs; the one number (the "Sehr langer Block" limit) comes from Einstellungen > Zeiterfassung.
        /// Which rules are SHOWN is the view's rule filter (<see cref="HiddenRulesFromSettings"/>), applied to the findings.
        /// </summary>
        public static PlausibilityOptions OptionsFromSettings() =>
            PlausibilityOptions.FromStored(Properties.Settings.Default.PlausibilityLongBlockHours);

        /// <summary>The rules the user hid with the rule filter of the view (stored in <c>PlausibilityDisabledRules</c>).</summary>
        public static List<PlausibilityRule> HiddenRulesFromSettings() =>
            PlausibilityOptions.ParseHidden(Properties.Settings.Default.PlausibilityDisabledRules);

        public static void SaveHiddenRules(IEnumerable<PlausibilityRule> hidden)
        {
            Properties.Settings.Default.PlausibilityDisabledRules = PlausibilityOptions.SerializeHidden(hidden);
            Properties.Settings.Default.Save();
        }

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
