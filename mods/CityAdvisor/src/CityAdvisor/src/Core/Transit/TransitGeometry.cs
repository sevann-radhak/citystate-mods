using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>Small ground geometry for the bus advice (x and z only) and a grid to count lots near a point.</summary>
    internal static class TransitGeometry
    {
        public static float Manhattan(float ax, float az, float bx, float bz)
        {
            return Math.Abs(ax - bx) + Math.Abs(az - bz);
        }

        /// <summary>Distance from a point to a segment, and the share (0..1) of the segment where the nearest point lies.</summary>
        public static float ToSegment(float px, float pz, MapPoint a, MapPoint b, out float share)
        {
            float dx = b.X - a.X;
            float dz = b.Z - a.Z;
            float lengthSq = (dx * dx) + (dz * dz);
            float t = lengthSq <= 0.0001f ? 0f : (((px - a.X) * dx) + ((pz - a.Z) * dz)) / lengthSq;
            t = Math.Max(0f, Math.Min(1f, t));
            share = t;
            float cx = a.X + (dx * t);
            float cz = a.Z + (dz * t);
            return (float)Math.Sqrt(((px - cx) * (px - cx)) + ((pz - cz) * (pz - cz)));
        }

        /// <summary>Distance from a point to a polyline. Infinity for a polyline with no point.</summary>
        public static float ToPolyline(float px, float pz, IReadOnlyList<MapPoint> points)
        {
            if (points.Count == 0)
            {
                return float.PositiveInfinity;
            }
            if (points.Count == 1)
            {
                return (float)Math.Sqrt(((px - points[0].X) * (px - points[0].X)) + ((pz - points[0].Z) * (pz - points[0].Z)));
            }

            float best = float.PositiveInfinity;
            for (int i = 0; i < points.Count - 1; i++)
            {
                best = Math.Min(best, ToSegment(px, pz, points[i], points[i + 1], out _));
            }
            return best;
        }

        /// <summary>The length of the polyline up to each point. Same count as the points.</summary>
        public static float[] Cumulative(IReadOnlyList<MapPoint> points)
        {
            float[] result = new float[points.Count];
            for (int i = 1; i < points.Count; i++)
            {
                result[i] = result[i - 1] + points[i - 1].GroundDistance(points[i]);
            }
            return result;
        }

        /// <summary>The place of a point along a polyline (metres from its start) and the distance to the polyline.</summary>
        public static float Project(float px, float pz, IReadOnlyList<MapPoint> points, float[] cumulative, out float distance)
        {
            distance = float.PositiveInfinity;
            float arc = 0f;
            for (int i = 0; i < points.Count - 1; i++)
            {
                float d = ToSegment(px, pz, points[i], points[i + 1], out float t);
                if (d < distance)
                {
                    distance = d;
                    arc = cumulative[i] + (t * (cumulative[i + 1] - cumulative[i]));
                }
            }
            return arc;
        }

        /// <summary>The point at a distance along a polyline (clamped to its ends).</summary>
        public static MapPoint PointAt(IReadOnlyList<MapPoint> points, float[] cumulative, float arc)
        {
            if (points.Count == 0)
            {
                return new MapPoint(0f, 0f, 0f);
            }
            if (arc <= 0f || points.Count == 1)
            {
                return points[0];
            }
            for (int i = 0; i < points.Count - 1; i++)
            {
                if (arc <= cumulative[i + 1])
                {
                    float span = cumulative[i + 1] - cumulative[i];
                    float t = span <= 0.0001f ? 0f : (arc - cumulative[i]) / span;
                    return new MapPoint(
                        points[i].X + ((points[i + 1].X - points[i].X) * t),
                        points[i].Y + ((points[i + 1].Y - points[i].Y) * t),
                        points[i].Z + ((points[i + 1].Z - points[i].Z) * t));
                }
            }
            return points[points.Count - 1];
        }
    }

    /// <summary>Lots in a grid of one reach per cell: the sum of people within a Manhattan reach of a point.</summary>
    internal sealed class LotGrid
    {
        private readonly float cell;
        private readonly Dictionary<(int, int), List<int>> cells = new();
        private readonly IReadOnlyList<LotPoint> lots;

        public LotGrid(IReadOnlyList<LotPoint> lots, float cell)
        {
            this.lots = lots;
            this.cell = Math.Max(1f, cell);
            for (int i = 0; i < lots.Count; i++)
            {
                (int, int) key = CellOf(lots[i].X, lots[i].Z);
                if (!cells.TryGetValue(key, out List<int> list))
                {
                    list = new List<int>();
                    cells[key] = list;
                }
                list.Add(i);
            }
        }

        private (int, int) CellOf(float x, float z)
        {
            return ((int)Math.Floor(x / cell), (int)Math.Floor(z / cell));
        }

        /// <summary>Residents and jobs of the lots whose Manhattan distance to the point is at most <paramref name="reach"/> (reach up to one cell).</summary>
        public void Sum(float x, float z, float reach, out int residents, out int jobs)
        {
            residents = 0;
            jobs = 0;
            (int cx, int cz) = CellOf(x, z);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (!cells.TryGetValue((cx + dx, cz + dz), out List<int> list))
                    {
                        continue;
                    }
                    foreach (int i in list)
                    {
                        LotPoint lot = lots[i];
                        if (TransitGeometry.Manhattan(x, z, lot.X, lot.Z) <= reach)
                        {
                            residents += lot.Residents;
                            jobs += lot.Jobs;
                        }
                    }
                }
            }
        }
    }

    /// <summary>Points in a grid of one reach per cell: is there one within a Manhattan reach?</summary>
    internal sealed class PointGrid
    {
        private readonly float cell;
        private readonly Dictionary<(int, int), List<MapPoint>> cells = new();

        public PointGrid(IEnumerable<MapPoint> points, float cell)
        {
            this.cell = Math.Max(1f, cell);
            foreach (MapPoint p in points)
            {
                (int, int) key = ((int)Math.Floor(p.X / this.cell), (int)Math.Floor(p.Z / this.cell));
                if (!cells.TryGetValue(key, out List<MapPoint> list))
                {
                    list = new List<MapPoint>();
                    cells[key] = list;
                }
                list.Add(p);
            }
        }

        public bool AnyWithin(float x, float z, float reach)
        {
            int cx = (int)Math.Floor(x / cell);
            int cz = (int)Math.Floor(z / cell);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (!cells.TryGetValue((cx + dx, cz + dz), out List<MapPoint> list))
                    {
                        continue;
                    }
                    foreach (MapPoint p in list)
                    {
                        if (TransitGeometry.Manhattan(x, z, p.X, p.Z) <= reach)
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }
    }
}
