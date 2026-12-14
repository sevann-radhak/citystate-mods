using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Rules
{
    /// <summary>A building that is being expanded. Informational only.</summary>
    public sealed class UpgradingRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot building, CityState city)
        {
            return building.IsUpgrading ? Diagnosis.Info(ProblemId.Upgrading) : null;
        }
    }
}
