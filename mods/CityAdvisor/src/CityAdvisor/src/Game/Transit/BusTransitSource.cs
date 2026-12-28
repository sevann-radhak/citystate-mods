using CityAdvisor.src.Core.Transit;
using CityAdvisor.src.Game.Fleet;
using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEngine;

namespace CityAdvisor.src.Game.Transit
{
    /// <summary>
    /// Bus lines of the game. Lines: TrafficManager.transitBusLines (indexes into TrafficManager.allPaths), numbers:
    /// transitBusLineData, colours: agent type 18 with TransitTool.GetLineColorIndex, the same as the game's
    /// own line display. Stops: RoadManager.allRoads[i].transitStops. The buses are read by FleetReader
    /// (SPEC v8.4).
    /// </summary>
    public sealed class BusTransitSource : ITransitSource
    {
        private const int BusAgentType = 18;
        private const float SampleMeters = 2f;    // TransitTool.BuildLinePoints: one sample every 2 m,
        private const float KeepMeters = 32f;     // a point kept every 32 m
        private const float KeepDegrees = 3f;     // or on a turn of 3 degrees

        public TransitMode Mode => TransitMode.Bus;

        // Caches (audit A-01/M-08): the route shape and the stops are sampled again only when they change.
        // The numbers of a line (users, vehicles) are read fresh at every scan: they are cheap.
        private readonly Dictionary<int, CachedLine> lineCache = new();
        private Dictionary<int, List<MapPoint>> stopCache;

        /// <summary>1.4.2 B6: the road index of each cached stop, in the same order.</summary>
        private Dictionary<int, List<int>> stopRoadCache;

        /// <summary>Diagnostics: stops whose own road index is not the road that holds them, at the last stop read.</summary>
        public static int StaleStopRoads { get; private set; }
        private int stopSignature;

        public void Invalidate()
        {
            lineCache.Clear();
            stopCache = null;
        }

        private sealed class CachedLine
        {
            public int Signature;
            public List<MapPoint> Points;
        }

        /// <summary>1.7.0 A2: the lines whose read failed at the last <see cref="ReadLines"/>. Their routes are not in its result.</summary>
        public IReadOnlyList<int> FailedIds => failedIds;
        private readonly List<int> failedIds = new();

        /// <summary>1.7.0 A2: the first error of the last read, for the log. Null when no line failed.</summary>
        public string FirstError { get; private set; }

        /// <summary>2.4.0: the route steps of the last read that have no street, for the diagnostics log. Null when every route is complete.</summary>
        public string BrokenSteps { get; private set; }

        public IReadOnlyList<TransitLine> ReadLines()
        {
            List<TransitLine> result = new();
            failedIds.Clear();
            FirstError = null;
            BrokenSteps = null;
            TrafficManager tm = TrafficManager._;
            Vector2Int[][] paths = TrafficManager.allPaths;
            if (tm == null || tm.transitBusLines == null || paths == null)
            {
                return result;
            }

            List<int> ids = new(tm.transitBusLines);
            List<TransitLineStats> raw = new();
            float ticketPrice = RoadReader.WageIndex;
            if (tm.transitBusLineData != null)
            {
                foreach (TransitLineData d in tm.transitBusLineData)
                {
                    raw.Add(d == null ? null : new TransitLineStats
                    {
                        LineId = d.allPathIndex,
                        Users = d.users,
                        Assigned = d.assignedVehicles,
                        Optimal = d.optimalVehicles,
                        Stops = d.stopCount,
                        LengthMeters = d.pathLengthMeters,
                        Speed = d.averageSpeed,
                        TotalCost = d.totalCost,
                        FreeTickets = d.freeTickets,
                        Tickets = d.Tickets,
                        TicketPrice = ticketPrice,
                    });
                }
            }
            IReadOnlyDictionary<int, TransitLineStats> stats = TransitLineStats.Match(ids, raw);
            Dictionary<int, List<MapPoint>> stops = CachedStops();
            Color[] colours = tm.agentTypes != null && tm.agentTypes.Length > BusAgentType ? tm.agentTypes[BusAgentType]?.colorTypes : null;

            for (int i = 0; i < ids.Count; i++)
            {
                int id = ids[i];
                if (id < 0 || id >= paths.Length || paths[id] == null)
                {
                    continue;
                }

                // 1.7.0 A2: one line that fails is left out and listed in FailedIds; the other lines are still read.
                try
                {
                    Color colour = colours != null && colours.Length > 0 ? colours[TransitTool.GetLineColorIndex(id) % colours.Length] : Color.white;
                    List<MapPoint> points = CachedPoints(id, paths[id], out int broken);
                    if (broken > 0)
                    {
                        BrokenSteps = (BrokenSteps == null ? string.Empty : BrokenSteps + "; ") + "line " + (i + 1) + ": " + broken + " steps, " + BrokenNote(paths[id]);
                    }
                    result.Add(new TransitLine
                    {
                        Id = id,
                        Mode = TransitMode.Bus,
                        Number = i + 1,
                        R = colour.r,
                        G = colour.g,
                        B = colour.b,
                        Points = points,
                        Stops = stops.TryGetValue(id, out List<MapPoint> s) ? s : new List<MapPoint>(),
                        StopRoads = stopRoadCache != null && stopRoadCache.TryGetValue(id, out List<int> sr) ? sr : new List<int>(),
                        Stats = stats.TryGetValue(id, out TransitLineStats st) ? st : null,
                        // 2.4.0: with a missing street the line stays on the map and in the list, but its route gives no speed and no advice.
                        Loss = broken > 0 ? null : RouteLoss(paths[id]),
                        Route = broken > 0 ? Array.Empty<RouteNode>() : RouteNodes(paths[id], StopRoadsOf(id)),   // 1.5.0 P5
                    });
                }
                catch (Exception e)
                {
                    failedIds.Add(id);
                    FirstError ??= e.ToString();
                }
            }
            if (lineCache.Count > ids.Count * 2 + 8)
            {
                // Lines were removed: drop their shapes.
                HashSet<int> alive = new(ids);
                List<int> gone = new();
                foreach (int key in lineCache.Keys)
                {
                    if (!alive.Contains(key)) { gone.Add(key); }
                }
                foreach (int key in gone) { _ = lineCache.Remove(key); }
            }
            return result;
        }

