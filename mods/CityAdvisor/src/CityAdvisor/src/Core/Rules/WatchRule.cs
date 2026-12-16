using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Rules
{
    /// <summary>
    /// SPEC v8.3 "watch": an open service building that is not a problem yet, but will be if the trend goes on.
    /// Usage from 80 % (<see cref="Thresholds.Watch"/>), or full within 6 months at its current pace (UsageHistory).
    /// The last rule: every warning and critical rule wins over it.
    /// </summary>
    public sealed class WatchRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot building, CityState city)
        {
            if (building.IsFleet || !building.IsOpen || building.Category.IsUtility() || building.Capacity <= 0f)
            {
                return null;
            }

            float usage = UsageCalculator.For(building, city);
            if (usage >= Thresholds.Watch)
            {
                return Diagnosis.Watch(ProblemId.GettingFull, Rounding.Whole(building.ShownUsers), Rounding.Whole(building.ShownCapacity),
                    Rounding.Whole(usage * 100f));
            }

            int? months = building.Trend.MonthsToFull;
            return UsageHistory.IsEligible(building) && months.HasValue && months.Value > 0 && months.Value <= Thresholds.WatchMonths
                ? Diagnosis.Watch(ProblemId.FillingSoon, months.Value)
                : null;
        }
    }
}
