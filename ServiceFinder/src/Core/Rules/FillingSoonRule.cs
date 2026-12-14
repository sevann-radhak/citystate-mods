using ServiceFinder.src.Core.Analysis;
using ServiceFinder.src.Core.Domain;

namespace ServiceFinder.src.Core.Rules
{
    /// <summary>An open building that is not full yet, but will be within a few months at its current pace.</summary>
    public sealed class FillingSoonRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot building, CityState city)
        {
            if (!UsageHistory.IsEligible(building) || UsageCalculator.For(building, city) >= Thresholds.NearlyFull)
            {
                return null;
            }

            int? months = building.Trend.MonthsToFull;
            return months.HasValue && months.Value > 0 && months.Value <= Thresholds.FillingSoonMonths
                ? Diagnosis.Warning(ProblemId.FillingSoon, months.Value)
                : null;
        }
    }
}
