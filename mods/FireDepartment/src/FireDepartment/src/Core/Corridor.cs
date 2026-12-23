using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>
    /// The way of a fire truck between two rows of cars: it drives on the border of two lanes, and the cars beside it move away from it.
    /// All places are metres to the right of the middle of the road, seen in the driving direction of the truck.
    /// </summary>
    public static class Corridor
    {
        /// <summary>Width of a fire truck in metres.</summary>
        public const double TruckWidth = 2.5;

        // Two lanes farther apart than this have something between them: grass, a tram, trees.
        private const double NeighbourLanes = 4.2;

        // A road with one lane: the truck keeps this far to the left, the cars go to the right.
        private const double SingleLaneShift = 0.6;

        // Space between the truck and a car, and the most that a car leaves its lane.
        private const double SideSpace = 0.3;
        private const double MostAside = 1.4;

        /// <summary>The most that a car of the outer lane leaves it, onto the edge of the road, when a truck drives in the middle of this lane.</summary>
        public const double MostOnEdge = 2.6;

        // A path with a side shift: straight in its lane at both ends, and one soft change over this many metres.
        private const double StartMetres = 2.0;
        private const double EndMetres = 14.0;
        private const double HalfWindow = 6.0;

        /// <summary>Middle of the corridor for a truck whose lane is at <paramref name="lane"/>. <paramref name="lanes"/>: all lanes for vehicles.</summary>
        public static double Middle(double lane, IReadOnlyList<double> lanes)
        {
            double left = double.NegativeInfinity, right = double.PositiveInfinity;
            foreach (double other in lanes)
            {
                if (other < lane - 0.1) left = Math.Max(left, other);
                else if (other > lane + 0.1) right = Math.Min(right, other);
            }
            if (lane - left <= NeighbourLanes) return (lane + left) / 2.0;
            if (right - lane <= NeighbourLanes) return (lane + right) / 2.0;
            return lane - SingleLaneShift;
        }

        /// <summary>
        /// Metres that a car in a lane has to go to the right (negative: to the left) to leave the corridor free. 0: it is not in the way.
        /// </summary>
        public static double Aside(double lane, double middle, double carWidth, double most = MostAside)
        {
            double space = (TruckWidth + carWidth) / 2.0 + SideSpace;
            double to = lane >= middle ? Math.Max(lane, middle + space) : Math.Min(lane, middle - space);
            return Math.Clamp(to - lane, -most, most);
        }

        /// <summary>
        /// Place of a car that leaves the corridor free, from its place now: it stays on its side of the truck. A car that changes lanes can be
        /// on the other side than its lane.
        /// </summary>
        public static double Clear(double car, double lane, double middle, double carWidth, double most = MostAside)
        {
            bool right = Math.Abs(car - middle) > 0.3 ? car > middle : lane >= middle;
            if (right == lane >= middle) return lane + Aside(lane, middle, carWidth, most);
            double space = (TruckWidth + carWidth) / 2.0 + SideSpace;
            return right ? middle + space : middle - space;
        }

        /// <summary>
        /// Side of a path at each of its distances: the values of the pieces, 0 near both ends, without jumps.
        /// <paramref name="targets"/> has one value for each distance; NaN: between the values before and after it (a junction).
        /// <paramref name="row"/>: metres of the row of trucks that stands at the end, straight in its lane.
        /// </summary>
        public static double[] Profile(IReadOnlyList<double> distances, IReadOnlyList<double> targets, double row = 0.0)
        {
            int n = distances.Count;
            var plan = new double[n];
            double length = distances[n - 1];
            int last = -1; // last point with a value
            for (int i = 0; i < n; i++)
            {
                if (double.IsNaN(targets[i])) continue;
                plan[i] = targets[i];
                double before = last >= 0 ? plan[last] : targets[i];
                double from = last >= 0 ? distances[last] : 0.0;
                for (int k = last + 1; k < i; k++)
                {
                    double span = distances[i] - from;
                    plan[k] = before + (targets[i] - before) * (span > 0.0 ? (distances[k] - from) / span : 1.0);
                }
                last = i;
            }
            for (int k = last + 1; k < n; k++) plan[k] = last >= 0 ? plan[last] : 0.0;
            for (int i = 0; i < n; i++)
            {
                if (distances[i] < StartMetres || distances[i] > length - EndMetres - row) plan[i] = 0.0;
            }
            return Average(distances, Average(distances, plan));
        }

        // Mean over a window of metres. Before the start and after the end the value is 0.
        private static double[] Average(IReadOnlyList<double> distances, double[] values)
        {
            int n = values.Length;
            var sum = new double[n]; // integral from the start
            for (int i = 1; i < n; i++)
            {
                sum[i] = sum[i - 1] + (values[i] + values[i - 1]) / 2.0 * (distances[i] - distances[i - 1]);
            }

            var result = new double[n];
            int low = 0, high = 0;
            for (int i = 0; i < n; i++)
            {
                result[i] = (Integral(distances, values, sum, distances[i] + HalfWindow, ref high)
                             - Integral(distances, values, sum, distances[i] - HalfWindow, ref low)) / (2.0 * HalfWindow);
            }
            return result;
        }

        private static double Integral(IReadOnlyList<double> distances, double[] values, double[] sum, double to, ref int at)
        {
            int n = values.Length;
            if (to <= distances[0]) return 0.0;
            if (to >= distances[n - 1]) return sum[n - 1];
            while (distances[at + 1] < to) at++;
            double span = distances[at + 1] - distances[at];
            double t = (to - distances[at]) / span;
            double value = values[at] + (values[at + 1] - values[at]) * t;
            return sum[at] + (values[at] + value) / 2.0 * (to - distances[at]);
        }
    }
}
