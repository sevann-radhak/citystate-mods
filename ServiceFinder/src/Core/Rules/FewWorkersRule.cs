using ServiceFinder.src.Core.Domain;

namespace ServiceFinder.src.Core.Rules
{
    /// <summary>An open building that has some workers, but fewer than its jobs need.</summary>
    public sealed class FewWorkersRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot building, CityState city)
        {
            bool applies = building.Jobs > 0f && building.Workers < building.Jobs * Thresholds.StaffingRatio;
            return !applies ? null : Diagnosis.Warning(ProblemId.FewWorkers, Rounding.Whole(building.Workers), Rounding.Whole(building.Jobs));
        }
    }
}
