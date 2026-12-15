using System;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// Bus numbers of the depot detail. The game gives the need of the lines only for the whole city
    /// (TrafficManager.linesBusesNeeded) and takes buses from any depot, so a depot shows its free buses and the
    /// city shows the buses it is short of. Pure logic.
    /// </summary>
    public static class DepotDemand
    {
        /// <summary>Buses of the depot that are not in use. Zero when all are out.</summary>
        public static int Free(int depotBuses, int inUse)
        {
            return Math.Max(0, depotBuses - Math.Max(0, inUse));
        }

        /// <summary>Buses the city is short of: the need of the lines minus the buses of the open depots.</summary>
        public static int CityMissing(int linesBusesNeeded, int openFleet)
        {
            return Math.Max(0, linesBusesNeeded - Math.Max(0, openFleet));
        }
    }
}
