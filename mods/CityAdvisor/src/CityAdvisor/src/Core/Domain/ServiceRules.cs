namespace CityAdvisor.src.Core.Domain
{
    /// <summary>
    /// Which game service types City Advisor knows (design 2.4). The game's ServiceType has values 0 to 16; 7 and 17 to 63 are
    /// holes that the game does not use. 4 and 5 were holes until the game build of 2026-12-24: private schools. Pure.
    /// </summary>
    public static class ServiceRules
    {
        /// <summary>The 13 known types: Elementary 1, HighSchool 2, University 3, Hospital 6, and 8 to 16 (Police, Fire, Prison, Landfill, Recycling, Gas, Depot, Pump, Park).</summary>
        public static bool IsKnown(int serviceType) => serviceType is 1 or 2 or 3 or 6 || (serviceType >= 8 && serviceType <= 16);

        /// <summary>
        /// A private school of the base game (PrivateElementary 4, PrivateHighSchool 5). The city does not run it: it gets no level and no
        /// advice, and it is not a building of another mod. By number, because older builds of the game do not have the names.
        /// </summary>
        public static bool IsPrivateSchool(int serviceType) => serviceType is 4 or 5;

        /// <summary>
        /// True when a building of type <paramref name="building"/> is a private school that gives the public service
        /// <paramref name="service"/>: the game keeps it in the same place of a home's list (EstateUtils.ServiceSlot).
        /// </summary>
        public static bool IsPrivateSchoolFor(int building, int service) => (building == 4 && service == 1) || (building == 5 && service == 2);

        /// <summary>
        /// A service type of another mod: not None (0, the base game's lots without a type, which keep the class fallback), not one of the
        /// known types and not a private school.
        /// </summary>
        public static bool IsOtherMod(int serviceType) => serviceType != 0 && !IsKnown(serviceType) && !IsPrivateSchool(serviceType);
    }
}
