using ServiceFinder.src.Core.Domain;

namespace ServiceFinder.src.Core.Rules
{
    /// <summary>A building that is still being built. Informational only.</summary>
    public sealed class UnderConstructionRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot building, CityState city)
        {
            return building.IsConstructing ? Diagnosis.Info(ProblemId.UnderConstruction) : null;
        }
    }
}
