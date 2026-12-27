using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>Time of each point of a road path: soft start and stop, slower in curves.</summary>
    public sealed class DriveTimes
    {
        /// <summary>110 km/h in metres per second.</summary>
        public const double MaxSpeed = 110.0 / 3.6;

        // Curve: speed factor from the radius, at least this.
        private const double MinCurveFactor = 0.35;
        private const double CurveRadius = 40.0;

        // A point is at most (1 + metres / this) times its neighbour.
        private const double NeighbourMetres = 20.0;

        // Near an end: the factor grows with the metres to the end, full after EndMetres.
        private const double EndMetres = 30.0;
        private const double EndOffset = 1.5;

        private readonly RoadPath cutPath;
        private readonly double startOffset;
        private readonly double[] distances;
        private readonly double[] times;

        private DriveTimes(RoadPath path, double offset, double[] time)
        {
            cutPath = path;
            startOffset = offset;
            times = time;
            distances = new double[path.Count];
            for (int i = 0; i < path.Count; i++) distances[i] = path.DistanceOf(i);
        }

        /// <summary>Distance where the drive starts. The part before it is left out (more than 110 km/h).</summary>
        public double StartDistance => startOffset;

        /// <summary>Seconds from the start to the end.</summary>
        public double Total => times[times.Length - 1];

        /// <summary>
        /// Drive that ends exactly at this many seconds. Average speed above 110 km/h: starts later.
        /// <paramref name="junctions"/> (optional): first and last metre of each junction, in metres of <paramref name="path"/> as passed in.
        /// A caller that cuts the path must shift these metres by the cut. Inside a junction the speed
        /// weight is half of the value without it; the total time is still exactly <paramref name="seconds"/>. Without the list the
        /// result is the same as before. A junction that ends before the start of the drive is ignored.
        /// Road points are added 10 m before and after each junction and once between two junctions, so a path with few points still slows down.
        /// The top speed is kept at or below the larger of 110 km/h and the top speed without junctions: when the half factor would
        /// break that, the smallest factor in [0.5, 1] that holds it is used (bisection). If even factor 1 breaks it, the drive has no junctions.
        /// </summary>
        public static DriveTimes Exact(RoadPath path, double seconds, IReadOnlyList<(double From, double To)> junctions = null)
        {
            if (path == null) throw new ArgumentNullException(nameof(path));
            if (!(seconds > 0)) throw new ArgumentOutOfRangeException(nameof(seconds), "The time must be above 0.");
            if (junctions != null)
            {
                foreach (var junction in junctions)
                {
                    if (!(junction.From <= junction.To)) throw new ArgumentException("Each junction ends after it starts.", nameof(junctions));
                }
            }

            double offset = Math.Max(0.0, path.Length - MaxSpeed * seconds);
            var ahead = new List<(double From, double To)>();
            if (junctions != null)
            {
                foreach (var junction in junctions)
                {
                    if (junction.To >= offset) ahead.Add(junction);
                }
            }

            DriveTimes plain = Build(path, seconds, offset, null, 1.0);
            if (ahead.Count == 0) return plain;

            double limit = Math.Max(MaxSpeed, plain.TopSpeed());
            DriveTimes half = Build(path, seconds, offset, ahead, JunctionFactor);
            if (half.TopSpeed() <= limit) return half;

            DriveTimes whole = Build(path, seconds, offset, ahead, 1.0);
            if (whole.TopSpeed() > limit) return plain;

            double low = JunctionFactor, high = 1.0;
            for (int step = 0; step < FactorSteps; step++)
            {
                double middle = (low + high) / 2.0;
                if (Build(path, seconds, offset, ahead, middle).TopSpeed() <= limit) high = middle;
                else low = middle;
            }
            return Build(path, seconds, offset, ahead, high);
        }

        // Drive with the junction weight factor, from the start offset on. Every junction here ends at or after the offset.
        private static DriveTimes Build(RoadPath path, double seconds, double offset, IReadOnlyList<(double From, double To)> junctions, double factor)
        {
            bool withJunctions = junctions != null && junctions.Count > 0;
            RoadPath whole = withJunctions ? WithJunctionEnds(path, junctions) : path;
            RoadPath part = offset > 0.0 ? RoadPath.Cut(whole, offset) : whole;

            var ones = new double[part.Count];
            for (int i = 0; i < ones.Length; i++) ones[i] = withJunctions && InJunction(part.DistanceOf(i) + offset, junctions) ? factor : 1.0;
            double[] time = Times(part, Weights(part, ones));

            double scale = seconds / time[time.Length - 1];
            for (int i = 0; i < time.Length; i++) time[i] *= scale;
            return new DriveTimes(part, offset, time);
        }

        // Highest speed of the drive, in metres per second: the fastest segment.
        private double TopSpeed()
        {
            double top = 0.0;
            for (int i = 0; i < times.Length - 1; i++)
            {
                double seconds = times[i + 1] - times[i];
                if (seconds > 0.0) top = Math.Max(top, (distances[i + 1] - distances[i]) / seconds);
            }
            return top;
        }

        /// <summary>Drive with a speed in m/s at each point. No fixed end. Every speed must be above 0.</summary>
        public static DriveTimes Free(RoadPath path, IReadOnlyList<double> speeds)
        {
            if (path == null) throw new ArgumentNullException(nameof(path));
            if (speeds == null) throw new ArgumentNullException(nameof(speeds));
            if (speeds.Count != path.Count) throw new ArgumentException("One speed for each point.", nameof(speeds));

            var speed = new double[path.Count];
            for (int i = 0; i < speed.Length; i++)
            {
                if (!(speeds[i] > 0)) throw new ArgumentException("Every speed must be above 0.", nameof(speeds));
                speed[i] = speeds[i];
            }
            return new DriveTimes(path, 0.0, Times(path, Weights(path, speed)));
        }

        /// <summary>Distance on the path at this time. Before 0: StartDistance. After Total: the end.</summary>
        public double PlaceAt(double seconds)
        {
            if (!(seconds > 0)) return startOffset;
            if (seconds >= Total) return startOffset + cutPath.Length;

            int i = Segment(times, seconds);
            double t = (seconds - times[i]) / (times[i + 1] - times[i]);
            return startOffset + distances[i] + (distances[i + 1] - distances[i]) * t;
        }

        /// <summary>Time in seconds at a distance on the path.</summary>
        public double TimeAt(double distance)
        {
            double local = distance - startOffset;
            if (!(local > 0)) return 0.0;
            if (local >= cutPath.Length) return Total;

            int i = Segment(distances, local);
            double t = (local - distances[i]) / (distances[i + 1] - distances[i]);
            return times[i] + (times[i + 1] - times[i]) * t;
        }

        /// <summary>Speed in metres per second at a distance on the path.</summary>
        public double SpeedAt(double distance)
        {
            int i = Segment(distances, Math.Clamp(distance - startOffset, 0.0, cutPath.Length));
            return (distances[i + 1] - distances[i]) / (times[i + 1] - times[i]);
        }

        // Speed weight inside a junction, as a share of the weight without it: the start of the search.
        private const double JunctionFactor = 0.5;

        // Steps of the bisection for the factor between 0.5 and 1 (the width halves each step).
        private const int FactorSteps = 40;

        // Road points this far before and after each junction, and one in the middle between two junctions.
        private const double NearJunctionMetres = 10.0;

        // Metres within which a distance counts as the end of a junction.
        private const double Tolerance = 1e-9;

        // True when a distance on the whole path is inside one of the junctions (ends included).
        private static bool InJunction(double distance, IReadOnlyList<(double From, double To)> junctions)
        {
            foreach (var junction in junctions)
            {
                if (distance >= junction.From - Tolerance && distance <= junction.To + Tolerance) return true;
            }
            return false;
        }

        // Same path with a point at the first and last metre of each junction, 10 m before and after each, and one between two junctions,
        // so that a junction on a long straight counts and a path with few points still slows down.
        private static RoadPath WithJunctionEnds(RoadPath path, IReadOnlyList<(double From, double To)> junctions)
        {
            var ends = new List<double>();
            var sorted = new List<(double From, double To)>(junctions);
            sorted.Sort((a, b) => a.From.CompareTo(b.From));
            foreach (var junction in sorted)
            {
                AddEnd(ends, path, junction.From);
                AddEnd(ends, path, junction.To);
                AddEnd(ends, path, junction.From - NearJunctionMetres);
                AddEnd(ends, path, junction.To + NearJunctionMetres);
            }
            for (int k = 1; k < sorted.Count; k++)
            {
                double before = sorted[k - 1].To, after = sorted[k].From;
                if (after > before) AddEnd(ends, path, (before + after) / 2.0);
            }
            ends.Sort();

            var points = new List<RoadPoint>(path.Count + ends.Count);
            int next = 0;
            for (int i = 0; i < path.Count; i++)
            {
                while (next < ends.Count && ends[next] < path.DistanceOf(i) - Tolerance)
                {
                    points.Add(path.At(ends[next]));
                    next++;
                }
                points.Add(path.PointOf(i));
            }
            while (next < ends.Count)
            {
                points.Add(path.At(ends[next]));
                next++;
            }
            return new RoadPath(points);
        }

        // Adds a junction end inside the path. Not at the start or the end, and not closer than a road point's minimum step to a point
        // or to another end: RoadPath would drop the closer one and change the length.
        private static void AddEnd(List<double> ends, RoadPath path, double metres)
        {
            if (!(metres > Tolerance && metres < path.Length - Tolerance)) return;
            for (int i = 0; i < path.Count; i++)
            {
                if (Math.Abs(path.DistanceOf(i) - metres) < RoadPath.MinStep) return;
            }
            foreach (double end in ends)
            {
                if (Math.Abs(end - metres) < RoadPath.MinStep) return;
            }
            ends.Add(metres);
        }

        // Seconds from the start of the path to each point.
        private static double[] Times(RoadPath path, double[] weight)
        {
            var time = new double[path.Count];
            for (int i = 1; i < path.Count; i++)
            {
                double metres = path.DistanceOf(i) - path.DistanceOf(i - 1);
                time[i] = time[i - 1] + metres / ((weight[i - 1] + weight[i]) / 2.0);
            }
            return time;
        }

        // Weight of each point: speed x curve factor, limited by the neighbours and by the ends.
        private static double[] Weights(RoadPath path, double[] speed)
        {
            int n = path.Count;
            var weight = new double[n];
            for (int i = 0; i < n; i++)
            {
                double curve = Math.Clamp(Math.Sqrt(path.Radius(i) / CurveRadius), MinCurveFactor, 1.0);
                weight[i] = speed[i] * curve;
            }

            for (int i = 1; i < n; i++)
            {
                double metres = path.DistanceOf(i) - path.DistanceOf(i - 1);
                weight[i] = Math.Min(weight[i], weight[i - 1] * (1.0 + metres / NeighbourMetres));
            }
            for (int i = n - 2; i >= 0; i--)
            {
                double metres = path.DistanceOf(i + 1) - path.DistanceOf(i);
                weight[i] = Math.Min(weight[i], weight[i + 1] * (1.0 + metres / NeighbourMetres));
            }

            for (int i = 0; i < n; i++)
            {
                double near = Math.Min(path.DistanceOf(i), path.Length - path.DistanceOf(i));
                weight[i] *= Math.Min(1.0, Math.Sqrt((near + EndOffset) / EndMetres));
            }
            return weight;
        }

        // Largest index i (0 to length - 2) with sorted[i] <= value.
        private static int Segment(double[] sorted, double value)
        {
            int low = 0;
            int high = sorted.Length - 2;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (sorted[middle] <= value) low = middle;
                else high = middle - 1;
            }
            return low;
        }
    }
}
