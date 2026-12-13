using ServiceFinder.src.Core.Domain;

namespace ServiceFinder.src.Core.Rules
{
    /// <summary>A building that exists but does not work.</summary>
    public sealed class AbandonedRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot building, CityState city)
        {
            return building.IsBuilt ? null : Diagnosis.Critical(ProblemId.Abandoned);
        }
    }
}
