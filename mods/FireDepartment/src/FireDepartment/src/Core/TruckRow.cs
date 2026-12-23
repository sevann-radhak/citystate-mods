using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>The places of the trucks of one crew at a fire: a row on the road, with no truck in a junction.</summary>
    public static class TruckRow
    {
        /// <summary>Metres between two trucks of a row.</summary>
        public const double Space = 2.0;

        // A truck before a junction leaves the crossing for walkers free.
        private const double BeforeJunction = 4.0;

        /// <summary>
        /// Metres on the way to the fire where the middle of each truck stops. The first one: <paramref name="rowStart"/> metres before the end.
        /// A truck that would stand in a junction stands before it. Without road for that, it keeps its place in the row.
        /// </summary>
        /// <param name="length">Length of the way.</param>
        /// <param name="rowStart">Metres at the end that an earlier crew uses.</param>
        /// <param name="trucks">Length of each truck.</param>
        /// <param name="junctions">First and last metre of each junction on the way, in order.</param>
        public static double[] Stops(double length, double rowStart, IReadOnlyList<double> trucks, IReadOnlyList<(double From, double To)> junctions)
        {
            var stops = new double[trucks.Count];
            double front = double.NaN;
            for (int k = 0; k < stops.Length; k++)
            {
                double half = trucks[k] / 2.0;
                double plain = double.IsNaN(front) ? length - rowStart : front - Space - half;
                double stop = plain;
                for (int j = junctions.Count - 1; j >= 0; j--)
                {
                    if (stop + half > junctions[j].From && stop - half < junctions[j].To) stop = junctions[j].From - BeforeJunction - half;
                }
                stops[k] = stop - half >= 0.0 ? stop : plain;
                front = stops[k] - half;
            }
            return stops;
        }
    }
}