        /// <summary>The roads that hold a stop of the line (the cache of the last stop read), or null.</summary>
        private List<int> StopRoadsOf(int id) => stopRoadCache != null && stopRoadCache.TryGetValue(id, out List<int> roads) ? roads : null;

        /// <summary>
        /// 1.5.0 P5: the route as lane-graph nodes (node = road × 20 + slot, TrafficManager.GetAllNodesIndex). The game's bus stops on
        /// a step of its path that stays on one road (start.x == destination.x) when that road holds transit stops
        /// (TrafficManager agent update, commute 2: stopPercent). Both nodes of such a step are marked as a stop visit. Nodes that do
        /// not exist are left out.
        /// </summary>
        private static IReadOnlyList<RouteNode> RouteNodes(Vector2Int[] path, IReadOnlyList<int> stopRoads)
        {
            List<RouteNode> result = new();
            TrafficNode[] nodes = TrafficManager.allNodes;
            SplineComputer[] allRoads = RoadManager.allRoads;
            if (path == null || nodes == null || allRoads == null)
            {
                return result;
            }

            List<(int Index, int Road)> kept = new();
            for (int k = 0; k < path.Length; k++)
            {
                int index = TrafficManager.GetAllNodesIndex(path[k].x, path[k].y);
                if (index >= 0 && index < nodes.Length && nodes[index].exists)
                {
                    kept.Add((index, path[k].x));
                }
            }

            bool[] stop = new bool[kept.Count];
            for (int k = 1; k < kept.Count; k++)
            {
                int road = kept[k].Road;
                if (road != kept[k - 1].Road || road < 0 || road >= allRoads.Length)
                {
                    continue;
                }
                SplineComputer spline = allRoads[road];
                if (spline != null && spline.transitStops != null && spline.transitStops.Count > 0)
                {
                    stop[k - 1] = true;
                    stop[k] = true;
                }
            }
            for (int k = 0; k < kept.Count; k++)
            {
                result.Add(new RouteNode(kept[k].Index, stop[k]));
            }
            return result;
        }

