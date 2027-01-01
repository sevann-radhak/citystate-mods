using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Outcomes;

namespace CityAdvisor.src.Core.Nature
{
    // 2.6.0 (A5): the park list. Pure: the reader copies the game's park numbers into ParkFacts.
    // The formula is the mod's (design zonas y parques). Wanted, have: index 1 to 5 are seat, light, greenery, monument, water.

    /// <summary>The parts a park can complete. The order is the order of ties.</summary>
    public enum ParkWork { Seats, Lights, Greenery, Monument, Water, Trees, Entrances, DeadEnds }

    /// <summary>The numbers of one park, as the game gives them.</summary>
    public sealed class ParkFacts
    {
        /// <summary>
        /// B12: the position in the game's list Parks._.parks (0 based), or -1 when unknown. The game keeps that list in the order of the
        /// borders: a new park is last, so the number of a park does not change when another is added (PC2, round 3, to check in the game).
        /// </summary>
        public int GameIndex = -1;

        public float X, Y, Z;

        /// <summary>Area = Cells × 16 m².</summary>
        public int Cells;

        /// <summary>Index 1 to 5: seat, light, greenery, monument, water. Index 0 is not used.</summary>
        public float[] Have = new float[6];
        public float[] Wanted = new float[6];

        public float TreeShare;

        /// <summary>The "paths" field of the game, 0 to 1.</summary>
        public float PathPart;

        public float Entrances, EntrancesWanted;
        public int DeadEnds;
        public float Visits, VisitsWanted;

        /// <summary>The game's own score and potential. 0 for both: the game has not computed them yet.</summary>
        public float GameScore, GamePotential;
    }

    /// <summary>What one part adds to the score: the points, and how many are missing.</summary>
    public sealed record ParkGain(ParkWork Work, int Points, int Missing);

    public sealed class ParkCard
    {
        public ParkFacts Park;

        /// <summary>The number: the game index + 1 (B12), or by position (X, then Z) when there is no index.</summary>
        public int Number;

        public float AreaM2;

        /// <summary>The score, rounded: the number shown.</summary>
        public int Score;

        /// <summary>The score before rounding. Used to sort.</summary>
        public double Calculated;

        /// <summary>Green from 60, yellow from 35, red below. Info while the game is computing.</summary>
        public Severity Level;

        /// <summary>The calculated score and the game's agree within one point.</summary>
        public bool Exact;

        /// <summary>At most two parts with 3 points or more. Empty when not exact.</summary>
        public IReadOnlyList<ParkGain> Gains = Array.Empty<ParkGain>();

        /// <summary>The potential, rounded down: the score it can reach with all parts and today's visits.</summary>
        public int CanReach;
    }

    public sealed class ParkSummary
    {
        /// <summary>True when there are parks and every one has a game score and potential of 0.</summary>
        public bool Computing;

        /// <summary>Parks of at least 25 cells, from the lowest score to the highest. Ties: the larger first.</summary>
        public IReadOnlyList<ParkCard> Parks = Array.Empty<ParkCard>();

        /// <summary>Area-weighted mean score of the listed parks. Null: none, or the game is computing.</summary>
        public int? Average;

        /// <summary>Where a park is missing, or null.</summary>
        public ParkGap Gap;

        public static ParkSummary Of(IReadOnlyList<ParkFacts> parks, IReadOnlyList<HomeHealthInput> homes, IReadOnlyList<CityAdvisor.src.Core.Domain.ParkSnapshot> buildings = null)
        {
            IReadOnlyList<ParkFacts> all = parks ?? Array.Empty<ParkFacts>();
            var summary = new ParkSummary
            {
                // B11: the park buildings count too, for the gap only (the list keeps the drawn parks).
                Gap = ParkGap.Of(homes, all, buildings),
            };
            if (all.Count == 0)
            {
                return summary;
            }

            bool computing = all.All(p => p.GameScore == 0 && p.GamePotential == 0);
            summary.Computing = computing;

            List<ParkCard> cards = CardsOf(all, computing);
            summary.Parks = cards;

            double area = cards.Sum(c => (double)c.AreaM2);
            if (!computing && area > 0)
            {
                double weighted = cards.Sum(c => c.Calculated * c.AreaM2);
                summary.Average = (int)Math.Round(weighted / area, MidpointRounding.AwayFromZero);
            }
            return summary;
        }

        /// <summary>2.7.0 CA-6: the list alone, without the search for the gap: the scan fingerprint needs only this.</summary>
        public static IReadOnlyList<ParkCard> ListOf(IReadOnlyList<ParkFacts> parks)
        {
            IReadOnlyList<ParkFacts> all = parks ?? Array.Empty<ParkFacts>();
            return CardsOf(all, all.All(p => p.GameScore == 0 && p.GamePotential == 0));
        }

        private static List<ParkCard> CardsOf(IReadOnlyList<ParkFacts> all, bool computing)
        {
            var listed = all.Where(p => p.Cells >= ParkRules.MinCells).ToList();
            var numbers = new Dictionary<ParkFacts, int>();
            if (listed.All(p => p.GameIndex >= 0))
            {
                // B12: the number is the game's index + 1: adding a park does not move the others.
                foreach (ParkFacts p in listed)
                {
                    numbers[p] = p.GameIndex + 1;
                }
            }
            else
            {
                // No game index (a test, or an old read): by position, as before.
                int n = 1;
                foreach (ParkFacts p in listed.OrderBy(p => p.X).ThenBy(p => p.Z))
                {
                    numbers[p] = n++;
                }
            }

            return listed.Select(p => ParkRules.Evaluate(p, numbers[p], computing))
                .OrderBy(c => c.Calculated)
                .ThenByDescending(c => c.Park.Cells)
                .ToList();
        }
    }

