namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// Which buildings have a 400 m ring: the built ones of a service with an area (school, hospital, police, fire). A switched-off
    /// building has its ring too: where it would serve once switched on (1.3.0).
    /// </summary>
    public static class RingRules
    {
        public static bool HasRing(BuildingReport building)
        {
            return building.Snapshot.IsBuilt && !building.Snapshot.IsConstructing && building.Snapshot.Service.HasValue;
        }

        /// <summary>A closed building serves nobody now: its ring has no service colour, only a grey edge and a faint fill.</summary>
        public static bool IsGrey(BuildingReport building)
        {
            return HasRing(building) && !building.IsOpen;
        }
    }
}
