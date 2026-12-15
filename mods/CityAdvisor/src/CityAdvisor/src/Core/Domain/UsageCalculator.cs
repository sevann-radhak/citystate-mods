namespace CityAdvisor.src.Core.Domain
{
    /// <summary>
    /// Usage of one building: users divided by capacity, the network load for utilities,
    /// or the buses in use divided by the buses for a depot.
    /// </summary>
    public static class UsageCalculator
    {
        public static float For(BuildingSnapshot building, CityState city)
        {
            if (building.IsFleet)
            {
                return Fleet(building.FleetInUse, building.FleetSize);
            }
            return building.Category.IsUtility() ? city.NetworkLoad(building.Category) : building.Users / System.Math.Max(building.Capacity, 1f);
        }

        /// <summary>Buses in use divided by buses. Zero when there are no buses.</summary>
        public static float Fleet(int inUse, int size)
        {
            return size > 0 ? inUse / (float)size : 0f;
        }
    }
}
