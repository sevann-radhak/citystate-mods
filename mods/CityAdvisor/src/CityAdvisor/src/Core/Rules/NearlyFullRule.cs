using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Rules
{
    /// <summary>An open building close to its capacity.</summary>
    public sealed class NearlyFullRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot building, CityState city)
        {
            float usage = UsageCalculator.For(building, city);
            return building.IsFleet || usage < Thresholds.NearlyFull
                ? null
                : CapacityDiagnosis.Of(Severity.Warning, ProblemId.NearlyFull, building,
                    Rounding.Whole(building.ShownUsers), Rounding.Whole(building.ShownCapacity));
        }
    }
}
