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