    public static class ParkRules
    {
        /// <summary>400 m²: smaller parks are not listed.</summary>
        public const int MinCells = 25;

        /// <summary>Square metres of one cell.</summary>
        public const float CellM2 = 16f;

        /// <summary>Share of trees that gives the full tree score (mod).</summary>
        public const double TreeTarget = 0.04;

        /// <summary>Calculated and game score within this are "exact" (mod).</summary>
        public const double ExactTolerance = 1.0;

        /// <summary>Only gains of at least this many points are shown (mod).</summary>
        public const int MinGainPoints = 3;

        public const int MaxGains = 2;

        /// <summary>Rounding margin before a floor, so that 4.0000 is not read as 3 (mod).</summary>
        private const double FloorMargin = 0.0001;

        public static ParkCard Evaluate(ParkFacts p, int number, bool computing)
        {
            double entrances = Ratio(p.Entrances, p.EntrancesWanted);
            double exit = ExitShare(p, entrances);
            double trees = Clamp01(p.TreeShare / TreeTarget);
            double visits = Ratio(p.Visits, p.VisitsWanted);

            double potential = Potential(p, p.Have, trees, entrances, exit);
            double score = potential * (0.5 + 0.5 * visits);
            bool exact = Math.Abs(score - p.GameScore) <= ExactTolerance;

            var gains = new List<ParkGain>();
            if (exact)
            {
                foreach (ParkGain g in Gains(p, score, trees, entrances, exit, visits))
                {
                    gains.Add(g);
                }
            }

            int shown = (int)Math.Round(score, MidpointRounding.AwayFromZero);
            return new ParkCard
            {
                Park = p,
                Number = number,
                AreaM2 = p.Cells * CellM2,
                Calculated = score,
                Score = shown,
                Level = computing ? Severity.Info : Level(shown),
                Exact = exact,
                Gains = gains,
                CanReach = (int)Math.Floor(potential + FloorMargin),
            };
        }

        /// <summary>The variety (5 parts), the trees, and the paths: the potential, 0 to 100.</summary>
        private static double Potential(ParkFacts p, float[] have, double trees, double entrances, double exit)
        {
            double variety = 0;
            for (int k = 1; k <= 5; k++)
            {
                variety += Ratio(have[k], p.Wanted[k]);
            }
            variety /= 5;
            double paths = 0.5 * entrances + 0.5 * exit;
            return 100 * (variety + trees + paths) / 3;
        }

        /// <summary>Share of paths that lead out: 2 × PathPart − entrances (today's), 0 to 1.</summary>
        private static double ExitShare(ParkFacts p, double entrances) => Clamp01(2 * p.PathPart - entrances);

        /// <summary>Gains of the parts that are not complete, computed with the score of today. Two at most, with 3 points or more.</summary>
        private static IEnumerable<ParkGain> Gains(ParkFacts p, double score, double trees, double entrances, double exit, double visits)
        {
            var found = new List<(ParkGain Gain, int Order)>();
            for (int i = 0; i < 5; i++)
            {
                int k = i + 1;
                var have = (float[])p.Have.Clone();
                have[k] = p.Wanted[k];
                double s = Score(p, have, trees, entrances, exit, visits);
                int points = (int)Math.Floor(s - score + FloorMargin);
                int missing = (int)Math.Ceiling(Math.Max(0, p.Wanted[k] - p.Have[k]));
                Add(found, (ParkWork)i, points, missing, i);
            }

            double treeScore = Score(p, p.Have, 1, entrances, exit, visits);
            Add(found, ParkWork.Trees, (int)Math.Floor(treeScore - score + FloorMargin), 0, 5);

            double entranceScore = Score(p, p.Have, trees, 1, exit, visits);
            Add(found, ParkWork.Entrances, (int)Math.Floor(entranceScore - score + FloorMargin),
                (int)Math.Ceiling(Math.Max(0, p.EntrancesWanted - p.Entrances)), 6);

            if (p.DeadEnds > 0)
            {
                double deadEndScore = Score(p, p.Have, trees, entrances, 1, visits);
                Add(found, ParkWork.DeadEnds, (int)Math.Floor(deadEndScore - score + FloorMargin), p.DeadEnds, 7);
            }

            return found
                .Where(f => f.Gain.Points >= MinGainPoints)
                .OrderByDescending(f => f.Gain.Points)
                .ThenBy(f => f.Order)
                .Take(MaxGains)
                .Select(f => f.Gain)
                .ToList();
        }

        private static void Add(List<(ParkGain Gain, int Order)> list, ParkWork work, int points, int missing, int order)
        {
            list.Add((new ParkGain(work, points, missing), order));
        }

        private static double Score(ParkFacts p, float[] have, double trees, double entrances, double exit, double visits)
        {
            return Potential(p, have, trees, entrances, exit) * (0.5 + 0.5 * visits);
        }

        /// <summary>The colour level of a score: green from 60, amber from 35, red below (CD3m: also the average's).</summary>
        public static Severity Level(int score) => score >= 60 ? Severity.Ok : score >= 35 ? Severity.Warning : Severity.Critical;

        private static double Ratio(double have, double wanted)
        {
            if (wanted <= 0)
            {
                return 1;
            }
            return Clamp01(have / wanted);
        }

        private static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
    }
}
