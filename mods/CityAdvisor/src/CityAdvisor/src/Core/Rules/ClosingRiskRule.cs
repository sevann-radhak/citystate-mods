using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Rules
{
    /// <summary>
    /// An open building that has started to fail the game's flood or road checks (G-04). The game closes it at five
    /// checks (<see cref="Thresholds.BlockedChecks"/>): from the first one the card says "n of 5" (warning), so the player
    /// can act before it closes. At five the closed-building rules take over (critical). Flood comes first: it is the
    /// game's own order (MainInterface.FindLotAlert).
    /// </summary>
    public sealed class ClosingRiskRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot b, CityState city)
        {
            if (!b.IsBuilt)
            {
                return null;
            }

            if (b.FloodChecks > 0 && b.FloodChecks < Thresholds.BlockedChecks)
            {
                return Diagnosis.Warning(ProblemId.FloodRisk, b.FloodChecks, Thresholds.BlockedChecks);
            }

            if ((b.RoadlessPasses > 0 || b.LostRoadAccess) && b.RoadlessPasses < Thresholds.BlockedChecks)
            {
                return Diagnosis.Warning(ProblemId.NoRoadRisk, b.RoadlessPasses, Thresholds.BlockedChecks);
            }

            return null;
        }
    }
}
