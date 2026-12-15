using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Rules;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// The last monthly loads of each utility network, for the forecast "critical within 6 months" (SPEC v8.3).
    /// Reuses <see cref="UsageTrend"/>: a sample is (load × 100, critical mark × 100), so "full" means the critical mark.
    /// Kept in memory only: after loading a city the forecast needs two months.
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
    }
}