        /// <summary>
        /// 1.5.0 P3: the time each street of the route loses to traffic, as the game walks it (TrafficManager.GetPathTravelTime):
        /// the consecutive nodes that exist, each edge with the speed limit of its road and the congestion of its second node. The
        /// edges that are transit stops are left out: the game gives them a wait, not a drive. Null without the game's data.
        /// </summary>
        private static LineTimeLoss RouteLoss(Vector2Int[] path)
        {
            TrafficNode[] nodes = TrafficManager.allNodes;
            float[] congestion = TrafficManager.allNodeCongestion;
            if (path == null || nodes == null || congestion == null || TrafficNetwork.roadSpeedLimits == null)
            {
                return null;
            }

            List<RouteEdge> edges = new();
            int previous = -1;
            Vector2Int previousNode = default;
            for (int k = 0; k < path.Length; k++)
            {
                int index = TrafficManager.GetAllNodesIndex(path[k].x, path[k].y);
                if (index < 0 || index >= nodes.Length || !nodes[index].exists)
                {
                    continue;
                }

                if (previous >= 0)
                {
                    SplineComputer road = RoadManager.allRoads[previousNode.x];
                    bool stop = nodes[previous].commute == 1 && road != null && road.transitStops != null && road.transitStops.Count > 0;
                    if (!stop)
                    {
                        // 1.6.0 §1.9.2: the commute of the second node tells a frozen bus-lane edge apart from a live one.
                        edges.Add(new RouteEdge(path[k].x, Utils.OctogonalDistance(nodes[previous].position, nodes[index].position),
                            TrafficNetwork.roadSpeedLimits[path[k].x], congestion[index], nodes[previous].commute, nodes[index].commute));
                    }
                }
                previous = index;
                previousNode = path[k];
            }
            return LineTimeLosses.Of(edges) with
            {
                Missed = Safe(() => MissedLanes(path, nodes, congestion)),
                LeftTurnRoads = Safe(() => LeftTurns(path, nodes)),
            };
        }

