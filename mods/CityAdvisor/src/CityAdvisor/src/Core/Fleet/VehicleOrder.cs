using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Fleet
{
    /// <summary>Which vehicles get a marker when there are too many. Pure logic.</summary>
    public static class VehicleOrder
    {
        /// <summary>Most vehicle markers at a time.</summary>
        public const int MaxMarkers = 600;

        /// <summary>
        /// The vehicles to draw: moving ones first, then the ones nearest to the camera (ground distance from
        /// <paramref name="cameraX"/>, <paramref name="cameraZ"/>), at most <paramref name="max"/>. Slots without a
        /// vehicle are left out.
        /// </summary>
        public static IReadOnlyList<VehicleSnapshot> Pick(IEnumerable<VehicleSnapshot> vehicles, float cameraX, float cameraZ, int max = MaxMarkers)
        {
            if (max <= 0)
            {
                return Array.Empty<VehicleSnapshot>();
            }

            List<VehicleSnapshot> all = (vehicles ?? Enumerable.Empty<VehicleSnapshot>()).Where(v => v.Exists).ToList();
            if (all.Count <= max)
            {
                // No cap: moving first, the rest keeps its order.
                return all.Where(v => v.OnRoad).Concat(all.Where(v => !v.OnRoad)).ToList();
            }

            return all
                .OrderBy(v => v.OnRoad ? 0 : 1)
                .ThenBy(v => DistanceSquared(v, cameraX, cameraZ))
                .ThenBy(v => v.AgentIndex)
                .Take(max)
                .ToList();
        }

        private static float DistanceSquared(VehicleSnapshot v, float x, float z)
        {
            float dx = v.X - x, dz = v.Z - z;
            return (dx * dx) + (dz * dz);
        }
    }
}
