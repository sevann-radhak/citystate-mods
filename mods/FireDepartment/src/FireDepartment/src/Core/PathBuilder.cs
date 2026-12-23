using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>A piece of a lane: a cubic curve with its length, the part of it that is used (0 to 1) and the speed on it.</summary>
    public readonly struct Curve
    {
        public Curve(RoadPoint p0, RoadPoint p1, RoadPoint p2, RoadPoint p3, double length, double start, double end, double speed)
        {
            P0 = p0;
            P1 = p1;
            P2 = p2;
            P3 = p3;
            Length = length;
            Start = start;
            End = end;
            Speed = speed;
        }

        public RoadPoint P0 { get; }
        public RoadPoint P1 { get; }
        public RoadPoint P2 { get; }
        public RoadPoint P3 { get; }

        /// <summary>Length of the whole curve in metres.</summary>
        public double Length { get; }

        /// <summary>Share of the curve where the used part starts (0 to 1).</summary>
        public double Start { get; }

        /// <summary>Share of the curve where the used part ends (0 to 1).</summary>
        public double End { get; }

        /// <summary>Speed on the curve in metres per second.</summary>
        public double Speed { get; }
    }

    /// <summary>Joins lane curves into one path. A lane change is smoothed over the metres before it.</summary>
    public static class PathBuilder
    {
        // One sample about every 2 m.
        private const double SampleMetres = 2.0;

        // A gap of more than this between two curves is a lane change.
        private const double LaneChangeGap = 0.5;

        // The points before a lane change move over this many metres (or to the start).
        private const double RampMetres = 30.0;

        /// <summary>
        /// Path through the curves, in order. <paramref name="speeds"/> has one speed for each point of the path: the speed of the
        /// curve that the point is on. A point that the path leaves out (closer than 0.2 m to the last kept point) is left out of the speeds too.
        /// </summary>
        public static RoadPath Build(IReadOnlyList<Curve> curves, out double[] speeds) => Build(curves, null, out speeds, out _, out _);

        /// <summary>
        /// Path through the curves, moved to the side. <paramref name="sides"/> has one value for each curve: metres to the right, NaN between
        /// the curves before and after it. Null: not moved. <paramref name="starts"/> is the distance on the path where each curve starts,
        /// <paramref name="shifts"/> the metres that each point of the path went to the right. <paramref name="row"/>: see <see cref="Corridor.Profile"/>.
        /// <paramref name="from"/>: the path starts at this place, beside its first lane, and goes to its own way over some metres.
        /// </summary>
        public static RoadPath Build(IReadOnlyList<Curve> curves, IReadOnlyList<double> sides, out double[] speeds, out double[] starts,
            out double[] shifts, double row = 0.0, RoadPoint? from = null)
        {
            if (curves == null) throw new ArgumentNullException(nameof(curves));

            var raw = new List<RoadPoint>();
            var rawCurve = new List<int>();
            var changes = new List<(int From, int To, RoadPoint Shift)>();
            for (int n = 0; n < curves.Count; n++)
            {
                Curve c = curves[n];
                int steps = Math.Max(1, (int)Math.Ceiling(c.Length * (c.End - c.Start) / SampleMetres));
                for (int k = 0; k <= steps; k++)
                {
                    double t = c.Start + (c.End - c.Start) * k / steps;
                    RoadPoint p = RoadPoint.Cubic(c.P0, c.P1, c.P2, c.P3, t);
                    if (k == 0 && raw.Count > 0)
                    {
                        RoadPoint last = raw[raw.Count - 1];
                        if (last.DistanceTo(p) <= LaneChangeGap) continue;
                        changes.Add((raw.Count - 1, raw.Count, p - last));
                    }
                    raw.Add(p);
                    rawCurve.Add(n);
                }
            }

            // Distance of each raw point from the start.
            var distance = new double[raw.Count];
            for (int i = 1; i < raw.Count; i++)
            {
                distance[i] = distance[i - 1] + raw[i - 1].DistanceTo(raw[i]);
            }

            // The same rule as RoadPath: a point closer than the minimum step to the last kept point is left out.
            var result = new List<RoadPoint>(raw.Count);
            var resultCurve = new List<int>(raw.Count);
            for (int i = 0; i < raw.Count; i++)
            {
                RoadPoint p = raw[i];
                foreach (var change in changes)
                {
                    if (change.To <= i) continue;
                    double atChange = distance[change.From];
                    double rampLength = Math.Min(RampMetres, atChange);
                    double u = rampLength > 0.0 ? Math.Min(1.0, Math.Max(0.0, 1.0 - (atChange - distance[i]) / rampLength)) : 1.0;
                    p = p + change.Shift * Smooth(u);
                }
                if (result.Count > 0 && result[result.Count - 1].DistanceTo(p) < RoadPath.MinStep) continue;
                result.Add(p);
                resultCurve.Add(rawCurve[i]);
            }
            shifts = sides != null ? MoveAside(ref result, ref resultCurve, sides, row) : new double[result.Count];

            if (from.HasValue) StartFrom(result, from.Value);

            speeds = new double[result.Count];
            for (int i = 0; i < speeds.Length; i++) speeds[i] = curves[resultCurve[i]].Speed;

            // A curve starts at the last point of the curve before it.
            var path = new RoadPath(result);
            starts = new double[curves.Count];
            int point = 0;
            for (int n = 0; n < starts.Length; n++)
            {
                while (point + 1 < path.Count && resultCurve[point + 1] < n) point++;
                starts[n] = n == 0 ? 0.0 : path.DistanceOf(point);
            }
            return path;
        }

        // Moves the start of the path to a place. The other points follow less and less, over the metres of a lane change.
        private static void StartFrom(List<RoadPoint> points, RoadPoint from)
        {
            RoadPoint shift = from - points[0];
            RoadPoint before = points[0];
            double distance = 0.0;
            for (int i = 0; i < points.Count && distance < RampMetres; i++)
            {
                distance += before.DistanceTo(points[i]);
                before = points[i];
                points[i] = points[i] + shift * (1.0 - Smooth(Math.Min(1.0, distance / RampMetres)));
            }
        }

        // Each point goes to its side of the path. A point that comes too near to the one before it is left out.
        private static double[] MoveAside(ref List<RoadPoint> points, ref List<int> curveOf, IReadOnlyList<double> sides, double row)
        {
            var path = new RoadPath(points);
            int count = path.Count;
            var distances = new double[count];
            var targets = new double[count];
            for (int i = 0; i < count; i++)
            {
                distances[i] = path.DistanceOf(i);
                targets[i] = sides[curveOf[i]];
            }

            double[] side = Corridor.Profile(distances, targets, row);
            var moved = new List<RoadPoint>(count);
            var movedCurve = new List<int>(count);
            var shifts = new List<double>(count);
            for (int i = 0; i < count; i++)
            {
                RoadPoint way = path.PointOf(Math.Min(i + 1, count - 1)) - path.PointOf(Math.Max(i - 1, 0));
                double length = Math.Sqrt(way.X * way.X + way.Z * way.Z);
                RoadPoint p = path.PointOf(i);
                if (length > 0.0) p = p + new RoadPoint(way.Z / length, 0.0, -way.X / length) * side[i];
                if (moved.Count > 0 && moved[moved.Count - 1].DistanceTo(p) < RoadPath.MinStep) continue;
                moved.Add(p);
                movedCurve.Add(curveOf[i]);
                shifts.Add(side[i]);
            }
            points = moved;
            curveOf = movedCurve;
            return shifts.ToArray();
        }

        // Smooth step from 0 to 1.
        private static double Smooth(double u) => u * u * (3.0 - 2.0 * u);
    }
}