        /// <summary>
        /// 1.5.0: the passes along a street with a bus lane (a commute 2 node on the road) that end in a car-lane node: the game takes the
        /// congestion of that end, so the pass is in traffic (also when the bus enters the bus lane and changes lane before the end).
        /// The reason comes from the game's lane links (TrafficNetwork.edgeStart/edgeTarget): no bus-lane node at the exit end links
        /// to the next street (Exit), or the node before does not link to a bus-lane node of the street (Entry).
        /// </summary>
        private static IReadOnlyList<MissedBusLane> MissedLanes(Vector2Int[] path, TrafficNode[] nodes, float[] congestion)
        {
            int[] es = TrafficNetwork.edgeStart;
            int[] et = TrafficNetwork.edgeTarget;
            float[] limits = TrafficNetwork.roadSpeedLimits;
            if (es == null || et == null || limits == null)
            {
                return Array.Empty<MissedBusLane>();
            }

            bool Valid(int n) => n >= 0 && n < nodes.Length && n + 1 < es.Length && nodes[n].exists;
            bool Links(int from, Func<int, bool> to)
            {
                for (int j = es[from]; j < es[from + 1] && j < et.Length; j++)
                {
                    if (to(et[j]))
                    {
                        return true;
                    }
                }
                return false;
            }
            bool BusLaneNode(int n) => Valid(n) && nodes[n].commute == 2;
            // 2.3.0: a bus-lane node the bus arrives in (Arrives) or leaves from (not Arrives). The lane has one direction.
            bool Arriving(int n) => BusLaneNode(n) && nodes[n].Arrives;
            bool Leaving(int n) => BusLaneNode(n) && !nodes[n].Arrives;
            MapPoint PointOf(int n) => new MapPoint(nodes[n].position.x, nodes[n].position.y, nodes[n].position.z);

            // 1.6.0 §1.9.6: the game's pathfinder costs, and the steps of a chain of lane nodes (null step: no link).
            TrafficManager tm = TrafficManager._;
            PassCosts costs = tm != null ? new PassCosts(tm.junctionSeconds, tm.junctionLightSeconds, tm.laneChangeSeconds) : PassCosts.Default;
            float[] edgeLength = TrafficNetwork.edgeLength;

            bool TryLink(int from, int to, out double meters)
            {
                meters = 0.0;
                if (edgeLength == null || !Valid(from) || !Valid(to))
                {
                    return false;
                }
                for (int j = es[from]; j < es[from + 1] && j < et.Length && j < edgeLength.Length; j++)
                {
                    if (et[j] == to)
                    {
                        meters = edgeLength[j];
                        return true;
                    }
                }
                return false;
            }

            PassStep StepOf(int from, int to)
            {
                if (!TryLink(from, to, out double m))
                {
                    return null;
                }
                int road = to / 20;
                if (road < 0 || road >= limits.Length)
                {
                    return null;
                }
                return BusLanePass.Step(m, limits[road], nodes[to].commute, CrossingOf(from), from, to);
            }

            List<int> Targets(int from, Func<int, bool> keep)
            {
                List<int> list = new();
                if (!Valid(from))
                {
                    return list;
                }
                for (int j = es[from]; j < es[from + 1] && j < et.Length; j++)
                {
                    int t = et[j];
                    if (Valid(t) && keep(t))
                    {
                        list.Add(t);
                    }
                }
                return list;
            }

            List<int> SlotsOf(int r, int half)
            {
                List<int> list = new();
                for (int s = half * 10; s < half * 10 + 10; s++)
                {
                    int n = r * 20 + s;
                    if (BusLaneNode(n))
                    {
                        list.Add(n);
                    }
                }
                return list;
            }

            List<int> Chain(params int[] parts)
            {
                List<int> c = new();
                foreach (int p in parts)
                {
                    if (p >= 0)
                    {
                        c.Add(p);
                    }
                }
                return c;
            }

            // §1.9.6 item 2: the current pass antes → a → b → sig → desp against the cheapest linked alternative antes → x → y → z → desp,
            // x and y bus-lane nodes of the same street (at its entry and exit ends), z a node of the next street. −1: that end is missing.
            bool OldRouteCheaper(int antes, int a, int b, int sig, int desp, int exitEnd, int entryEnd)
            {
                int road = a / 20;
                int roadSig = sig >= 0 ? sig / 20 : -1;
                // On a street with stops the game also counts the distance of the lane to the kerb. Only the lane of the route now, or a bus
                // lane (next to the kerb), is surely not dearer there: another lane could give an "old route" that the game never takes.
                bool stopAhead = HasStops(roadSig);
                double current = BusLanePass.ChainSeconds(Chain(antes, a, b, sig, desp), StepOf, costs) ?? double.PositiveInfinity;
                if (double.IsPositiveInfinity(current))
                {
                    return false;
                }

                double best = double.PositiveInfinity;
                List<int> starts = antes >= 0
                    ? Targets(antes, t => t / 20 == road && BusLaneNode(t) && (t % 20) / 10 == entryEnd)
                    : SlotsOf(road, entryEnd);
                foreach (int x in starts)
                {
                    foreach (int y in Targets(x, t => t / 20 == road && BusLaneNode(t) && (t % 20) / 10 == exitEnd))
                    {
                        List<int> ends = sig >= 0
                            ? Targets(y, t => t / 20 == roadSig && (t % 20) / 10 == (sig % 20) / 10 && (t == sig || !stopAhead || BusLaneNode(t)))
                            : new List<int> { -1 };
                        foreach (int z in ends)
                        {
                            double alt = BusLanePass.ChainSeconds(Chain(antes, x, y, z, desp), StepOf, costs) ?? double.PositiveInfinity;
                            best = Math.Min(best, alt);
                        }
                    }
                }
                return BusLanePass.IsOldRoute(current, best);
            }

            List<int> kept = new();
            for (int k = 0; k < path.Length; k++)
            {
                int index = TrafficManager.GetAllNodesIndex(path[k].x, path[k].y);
                if (Valid(index))
                {
                    kept.Add(index);
                }
            }

            // 2.3.0 §1.2: the lanes to connect. Null when the lanes do not match what the game requires (carril 1 arrives, carril 2 leaves).
            int Nearest(IEnumerable<int> candidates, int to)
            {
                int best = -1;
                double bestDistance = double.PositiveInfinity;
                foreach (int n in candidates)
                {
                    double d = Utils.OctogonalDistance(nodes[n].position, nodes[to].position);
                    if (d < bestDistance)
                    {
                        bestDistance = d;
                        best = n;
                    }
                }
                return best;
            }
            LaneLink LanesOf(MissedLaneReason reason, int road, int a0, int b0, int antes0, int sig0, int desp0, int exitHalf, int entryHalf, int nextRoad0)
            {
                int first = -1;
                int second = -1;
                if (reason == MissedLaneReason.Exit)
                {
                    List<int> arriving = new();
                    for (int s = exitHalf * 10; s < exitHalf * 10 + 10; s++)
                    {
                        if (Arriving(road * 20 + s))
                        {
                            arriving.Add(road * 20 + s);
                        }
                    }
                    first = Nearest(arriving, b0);
                    if (sig0 < 0)
                    {
                        return null;
                    }
                    second = sig0;
                    if (nextRoad0 >= 0)
                    {
                        List<int> leaving = new();
                        int half = (sig0 % 20) / 10;
                        for (int s = half * 10; s < half * 10 + 10; s++)
                        {
                            int t = nextRoad0 * 20 + s;
                            if (Leaving(t) && (desp0 < 0 || Links(t, x => x == desp0)))
                            {
                                leaving.Add(t);
                            }
                        }
                        if (leaving.Count > 0)
                        {
                            second = leaving[0];
                        }
                    }
                }
                else
                {
                    first = antes0;
                    List<int> leaving = new();
                    for (int s = entryHalf * 10; s < entryHalf * 10 + 10; s++)
                    {
                        if (Leaving(road * 20 + s))
                        {
                            leaving.Add(road * 20 + s);
                        }
                    }
                    second = Nearest(leaving, a0);
                }
                if (first < 0 || second < 0 || !Valid(first) || !Valid(second))
                {
                    return null;
                }
                if (!nodes[first].Arrives || nodes[second].Arrives)
                {
                    return null;
                }
                if (nodes[first].commute != 0 && nodes[first].commute != 2 || nodes[second].commute != 0 && nodes[second].commute != 2)
                {
                    return null;
                }
                return new LaneLink(first / 20, first % 20, second / 20, second % 20, PointOf(first), PointOf(second));
            }

            List<MissedBusLane> result = new();
            for (int k = 1; k < kept.Count; k++)
            {
                int a = kept[k - 1], b = kept[k];
                int road = a / 20;
                if (b / 20 != road || nodes[b].commute != 0 || road >= limits.Length)
                {
                    continue;
                }
                int exitEnd = (b % 20) / 10;
                int entryEnd = (a % 20) / 10;
                // 2.3.0: the lane has one direction: an arriving lane at the exit end and a leaving lane at the entry end.
                bool hasLane = false;
                for (int slot = exitEnd * 10; slot < exitEnd * 10 + 10 && !hasLane; slot++)
                {
                    hasLane = Arriving(road * 20 + slot);
                }
                bool hasLeaving = false;
                for (int slot = entryEnd * 10; slot < entryEnd * 10 + 10 && !hasLeaving; slot++)
                {
                    hasLeaving = Leaving(road * 20 + slot);
                }
                if (!hasLane || !hasLeaving)
                {
                    continue;
                }

                int sig = BusLanePass.NodeAt(kept, k + 1);
                int nextRoad = sig >= 0 && sig / 20 != road ? sig / 20 : -1;
                int antes = BusLanePass.NodeAt(kept, k - 2);
                int desp = BusLanePass.NodeAt(kept, k + 2);
                bool exitOk = nextRoad < 0;
                for (int slot = exitEnd * 10; slot < exitEnd * 10 + 10 && !exitOk; slot++)
                {
                    int n = road * 20 + slot;
                    exitOk = Arriving(n) && Links(n, t => t / 20 == nextRoad);
                }
                bool entryOk = antes < 0 || antes / 20 == road || Links(antes, t => t / 20 == road && Leaving(t) && (t % 20) / 10 == entryEnd);
                // §1.9.6 item 2: the old route is asked only when both ends are linked (else Exit or Entry is the cause).
                bool oldRoute = exitOk && entryOk && OldRouteCheaper(antes, a, b, sig, desp, exitEnd, entryEnd);
                MissedLaneReason reason = BusLanePass.Classify(exitOk, entryOk, oldRoute);

                double meters = Utils.OctogonalDistance(nodes[a].position, nodes[b].position);
                double limit = limits[road];
                // §1.9.6 item 4: the game's own time of the edge a → b, with the commute of a (it takes 4 off a bus lane).
                RouteEdge edge = new(road, meters, limit, congestion[b], nodes[a].commute);
                double lost = Math.Max(LineTimeLosses.EdgeTime(edge, congestion[b]) - LineTimeLosses.EdgeTime(edge, 1.0), 0.0);
                MapPoint? junction = reason == MissedLaneReason.Exit ? JunctionAt(b) : reason == MissedLaneReason.Entry ? JunctionAt(a) : null;
                // 2.3.0: the two lanes to connect, and whether the game's lane editor can edit this junction at all.
                LaneLink lanes = null;
                bool editable = true;
                if (reason == MissedLaneReason.Exit || reason == MissedLaneReason.Entry)
                {
                    editable = JunctionEditable(reason == MissedLaneReason.Exit ? b : a);
                    if (editable)
                    {
                        lanes = LanesOf(reason, road, a, b, antes, sig, desp, exitEnd, entryEnd, nextRoad);
                    }
                }
                result.Add(new MissedBusLane(road, meters, lost, nextRoad, reason, junction, lanes, editable));
            }
            return result;
        }

