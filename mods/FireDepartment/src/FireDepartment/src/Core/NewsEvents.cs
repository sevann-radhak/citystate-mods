using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace FireDepartment.Core
{
    /// <summary>
    /// The news of the fires of one year, for the yearly paper of City Advisor (slot "citystate.events.v1").
    /// Pure: the texts come in through a function, so the rules can be tested without the game.
    /// A year Y is asked as Y*12+1 .. Y*12+12. The fires of that year are the ones of the months Y*12 .. Y*12+11.
    /// </summary>
    public static class NewsEvents
    {
        /// <summary>Text keys in the Loc files. The summary has {0} fires, {1} saved, {2} damaged, {3} lost.</summary>
        public const string SummaryKey = "fd_news_year";
        public const string LandmarkKey = "fd_news_landmark";

        /// <summary>Most news lines for one year.</summary>
        public const int MaxEvents = 3;

        /// <summary>Longest text that City Advisor reads.</summary>
        public const int MaxText = 120;

        /// <summary>Kind that City Advisor reads: a fire.</summary>
        public const string Kind = "fire";

        /// <summary>Text key of a lost building, by its kind. Null for a kind that is never lost.</summary>
        public static string LostKey(BuildingKind kind)
        {
            switch (kind)
            {
                case BuildingKind.Home: return "fd_news_lost_home";
                case BuildingKind.Shop: return "fd_news_lost_shop";
                case BuildingKind.Office: return "fd_news_lost_office";
                case BuildingKind.Factory: return "fd_news_lost_factory";
                default: return null;
            }
        }

        /// <summary>Text key of several lost buildings of one kind, with no number. Null for a kind that is never lost.</summary>
        public static string LostManyKey(BuildingKind kind)
        {
            switch (kind)
            {
                case BuildingKind.Home: return "fd_news_lost_home_many";
                case BuildingKind.Shop: return "fd_news_lost_shop_many";
                case BuildingKind.Office: return "fd_news_lost_office_many";
                case BuildingKind.Factory: return "fd_news_lost_factory_many";
                default: return null;
            }
        }

        /// <summary>
        /// The news of the year from <paramref name="first"/> to <paramref name="last"/> (both included), as City Advisor asks it.
        /// <paramref name="now"/> is the month of the city now. Empty when the year is not over yet, when it is not fully in the
        /// kept months, or when the range is not one year. Never throws: a text that cannot be made is left out.
        /// </summary>
        public static IList<IDictionary<string, object>> Build(FireHistory history, int first, int last, int now, Func<string, string> text, int startMonth = 0)
        {
            var list = new List<IDictionary<string, object>>();
            if (history == null || text == null || first < 1 || last - first != 11) return list;
            if (now < last || first - 1 < now - (FireHistory.KeptMonths - 1)) return list;

            int startFire = first - 1;
            int endFire = last - 1;

            YearNumbers year = history.Between(startFire, endFire);
            // No summary for a year the mod did not see from January: its numbers would look complete.
            if (year.Fires > 0 && startMonth >= 0 && startMonth <= startFire)
            {
                int saved = year.Saved;
                int lost = year.Lost;
                int damaged = Math.Max(0, year.Fires - saved - lost);
                Add(list, last, lost > 0 ? 2 : 1, Format(text(SummaryKey), year.Fires, saved, damaged, lost));
            }

            if (list.Count >= MaxEvents) return list;
            FireEvent? lostEvent = Newest(history.Notable, startFire, endFire, e => e.Outcome == FireOutcome.Lost);
            if (lostEvent is FireEvent lostFire)
            {
                // Two or more of that kind in the year: the text says "several", with no number (the list keeps only the newest events).
                bool several = CountLost(history.Notable, startFire, endFire, lostFire.Kind) > 1;
                string key = several ? LostManyKey(lostFire.Kind) : LostKey(lostFire.Kind);
                if (key != null) Add(list, lostFire.Month + 1, 2, text(key));
            }

            if (list.Count >= MaxEvents) return list;
            FireEvent? landmark = Newest(history.Notable, startFire, endFire, e => e.Landmark);
            if (landmark is FireEvent landmarkFire) Add(list, landmarkFire.Month + 1, 3, text(LandmarkKey));

            return list;
        }

        /// <summary>One line without tags, at most <see cref="MaxText"/> letters. Null when nothing is left.</summary>
        public static string Clean(string line)
        {
            if (line == null) return null;
            string clean = new string(line.Where(c => c != '<' && c != '>').Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
            if (clean.Length == 0) return null;
            return clean.Length > MaxText ? clean.Substring(0, MaxText - 1) + "…" : clean;
        }

        // The newest notable fire of the months, in the list (newest first) that has the mark.
        private static FireEvent? Newest(IReadOnlyList<FireEvent> notable, int startFire, int endFire, Func<FireEvent, bool> mark)
        {
            foreach (FireEvent e in notable)
            {
                if (e.Month >= startFire && e.Month <= endFire && mark(e)) return e;
            }
            return null;
        }

        // The lost buildings of one kind in the months, in the notable list.
        private static int CountLost(IReadOnlyList<FireEvent> notable, int startFire, int endFire, BuildingKind kind)
        {
            int count = 0;
            foreach (FireEvent e in notable)
            {
                if (e.Month >= startFire && e.Month <= endFire && e.Outcome == FireOutcome.Lost && e.Kind == kind) count++;
            }
            return count;
        }

        private static string Format(string template, params object[] values)
        {
            if (template == null) return null;
            try
            {
                return string.Format(CultureInfo.InvariantCulture, template, values);
            }
            catch (FormatException)
            {
                return null;
            }
        }

        private static void Add(List<IDictionary<string, object>> list, int month, int weight, string line)
        {
            string text = Clean(line);
            if (text == null) return;
            list.Add(new Dictionary<string, object>
            {
                ["month"] = month,
                ["text"] = text,
                ["weight"] = weight,
                ["kind"] = Kind,
            });
        }
    }
}
