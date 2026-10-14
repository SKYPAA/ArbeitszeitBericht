using System.Collections.Concurrent;

namespace ArbeitszeitBericht.Helpers
{
    /// <summary>A region the holidays can be computed for: ISO 3166-2 code and the German name shown in the UI.</summary>
    public sealed record HolidayRegion(string Code, string Name);

    /// <summary>
    /// Statutory public holidays of the German states and Austria, computed from the rules (never
    /// stored). Pure and static. Region codes are ISO 3166-2 ("DE-BY", ..., "AT"); an empty or
    /// unknown code means "no holidays".
    ///
    /// Ostersonntag/Pfingstsonntag are holidays only in Brandenburg and Hessen (they always fall on
    /// a Sunday, so they only matter when a Sunday has target hours); Austria's 13 statutory
    /// holidays do not list them.
    ///
    /// Deliberately NOT included: the Augsburger Friedensfest (8.8., city of Augsburg only),
    /// Fronleichnam in individual communes of Sachsen/Thüringen, the Austrian Landespatron days
    /// (not statutory days off) and 24.12./31.12. (not statutory).
    /// </summary>
    public static class HolidayCalculator
    {
        public const string Austria = "AT";
        public const string Bavaria = "DE-BY";

        /// <summary>The selectable regions: the 16 German states alphabetically, then Austria.</summary>
        public static readonly IReadOnlyList<HolidayRegion> Regions =
        [
            new("DE-BW", "Baden-Württemberg"),
            new("DE-BY", "Bayern"),
            new("DE-BE", "Berlin"),
            new("DE-BB", "Brandenburg"),
            new("DE-HB", "Bremen"),
            new("DE-HH", "Hamburg"),
            new("DE-HE", "Hessen"),
            new("DE-MV", "Mecklenburg-Vorpommern"),
            new("DE-NI", "Niedersachsen"),
            new("DE-NW", "Nordrhein-Westfalen"),
            new("DE-RP", "Rheinland-Pfalz"),
            new("DE-SL", "Saarland"),
            new("DE-SN", "Sachsen"),
            new("DE-ST", "Sachsen-Anhalt"),
            new("DE-SH", "Schleswig-Holstein"),
            new("DE-TH", "Thüringen"),
            new(Austria, "Österreich"),
        ];

        private static readonly ConcurrentDictionary<(string Region, int Year, bool BavariaAssumption), IReadOnlyDictionary<DateTime, string>> Cache = new();

        /// <summary>The canonical region code for the given text, or an empty string when it is not a known region.</summary>
        public static string NormalizeRegion(string? region)
        {
            if (string.IsNullOrWhiteSpace(region)) return string.Empty;
            string trimmed = region.Trim();
            foreach (var known in Regions)
            {
                if (string.Equals(known.Code, trimmed, StringComparison.OrdinalIgnoreCase)) return known.Code;
            }
            return string.Empty;
        }

        public static string GetRegionName(string? region)
        {
            string code = NormalizeRegion(region);
            foreach (var known in Regions)
            {
                if (known.Code == code) return known.Name;
            }
            return string.Empty;
        }

        /// <summary>Easter Sunday of the given (Gregorian) year - anonymous Gregorian algorithm (Meeus/Jones/Butcher).</summary>
        public static DateTime EasterSunday(int year)
        {
            int a = year % 19;
            int b = year / 100;
            int c = year % 100;
            int d = b / 4;
            int e = b % 4;
            int f = (b + 8) / 25;
            int g = (b - f + 1) / 3;
            int h = (19 * a + b - d - g + 15) % 30;
            int i = c / 4;
            int k = c % 4;
            int l = (32 + 2 * e + 2 * i - h - k) % 7;
            int m = (a + 11 * h + 22 * l) / 451;
            int month = (h + l - 7 * m + 114) / 31;
            int day = (h + l - 7 * m + 114) % 31 + 1;
            return new DateTime(year, month, day);
        }

        /// <summary>The Wednesday before 23 November (Buß- und Bettag).</summary>
        public static DateTime BussUndBettag(int year)
        {
            DateTime date = new DateTime(year, 11, 22);
            while (date.DayOfWeek != DayOfWeek.Wednesday) date = date.AddDays(-1);
            return date;
        }