        /// <summary>
        /// 1.6.0 §1.9.6 item 5: the centre of the junction of a node (NodeRule.junction → RoadManager.allIntersections[j].center), or null.
        /// </summary>
        private static MapPoint? JunctionAt(int node)
        {
            NativeArray<NodeRule> rules = TrafficManager.nodeRules;
            RoadIntersection[] inter = RoadManager.allIntersections;
            if (!rules.IsCreated || node < 0 || node >= rules.Length || inter == null)
            {
                return null;
            }
            int j = rules[node].junction;
            if (j < 0 || j >= inter.Length || inter[j] == null)
            {
                return null;
            }
            Vector3 c = inter[j].center;
            return new MapPoint(c.x, c.y, c.z);
        }

        /// <summary>
        /// 2.3.0 §1.3: true when the game's lane editor offers its button on the junction of this node. Same rules as the game's editor:
        /// a junction with its own surface, not a highway layout or a roundabout, and at least 2 streets with car lanes. Unknown: true.
        /// </summary>
        private static bool JunctionEditable(int node)
        {
            try
            {
                return LaneEditorAccepts(node);   // Its own method: a member the game no longer has fails here, inside the try
            }
            catch (Exception)
            {
                return true;
            }
        }

        private static bool LaneEditorAccepts(int node)
        {
            NativeArray<NodeRule> rules = TrafficManager.nodeRules;
            RoadIntersection[] inter = RoadManager.allIntersections;
            if (!rules.IsCreated || node < 0 || node >= rules.Length || inter == null)
            {
                return true;
            }
            int j = rules[node].junction;
            if (j < 0 || j >= inter.Length || inter[j] == null)
            {
                return true;
            }
            RoadIntersection r = inter[j];
            if (!r.withSurface || r.HasHighwayLayout || r.IsRoundabout)
            {
                return false;
            }
            int streets = 0;
            for (int i = 0; i < r.splinesBranch.Count; i++)
            {
                if (RoadIntersectionLayout.CarLanes(r.GetBranch(i).roadData.RoadMesh()) > 0)
                {
                    streets++;
                }
            }
            return streets >= 2;
        }

