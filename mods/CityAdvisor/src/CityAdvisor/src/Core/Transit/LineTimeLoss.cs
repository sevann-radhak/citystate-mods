using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>
    /// One edge of a line's route, between two consecutive nodes that exist: the road of the second node, its distance, the speed
    /// limit of that road, the congestion of the second node and the commute class of the first node (the game's EdgeTravelTime).
    /// </summary>
    public readonly struct RouteEdge
    {
        public RouteEdge(int road, double distance, double speedLimit, double congestion, byte commute, byte targetCommute = 0)
        {
            Road = road;
            Distance = distance;
            SpeedLimit = speedLimit;
            Congestion = congestion;
            Commute = commute;
            TargetCommute = targetCommute;
        }

        /// <summary>The road of the second node.</summary>
        public int Road { get; }

        public double Distance { get; }

        public double SpeedLimit { get; }

        /// <summary>The congestion of the second node (1 when empty).</summary>
        public double Congestion { get; }

        /// <summary>The commute class of the first node.</summary>
        public byte Commute { get; }

        /// <summary>1.6.0 §1.9.2: the commute class of the second node. A bus lane (2) whose congestion is below 1 is frozen: the game does not measure it again.</summary>
        public byte TargetCommute { get; }
    }


    /// <summary>
    /// A street of a line's route that costs time: the game seconds it loses to traffic, its share of the line's lost time, and the
    /// share of the line's whole time (the real time of the route) that it takes.
    /// </summary>
    public sealed record RoadLoss(int Road, double Lost, double ShareOfLost, double ShareOfTime);

    /// <summary>
    /// 1.5.0 P4: one street of a route, all its edges together: its metres, the real and the free seconds, the lost seconds (real − free,
    /// only the edges that lose), the metres on bus lanes, and <see cref="BusLaneTime"/>: the seconds the street would take as a bus lane.
    /// </summary>
    public sealed record RouteRoad(int Road, double Meters, double RealTime, double FreeTime, double Lost, double BusLaneMeters, double BusLaneTime)
    {
        /// <summary>1.6.0 §1.9.2: the part of <see cref="Lost"/> that is old traffic on frozen bus-lane edges (see <see cref="LineTimeLoss.FrozenLost"/>).</summary>
        public double FrozenLost { get; init; }

        /// <summary>1.6.0: the time lost to traffic that the game still measures (<see cref="Lost"/> without the frozen part).</summary>
        public double LiveLost => Lost - FrozenLost;
    }

    /// <summary>Why a line drives in the car lanes of a street that has a bus lane.</summary>
    public enum MissedLaneReason
    {
        /// <summary>At the end of the street the line turns into a street that the bus lane does not lead to.</summary>
        Exit,

        /// <summary>The line comes from a street whose lanes do not lead into the bus lane.</summary>
        Entry,

        /// <summary>1.6.0: the links allow the bus lane and the route is connected, but the game's route is still the old one (a cheaper linked alternative exists).</summary>
        OldRoute,

        /// <summary>The bus lane leads in and out, but the game's bus-line route still takes the car lane, with no cheaper linked route.</summary>
        Other,
    }

    /// <summary>
    /// 1.5.0: one pass of a line along a street that has a bus lane, driven in a car lane: the street, its metres, the seconds lost
    /// to traffic on that pass, the street the line takes next (−1 when none) and why the bus lane is not used.
    /// </summary>
    /// <remarks>1.6.0: <see cref="Junction"/> is the centre of the junction to act on (the exit end for Exit, the entry end for Entry); null otherwise.</remarks>
    public sealed record MissedBusLane(int Road, double Meters, double Lost, int NextRoad, MissedLaneReason Reason, MapPoint? Junction = null,
        LaneLink Lanes = null, bool Editable = true);

    /// <summary>
    /// 2.3.0: the two lanes the player connects at a junction: 1 is where the bus arrives, 2 is where it leaves. Road and slot are the game's.
    /// </summary>
    public sealed record LaneLink(int FromRoad, int FromSlot, int ToRoad, int ToSlot, MapPoint From, MapPoint To);

    /// <summary>The time of a line: the real time, the time with empty streets, and the streets that lose the most (top 3).</summary>
    public sealed record LineTimeLoss(double RealTime, double FreeTime, IReadOnlyList<RoadLoss> Top)
    {
        /// <summary>Metres of the route on lanes of any kind (stop edges left out).</summary>
        public double Meters { get; init; }

        /// <summary>Metres of the route on bus lanes (commute class 2 in the game): the game never puts traffic on them.</summary>
        public double BusLaneMeters { get; init; }

        /// <summary>1.5.0 P4: every street of the route, by road index (the top 3 are in <see cref="Top"/>).</summary>
        public IReadOnlyList<RouteRoad> Roads { get; init; } = Array.Empty<RouteRoad>();

        /// <summary>1.5.0: the passes along streets with a bus lane that the line drives in a car lane.</summary>
        public IReadOnlyList<MissedBusLane> Missed { get; init; } = Array.Empty<MissedBusLane>();

        /// <summary>1.6.0 §1.9.6 item 8: the streets the line leaves to the left, into another street, at a junction of three or more streets.</summary>
        public IReadOnlyList<int> LeftTurnRoads { get; init; } = Array.Empty<int>();

        /// <summary>
        /// 1.6.0 §1.9.2: the seconds lost on frozen edges (bus lane nodes with congestion below 1, the game never measures them again
        /// after the lane changed). Old traffic, not a live jam.
        /// </summary>
        public double FrozenLost { get; init; }

        /// <summary>1.6.0 §1.9.2: the real time without the frozen part (the time the game would show with live traffic).</summary>
        public double LiveRealTime => RealTime - FrozenLost;

        /// <summary>1.6.0 §1.9.2: the line speed without the frozen part (1 = free). 0 when there is no time.</summary>
        public double LiveSpeed => LiveRealTime > 0.0 ? FreeTime / LiveRealTime : 0.0;

        /// <summary>No route, or nothing lost.</summary>
        public static LineTimeLoss None { get; } = new(0.0, 0.0, Array.Empty<RoadLoss>());
    }

    /// <summary>
    /// 1.5.0 P3: the time each street of a line costs. Pure: the game's numbers go in as edges (<see cref="RouteEdge"/>).
    /// Real time of an edge = distance / max(speed limit × node congestion, 1); free time = the same with congestion 1
    /// (TrafficManager.GetPathTravelTime, TrafficPathfind.EdgeTravelTime). The commute classes 2 and 4 lose 4 of the speed, as in
    /// the game. The lost time of a street is real − free, summed over its edges.
    /// </summary>
    public static class LineTimeLosses
    {
        /// <summary>The sums of one street while its edges are added.</summary>
        private sealed class RoadSum
        {
            public double Meters, Real, Free, Lost, BusLaneMeters, BusLaneTime, Frozen;
        }

        /// <summary>Streets in the card.</summary>
        public const int TopRoads = 3;

        /// <summary>The speed of an edge in the game: the limit times the congestion, less 4 for commute classes 2 and 4.</summary>
        private static double Speed(double limit, double congestion, byte commute)
        {
            double speed = limit * congestion;
            return commute is 2 or 4 ? speed - 4.0 : speed;
        }

        /// <summary>Time of one edge at a congestion (seconds in the game's units). At least distance / 1.</summary>
        public static double EdgeTime(RouteEdge e, double congestion) => e.Distance / Math.Max(Speed(e.SpeedLimit, congestion, e.Commute), 1.0);

        /// <summary>The lost time of a route. Null or empty routes give <see cref="LineTimeLoss.None"/>.</summary>
        public static LineTimeLoss Of(IReadOnlyList<RouteEdge> edges)
        {
            if (edges == null || edges.Count == 0)
            {
                return LineTimeLoss.None;
            }

            double real = 0.0, free = 0.0, meters = 0.0, busLane = 0.0, frozen = 0.0;
            Dictionary<int, RoadSum> roads = new();
            foreach (RouteEdge e in edges)
            {
                meters += e.Distance;
                busLane += e.Commute == 2 ? e.Distance : 0.0;
                double r = EdgeTime(e, e.Congestion);
                double f = EdgeTime(e, 1.0);
                // 1.6.0 §1.9.2: a frozen edge is a bus-lane node the game does not measure again (its congestion stays below 1).
                double fr = e.TargetCommute == 2 && e.Congestion < 1.0 && r > f ? r - f : 0.0;
                frozen += fr;
                real += r;
                free += f;
                if (!roads.TryGetValue(e.Road, out RoadSum sum))
                {
                    sum = new RoadSum();
                    roads[e.Road] = sum;
                }
                sum.Meters += e.Distance;
                sum.Real += r;
                sum.Free += f;
                sum.Lost += r > f ? r - f : 0.0;
                sum.Frozen += fr;
                sum.BusLaneMeters += e.Commute == 2 ? e.Distance : 0.0;
                sum.BusLaneTime += e.Distance / Math.Max(e.SpeedLimit - 4.0, 1.0);
            }

            List<RouteRoad> all = roads
                .OrderBy(p => p.Key)
                .Select(p => new RouteRoad(p.Key, p.Value.Meters, p.Value.Real, p.Value.Free, p.Value.Lost, p.Value.BusLaneMeters, p.Value.BusLaneTime) { FrozenLost = p.Value.Frozen })
                .ToList();
            double totalLost = all.Sum(r => r.Lost);
            List<RoadLoss> top = all
                .Where(r => r.Lost > 0.0)
                .OrderByDescending(r => r.Lost)
                .ThenBy(r => r.Road)
                .Take(TopRoads)
                .Select(r => new RoadLoss(r.Road, r.Lost, totalLost > 0.0 ? r.Lost / totalLost : 0.0, real > 0.0 ? r.Lost / real : 0.0))
                .ToList();
            return new LineTimeLoss(real, free, top) { Meters = meters, BusLaneMeters = busLane, Roads = all, FrozenLost = frozen };
        }
    }
}
