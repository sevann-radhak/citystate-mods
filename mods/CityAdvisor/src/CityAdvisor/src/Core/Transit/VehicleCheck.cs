using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>
    /// Checks that the vehicle places the mod reads are on the routes: the ground distance from each vehicle that
    /// drives its route to the nearest segment of that route. The buses layer is used only when the median distance
    /// is small. Pure logic.
    /// </summary>
    public static class VehicleCheck
    {
        /// <summary>Median distance in metres that still passes: lane offset, kerb stops and the 32 m line points.</summary>
        public const float MaxMedianMeters = 25f;

        /// <summary>Vehicles needed before the check gives a result.</summary>
        public const int MinVehicles = 1;

        /// <summary>The median distance of the vehicles on their routes. Null when no vehicle drives its route.</summary>
        public static float? MedianDistance(IEnumerable<TransitVehicle> vehicles, IEnumerable<TransitLine> lines)
        {
            Dictionary<int, IReadOnlyList<MapPoint>> routes = (lines ?? Enumerable.Empty<TransitLine>())
                .Where(l => l.Points.Count > 0)
                .GroupBy(l => l.Id)
                .ToDictionary(g => g.Key, g => g.First().Points);
            List<float> distances = new();
            foreach (TransitVehicle v in vehicles ?? Enumerable.Empty<TransitVehicle>())
            {
                if (v.OnRoute && routes.TryGetValue(v.LineId, out IReadOnlyList<MapPoint> route))
                {
                    distances.Add(DistanceToRoute(v.Position, route));
                }
            }

            if (distances.Count < MinVehicles)
            {
                return null;
            }

            distances.Sort();
            int mid = distances.Count / 2;
            return distances.Count % 2 == 1 ? distances[mid] : (distances[mid - 1] + distances[mid]) / 2f;
        }

        /// <summary>True, false, or null when there is nothing to check yet.</summary>
        public static bool? Passes(float? median)
        {
            return median.HasValue ? median.Value <= MaxMedianMeters : (bool?)null;
        }

        /// <summary>Ground distance from a point to the nearest segment of a polyline.</summary>
        public static float DistanceToRoute(MapPoint p, IReadOnlyList<MapPoint> route)
        {
            if (route.Count == 1)
            {
                return p.GroundDistance(route[0]);
            }

            float best = float.MaxValue;
            for (int i = 0; i < route.Count - 1; i++)
            {
                best = Math.Min(best, DistanceToSegment(p, route[i], route[i + 1]));
            }
            return best;
        }

        private static float DistanceToSegment(MapPoint p, MapPoint a, MapPoint b)
        {
            float dx = b.X - a.X, dz = b.Z - a.Z;
            float lengthSquared = (dx * dx) + (dz * dz);
            float t = lengthSquared <= 0f ? 0f : (((p.X - a.X) * dx) + ((p.Z - a.Z) * dz)) / lengthSquared;
            t = Math.Max(0f, Math.Min(1f, t));
            float x = a.X + (t * dx) - p.X, z = a.Z + (t * dz) - p.Z;
            return (float)Math.Sqrt((x * x) + (z * z));
        }
    }
}