        /// <summary>The crossing a node leaves from (NodeRule.crossingCost: 0 none, 1 junction, 2 junction with lights), 0 when unknown.</summary>
        private static byte CrossingOf(int node)
        {
            NativeArray<NodeRule> rules = TrafficManager.nodeRules;
            return rules.IsCreated && node >= 0 && node < rules.Length ? rules[node].crossingCost : (byte)0;
        }

        /// <summary>
        /// 1.6.0 §1.9.6 item 8: the streets the line leaves to the left, into another street, at a junction of three or more streets with
        /// a straight or right exit from another street. Headings: NodeRule.heading (the approach is the last node of the street).
        /// </summary>
        private static IReadOnlyList<int> LeftTurns(Vector2Int[] path, TrafficNode[] nodes)
        {
            List<int> result = new();
            NativeArray<NodeRule> rules = TrafficManager.nodeRules;
            RoadIntersection[] inter = RoadManager.allIntersections;
            if (!rules.IsCreated || nodes == null || inter == null || path == null)
            {
                return result;
            }

            List<int> kept = new();
            for (int k = 0; k < path.Length; k++)
            {
                int index = TrafficManager.GetAllNodesIndex(path[k].x, path[k].y);
                if (index >= 0 && index < nodes.Length && nodes[index].exists && index < rules.Length)
                {
                    kept.Add(index);
                }
            }

            for (int k = 1; k < kept.Count; k++)
            {
                int x = kept[k - 1], y = kept[k];
                int road = x / 20;
                if (y / 20 == road)
                {
                    continue;
                }
                NodeRule approach = rules[x];
                if (BusLanePass.TurnOf(approach.heading, rules[y].heading) != 2)
                {
                    continue;
                }
                int j = approach.junction;
                if (j < 0 || j >= inter.Length || inter[j] == null || approach.mergeOnly || inter[j].splinesBranch == null || inter[j].splinesBranch.Count <= 2)
                {
                    continue;
                }
                bool otherExit = false;
                foreach (Vector2Int branch in inter[j].splinesBranch)
                {
                    // A branch is a street and its end at this junction (0: slots 0 to 9, else 10 to 19), as in ConnectTrafficNodesAtIntersection.
                    if (branch.x == road || branch.x < 0 || branch.x >= RoadManager.allRoads.Length || RoadManager.allRoads[branch.x] == null)
                    {
                        continue;
                    }
                    int first = (branch.x * 20) + (branch.y == 0 ? 0 : 10);
                    for (int n = first; n < first + 10 && !otherExit; n++)
                    {
                        if (n >= nodes.Length || n >= rules.Length || !nodes[n].exists || nodes[n].Arrives || (nodes[n].commute != 0 && nodes[n].commute != 2))
                        {
                            continue;
                        }
                        int turn = BusLanePass.TurnOf(approach.heading, rules[n].heading);
                        otherExit = turn == 0 || turn == 1;
                    }
                    if (otherExit)
                    {
                        break;
                    }
                }
                if (otherExit && !result.Contains(road))
                {
                    result.Add(road);
                }
            }
            return result;
        }

