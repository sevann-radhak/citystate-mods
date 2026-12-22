using System.Collections.Generic;

namespace CityAdvisor.src.Core.City
{
    /// <summary>The indicators of the pulse and their parts, from the game's StatsUI.HeroContributors.</summary>
    public static class PulseCatalog
    {
        /// <summary>1.3.2 F7: from this score on, a part is not "the weakest" and the card says nothing to improve.</summary>
        public const float GoodEnough = 90f;

        private const int UniversityPart = 5;

        public sealed record Part(int Variable, string Key);

        public sealed record Indicator(int Variable, string NameKey, IReadOnlyList<Part> Parts);

        public static readonly IReadOnlyList<Indicator> Indicators = new[]
        {
            new Indicator(0, "edulvl", new[]
            {
                new Part(12, "schoolcov"), new Part(1, "elemqual"), new Part(2, "elemcomm"), new Part(3, "hsqual"),
                new Part(4, "hscomm"), new Part(5, "univ"), new Part(6, "capload"), new Part(7, "sec"),
            }),
            new Indicator(8, "col", new[] { new Part(9, "homeapp"), new Part(10, "laff"), new Part(11, "baff") }),
            new Indicator(14, "qol", new[]
            {
                new Part(21, "environ"), new Part(15, "healthlvl"), new Part(59, "hospcomm"), new Part(16, "rby"),
                new Part(17, "capp"), new Part(18, "por"), new Part(19, "cspeed"), new Part(13, "pav"),
            }),
            new Indicator(21, "environ", new[]
            {
                new Part(22, "nat"), new Part(20, "lvb"), new Part(32, "lspace"), new Part(24, "airpollu"), new Part(25, "noipollu"),
            }),
            new Indicator(26, "infrast", new[]
            {
                new Part(27, "pow"), new Part(28, "wat"), new Part(29, "sanit"), new Part(30, "freight"), new Part(31, "trafficflow"),
            }),
            new Indicator(33, "bcondi", new[]
            {
                new Part(38, "wrkp"), new Part(61, "wrkedu"), new Part(62, "wrkqol"), new Part(63, "labcos"), new Part(36, "labsup"),
                new Part(34, "txbonus"), new Part(35, "infbonus"), new Part(23, "wrkenv"), new Part(64, "bizrent"), new Part(66, "por"),
                new Part(60, "binvest"),
            }),
        };

        /// <summary>The part with the lowest value. Parts outside the array are ignored. Null when none can be read or when the lowest is at least <see cref="GoodEnough"/>.</summary>
        public static (Part Part, float Value)? Weakest(IReadOnlyList<Part> parts, float[] values, int? population = null)
        {
            Part best = null;
            float bestValue = 0f;
            if (parts == null || values == null)
            {
                return null;
            }

            foreach (Part part in parts)
            {
                if (part.Variable < 0 || part.Variable >= values.Length)
                {
                    continue;
                }
                if (part.Variable == UniversityPart
                    && CityAdvisor.src.Core.Planning.CityStage.IsTooEarly(CityAdvisor.src.Core.Coverage.CoverageService.University, population))
                {
                    continue;   // 1.3.2: the services tab says "University: not needed yet"; the pulse must not ask for one
                }

                float v = values[part.Variable];
                if (best == null || v < bestValue)
                {
                    best = part;
                    bestValue = v;
                }
            }
            if (best == null || bestValue >= GoodEnough)
            {
                return null;
            }
            return (best, bestValue);
        }

        /// <summary>
        /// The mod's bands of a pulse score (all scores are 0 to 100, higher is better): 70 or more good (the game's own
        /// goal for quality of life), 40 to 69 fair, below 40 bad.
        /// </summary>
        public static Mood BandOf(float value)
        {
            return value >= 70f ? Mood.Good : value >= 40f ? Mood.Fair : Mood.Bad;
        }

        /// <summary>All the parts of an indicator that can be read, lowest value first. Parts outside the array are skipped.</summary>
        public static IReadOnlyList<PulsePart> PartsOf(IReadOnlyList<Part> parts, float[] values)
        {
            List<PulsePart> result = new();
            if (parts == null || values == null)
            {
                return result;
            }

            foreach (Part part in parts)
            {
                if (part.Variable >= 0 && part.Variable < values.Length)
                {
                    result.Add(new PulsePart(part.Key, values[part.Variable]));
                }
            }
            result.Sort((a, b) => a.Value.CompareTo(b.Value));
            return result;
        }
    }
}
