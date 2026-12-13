using ServiceFinder.src.Core.Domain;

namespace ServiceFinder.src.Core.Rules
{
    /// <summary>An open building with jobs and no workers at all.</summary>
    public sealed class NoWorkersRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot building, CityState city)
        {
            return !(building.Jobs > 0f && building.Workers <= 0f)
                ? null
                : Diagnosis.Critical(ProblemId.NoWorkers, 0, Rounding.Whole(building.Jobs));
        }
    }
}