        /// <summary>True when a street holds bus stops: the game then adds a cost to the lanes far from the kerb (TransitTool.AddStopLanes).</summary>
        private static bool HasStops(int road)
        {
            SplineComputer[] all = RoadManager.allRoads;
            SplineComputer spline = all != null && road >= 0 && road < all.Length ? all[road] : null;
            return spline != null && spline.transitStops != null && spline.transitStops.Count > 0;
        }

        /// <summary>A part of the reading that must not take the line off the map when a member of the game changed: empty on any error.</summary>
        private static IReadOnlyList<T> Safe<T>(Func<IReadOnlyList<T>> read)
        {
            try { return read(); }
            catch (Exception) { return Array.Empty<T>(); }
        }

        /// <summary>The route points of a line, sampled again only when its path changed.</summary>

        private List<MapPoint> CachedPoints(int id, Vector2Int[] path, out int broken)
        {
            broken = 0;
            int signature = PathSignature(path);
            if (lineCache.TryGetValue(id, out CachedLine cached) && cached.Signature == signature)
            {
                return cached.Points;
            }
            List<MapPoint> points = LinePoints(path, out broken);
            if (broken == 0)   // A broken shape is read again at each scan, so it is right as soon as the game repairs the route
            {
                lineCache[id] = new CachedLine { Signature = signature, Points = points };
            }
            return points;
        }

        private static int PathSignature(Vector2Int[] path)
        {
            unchecked
            {
                int hash = 17 + (path.Length * 31);
                for (int i = 0; i < path.Length; i++)
                {
                    hash = (hash * 31) + path[i].x;
                    hash = (hash * 31) + path[i].y;
                }
                return hash;
            }
        }

        /// <summary>The stops, read again only when a stop was added, moved or removed (a cheap pass without curves).</summary>
        private Dictionary<int, List<MapPoint>> CachedStops()
        {
            int signature = StopSignature();
            if (stopCache == null || signature != stopSignature)
            {
                stopCache = ReadStops(out stopRoadCache);
                stopSignature = signature;
            }
            return stopCache;
        }

        private static int StopSignature()
        {
            SplineComputer[] roads = RoadManager.allRoads;
            if (roads == null)
            {
                return 0;
            }
            unchecked
            {
                int hash = 17 + roads.Length;
                for (int r = 0; r < roads.Length; r++)
                {
                    SplineComputer road = roads[r];
                    if (road == null || road.transitStops == null || road.transitStops.Count == 0)
                    {
                        continue;
                    }
                    hash = (hash * 31) + r;
                    hash = (hash * 31) + road.GetInstanceID();
                    foreach (TransitStopData stop in road.transitStops)
                    {
                        hash = (hash * 31) + stop.allPathIndex;
                        hash = (hash * 31) + stop.splinePercent.GetHashCode();
                        hash = (hash * 31) + (stop.isRightSide ? 1 : 0);
                    }
                }
                return hash;
            }
        }

        /// <summary>The stops of every line, by line id. A stop shared by lines is listed once per line.</summary>
        private static Dictionary<int, List<MapPoint>> ReadStops(out Dictionary<int, List<int>> roadsOf)
        {
            Dictionary<int, List<MapPoint>> result = new();
            roadsOf = new Dictionary<int, List<int>>();
            Dictionary<int, List<(int Order, MapPoint At, int Road)>> ordered = new();
            int stale = 0;
            SplineComputer[] roads = RoadManager.allRoads;
            if (roads == null)
            {
                return result;
            }

            for (int r = 0; r < roads.Length; r++)
            {
                SplineComputer road = roads[r];
                if (road == null || road.transitStops == null || road.transitStops.Count == 0)
                {
                    continue;
                }

                foreach (TransitStopData stop in road.transitStops)
                {
                    // 1.4.2 T3: only bus stops. A train or tram stop (other transitType) belongs to the source of its own mode.
                    if (stop.transitType != (int)TransitMode.Bus)
                    {
                        continue;
                    }

                    MapPoint? at = StopPosition(road, stop);
                    if (!at.HasValue)
                    {
                        continue;
                    }

                    if (!ordered.TryGetValue(stop.allPathIndex, out List<(int Order, MapPoint At, int Road)> entries))
                    {
                        entries = new List<(int, MapPoint, int)>();
                        ordered[stop.allPathIndex] = entries;
                    }
                    // 2.3.0: the stops of a line are kept in the order of the line (stopIndex), not by street.
                    entries.Add((stop.stopIndex, at.Value, r));
                    if (stop.roadIndex != r)
                    {
                        stale++;
                    }
                }
            }
            foreach (KeyValuePair<int, List<(int Order, MapPoint At, int Road)>> line in ordered)
            {
                // Stable sort: stops with the same stopIndex keep the order of their streets.
                List<(int Order, MapPoint At, int Road)> sorted = line.Value.OrderBy(e => e.Order).ToList();
                result[line.Key] = sorted.Select(e => e.At).ToList();
                roadsOf[line.Key] = sorted.Select(e => e.Road).ToList();
            }
            StaleStopRoads = stale;
            return result;
        }

