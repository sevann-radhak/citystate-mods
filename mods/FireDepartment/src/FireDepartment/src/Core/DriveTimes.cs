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

        /// <summary>Drive that ends exactly at this many seconds. Average speed above 110 km/h: starts later.</summary>
        public static DriveTimes Exact(RoadPath path, double seconds)
        {
            if (path == null) throw new ArgumentNullException(nameof(path));
            if (!(seconds > 0)) throw new ArgumentOutOfRangeException(nameof(seconds), "The time must be above 0.");

            double offset = Math.Max(0.0, path.Length - MaxSpeed * seconds);
            RoadPath part = offset > 0.0 ? RoadPath.Cut(path, offset) : path;

            var ones = new double[part.Count];
            for (int i = 0; i < ones.Length; i++) ones[i] = 1.0;
            double[] time = Times(part, Weights(part, ones));

            double scale = seconds / time[time.Length - 1];
            for (int i = 0; i < time.Length; i++) time[i] *= scale;
            return new DriveTimes(part, offset, time);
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
