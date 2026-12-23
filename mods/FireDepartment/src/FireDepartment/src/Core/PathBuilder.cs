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
        public static RoadPath Build(IReadOnlyList<Curve> curves, out double[] speeds)
        {
            if (curves == null) throw new ArgumentNullException(nameof(curves));

            var raw = new List<RoadPoint>();
            var rawSpeed = new List<double>();
            var changes = new List<(int From, int To, RoadPoint Shift)>();
            foreach (Curve c in curves)
            {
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
                    rawSpeed.Add(c.Speed);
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
            var resultSpeed = new List<double>(raw.Count);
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
                resultSpeed.Add(rawSpeed[i]);
            }
            speeds = resultSpeed.ToArray();
            return new RoadPath(result);
        }

        // Smooth step from 0 to 1.
        private static double Smooth(double u) => u * u * (3.0 - 2.0 * u);
    }
}
