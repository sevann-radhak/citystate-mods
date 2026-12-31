using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Zoning
{
    /// <summary>One cell of the strip beside a street: 24 m of front and 24 m of depth (2.6.0 A3).</summary>
    public readonly struct StripCell
    {
        public StripCell(ZonePoint a, ZonePoint b, ZonePoint c, ZonePoint d)
        {
            A = a;
            B = b;
            C = c;
            D = d;
            Centre = new ZonePoint((a.X + c.X) / 2, (a.Z + c.Z) / 2);
        }

        public ZonePoint A { get; }
        public ZonePoint B { get; }
        public ZonePoint C { get; }
        public ZonePoint D { get; }
        public ZonePoint Centre { get; }
    }

    /// <summary>
    /// Says whether a side of a street "looks free": its strip of cells has room that no lot or other road touches.
    /// The strip starts half a road width plus a kerb gap from the centre line. The ends of 12 m are skipped (the crossings).
    /// Left and right are taken from the direction of the line: left is the normal (-dz, dx).
    /// </summary>
    public static class FreeStrip
    {
        public const float CellFront = 24f;
        public const float CellDepth = 24f;
        public const float KerbGap = 1f;
        public const float EndSkip = 12f;

        private const double Epsilon = 1e-9;

        public static IReadOnlyList<StripCell> Cells(IReadOnlyList<ZonePoint> centreLine, float halfWidth, bool left)
        {
            var cells = new List<StripCell>();
            if (centreLine == null || centreLine.Count < 2)
            {
                return cells;
            }
            var cum = new double[centreLine.Count];
            for (int i = 1; i < centreLine.Count; i++)
            {
                cum[i] = cum[i - 1] + centreLine[i - 1].DistanceTo(centreLine[i]);
            }
            double total = cum[cum.Length - 1];
            double from = EndSkip, to = total - EndSkip;
            if (to - from < CellFront)
            {
                return cells;
            }

            int count = (int)Math.Floor((to - from) / CellFront);
            double near = halfWidth + KerbGap, far = near + CellDepth;
            double sign = left ? 1 : -1;
            for (int k = 0; k < count; k++)
            {
                double s0 = from + k * CellFront, s1 = s0 + CellFront;
                ZonePoint p0 = PointAt(centreLine, cum, s0, out double n0x, out double n0z);
                ZonePoint p1 = PointAt(centreLine, cum, s1, out double n1x, out double n1z);
                ZonePoint a = Offset(p0, n0x, n0z, sign * near);
                ZonePoint b = Offset(p1, n1x, n1z, sign * near);
                ZonePoint c = Offset(p1, n1x, n1z, sign * far);
                ZonePoint d = Offset(p0, n0x, n0z, sign * far);
                cells.Add(new StripCell(a, b, c, d));
            }
            return cells;
        }

        /// <summary>True when a lot touches the cell: an edge crosses, or one shape holds a point of the other.</summary>
        public static bool TouchesLot(StripCell c, IReadOnlyList<ZonePoint> polygon)
        {
            if (polygon == null || polygon.Count < 3)
            {
                return false;
            }
            ZonePoint[] quad = Quad(c);
            for (int i = 0; i < polygon.Count; i++)
            {
                if (PointInPolygon(polygon[i], quad))
                {
                    return true;
                }
            }
            for (int i = 0; i < 4; i++)
            {
                if (PointInPolygon(quad[i], polygon))
                {
                    return true;
                }
            }
            for (int i = 0; i < polygon.Count; i++)
            {
                ZonePoint p1 = polygon[i], p2 = polygon[(i + 1) % polygon.Count];
                for (int e = 0; e < 4; e++)
                {
                    if (SegmentsCross(p1, p2, quad[e], quad[(e + 1) % 4]))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>True when the centre line of another road, with its half width, reaches the cell.</summary>
        public static bool TouchesRoad(StripCell c, IReadOnlyList<ZonePoint> otherLine, float otherHalfWidth)
        {
            if (otherLine == null || otherLine.Count < 2)
            {
                return false;
            }
            ZonePoint[] quad = Quad(c);
            for (int i = 0; i + 1 < otherLine.Count; i++)
            {
                ZonePoint a = otherLine[i], b = otherLine[i + 1];
                if (PointInPolygon(a, quad) || PointInPolygon(b, quad))
                {
                    return true;
                }
                for (int e = 0; e < 4; e++)
                {
                    ZonePoint q1 = quad[e], q2 = quad[(e + 1) % 4];
                    if (SegmentsCross(a, b, q1, q2) || SegmentDistance(a, b, q1, q2) <= otherHalfWidth)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>The longest run of free cells: its first index and its length. Ties: the first run. Length 0: no free cell.</summary>
        public static (int From, int Count) LongestRun(IReadOnlyList<bool> free)
        {
            int bestFrom = 0, bestCount = 0, runFrom = 0, runCount = 0;
            for (int i = 0; i < free.Count; i++)
            {
                if (free[i])
                {
                    if (runCount == 0)
                    {
                        runFrom = i;
                    }
                    runCount++;
                    if (runCount > bestCount)
                    {
                        bestCount = runCount;
                        bestFrom = runFrom;
                    }
                }
                else
                {
                    runCount = 0;
                }
            }
            return (bestFrom, bestCount);
        }

        /// <summary>The centre of a run of cells: the mean of their centres. Count 0 gives the origin.</summary>
        public static ZonePoint RunCentre(IReadOnlyList<StripCell> cells, int from, int count)
        {
            if (count <= 0)
            {
                return default;
            }
            double x = 0, z = 0;
            for (int i = from; i < from + count; i++)
            {
                x += cells[i].Centre.X;
                z += cells[i].Centre.Z;
            }
            return new ZonePoint(x / count, z / count);
        }

        private static ZonePoint[] Quad(StripCell c) => new[] { c.A, c.B, c.C, c.D };

        private static ZonePoint Offset(ZonePoint p, double nx, double nz, double distance) =>
            new ZonePoint(p.X + nx * distance, p.Z + nz * distance);

        /// <summary>The point at a distance along the line, and the unit left normal of the segment it is on.</summary>
        private static ZonePoint PointAt(IReadOnlyList<ZonePoint> line, double[] cum, double s, out double nx, out double nz)
        {
            int last = line.Count - 2;
            int i = 0;
            while (i < last && cum[i + 1] < s)
            {
                i++;
            }
            while (i < last && cum[i + 1] - cum[i] <= Epsilon)
            {
                i++;
            }
            ZonePoint a = line[i], b = line[i + 1];
            double len = a.DistanceTo(b);
            if (len <= Epsilon)
            {
                nx = 0;
                nz = 1;
                return a;
            }
            double dx = (b.X - a.X) / len, dz = (b.Z - a.Z) / len;
            nx = -dz;
            nz = dx;
            double t = Math.Min(1, Math.Max(0, (s - cum[i]) / len));
            return new ZonePoint(a.X + (b.X - a.X) * t, a.Z + (b.Z - a.Z) * t);
        }

        private static bool PointInPolygon(ZonePoint p, IReadOnlyList<ZonePoint> poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                ZonePoint a = poly[i], b = poly[j];
                if ((a.Z > p.Z) != (b.Z > p.Z) && p.X < (b.X - a.X) * (p.Z - a.Z) / (b.Z - a.Z) + a.X)
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        private static double Cross(ZonePoint o, ZonePoint a, ZonePoint b) => (a.X - o.X) * (b.Z - o.Z) - (a.Z - o.Z) * (b.X - o.X);

        private static bool SegmentsCross(ZonePoint p1, ZonePoint p2, ZonePoint q1, ZonePoint q2)
        {
            double d1 = Cross(q1, q2, p1), d2 = Cross(q1, q2, p2), d3 = Cross(p1, p2, q1), d4 = Cross(p1, p2, q2);
            if (((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0)))
            {
                return true;
            }
            return (Math.Abs(d1) <= Epsilon && OnSegment(q1, q2, p1))
                || (Math.Abs(d2) <= Epsilon && OnSegment(q1, q2, p2))
                || (Math.Abs(d3) <= Epsilon && OnSegment(p1, p2, q1))
                || (Math.Abs(d4) <= Epsilon && OnSegment(p1, p2, q2));
        }

        private static bool OnSegment(ZonePoint a, ZonePoint b, ZonePoint p) =>
            p.X >= Math.Min(a.X, b.X) - Epsilon && p.X <= Math.Max(a.X, b.X) + Epsilon
            && p.Z >= Math.Min(a.Z, b.Z) - Epsilon && p.Z <= Math.Max(a.Z, b.Z) + Epsilon;

        /// <summary>Distance between two segments that do not cross: the least of the four end-to-segment distances.</summary>
        private static double SegmentDistance(ZonePoint a, ZonePoint b, ZonePoint c, ZonePoint d) =>
            Math.Min(Math.Min(PointSegment(a, c, d), PointSegment(b, c, d)), Math.Min(PointSegment(c, a, b), PointSegment(d, a, b)));

        private static double PointSegment(ZonePoint p, ZonePoint a, ZonePoint b)
        {
            double dx = b.X - a.X, dz = b.Z - a.Z;
            double len2 = dx * dx + dz * dz;
            double t = len2 <= Epsilon ? 0 : Math.Min(1, Math.Max(0, ((p.X - a.X) * dx + (p.Z - a.Z) * dz) / len2));
            return new ZonePoint(a.X + t * dx, a.Z + t * dz).DistanceTo(p);
        }
    }
}
