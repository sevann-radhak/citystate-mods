using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Rules
{
    /// <summary>An open building with more users than places.</summary>
    public sealed class OverCapacityRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot building, CityState city)
        {
            float usage = UsageCalculator.For(building, city);
            if (building.IsFleet || usage < Thresholds.OverCapacity)
            {
                return null;
            }

            object[] args = new object[]
            {
                Rounding.Whole(building.Users),
                Rounding.Whole(building.Capacity),
                Rounding.Whole(usage * 100f),
            };
            bool canExpand = building.Floors < building.MaxFloors;
            return new Diagnosis(Severity.Critical, ProblemId.OverCapacity, args, canExpand, building.FundingPercent);
        }
    }
}
