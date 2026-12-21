using CityAdvisor.src.Core.Transit;
using System;
using System.Collections.Generic;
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

        public IReadOnlyList<TransitLine> ReadLines()
        {
            List<TransitLine> result = new();
            TrafficManager tm = TrafficManager._;
            Vector2Int[][] paths = TrafficManager.allPaths;
            if (tm == null || tm.transitBusLines == null || paths == null)
            {
                return result;
            }

            List<int> ids = new(tm.transitBusLines);
            List<TransitLineStats> raw = new();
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
                        CostPerCommuter = d.costPerCommuter,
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

                Color colour = colours != null && colours.Length > 0 ? colours[TransitTool.GetLineColorIndex(id) % colours.Length] : Color.white;
                result.Add(new TransitLine
                {
                    Id = id,
                    Mode = TransitMode.Bus,
                    Number = i + 1,
                    R = colour.r,
                    G = colour.g,
                    B = colour.b,
                    Points = CachedPoints(id, paths[id]),
                    Stops = stops.TryGetValue(id, out List<MapPoint> s) ? s : new List<MapPoint>(),
                    StopRoads = stopRoadCache != null && stopRoadCache.TryGetValue(id, out List<int> sr) ? sr : new List<int>(),
                    Stats = stats.TryGetValue(id, out TransitLineStats st) ? st : null,
                    Loss = RouteLoss(paths[id]),
                    Route = RouteNodes(paths[id], StopRoadsOf(id)),   // 1.5.0 P5
                });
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
                        edges.Add(new RouteEdge(path[k].x, Utils.OctogonalDistance(nodes[previous].position, nodes[index].position),
                            TrafficNetwork.roadSpeedLimits[path[k].x], congestion[index], nodes[previous].commute));
                    }
                }
                previous = index;
                previousNode = path[k];
            }
            return LineTimeLosses.Of(edges) with { Missed = MissedLanes(path, nodes, congestion) };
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

            List<int> kept = new();
            for (int k = 0; k < path.Length; k++)
            {
                int index = TrafficManager.GetAllNodesIndex(path[k].x, path[k].y);
                if (Valid(index))
                {
                    kept.Add(index);
                }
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
                bool hasLane = false;
                for (int slot = 0; slot < 20 && !hasLane; slot++)
                {
                    hasLane = BusLaneNode(road * 20 + slot);
                }
                if (!hasLane)
                {
                    continue;
                }

                int next = k + 1 < kept.Count ? kept[k + 1] : -1;
                int nextRoad = next >= 0 && next / 20 != road ? next / 20 : -1;
                int before = k >= 2 ? kept[k - 2] : -1;
                int exitEnd = (b % 20) / 10;
                int entryEnd = (a % 20) / 10;
                bool exitOk = nextRoad < 0;
                for (int slot = exitEnd * 10; slot < exitEnd * 10 + 10 && !exitOk; slot++)
                {
                    int n = road * 20 + slot;
                    exitOk = BusLaneNode(n) && Links(n, t => t / 20 == nextRoad);
                }
                bool entryOk = before < 0 || before / 20 == road || Links(before, t => t / 20 == road && BusLaneNode(t) && (t % 20) / 10 == entryEnd);
                MissedLaneReason reason = !exitOk ? MissedLaneReason.Exit : !entryOk ? MissedLaneReason.Entry : MissedLaneReason.Other;

                double meters = Utils.OctogonalDistance(nodes[a].position, nodes[b].position);
                double limit = limits[road];
                double real = meters / Math.Max(limit * congestion[b], 1.0);
                double free = meters / Math.Max(limit, 1.0);
                result.Add(new MissedBusLane(road, meters, Math.Max(real - free, 0.0), nextRoad, reason));
            }
            return result;
        }

        /// <summary>The route points of a line, sampled again only when its path changed.</summary>

        private List<MapPoint> CachedPoints(int id, Vector2Int[] path)
        {
            int signature = PathSignature(path);
            if (lineCache.TryGetValue(id, out CachedLine cached) && cached.Signature == signature)
            {
                return cached.Points;
            }
            List<MapPoint> points = LinePoints(path);
            lineCache[id] = new CachedLine { Signature = signature, Points = points };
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

                    if (!result.TryGetValue(stop.allPathIndex, out List<MapPoint> list))
                    {
                        list = new List<MapPoint>();
                        result[stop.allPathIndex] = list;
                        roadsOf[stop.allPathIndex] = new List<int>();
                    }
                    list.Add(at.Value);
                    roadsOf[stop.allPathIndex].Add(r);
                    if (stop.roadIndex != r)
                    {
                        stale++;
                    }
                }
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

        /// <summary>The route as the game draws it (TransitTool.BuildLinePoints).</summary>
        public static List<MapPoint> LinePoints(Vector2Int[] path)
        {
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
                BezierPath bezier = network.GetBezierToOtherEnd(path[i + 1], path[i]);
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

            BezierPath last = network.GetBezierToOtherEnd(path[path.Length - 1], path[path.Length - 2]);
            Vector3 end = last.p3;
            points.Add(new MapPoint(end.x, end.y, end.z));
            return points;
        }
    }
}