        /// <summary>
        /// The holidays of one region and year (date -> name). Two holidays on the same date (e.g.
        /// 1 May and Christi Himmelfahrt in 2008) are joined into one name. Cached per
        /// (region, year, flag).
        /// </summary>
        /// <param name="bavariaAssumption">
        /// Bayern only: whether Mariä Himmelfahrt (15.8.) counts. It is a holiday only in communes
        /// with a predominantly Catholic population, so it is an assumption the user makes.
        /// </param>
        public static IReadOnlyDictionary<DateTime, string> GetHolidays(string? region, int year, bool bavariaAssumption = true)
        {
            string code = NormalizeRegion(region);
            if (code.Length == 0 || year < 1 || year > 9998) return EmptyHolidays;

            // The flag only matters for Bayern; normalizing it keeps the cache from holding duplicates.
            bool flag = code == Bavaria && bavariaAssumption;
            return Cache.GetOrAdd((code, year, flag), key => Compute(key.Region, key.Year, key.BavariaAssumption));
        }

        public static string? GetHolidayName(string? region, DateTime date, bool bavariaAssumption = true)
        {
            var holidays = GetHolidays(region, date.Year, bavariaAssumption);
            return holidays.TryGetValue(date.Date, out string? name) ? name : null;
        }

        private static readonly IReadOnlyDictionary<DateTime, string> EmptyHolidays = new Dictionary<DateTime, string>();

        private static IReadOnlyDictionary<DateTime, string> Compute(string region, int year, bool bavariaAssumption)
        {
            bool austria = region == Austria;
            bool germany = !austria;
            var map = new Dictionary<DateTime, string>();

            void Add(DateTime date, string name)
            {
                map[date] = map.TryGetValue(date, out string? existing) ? existing + " / " + name : name;
            }

            bool In(params string[] codes) => Array.IndexOf(codes, region) >= 0;

            DateTime easter = EasterSunday(year);

            // Fixed dates
            Add(new DateTime(year, 1, 1), "Neujahr");

            if (In("DE-BW", "DE-BY", "DE-ST", Austria))
                Add(new DateTime(year, 1, 6), "Heilige Drei Könige");

            if ((region == "DE-BE" && year >= 2019) || (region == "DE-MV" && year >= 2023))
                Add(new DateTime(year, 3, 8), "Internationaler Frauentag");

            Add(new DateTime(year, 5, 1), austria ? "Staatsfeiertag" : "Tag der Arbeit");

            if (region == "DE-BE" && (year == 2020 || year == 2025))
                Add(new DateTime(year, 5, 8), "Tag der Befreiung");

            if (region == "DE-SL" || austria || (region == Bavaria && bavariaAssumption))
                Add(new DateTime(year, 8, 15), "Mariä Himmelfahrt");

            if (region == "DE-TH" && year >= 2019)
                Add(new DateTime(year, 9, 20), "Weltkindertag");

            if (germany && year >= 1990)
                Add(new DateTime(year, 10, 3), "Tag der Deutschen Einheit");

            if (austria)
                Add(new DateTime(year, 10, 26), "Nationalfeiertag");

            if (HasReformationstag(region, year))
                Add(new DateTime(year, 10, 31), "Reformationstag");

            if (In("DE-BW", "DE-BY", "DE-NW", "DE-RP", "DE-SL", Austria))
                Add(new DateTime(year, 11, 1), "Allerheiligen");

            if (region == "DE-SN")
                Add(BussUndBettag(year), "Buß- und Bettag");

            if (austria)
                Add(new DateTime(year, 12, 8), "Mariä Empfängnis");

            Add(new DateTime(year, 12, 25), austria ? "Christtag" : "1. Weihnachtstag");
            Add(new DateTime(year, 12, 26), austria ? "Stefanitag" : "2. Weihnachtstag");

            // Easter-based
            if (germany)
                Add(easter.AddDays(-2), "Karfreitag"); // abolished as a public holiday in Austria in 2019

            if (In("DE-BB", "DE-HE"))
                Add(easter, "Ostersonntag");

            Add(easter.AddDays(1), "Ostermontag");
            Add(easter.AddDays(39), "Christi Himmelfahrt");

            if (In("DE-BB", "DE-HE"))
                Add(easter.AddDays(49), "Pfingstsonntag");

            Add(easter.AddDays(50), "Pfingstmontag");

            if (In("DE-BW", "DE-BY", "DE-HE", "DE-NW", "DE-RP", "DE-SL", Austria))
                Add(easter.AddDays(60), "Fronleichnam");

            return map;
        }

        // BB, MV, SN, ST, TH always; HB, HH, NI, SH since 2018; all of Germany in 2017 only (500 years of the Reformation).
        private static bool HasReformationstag(string region, int year)
        {
            if (region == Austria) return false;
            if (year == 2017) return true;
            return region switch
            {
                "DE-BB" or "DE-MV" or "DE-SN" or "DE-ST" or "DE-TH" => true,
                "DE-HB" or "DE-HH" or "DE-NI" or "DE-SH" => year >= 2018,
                _ => false
            };
        }
    }
}
