using ServiceFinder.src.Core.Domain;

namespace ServiceFinder.src.Core.Rules
{
    /// <summary>A closed building with no road access.</summary>
    public sealed class NoRoadRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot building, CityState city)
        {
            bool applies = !building.IsOpen && building.RoadlessPasses >= Thresholds.BlockedChecks;
            return applies ? Diagnosis.Critical(ProblemId.NoRoad) : null;
        }
    }
}
