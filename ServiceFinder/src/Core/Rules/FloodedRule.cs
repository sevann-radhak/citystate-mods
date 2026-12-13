using ServiceFinder.src.Core.Domain;

namespace ServiceFinder.src.Core.Rules
{
    /// <summary>A closed building that is flooded.</summary>
    public sealed class FloodedRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot building, CityState city)
        {
            bool applies = !building.IsOpen && building.FloodChecks >= Thresholds.BlockedChecks;
            return applies ? Diagnosis.Critical(ProblemId.Flooded) : null;
        }
    }
}
