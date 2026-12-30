using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Domain;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>
    /// The cards of the ferry lines of another mod: a line with no way on the water, a pier that no street reaches (warnings), and a
    /// running line with no riders for <see cref="TransitRules.NoRiderMonths"/> game months (information), the time of the bus card. A
    /// fact that the mod does not give makes no card. A closing line makes none, and a pause alone makes none. 2.5.1: a cable car has its own
    /// words; a line of another kind (<see cref="TransitMode.OtherLine"/>) makes no card and is not counted for "no riders". Pure logic.
    /// </summary>
    public static class FerryRules
    {
        /// <param name="previous">Per <see cref="OutsideLine.MemoryKey"/>, the first game month without riders, from the last call.</param>
        /// <param name="next">The same for the next call. Only lines of this scan with no riders are in it: a line that is gone is forgotten.</param>
        /// <param name="month">World.totalMonths, or -1 when not known: then there is no "no riders" card, and the memory stays.</param>
        public static IReadOnlyList<Advice> Evaluate(IReadOnlyList<OutsideLine> lines, IReadOnlyDictionary<string, int> previous,
            out Dictionary<string, int> next, int month)
        {
            var result = new List<Advice>();
            next = new Dictionary<string, int>();
            if (lines == null)
            {
                return result;
            }

            foreach (OutsideLine line in lines)
            {
                if (line.Closing || line.Shape.Mode == TransitMode.OtherLine)
                {
                    continue;
                }
                LineWords words = FerryText.WordsOf(line.Shape.Mode);

                if (line.State == OutsideLineState.NoRoute)
                {
                    result.Add(Card(line, "noRoute", Severity.Warning, words.NoRouteTitle, words.NoRouteCause, words.NoRouteFix, null));
                }

                OutsideStop apart = line.Stops.FirstOrDefault(s => s.Connected == false);
                if (apart != null)
                {
                    result.Add(Card(line, "noStreet", Severity.Warning, words.NoStreetTitle, words.NoStreetCause, words.NoStreetFix, apart));
                }

                // One reason is enough: a line that does not run has no riders because of it.
                if (line.Riders > 0 || line.State != OutsideLineState.Running || apart != null)
                {
                    continue;
                }
                int first = month;
                bool had = previous != null && previous.TryGetValue(line.MemoryKey, out first);
                first = had ? first : month;
                if (month < 0 || line.Riders == null)   // Not known now: the memory stays as it is
                {
                    if (had)
                    {
                        next[line.MemoryKey] = first;
                    }
                    continue;
                }
                first = first > month ? month : first;
                next[line.MemoryKey] = first;
                if (month - first >= TransitRules.NoRiderMonths)
                {
                    result.Add(Card(line, "noRiders", Severity.Info, FerryKeys.NoRidersTitle, FerryKeys.NoRidersCause, words.NoRidersFix, null, month - first));
                }
            }
            return result;
        }

        private static Advice Card(OutsideLine line, string name, Severity severity, string title, string cause, string fix, OutsideStop stop, int months = 0)
        {
            MapPoint? at = stop?.At ?? line.Shape.Centre ?? line.Stops[0].At;
            return new Advice
            {
                Id = "transit|" + line.Shape.Mode + "|" + line.Key + "|" + name,
                Domain = AdviceDomain.Transit,
                Severity = severity,
                TitleKey = title,
                CauseKey = cause,
                FixKey = fix,
                Args = new object[] { FerryText.NameOf(line), months },
                Category = Category.Transport,
                Impact = Analysis.ImpactRules.Of(Category.Transport),
                Target = new MapTarget(at.Value.X, at.Value.Y, at.Value.Z),
            };
        }
    }
}
