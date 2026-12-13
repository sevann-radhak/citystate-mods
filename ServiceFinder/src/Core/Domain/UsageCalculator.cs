namespace ServiceFinder.src.Core.Domain
{
    /// <summary>Usage of one building: users divided by capacity, or the network load for utilities.</summary>
    public static class UsageCalculator
    {
        public static float For(BuildingSnapshot building, CityState city)
        {
            return building.Category.IsUtility() ? city.NetworkLoad(building.Category) : building.Users / System.Math.Max(building.Capacity, 1f);
        }
    }
}
