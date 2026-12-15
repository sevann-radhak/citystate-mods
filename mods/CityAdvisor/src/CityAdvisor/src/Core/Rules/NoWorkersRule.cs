using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Rules
{
    /// <summary>An open building with jobs and no workers at all. Depots never have workers: skipped.</summary>
    public sealed class NoWorkersRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot building, CityState city)
        {
            return building.IsFleet || !(building.Jobs > 0f && building.Workers <= 0f)
                ? null
                : Diagnosis.Critical(ProblemId.NoWorkers, 0, Rounding.Whole(building.Jobs));
        }
    }
}
