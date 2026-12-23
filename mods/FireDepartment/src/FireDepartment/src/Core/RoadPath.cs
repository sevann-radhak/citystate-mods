using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>A point in game metres: X right, Y up, Z forward.</summary>
    public readonly struct RoadPoint
    {
        public RoadPoint(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public double X { get; }
        public double Y { get; }
        public double Z { get; }

        /// <summary>Length of the vector, in 3D.</summary>
        public double Norm => Math.Sqrt(X * X + Y * Y + Z * Z);

        /// <summary>Distance to another point, in 3D.</summary>
        public double DistanceTo(RoadPoint other) => (this - other).Norm;

        public static RoadPoint operator +(RoadPoint a, RoadPoint b) => new RoadPoint(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

        public static RoadPoint operator -(RoadPoint a, RoadPoint b) => new RoadPoint(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        public static RoadPoint operator *(RoadPoint a, double factor) => new RoadPoint(a.X * factor, a.Y * factor, a.Z * factor);

        /// <summary>Point of a cubic Bezier curve at t (0 to 1).</summary>
        public static RoadPoint Cubic(RoadPoint p0, RoadPoint p1, RoadPoint p2, RoadPoint p3, double t)
        {
            double u = 1.0 - t;
            return p0 * (u * u * u) + p1 * (3.0 * u * u * t) + p2 * (3.0 * u * t * t) + p3 * (t * t * t);
        }
    }

    /// <summary>A road path: points in order, with the distance of each point from the start.</summary>
    public sealed class RoadPath
    {
        // A point closer than this to the last kept point is left out.
        internal const double MinStep = 0.2;

        // Join: reaches along the route (metres) and arm lengths (metres) that are tried.
        private const double MaxReach = 25.0;
        private static readonly double[] Arms = { 2.0, 3.0, 4.0, 5.0, 6.0, 8.0, 12.0 };

        // Follow: the next path starts no farther than this from the end (metres), and in the same direction (cosine of 20 degrees).
        private const double MaxGap = 0.5;
        private const double MinSameWay = 0.94;

        // Join: the curve is sampled every 0.5 m.
        private const double JoinStep = 0.5;

        private readonly RoadPoint[] points;
        private readonly double[] distances;

        /// <summary>Path through the points. Fewer than 2 points left after the cut: ArgumentException.</summary>
        public RoadPath(IReadOnlyList<RoadPoint> points)
        {
            if (points == null) throw new ArgumentNullException(nameof(points));

            var kept = new List<RoadPoint>(points.Count);
            foreach (RoadPoint p in points)
            {
                if (kept.Count == 0 || kept[kept.Count - 1].DistanceTo(p) >= MinStep) kept.Add(p);
            }
            if (kept.Count < 2) throw new ArgumentException("A path needs at least 2 points.", nameof(points));

            this.points = kept.ToArray();
            distances = new double[this.points.Length];
            for (int i = 1; i < this.points.Length; i++)
            {
                distances[i] = distances[i - 1] + this.points[i - 1].DistanceTo(this.points[i]);
            }
        }

        /// <summary>Number of points.</summary>
        public int Count => points.Length;

        /// <summary>Length in metres.</summary>
        public double Length => distances[distances.Length - 1];

        /// <summary>Point with this index.</summary>
        public RoadPoint PointOf(int index) => points[index];

        /// <summary>Metres from the start to the point with this index.</summary>
        public double DistanceOf(int index) => distances[index];

        /// <summary>Point at a distance. Before the start and after the end the path goes straight on.</summary>
        public RoadPoint At(double distance)
        {
            if (!(distance > 0)) return points[0] + Direction(0) * distance;

            int last = points.Length - 1;
            if (distance >= Length) return points[last] + Direction(last - 1) * (distance - Length);

            int i = Segment(distance);
            double t = (distance - distances[i]) / (distances[i + 1] - distances[i]);
            return points[i] + (points[i + 1] - points[i]) * t;
        }

        /// <summary>Radius in metres of the curve at a point, from the two neighbour segments (no height). Straight or at an end: infinity.</summary>
        public double Radius(int index)
        {
            if (index <= 0 || index >= points.Length - 1) return double.PositiveInfinity;

            RoadPoint a = points[index - 1];
            RoadPoint b = points[index];
            RoadPoint c = points[index + 1];
            double ax = a.X - b.X, az = a.Z - b.Z;
            double cx = c.X - b.X, cz = c.Z - b.Z;
            double lengthA = Math.Sqrt(ax * ax + az * az);
            double lengthC = Math.Sqrt(cx * cx + cz * cz);
            if (lengthA == 0.0 || lengthC == 0.0) return double.PositiveInfinity;

            // Sine of the angle at the point; the chord a-c is opposite to it: R = chord / (2 sin).
            double cross = Math.Abs(ax * cz - az * cx);
            if (cross <= 1e-9 * lengthA * lengthC) return double.PositiveInfinity;

            double chordX = a.X - c.X, chordZ = a.Z - c.Z;
            double chord = Math.Sqrt(chordX * chordX + chordZ * chordZ);
            return chord * lengthA * lengthC / (2.0 * cross);
        }

        /// <summary>
        /// Curve from a point with a direction to a route, after <paramref name="leadIn"/> straight metres. The curve is tried with several reaches
        /// along the route and several arm lengths; the one with the smallest largest turn per metre
        /// is taken. Then the rest of the route after the reach.
        /// <paramref name="reach"/> is the route distance where the curve ends; <paramref name="curveLength"/>
        /// is the length of the straight part and the curve.
        /// </summary>
        public static RoadPath Join(RoadPoint from, RoadPoint direction, double leadIn, RoadPath route, out double reach, out double curveLength)
        {
            if (route == null) throw new ArgumentNullException(nameof(route));
            if (!(direction.Norm > 0)) throw new ArgumentException("The direction must not be zero.", nameof(direction));

            RoadPoint forward = direction * (1.0 / direction.Norm);
            RoadPoint start = from;
            from += forward * leadIn;
            double smallestTurn = double.PositiveInfinity;
            List<RoadPoint> bestCurve = null;
            reach = 0.0;
            curveLength = 0.0;

            double farthest = Math.Min(MaxReach, route.Length / 2.0);
            for (double at = 0.0; at <= farthest; at += 1.0)
            {
                RoadPoint target = route.At(at);
                RoadPoint routeDirection = route.At(at + 0.5) - route.At(at - 0.5);
                RoadPoint unitRoute = routeDirection * (1.0 / routeDirection.Norm);

                foreach (double arm in Arms)
                {
                    List<RoadPoint> curve = SampleCurve(from, from + forward * arm, target - unitRoute * arm, target, out double length);
                    double turn = LargestTurn(forward, curve, unitRoute);
                    if (turn < smallestTurn)
                    {
                        smallestTurn = turn;
                        bestCurve = curve;
                        reach = at;
                        curveLength = length;
                    }
                }
            }

            var result = new List<RoadPoint>(bestCurve.Count + route.Count + 1);
            if (leadIn > 0.0) result.Add(start);
            result.AddRange(bestCurve);
            curveLength += leadIn;
            for (int i = 0; i < route.Count; i++)
            {
                if (route.DistanceOf(i) > reach) result.Add(route.PointOf(i));
            }
            return new RoadPath(result);
        }

        /// <summary>
        /// The rest of one path from a distance on, and then the next path, when the next path goes straight on from the end of the first.
        /// Null: it starts at another place or in another direction. <paramref name="restLength"/> is the length of the first part.
        /// </summary>
        public static RoadPath Follow(RoadPath path, double from, RoadPath next, out double restLength)
        {
            restLength = Math.Max(0.0, path.Length - from);
            RoadPoint a = path.Direction(path.Count - 2), b = next.Direction(0);
            bool sameWay = a.X * b.X + a.Y * b.Y + a.Z * b.Z > MinSameWay;
            if (!sameWay || path.points[path.Count - 1].DistanceTo(next.points[0]) > MaxGap) return null;

            var result = new List<RoadPoint> { path.At(from) };
            for (int i = 0; i < path.Count; i++)
            {
                if (path.DistanceOf(i) > from) result.Add(path.points[i]);
            }
            result.AddRange(next.points);
            return new RoadPath(result);
        }

        /// <summary>The path from a distance on: its first point is At(from).</summary>
        internal static RoadPath Cut(RoadPath path, double from)
        {
            var result = new List<RoadPoint> { path.At(from) };
            for (int i = 0; i < path.Count; i++)
            {
                if (path.DistanceOf(i) > from) result.Add(path.points[i]);
            }
            return new RoadPath(result);
        }

        // Points of a cubic curve at equal steps of about JoinStep metres. The length is the curve's length.
        private static List<RoadPoint> SampleCurve(RoadPoint p0, RoadPoint p1, RoadPoint p2, RoadPoint p3, out double length)
        {
            const int denseSteps = 200;
            var dense = new RoadPoint[denseSteps + 1];
            var arc = new double[denseSteps + 1];
            for (int k = 0; k <= denseSteps; k++)
            {
                dense[k] = RoadPoint.Cubic(p0, p1, p2, p3, (double)k / denseSteps);
                if (k > 0) arc[k] = arc[k - 1] + dense[k - 1].DistanceTo(dense[k]);
            }

            length = arc[denseSteps];
            int steps = Math.Max(1, (int)Math.Ceiling(length / JoinStep));
            var points = new List<RoadPoint>(steps + 1);
            int j = 0;
            for (int k = 0; k <= steps; k++)
            {
                double s = length * k / steps;
                while (j < denseSteps - 1 && arc[j + 1] < s) j++;
                double span = arc[j + 1] - arc[j];
                double t = span > 0.0 ? (s - arc[j]) / span : 0.0;
                points.Add(dense[j] + (dense[j + 1] - dense[j]) * t);
            }
            return points;
        }

        // Largest turn in degrees between two steps of the curve. The direction before the curve and the direction after it count too:
        // a sharp turn inside the first or the last step is then not missed.
        private static double LargestTurn(RoadPoint before, List<RoadPoint> curve, RoadPoint after)
        {
            double largest = 0.0;
            RoadPoint last = before;
            for (int i = 1; i <= curve.Count; i++)
            {
                RoadPoint next = i < curve.Count ? curve[i] - curve[i - 1] : after;
                if (!(next.Norm > 0.0)) continue;
                double cos = (last.X * next.X + last.Y * next.Y + last.Z * next.Z) / (last.Norm * next.Norm);
                largest = Math.Max(largest, Math.Acos(Math.Clamp(cos, -1.0, 1.0)) * 180.0 / Math.PI);
                last = next;
            }
            return largest;
        }

        // Index of the segment that holds a distance: the last point at or before it.
        private int Segment(double distance)
        {
            int low = 0;
            int high = points.Length - 2;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (distances[middle] <= distance) low = middle;
                else high = middle - 1;
            }
            return low;
        }

        // Unit vector of a segment.
        private RoadPoint Direction(int segment)
        {
            RoadPoint d = points[segment + 1] - points[segment];
            return d * (1.0 / d.Norm);
        }
    }
}
