using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Rules;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// The last monthly loads of each utility network, for the forecast "critical within 6 months" (SPEC v8.3).
    /// Reuses <see cref="UsageTrend"/>: a sample is (load × 100, critical mark × 100), so "full" means the critical mark.
    /// Saved with the city (history.json, R-07), so the forecast works at once after loading.
    /// </summary>
    public sealed class NetworkHistory
    {
        private static readonly Category[] Networks = { Category.Energy, Category.Water, Category.Waste };
        private readonly Dictionary<Category, List<UsageSample>> samples = new();

        public void RecordMonth(CityState city)
        {
            foreach (Category c in Networks)
            {
                if (!samples.TryGetValue(c, out List<UsageSample> list))
                {
                    list = new List<UsageSample>();
                    samples[c] = list;
                }

                list.Add(new UsageSample(city.NetworkLoad(c) * 100f, Thresholds.NetworkCritical * 100f));
                if (list.Count > UsageHistory.MaxSamples)
                {
                    list.RemoveRange(0, list.Count - UsageHistory.MaxSamples);
                }
            }
        }

        /// <summary>Months until each network reaches the critical mark at its pace. Missing when unknown or not rising.</summary>
        public IReadOnlyDictionary<Category, int> MonthsToCritical()
        {
            Dictionary<Category, int> result = new();
            foreach (KeyValuePair<Category, List<UsageSample>> pair in samples)
            {
                int? months = UsageTrend.From(pair.Value).MonthsToFull;
                if (months.HasValue)
                {
                    result[pair.Key] = months.Value;
                }
            }
            return result;
        }

        public void Clear()
        {
            samples.Clear();
        }

        /// <summary>The samples of one network, oldest first. Empty when there are none.</summary>
        public IReadOnlyList<UsageSample> SamplesOf(Category category)
        {
            return samples.TryGetValue(category, out List<UsageSample> list) ? list : new List<UsageSample>();
        }

        /// <summary>Restores the samples of one network from a saved file. A damaged list, or a category that is not a network, is ignored.</summary>
        public void Restore(Category category, IEnumerable<UsageSample> restored)
        {
            if (System.Array.IndexOf(Networks, category) < 0)
            {
                return;
            }

            List<UsageSample> clean = HistoryValidation.CleanSamples(restored, UsageHistory.MaxSamples);
            if (clean != null)
            {
                samples[category] = clean;
            }
        }
    }
}