        /// <summary>The kerb place of a stop, as TransitTool.SetBusStopPosition puts the game's stop.</summary>
        private static MapPoint? StopPosition(SplineComputer road, TransitStopData stop)
        {
            try
            {
                Utils.SplineToBezierPoints(road, out Vector3 p0, out Vector3 p1, out Vector3 p2, out Vector3 p3);
                float t = stop.splinePercent;
                Vector3 position = Utils.GetPositionAlongBezierCurve(p0, p1, p2, p3, t);
                Vector3 direction = Utils.GetBezierTangent(p0, p1, p2, p3, t).normalized;
                float half = road.roadData != null ? road.roadData.halfSize - 1f : 0f;
                Vector3 side = Utils.PerpendicularPoint(position, position + direction, stop.isRightSide ? half : -half);
                return new MapPoint(side.x, side.y, side.z);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// The route as the game draws it (TransitTool.BuildLinePoints). 2.4.0: a step without a curve (its street is gone) is a straight
        /// line between the places that still exist, so one step no longer takes the whole line away.
        /// </summary>
        /// <param name="broken">The number of those steps.</param>
        public static List<MapPoint> LinePoints(Vector2Int[] path, out int broken)
        {
            broken = 0;
            List<MapPoint> points = new();
            TrafficNetwork network = TrafficNetwork._;
            if (network == null || path.Length < 2)
            {
                return points;
            }

            float sinceLast = KeepMeters;
            Vector2 lastDirection = Vector2.zero;
            for (int i = 0; i < path.Length - 1; i++)
            {
                if (!TryBezier(network, path[i + 1], path[i], out BezierPath bezier))
                {
                    broken++;
                    AddPlace(points, path[i]);
                    AddPlace(points, path[i + 1]);
                    lastDirection = Vector2.zero;
                    sinceLast = KeepMeters;
                    continue;
                }
                float length = Utils.RoughBezierLength2D(bezier.p0, bezier.p1, bezier.p2, bezier.p3);
                if (length < 0.01f)
                {
                    continue;
                }

                for (float d = 0f; d < length; d += SampleMeters)
                {
                    float t = d / length;
                    Vector3 position = Utils.GetPositionAlongBezierCurve(bezier.p0, bezier.p1, bezier.p2, bezier.p3, t);
                    Vector3 tangent = Utils.GetBezierTangent(bezier.p0, bezier.p1, bezier.p2, bezier.p3, t);
                    Vector2 direction = new(tangent.x, tangent.z);
                    if (direction.sqrMagnitude > 0.0001f)
                    {
                        direction.Normalize();
                    }

                    float angle = lastDirection.sqrMagnitude > 0.0001f ? Vector2.Angle(lastDirection, direction) : 0f;
                    if (sinceLast >= KeepMeters || angle >= KeepDegrees)
                    {
                        points.Add(new MapPoint(position.x, position.y, position.z));
                        lastDirection = direction;
                        sinceLast = 0f;
                    }
                    sinceLast += SampleMeters;
                }
            }

            if (TryBezier(network, path[path.Length - 1], path[path.Length - 2], out BezierPath last))
            {
                points.Add(new MapPoint(last.p3.x, last.p3.y, last.p3.z));
            }
            else
            {
                AddPlace(points, path[path.Length - 1]);
            }
            return points;
        }

        private static bool TryBezier(TrafficNetwork network, Vector2Int to, Vector2Int from, out BezierPath bezier)
        {
            try
            {
                bezier = network.GetBezierToOtherEnd(to, from);
                return true;
            }
            catch (Exception)
            {
                bezier = default;
                return false;
            }
        }

        private static void AddPlace(List<MapPoint> points, Vector2Int node)
        {
            if (FleetReader.NodePlace(node, out Vector3 at))
            {
                points.Add(new MapPoint(at.x, at.y, at.z));
            }
        }

        /// <summary>The first streets of a route that no longer exist, by their game number.</summary>
        private static string BrokenNote(Vector2Int[] path)
        {
            SplineComputer[] roads = RoadManager.allRoads;
            List<int> gone = path.Select(p => p.x).Distinct().Where(r => roads == null || r < 0 || r >= roads.Length || roads[r] == null).ToList();
            return gone.Count == 0 ? "every street exists" : "streets gone: " + string.Join(", ", gone.Take(8));
        }
    }
}
