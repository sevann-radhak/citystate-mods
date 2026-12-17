using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Rules
{
    /// <summary>
    /// The game's NoRoute alert for a service (MainInterface.cs:403-415): fewer than 66 % of the jobs filled and failed
    /// path searches. The workers cannot arrive. It is the first alert of the game's chain.
    /// </summary>
    public sealed class NoWorkerRouteRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot b, CityState city)
        {
            if (!b.IsOpen || b.IsFleet || b.Category.IsUtility() || b.Jobs <= 0f || b.FailedPathfinds <= 0
                || b.Workers >= b.Jobs * Thresholds.StaffNoRoute)
            {
                return null;
            }

            object[] args = { Rounding.Whole(b.Workers), Rounding.Whole(b.Jobs) };
            return b.Workers < b.Jobs * Thresholds.StaffCritical
                ? Diagnosis.Critical(ProblemId.NoWorkerRoute, args)
                : Diagnosis.Warning(ProblemId.NoWorkerRoute, args);
        }
    }
}
