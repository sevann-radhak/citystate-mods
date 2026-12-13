using ServiceFinder.src.Core.Domain;

namespace ServiceFinder.src.Core.Rules
{
    /// <summary>A service lot with no building on it. Informational only.</summary>
    public sealed class VacantRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot building, CityState city)
        {
            return building.IsVacant ? Diagnosis.Info(ProblemId.Vacant) : null;
        }
    }
}
