using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Rules
{
    /// <summary>
    /// A building that exists but does not work. With the game's lot state the cause is exact (power, water, road access,
    /// transport, demand, land value, flood); a lot with no state (old snapshots) keeps the general text. A lot the game
    /// has not finished placing is "under construction": it is not abandoned.
    /// </summary>
    public sealed class AbandonedRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot building, CityState city)
        {
            if (building.IsBuilt)
            {
                return null;
            }

            return building.Status switch
            {
                LotStatus.Provisional or LotStatus.Constructing or LotStatus.Upgrading => Diagnosis.Info(ProblemId.UnderConstruction),
                LotStatus.AbandonedPower => Diagnosis.Critical(ProblemId.AbandonedPower),
                LotStatus.AbandonedWater => Diagnosis.Critical(ProblemId.AbandonedWater),
                LotStatus.AbandonedRoadAccess => Diagnosis.Critical(ProblemId.AbandonedRoad),
                LotStatus.AbandonedTransport => Diagnosis.Critical(ProblemId.AbandonedTransport),
                LotStatus.AbandonedLowDemand => Diagnosis.Critical(ProblemId.AbandonedLowDemand),
                LotStatus.AbandonedLowLandValue => Diagnosis.Critical(ProblemId.AbandonedLowLandValue),
                LotStatus.AbandonedFlood => Diagnosis.Critical(ProblemId.AbandonedFlood),
                _ => Diagnosis.Critical(ProblemId.Abandoned),
            };
        }
    }
}
