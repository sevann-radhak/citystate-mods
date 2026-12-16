using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Rules
{
    /// <summary>An open building that is not full yet, but will be within 3 months at its current pace (warning).</summary>
    public sealed class FillingSoonRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot building, CityState city)
        {
            if (building.IsFleet || !UsageHistory.IsEligible(building) || UsageCalculator.For(building, city) >= Thresholds.NearlyFull)
            {
                return null;
            }

            int? months = building.Trend.MonthsToFull;
            return months.HasValue && months.Value > 0 && months.Value <= Thresholds.FillingSoonMonths
                ? CapacityDiagnosis.Of(Severity.Warning, ProblemId.FillingSoon, building, months.Value)
                : null;
        }
    }
}
