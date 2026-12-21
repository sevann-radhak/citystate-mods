using System;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>
    /// 1.5.0 P5: the game's lane graph as plain arrays, read on the main thread and used on the analysis worker. Node = road × 20 +
    /// lane slot (TrafficManager.GetAllNodesIndex). Edges are the game's CSR: the edges of node n are
    /// <c>edgeStart[n]..edgeStart[n+1]</c>, the target of an edge is <c>edgeTarget[j]</c>, its length <c>edgeLength[j]</c> (m).
    /// Pure: nothing here touches the game.
    /// </summary>
    public sealed class LaneGraph
    {
        /// <summary>Lane slots per road (the game's stride of the node index).</summary>
        public const int SlotsPerRoad = 20;

        /// <summary>Commute class of a car lane (the game's node rule).</summary>
        public const byte CarCommute = 0;

        /// <summary>Commute class of a bus lane.</summary>
        public const byte BusLaneCommute = 2;

        private readonly int[] edgeStart;
        private readonly int[] edgeTarget;
        private readonly double[] edgeLength;
        private readonly byte[] commute;
        private readonly byte[] crossingCost;
        private readonly double[] congestion;
        private readonly int[] zoneOfRoad;
        private readonly double[] speedLimit;

        /// <summary>
        /// The arrays of the game. <paramref name="edgeStart"/> has NodeCount + 1 entries; <paramref name="zoneOfRoad"/> is the
        /// game's localZones (−1: a public road, ≥ 0: a lot's private zone). Throws <see cref="ArgumentException"/> on sizes that do
        /// not fit; the game layer catches it.
        /// </summary>
        public LaneGraph(int[] edgeStart, int[] edgeTarget, double[] edgeLength, byte[] commute, byte[] crossingCost, double[] congestion,
            int[] zoneOfRoad, double[] speedLimit, double junctionSeconds, double junctionLightSeconds, double laneChangeSeconds)
        {
            int nodes = commute?.Length ?? 0;
            if (edgeStart == null || edgeStart.Length < nodes + 1 || crossingCost == null || crossingCost.Length < nodes
                || congestion == null || congestion.Length < nodes || edgeTarget == null || edgeLength == null || edgeLength.Length < edgeTarget.Length)
            {
                throw new ArgumentException("The lane graph arrays do not match.");
            }
            if (zoneOfRoad == null || speedLimit == null || zoneOfRoad.Length != speedLimit.Length)
            {
                throw new ArgumentException("The road arrays do not match.");
            }

            this.edgeStart = edgeStart;
            this.edgeTarget = edgeTarget;
            this.edgeLength = edgeLength;
            this.commute = commute;
            this.crossingCost = crossingCost;
            this.congestion = congestion;
            this.zoneOfRoad = zoneOfRoad;
            this.speedLimit = speedLimit;
            JunctionSeconds = junctionSeconds;
            JunctionLightSeconds = junctionLightSeconds;
            LaneChangeSeconds = laneChangeSeconds;
        }

        /// <summary>TrafficManager._.junctionSeconds (2 by default).</summary>
        public double JunctionSeconds { get; }

        /// <summary>TrafficManager._.junctionLightSeconds (6 by default).</summary>
        public double JunctionLightSeconds { get; }

        /// <summary>TrafficManager._.laneChangeSeconds (2 by default).</summary>
        public double LaneChangeSeconds { get; }

        public int NodeCount => commute.Length;

        public int RoadCount => zoneOfRoad.Length;

        public static int RoadOf(int node) => node / SlotsPerRoad;

        public static int SlotOf(int node) => node % SlotsPerRoad;

        public static int NodeOf(int road, int slot) => road * SlotsPerRoad + slot;

        public bool Exists(int node) => node >= 0 && node < commute.Length;

        /// <summary>A node a bus can drive on: a car lane or a bus lane (commute 0 or 2).</summary>
        public bool IsDrivable(int node) => Exists(node) && (commute[node] == CarCommute || commute[node] == BusLaneCommute);

        public byte Commute(int node) => commute[node];

        /// <summary>The game's crossingCost of a node: 0 none, 1 junction, 2 junction with lights.</summary>
        public byte Crossing(int node) => crossingCost[node];

        /// <summary>TrafficManager.allNodeCongestion (1 when empty).</summary>
        public double Congestion(int node) => congestion[node];

        /// <summary>TrafficNetwork.localZones of a road: −1 public, otherwise the zone it belongs to. Out of range: public.</summary>
        public int Zone(int road) => road >= 0 && road < zoneOfRoad.Length ? zoneOfRoad[road] : -1;

        /// <summary>TrafficNetwork.roadSpeedLimits of a road (0 when out of range).</summary>
        public double Limit(int road) => road >= 0 && road < speedLimit.Length ? speedLimit[road] : 0.0;

        /// <summary>First edge index of a node.</summary>
        public int EdgeBegin(int node) => edgeStart[node];

        /// <summary>One past the last edge index of a node.</summary>
        public int EdgeEnd(int node) => edgeStart[node + 1];

        public int EdgeTargetAt(int edge) => edgeTarget[edge];

        public double EdgeLengthAt(int edge) => edgeLength[edge];

        /// <summary>The length of the edge from <paramref name="from"/> to <paramref name="to"/>, the first one when there are more. False when none.</summary>
        public bool TryEdge(int from, int to, out double length)
        {
            length = 0.0;
            if (!Exists(from) || !Exists(to))
            {
                return false;
            }
            for (int j = edgeStart[from]; j < edgeStart[from + 1]; j++)
            {
                if (edgeTarget[j] == to)
                {
                    length = edgeLength[j];
                    return true;
                }
            }
            return false;
        }
    }
}
