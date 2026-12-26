using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.City
{
    /// <summary>One monthly sample of the city: residents and the monthly money.</summary>
    public sealed record CitySample(int Population, double TaxRevenue, double ServiceCosts, double CashFlow, double Balance)
    {
        /// <summary>2.1.0: the game month of the sample. Null for a sample saved before 2.1.0 (its month is worked out from the next one).</summary>
        public int? Month { get; init; }
    }

    /// <summary>What changed over the last months. Null fields: not enough samples.</summary>
    public sealed record CityTrends(int Span, double? TaxChangePercent, double? CostChangePercent, double? FlowChange, int? PopulationChange12, int? PopulationChange30)
    {
        public static CityTrends None { get; } = new CityTrends(0, null, null, null, null, null);

        /// <summary>True when the money arrows can be drawn (two samples or more).</summary>
        public bool HasMoney => Span > 0;
    }

    /// <summary>
    /// The mod's own monthly samples of the city (the game keeps no history of population, cash or taxes). At most
    /// <see cref="MaxSamples"/>; saved with the city. Pure logic.
    /// </summary>
    public sealed class CityTrendHistory
    {
        public const int MaxSamples = 25;

        private readonly List<CitySample> samples = new();

        public IReadOnlyList<CitySample> Samples => samples;

        public void Record(CitySample sample)
        {
            if (sample == null)
            {
                return;
            }

            samples.Add(sample);
            if (samples.Count > MaxSamples)
            {
                samples.RemoveRange(0, samples.Count - MaxSamples);
            }
        }

        public void Restore(IEnumerable<CitySample> restored)
        {
            samples.Clear();
            foreach (CitySample s in (restored ?? Enumerable.Empty<CitySample>()).Where(s => s != null))
            {
                Record(s);
            }
        }

        public void Clear() => samples.Clear();

        /// <summary>The change against up to 3 months ago, the 12-month population change with 13 samples, and the game's 30 days.</summary>
        public CityTrends Of(int? populationChange30)
        {
            int n = samples.Count;
            if (n < 2)
            {
                return new CityTrends(0, null, null, null, null, populationChange30);
            }

            int span = Math.Min(3, n - 1);
            CitySample last = samples[n - 1];
            CitySample back = samples[n - 1 - span];
            return new CityTrends(
                span,
                back.TaxRevenue > 0 ? (last.TaxRevenue - back.TaxRevenue) / back.TaxRevenue * 100.0 : (double?)null,
                back.ServiceCosts > 0 ? (last.ServiceCosts - back.ServiceCosts) / back.ServiceCosts * 100.0 : (double?)null,
                last.CashFlow - back.CashFlow,
                n >= 13 ? last.Population - samples[n - 13].Population : (int?)null,
                populationChange30);
        }
    }
}
