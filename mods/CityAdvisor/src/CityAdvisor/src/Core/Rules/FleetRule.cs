using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Rules
{
    /// <summary>
    /// An open bus depot. The game gives depots no workers and no Expenses or Overload alert (MainInterface.FindLotAlert):
    /// the depot is judged by its buses only. No bus in use for some scans is "not used" (information). The city-wide
    /// shortage of buses is a problem group (see the grouper). The rules after this one never see a depot.
    /// </summary>
    public sealed class FleetRule : IDiagnosisRule
    {
        public Diagnosis Evaluate(BuildingSnapshot building, CityState city)
        {
            if (!building.IsFleet)
            {
                return null;
            }

            if (IsUnused(building))
            {
                return new Diagnosis(Severity.Info, ProblemId.DepotUnused, new object[] { building.FleetSize });
            }

            // Every bus is out on the lines: the depot works, but has no bus left for a new or longer line.
            // Information only: other depots can still give buses, and a real shortage is the city-wide group.
            return IsFull(building)
                ? new Diagnosis(Severity.Info, ProblemId.DepotFull, new object[] { building.FleetInUse, building.FleetSize })
                : Diagnosis.Ok;
        }

        /// <summary>An open depot with buses and all of them in use.</summary>
        public static bool IsFull(BuildingSnapshot building)
        {
            return building.IsFleet && building.FleetSize > 0 && building.FleetInUse >= building.FleetSize;
        }

        /// <summary>A depot with buses and none in use for enough scans in a row.</summary>
        public static bool IsUnused(BuildingSnapshot building)
        {
            return building.IsFleet && building.FleetSize > 0 && building.FleetInUse == 0
                && building.IdleScans >= Thresholds.DepotIdleScans;
        }
    }
}
