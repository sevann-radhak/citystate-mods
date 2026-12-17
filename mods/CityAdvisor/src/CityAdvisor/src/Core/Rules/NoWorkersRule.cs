using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Rules
{
    /// <summary>
    /// An open building with fewer than 20 % of its jobs filled: the game's NoWorkforce alert (MainInterface.cs:438).
    /// Depots never have workers: skipped.
    /// </summary>
    public sealed class NoWorkersRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot building, CityState city)
        {
            return building.IsFleet || !(building.Jobs > 0f && building.Workers < building.Jobs * Thresholds.StaffCritical)
                ? null
                : Diagnosis.Critical(ProblemId.NoWorkers, Rounding.Whole(building.Workers), Rounding.Whole(building.Jobs));
        }
    }
}
