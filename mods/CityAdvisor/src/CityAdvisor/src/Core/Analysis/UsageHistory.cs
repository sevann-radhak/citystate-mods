using CityAdvisor.src.Core.Domain;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// The last months of users and places of each open, non-utility building. Filled on each new month;
    /// the trend of each building is computed from it. Lot indices are reused by the game, so each lot
    /// also keeps its category and its rounded position (R-07): a different category or another position starts a
    /// new history, and a lot that is no longer eligible loses its history. Pure logic: the game layer saves and restores it.
    /// </summary>
    public sealed class UsageHistory
    {
        /// <summary>How many monthly samples are kept per building.</summary>
        public const int MaxSamples = 6;

        private sealed class LotHistory
        {
            public Category Category;
            public bool HasPosition;   // False for a history restored from a file made before the position was saved: the first match sets it
            public int PosX;
            public int PosZ;
            public readonly List<UsageSample> Samples = new();

            /// <summary>The same lot: the same category and, when known, the same rounded position.</summary>
            public bool Matches(BuildingSnapshot b)
            {
                return Category == b.Category
                    && (!HasPosition || (PosX == HistoryValidation.Round(b.X) && PosZ == HistoryValidation.Round(b.Z)));
            }
        }

        private readonly Dictionary<int, LotHistory> byLot = new();

        public int Count => byLot.Count;

        /// <summary>Adds one sample per eligible building and forgets lots that are no longer eligible.
        /// Called once when a month starts.</summary>
        public void RecordMonth(IEnumerable<BuildingSnapshot> buildings)
        {
            List<BuildingSnapshot> eligible = buildings.Where(IsEligible).ToList();
            HashSet<int> current = new(eligible.Select(b => b.LotIndex));
            foreach (int lot in byLot.Keys.ToList())
            {
                if (!current.Contains(lot))
                {
                    _ = byLot.Remove(lot);
                }
            }

            foreach (BuildingSnapshot b in eligible)
            {
                if (!byLot.TryGetValue(b.LotIndex, out LotHistory history) || !history.Matches(b))
                {
                    history = new LotHistory { Category = b.Category };
                    byLot[b.LotIndex] = history;
                }

                if (!history.HasPosition)
                {
                    history.HasPosition = true;
                    history.PosX = HistoryValidation.Round(b.X);
                    history.PosZ = HistoryValidation.Round(b.Z);
                }

                history.Samples.Add(new UsageSample(b.Users, b.Capacity));
                if (history.Samples.Count > MaxSamples)
                {
                    history.Samples.RemoveRange(0, history.Samples.Count - MaxSamples);
                }
            }
        }

        /// <summary>Sets the trend of every building from its samples. Buildings without enough data get "unknown".</summary>
        public void Fill(IEnumerable<BuildingSnapshot> buildings)
        {
            foreach (BuildingSnapshot b in buildings)
            {
                b.Trend = IsEligible(b) && byLot.TryGetValue(b.LotIndex, out LotHistory history) && history.Matches(b)
                    ? UsageTrend.From(history.Samples, b.Users, b.Capacity > 0f ? b.Capacity : null)
                    : UsageTrend.Unknown;
            }
        }

        public void Clear()
        {
            byLot.Clear();
        }

        /// <summary>The samples of one lot, oldest first. Empty when there are none.</summary>
        public IReadOnlyList<UsageSample> SamplesOf(int lotIndex)
        {
            return byLot.TryGetValue(lotIndex, out LotHistory history) ? history.Samples : new List<UsageSample>();
        }

        /// <summary>The category the samples of a lot belong to. Null when the lot has none.</summary>
        public Category? CategoryOf(int lotIndex)
        {
            return byLot.TryGetValue(lotIndex, out LotHistory history) ? history.Category : null;
        }

        /// <summary>The rounded position (x, z) saved with a lot. Null when the lot has none or the position is not known.</summary>
        public (int X, int Z)? PositionOf(int lotIndex)
        {
            return byLot.TryGetValue(lotIndex, out LotHistory history) && history.HasPosition ? (history.PosX, history.PosZ) : ((int, int)?)null;
        }

        /// <summary>
        /// Restores the samples of one lot from a saved file. A damaged list (a value that is not valid, or more than
        /// <see cref="MaxSamples"/>) is ignored. A file made before 1.2.1 has no position: pass null.
        /// </summary>
        public void Restore(int lotIndex, Category category, IEnumerable<UsageSample> samples, (int X, int Z)? position = null)
        {
            if (!HistoryValidation.IsValidLot(lotIndex) || !HistoryValidation.IsValidCategory((int)category))
            {
                return;
            }

            List<UsageSample> clean = HistoryValidation.CleanSamples(samples, MaxSamples);
            if (clean == null)
            {
                return;
            }

            LotHistory history = new() { Category = category };
            history.Samples.AddRange(clean);
            if (position.HasValue)
            {
                history.HasPosition = true;
                history.PosX = position.Value.X;
                history.PosZ = position.Value.Z;
            }
            byLot[lotIndex] = history;
        }

        /// <summary>Lot indices that have samples, for saving.</summary>
        public IEnumerable<int> Lots => byLot.Keys;

        /// <summary>Only open, built, non-utility buildings with places have a meaningful history. Depots have none.</summary>
        public static bool IsEligible(BuildingSnapshot b)
        {
            return b.IsBuilt && b.IsOpen && !b.Category.IsUtility() && !b.IsFleet && b.Capacity > 0f;
        }
    }
}
