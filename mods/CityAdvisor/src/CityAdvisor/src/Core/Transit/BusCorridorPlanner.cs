using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>A line for the corridor plan: its number and the time of its route.</summary>
    public sealed record CorridorLine(int Number, LineTimeLoss Loss);

    /// <summary>
    /// One street of the plan: its road index, the metres it costs (its length, or its metres on the route when the length is not
    /// given), the numbers of the lines that use it, and the game seconds it saves, summed over those lines.
    /// </summary>
    public sealed record CorridorRoad(int Road, double Meters, IReadOnlyList<int> Lines, double Gain);

    /// <summary>A line before and after the plan: its predicted game speed (free / real, 0 to 1).</summary>
    public sealed record CorridorLineSpeed(int Number, double Before, double After);

    /// <summary>The plan: the streets to make bus lanes, their metres, and the speed of each line before and after.</summary>
    public sealed record BusCorridorPlan(IReadOnlyList<CorridorRoad> Roads, double Meters, IReadOnlyList<CorridorLineSpeed> Lines)
    {
        /// <summary>No line, or no street that a bus lane would help.</summary>
        public static BusCorridorPlan Empty { get; } = new(Array.Empty<CorridorRoad>(), 0.0, Array.Empty<CorridorLineSpeed>());

        /// <summary>Streets used by at least two lines.</summary>
        public int SharedRoads => Roads.Count(r => r.Lines.Count >= 2);
    }

    /// <summary>
    /// 1.5.0 P4: the bus lane corridor. Pure: the lines' routes go in as <see cref="LineTimeLoss"/> (every street of each route, see
    /// <see cref="RouteRoad"/>). A bus lane street takes BusLaneTime in both real and free time: the bus never waits in traffic, and
    /// drives at the limit less 4. The gain of a street is the seconds it saves, summed over every line that uses it. The streets are
    /// added best gain per metre first, until every line reaches <see cref="TransitAdvisor.LineSpeedWarning"/>, or
    /// <see cref="MaxRoads"/> streets are chosen, or the next street saves less than <see cref="MinGainShare"/> of the slowest line's lost time.
    /// </summary>
    public static class BusCorridorPlanner
    {
        /// <summary>Most streets in one plan.</summary>
        public const int MaxRoads = 12;

        /// <summary>The next street must save at least this share of the slowest line's lost time.</summary>
        public const double MinGainShare = 0.02;

        /// <summary>
        /// The plan. <paramref name="roadLengths"/> (road index → metres of the whole road) gives the cost of a street; without it, the
        /// metres of the street on the route are the cost. Lines with no route are left out. Never throws.
        /// </summary>
        public static BusCorridorPlan Plan(IReadOnlyList<CorridorLine> lines, IReadOnlyDictionary<int, double> roadLengths = null)
        {
            List<CorridorLine> routed = (lines ?? Array.Empty<CorridorLine>())
                .Where(l => l?.Loss != null && l.Loss.RealTime > 0.0)
                .ToList();
            if (routed.Count == 0)
            {
                return BusCorridorPlan.Empty;
            }

            // The candidates: the streets that lose time and are not a bus lane yet. Each keeps the lines that use it.
            Dictionary<int, List<(int Line, RouteRoad Road)>> uses = new();
            for (int i = 0; i < routed.Count; i++)
            {
                foreach (RouteRoad road in routed[i].Loss.Roads)
                {
                    if (road.Lost > 0.0 && road.BusLaneMeters <= 0.0)
                    {
                        if (!uses.TryGetValue(road.Road, out List<(int Line, RouteRoad Road)> list))
                        {
                            list = new List<(int Line, RouteRoad Road)>();
                            uses[road.Road] = list;
                        }
                        list.Add((i, road));
                    }
                }
            }

            List<Candidate> candidates = uses
                .Select(p => Candidate.Of(p.Key, p.Value, roadLengths))
                .OrderByDescending(c => c.Gain / c.Meters)
                .ThenBy(c => c.Road)
                .ToList();

            double[] real = routed.Select(l => l.Loss.RealTime).ToArray();
            double[] free = routed.Select(l => l.Loss.FreeTime).ToArray();
            double[] before = routed.Select(l => l.Loss.FreeTime / l.Loss.RealTime).ToArray();
            List<CorridorRoad> chosen = new();

            foreach (Candidate c in candidates)
            {
                if (AllAtTarget(real, free) || chosen.Count >= MaxRoads)
                {
                    break;
                }

                int slowest = 0;
                for (int i = 1; i < routed.Count; i++)
                {
                    if (free[i] / real[i] < free[slowest] / real[slowest])
                    {
                        slowest = i;
                    }
                }
                double slowestLost = real[slowest] - free[slowest];
                if (c.Gain < MinGainShare * slowestLost)
                {
                    break;
                }

                foreach ((int line, RouteRoad road) in uses[c.Road])
                {
                    real[line] += road.BusLaneTime - road.RealTime;
                    free[line] += road.BusLaneTime - road.FreeTime;
                }
                chosen.Add(new CorridorRoad(c.Road, c.Meters, uses[c.Road].Select(u => routed[u.Line].Number).Distinct().OrderBy(n => n).ToList(), c.Gain));
            }

            List<CorridorLineSpeed> speeds = routed
                .Select((l, i) => new CorridorLineSpeed(l.Number, before[i], free[i] / real[i]))
                .ToList();
            return new BusCorridorPlan(chosen, chosen.Sum(r => r.Meters), speeds);
        }

        /// <summary>True when every line predicts at least the warning speed.</summary>
        private static bool AllAtTarget(double[] real, double[] free)
        {
            for (int i = 0; i < real.Length; i++)
            {
                if (free[i] / real[i] < TransitAdvisor.LineSpeedWarning)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>A street that can become a bus lane: its gain (seconds, all lines) and its cost (metres).</summary>
        private sealed record Candidate(int Road, double Meters, double Gain)
        {
            public static Candidate Of(int road, List<(int Line, RouteRoad Road)> users, IReadOnlyDictionary<int, double> roadLengths)
            {
                double gain = users.Sum(u => u.Road.RealTime - u.Road.BusLaneTime);
                double length = roadLengths != null && roadLengths.TryGetValue(road, out double metres) && metres > 0.0
                    ? metres
                    : users.Max(u => u.Road.Meters);
                return new Candidate(road, Math.Max(length, 1.0), gain);
            }
        }
    }
}
