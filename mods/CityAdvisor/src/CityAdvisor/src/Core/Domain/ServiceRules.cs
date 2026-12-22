namespace CityAdvisor.src.Core.Domain
{
    /// <summary>
    /// Which game service types City Advisor knows (design 2.4). The game's ServiceType has values 0 to 16; 4, 5, 7 and 17 to 63 are
    /// holes that the game does not use. Pure.
    /// </summary>
    public static class ServiceRules
    {
        /// <summary>The 13 known types: Elementary 1, HighSchool 2, University 3, Hospital 6, and 8 to 16 (Police, Fire, Prison, Landfill, Recycling, Gas, Depot, Pump, Park).</summary>
        public static bool IsKnown(int serviceType) => serviceType is 1 or 2 or 3 or 6 || (serviceType >= 8 && serviceType <= 16);

        /// <summary>
        /// A service type of another mod: not None (0, the base game's lots without a type, which keep the class fallback) and not one of the known types.
        /// </summary>
        public static bool IsOtherMod(int serviceType) => serviceType != 0 && !IsKnown(serviceType);
    }
}
