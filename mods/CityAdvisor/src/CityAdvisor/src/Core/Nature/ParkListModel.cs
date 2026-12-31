using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Nature
{
    /// <summary>What one park row shows (2.6.0 D). Parks never count as problems: no alert, no red number.</summary>
    public sealed record ParkRowModel(int Number, int Score, Severity Level, int AreaM2, bool Exact, IReadOnlyList<ParkWork> Improvements, int CanReach);

    /// <summary>The park list of the Nature tab (2.6.0 D). Pure.</summary>
    public static class ParkListModel
    {
        /// <summary>Most park rows before "Mostrar más" (as the buildings list).</summary>
        public const int FirstRows = 20;

        /// <summary>One row per park. Without an exact score, no improvements are shown: the row shows the score and the size only.</summary>
        public static IReadOnlyList<ParkRowModel> Rows(IReadOnlyList<ParkCard> cards)
        {
            return (cards ?? Array.Empty<ParkCard>())
                .OrderBy(c => c.Number)
                .Select(c => new ParkRowModel(
                    c.Number,
                    c.Score,
                    c.Level,
                    (int)Math.Round(c.AreaM2),
                    c.Exact,
                    c.Exact ? c.Gains.Select(g => g.Work).ToList() : new List<ParkWork>(),
                    c.CanReach))
                .ToList();
        }

        /// <summary>A park is never a problem: this is the only answer the alerts and the problem count may use.</summary>
        public static bool CountsAsProblem(ParkCard card) => false;

        /// <summary>The number on the "Parques (N)" button: the number of parks.</summary>
        public static int ButtonCount(IReadOnlyList<ParkCard> cards) => cards?.Count ?? 0;

        /// <summary>
        /// A fingerprint of everything the park list shows (2.6.0 D). A change in a score, a size, a position or a part
        /// changes it, so the list is redrawn.
        /// </summary>
        public static long Signature(IReadOnlyList<ParkCard> cards)
        {
            unchecked
            {
                long h = 17;
                foreach (ParkCard c in (cards ?? Array.Empty<ParkCard>()).OrderBy(c => c.Number))
                {
                    h = h * 31 + c.Number;
                    h = h * 31 + c.Score;
                    h = h * 31 + (int)c.Level;
                    h = h * 31 + c.AreaM2.GetHashCode();
                    h = h * 31 + c.CanReach;
                    h = h * 31 + (c.Exact ? 1 : 0);
                    h = h * 31 + c.Park.X.GetHashCode();
                    h = h * 31 + c.Park.Z.GetHashCode();
                    foreach (ParkGain g in c.Gains)
                    {
                        h = h * 31 + (int)g.Work;
                        h = h * 31 + g.Points;
                        h = h * 31 + g.Missing;
                    }
                }
                return h;
            }
        }
    }
}
