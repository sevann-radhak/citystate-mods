using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Domain;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>
    /// Advice about the transit lines, from the game's numbers only: a line with fewer buses than the game's
    /// optimal number (warning), and a line with no riders for two scans in a row (information).
    /// Keeps the count of scans without riders per line. Pure logic.
    /// </summary>
    public sealed class TransitRules
    {
        /// <summary>Scans in a row with no riders before the "no riders" card.</summary>
        public const int NoRiderScans = 2;

        private const string Prefix = "cityadvisor.transit.";

        // {0} line number, {1} buses missing, {2} assigned, {3} optimal
        public const string ShortTitle = Prefix + "short.title";
        public const string ShortCause = Prefix + "short.cause";
        public const string ShortFix = Prefix + "short.fix";

        // {0} line number, {1} stops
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
        public static IReadOnlyList<Advice> Evaluate(IReadOnlyList<TransitLine> lines, IReadOnlyDictionary<int, int> previous,
            out Dictionary<int, int> next)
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
                    if (previous != null)
                    {
                        _ = previous.TryGetValue(line.Id, out before);
                    }
                    next[line.Id] = before + 1;
                    if (before + 1 >= NoRiderScans)
                    {
                        result.Add(Card(line, "noRiders", Severity.Info, NoRidersTitle, NoRidersCause, NoRidersFix,
                            new object[] { line.Number, s.Stops }));
                    }
                }
            }
            return result;
        }

        public void Clear()
        {
            emptyScans.Clear();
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
