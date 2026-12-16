using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Rules
{
    /// <summary>
    /// An open building with as many users as places or more, below 120 % (the over-capacity rule runs first).
    /// The game serves every user, but the quality of the service goes down.
    /// </summary>
    public sealed class FullRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot building, CityState city)
        {
            float usage = UsageCalculator.For(building, city);
            if (building.IsFleet || usage < Thresholds.Full)
            {
                return null;
            }

            return CapacityDiagnosis.Of(Severity.Warning, ProblemId.Full, building,
                Rounding.Whole(building.ShownUsers), Rounding.Whole(building.ShownCapacity), Rounding.Whole(usage * 100f));
        }
    }
}
