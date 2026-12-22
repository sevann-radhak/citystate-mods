using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>Chooses the lot of a new fire by weight, from random draws.</summary>
    public static class LotPicker
    {
        /// <summary>Stop drawing when this many different suitable lots are found.</summary>
        public const int TargetCandidates = 8;

        /// <summary>Maximum number of draws per pick.</summary>
        public const int MaxDraws = 200;

        /// <summary>
        /// Draws random lot indices until 8 different lots with weight above 0 are found or 200 draws are done,
        /// then chooses one of them by weight. Returns the lot index, or -1. weightOf is called at most once per draw.
        /// </summary>
        public static int Pick(int lotCount, Func<int, double> weightOf, IDice dice)
        {
            if (lotCount <= 0 || weightOf == null || dice == null) return -1;

            var lots = new List<int>(TargetCandidates);
            var weights = new List<double>(TargetCandidates);
            var seen = new HashSet<int>();
            for (int draw = 0; draw < MaxDraws && lots.Count < TargetCandidates; draw++)
            {
                int lot = IndexFrom(dice.Next(), lotCount);
                double weight = weightOf(lot);
                // Zero, negative, NaN and infinite weights are never chosen.
                if (!(weight > 0.0) || double.IsInfinity(weight)) continue;
                if (seen.Add(lot))
                {
                    lots.Add(lot);
                    weights.Add(weight);
                }
            }
            if (lots.Count == 0) return -1;

            double total = 0.0;
            for (int i = 0; i < weights.Count; i++) total += weights[i];

            double r = dice.Next() * total;
            for (int i = 0; i < lots.Count; i++)
            {
                r -= weights[i];
                if (r < 0.0) return lots[i];
            }
            return lots[lots.Count - 1];
        }

        private static int IndexFrom(double unit, int lotCount)
        {
            int i = (int)(unit * lotCount);
            if (i < 0) i = 0;
            if (i >= lotCount) i = lotCount - 1;
            return i;
        }
    }
}
