using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>Which buildings have a 400 m ring: the open ones of a service with an area (school, hospital, police, fire).</summary>
    public static class RingRules
    {
        public static bool HasRing(BuildingReport building)
        {
            return CanHaveRing(building) && building.IsOpen;
        }

        /// <summary>True when the city has buildings that could have a ring and all of them are closed.</summary>
        public static bool AllClosed(IReadOnlyList<BuildingReport> buildings)
        {
            return buildings != null && buildings.Any(CanHaveRing) && !buildings.Any(HasRing);
        }

        private static bool CanHaveRing(BuildingReport building)
        {
            return building.Snapshot.IsBuilt && building.Snapshot.Service.HasValue;
        }
    }
}
