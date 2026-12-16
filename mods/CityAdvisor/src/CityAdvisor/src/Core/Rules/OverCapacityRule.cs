using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Rules
{
    /// <summary>An open building with far more users than places (from 120 %): "saturated".</summary>
    public sealed class OverCapacityRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot building, CityState city)
        {
            float usage = UsageCalculator.For(building, city);
            if (building.IsFleet || usage < Thresholds.OverCapacity)
            {
                return null;
            }

            return CapacityDiagnosis.Of(Severity.Critical, ProblemId.OverCapacity, building,
                Rounding.Whole(building.ShownUsers), Rounding.Whole(building.ShownCapacity), Rounding.Whole(usage * 100f));
        }
    }
}
