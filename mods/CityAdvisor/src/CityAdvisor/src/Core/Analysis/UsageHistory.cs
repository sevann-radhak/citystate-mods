using CityAdvisor.src.Core.Domain;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// The last months of users and places of each open, non-utility building. Filled on each new month;
    /// the trend of each building is computed from it. Lot indices are reused by the game, so each lot
    /// also keeps its category: a different category starts a new history, and a lot that is no longer
    /// eligible loses its history. Pure logic: the game layer saves and restores it.
    /// </summary>
    public sealed class UsageHistory
    {
        /// <summary>How many monthly samples are kept per building.</summary>
        public const int MaxSamples = 6;

        private sealed class LotHistory
        {
            public Category Category;
            public readonly List<UsageSample> Samples = new();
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
                if (!byLot.TryGetValue(b.LotIndex, out LotHistory history) || history.Category != b.Category)
                {
                    history = new LotHistory { Category = b.Category };
                    byLot[b.LotIndex] = history;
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
                b.Trend = IsEligible(b) && byLot.TryGetValue(b.LotIndex, out LotHistory history) && history.Category == b.Category
                    ? UsageTrend.From(history.Samples)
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

        /// <summary>Restores the samples of one lot from a saved file. Damaged lists are ignored.</summary>
        public void Restore(int lotIndex, Category category, IEnumerable<UsageSample> samples)
        {
            LotHistory history = new() { Category = category };
            history.Samples.AddRange(samples);
            if (history.Samples.Count is > 0 and <= MaxSamples)
            {
                byLot[lotIndex] = history;
            }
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
