using CityAdvisor.src.Core.Domain;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Fleet
{
    /// <summary>Which fleets the map shows for a filter. Pure logic.</summary>
    public static class FleetLayers
    {
        /// <summary>
        /// With a category filter: the fleet of each chosen category that is on in the options (Transport: buses,
        /// Waste: garbage trucks, Health: ambulances, Security: police, Education: school buses). The view of all
        /// services shows no fleet (too many vehicles), except the fleets with "in the view of all" on.
        /// </summary>
        public static IReadOnlyCollection<FleetKind> Shown(IReadOnlyCollection<Category> filter, Func<FleetKind, FleetLayerSettings> settingsOf)
        {
            if (settingsOf == null)
            {
                throw new ArgumentNullException(nameof(settingsOf));
            }

            HashSet<FleetKind> result = new();
            if (filter == null || filter.Count == 0)
            {
                foreach (FleetKind kind in FleetKinds.All)
                {
                    FleetLayerSettings s = settingsOf(kind);
                    if (s.showVehicles && s.inAllView)
                    {
                        _ = result.Add(kind);
                    }
                }
                return result;
            }

            foreach (Category category in filter)
            {
                // 1.8.0: Security also shows fire trucks when their option is on.
                foreach (FleetKind kind in FleetKinds.AllForCategory(category))
                {
                    if (settingsOf(kind).showVehicles)
                    {
                        _ = result.Add(kind);
                    }
                }
            }
            return result;
        }

        /// <summary>True when the vehicle gets a marker: its fleet is shown, and a parked one only with "show parked".</summary>
        public static bool Draws(VehicleSnapshot v, IReadOnlyCollection<FleetKind> shown, Func<FleetKind, FleetLayerSettings> settingsOf)
        {
            return v.Exists && shown.Contains(v.Kind) && (v.OnRoad || settingsOf(v.Kind).showParked);
        }

        /// <summary>The categories of the shown fleets: their buildings are read for vehicles.</summary>
        public static IReadOnlyCollection<Category> CategoriesOf(IEnumerable<FleetKind> kinds)
        {
            return kinds.Select(FleetKinds.CategoryOf).Distinct().ToList();
        }
    }
}
