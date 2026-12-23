using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>Whether a fire jumps from a burning building to a neighbour.</summary>
    public static class Spread
    {
        /// <summary>Largest gap (in metres) between two buildings for a jump.</summary>
        public const double MaxGap = 6.0;

        /// <summary>Share of the limit used for the crew check.</summary>
        public const double CheckShare = 0.6;

        /// <summary>Buildings in one chain of jumps, the first one included.</summary>
        public const int MaxChain = 3;

        private const double ChanceFactory = 0.35;
        private const double ChanceOther = 0.25;

        /// <summary>A neighbour: lot number and the gap to it.</summary>
        public readonly struct Neighbour
        {
            public Neighbour(int lot, double gap)
            {
                Lot = lot;
                Gap = gap;
            }

            /// <summary>Lot number of the neighbour.</summary>
            public int Lot { get; }

            /// <summary>Gap to the neighbour in metres.</summary>
            public double Gap { get; }
        }

        /// <summary>Chance that a burning building sets fire to a neighbour.</summary>
        public static double Chance(BuildingKind burning)
        {
            return burning == BuildingKind.Factory ? ChanceFactory : ChanceOther;
        }

        /// <summary>
        /// Lot that catches fire next, or -1. The nearest neighbour within MaxGap is chosen
        /// (lower lot number on a tie). Gaps that are NaN are ignored. Uses one dice value
        /// when a neighbour is in reach.
        /// </summary>
        public static int Pick(IReadOnlyList<Neighbour> neighbours, BuildingKind burning, int chain, IDice dice)
        {
            if (chain >= MaxChain || neighbours == null) return -1;

            bool found = false;
            Neighbour best = default;
            for (int i = 0; i < neighbours.Count; i++)
            {
                Neighbour n = neighbours[i];
                if (double.IsNaN(n.Gap) || n.Gap < 0.0 || n.Gap > MaxGap) continue;

                if (!found || n.Gap < best.Gap || (n.Gap == best.Gap && n.Lot < best.Lot))
                {
                    best = n;
                    found = true;
                }
            }

            if (!found) return -1;
            return dice.Next() < Chance(burning) ? best.Lot : -1;
        }
    }
}
