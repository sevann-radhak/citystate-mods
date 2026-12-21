using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Domain;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>
    /// Advice about the transit lines, from the game's numbers only: a line with fewer buses than the game's
    /// optimal number (warning), and a line with no riders for <see cref="NoRiderMonths"/> game months (information).
    /// Keeps, per line, the first game month without riders (or the count of scans when the month is not known). Pure logic.
    /// 1.4.1 B2: the game picks car, bus or walking only when a household moves in or takes another job (about once a year),
    /// so a new line stays empty for months. A card after two scans told players to remove a line that was only new.
    /// </summary>
    public sealed class TransitRules
    {
        /// <summary>Scans in a row with no riders before the "no riders" card, when the game month is not known (tests).</summary>
        public const int NoRiderScans = 2;

        /// <summary>Game months with no riders before the "no riders" card.</summary>
        public const int NoRiderMonths = 6;

        private const string Prefix = "cityadvisor.transit.";

        // {0} line number, {1} buses missing, {2} assigned, {3} optimal
        public const string ShortTitle = Prefix + "short.title";
        public const string ShortCause = Prefix + "short.cause";
        public const string ShortFix = Prefix + "short.fix";

        // {0} line number, {1} stops, {2} months without riders
        public const string NoRidersTitle = Prefix + "noRiders.title";
        public const string NoRidersCause = Prefix + "noRiders.cause";
        public const string NoRidersFix = Prefix + "noRiders.fix";

        private readonly Dictionary<int, int> emptyScans = new();

        /// <summary>Called once per scan. Lines without numbers give no advice. Keeps the counts between calls.</summary>
        public IReadOnlyList<Advice> Evaluate(IReadOnlyList<TransitLine> lines)
        {
            IReadOnlyList<Advice> result = Evaluate(lines, emptyScans, out Dictionary<int, int> next);
            emptyScans.Clear();
            foreach (KeyValuePair<int, int> pair in next)
            {
                emptyScans[pair.Key] = pair.Value;
            }
            return result;
        }

        /// <summary>
        /// The same rules without memory: the scans without riders of the last call come in as <paramref name="previous"/> and the
        /// new counts go out as <paramref name="next"/> (only lines with no riders are in it). Touches nothing else, so it can run on
        /// a worker thread.
        /// </summary>
        /// <param name="month">World.totalMonths, or -1 when not known: then the values count scans.</param>
        public static IReadOnlyList<Advice> Evaluate(IReadOnlyList<TransitLine> lines, IReadOnlyDictionary<int, int> previous,
            out Dictionary<int, int> next, int month = -1)
        {
            List<Advice> result = new();
            next = new Dictionary<int, int>();
            if (lines == null)
            {
                return result;
            }

            for (int i = 0; i < lines.Count; i++)
            {
                TransitLine line = lines[i];
                TransitLineStats s = line.Stats;
                if (s == null)
                {
                    continue;
                }

                if (s.MissingBuses > 0)
                {
                    result.Add(Card(line, "short", Severity.Warning, ShortTitle, ShortCause, ShortFix,
                        new object[] { line.Number, s.MissingBuses, s.Assigned, s.Optimal }));
                }

                if (s.Users <= 0)
                {
                    int before = 0;
                    bool had = previous != null && previous.TryGetValue(line.Id, out before);
                    if (month >= 0)
                    {
                        int first = had && before <= month ? before : month;
                        next[line.Id] = first;
                        int waited = month - first;
                        if (waited >= NoRiderMonths)
                        {
                            result.Add(Card(line, "noRiders", Severity.Info, NoRidersTitle, NoRidersCause, NoRidersFix,
                                new object[] { line.Number, s.Stops, waited }));
                        }
                    }
                    else
                    {
                        int count = (had ? before : 0) + 1;
                        next[line.Id] = count;
                        if (count >= NoRiderScans)
                        {
                            result.Add(Card(line, "noRiders", Severity.Info, NoRidersTitle, NoRidersCause, NoRidersFix,
                                new object[] { line.Number, s.Stops, NoRiderMonths }));
                        }
                    }
                }
            }
            return result;
        }

        public void Clear()
        {
            emptyScans.Clear();
        }

        /// <summary>
        /// 1.4.1 B4: with the depots card ("lines need more buses than the depots have") and only one line short, the line card
        /// says the same thing again. It goes; with two or more short lines the line cards stay, because they name the lines.
        /// </summary>
        public static IReadOnlyList<Advice> WithoutRepeatedShortage(IReadOnlyList<Advice> cards, bool depotsCard)
        {
            if (!depotsCard || cards == null || cards.Count(IsShort) != 1)
            {
                return cards;
            }
            return cards.Where(c => !IsShort(c)).ToList();
        }

        private static bool IsShort(Advice card)
        {
            return card?.Id != null && card.Id.StartsWith("transit|", System.StringComparison.Ordinal)
                && card.Id.EndsWith("|short", System.StringComparison.Ordinal);
        }

        /// <summary>Every key of the transit cards, for the language files.</summary>
        public static IEnumerable<string> Keys => new[] { ShortTitle, ShortCause, ShortFix, NoRidersTitle, NoRidersCause, NoRidersFix };

        private static Advice Card(TransitLine line, string name, Severity severity, string title, string cause, string fix, object[] args)
        {
            MapPoint? centre = line.Centre;
            return new Advice
            {
                Id = "transit|" + line.Mode + "|" + line.Id + "|" + name,
                Domain = AdviceDomain.Transit,
                Severity = severity,
                TitleKey = title,
                CauseKey = cause,
                FixKey = fix,
                Args = args,
                Category = Category.Transport,
                Impact = Analysis.ImpactRules.Of(Category.Transport),
                Target = centre.HasValue ? new MapTarget(centre.Value.X, centre.Value.Y, centre.Value.Z) : null,
            };
        }
    }
}
