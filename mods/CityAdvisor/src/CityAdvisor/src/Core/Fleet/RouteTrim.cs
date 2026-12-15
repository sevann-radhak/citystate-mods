using CityAdvisor.src.Core.Transit;
using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Fleet
{
    /// <summary>
    /// The part of a route still ahead of the vehicle (SPEC v8.8.1): it starts at the vehicle, goes on along the step it
    /// drives now (from the point of that step nearest to the vehicle) and then along the next steps, in the order of
    /// the route's nodes. Nothing is reversed or skipped. Pure logic.
    /// </summary>
    public static class RouteTrim
    {
        /// <summary>Points closer than this to the last kept point are left out (metres).</summary>
        public const float MinGap = 0.5f;

        /// <param name="vehicle">Where the vehicle is now.</param>
        /// <param name="current">Samples of the step the vehicle drives now, in driving order. May be empty.</param>
        /// <param name="rest">Samples of the steps after it, in driving order.</param>
        public static List<MapPoint> FromVehicle(MapPoint vehicle, IReadOnlyList<MapPoint> current, IReadOnlyList<MapPoint> rest)
        {
            var result = new List<MapPoint> { vehicle };
            if (current != null && current.Count > 0)
            {
                int nearest = 0;
                float best = float.MaxValue;
                for (int i = 0; i < current.Count; i++)
                {
                    float d = vehicle.GroundDistance(current[i]);
                    if (d < best)
                    {
                        best = d;
                        nearest = i;
                    }
                }

                // The nearest sample stays only when it is still ahead: the step goes on from it away from the vehicle.
                int from = nearest + 1;
                if (nearest < current.Count - 1)
                {
                    MapPoint a = current[nearest], b = current[nearest + 1];
                    float dot = ((a.X - vehicle.X) * (b.X - a.X)) + ((a.Z - vehicle.Z) * (b.Z - a.Z));
                    if (dot > 0f)
                    {
                        from = nearest;
                    }
                }
                for (int i = from; i < current.Count; i++)
                {
                    Add(result, current[i]);
                }
            }
            if (rest != null)
            {
                foreach (MapPoint p in rest)
                {
                    Add(result, p);
                }
            }
            return result;
        }

        /// <summary>
        /// How well the route starts in the vehicle's direction: the cosine between its heading (degrees around the up
        /// axis, 0 = +z) and the way to the first route point at least <paramref name="minMeters"/> away. 1 = straight
        /// ahead, -1 = behind. Null when no point is that far.
        /// </summary>
        public static float? Alignment(MapPoint vehicle, float headingDeg, IReadOnlyList<MapPoint> points, float minMeters = 4f)
        {
            if (points == null)
            {
                return null;
            }

            foreach (MapPoint p in points)
            {
                float d = vehicle.GroundDistance(p);
                if (d < minMeters)
                {
                    continue;
                }

                double rad = headingDeg * Math.PI / 180.0;
                double fx = Math.Sin(rad), fz = Math.Cos(rad);
                return (float)((((p.X - vehicle.X) * fx) + ((p.Z - vehicle.Z) * fz)) / d);
            }
            return null;
        }

        /// <summary>Ground length of a polyline, in metres.</summary>
        public static float Length(IReadOnlyList<MapPoint> points)
        {
            float total = 0f;
            for (int i = 1; points != null && i < points.Count; i++)
            {
                total += points[i - 1].GroundDistance(points[i]);
            }
            return total;
        }

        private static void Add(List<MapPoint> points, MapPoint p)
        {
            if (points.Count > 0 && points[points.Count - 1].GroundDistance(p) < MinGap)
            {
                return;
            }
            points.Add(p);
        }
    }
}
