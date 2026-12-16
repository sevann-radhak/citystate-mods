using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Fleet
{
    /// <summary>
    /// The colour band of a bus depot. A depot with all its buses on the lines works well: its colour does not come from
    /// its own usage (100 % would be red) but from the level of the whole bus fleet of the city.
    /// </summary>
    public static class FleetColour
    {
        /// <summary>
        /// Good (fleet fine), Watch (fleet tight), Full (fleet nearly short, orange) or Over (fleet short, red). A building
        /// that is not an open depot has no fleet band: Closed.
        /// </summary>
        public static UsageLevel LevelOf(BuildingSnapshot depot, Severity fleet)
        {
            if (depot == null || !depot.IsFleet || !depot.IsOpen)
            {
                return UsageLevel.Closed;
            }

            return fleet switch
            {
                Severity.Critical => UsageLevel.Over,
                Severity.Warning => UsageLevel.Full,
                Severity.Watch => UsageLevel.Watch,
                _ => UsageLevel.Good,
            };
        }
    }
}
