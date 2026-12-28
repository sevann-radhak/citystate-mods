using CityAdvisor.src.Core.Fleet;
using CityAdvisor.src.Core.Transit;
using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace CityAdvisor.src.Game.Fleet
{
    /// <summary>
    /// Reads the vehicles of buildings from the game. Every vehicle is in TrafficManager.allAgents; a building finds
    /// its own by slot: bus depots (TRA) in lu.data.households, the other services in lu.data.serviceFleet
    /// (TrafficManager.ManageServiceFleets), each slot with allAgentsIndex (below 0 = no vehicle yet). The fleet comes
    /// from the agent type (18 bus, 19 school bus, 20 ambulance, 21 garbage truck, 22 police). The place is
    /// TrafficAgent.lanePosition and rotation, the same values the game draws the vehicle from (VPIGAgentManager).
    /// Only the agents of the slots are copied, never the whole array, and only after the traffic job is done.
    /// </summary>
    public sealed class FleetReader
    {
        /// <summary>Most slots read in one call: a safety stop for very large cities.</summary>
        public const int MaxSlots = 6000;

        private const int RoadSamples = 8;

        // The request: the slots of the buildings the map shows, made on the main thread (managed data).
        private readonly List<int> requestLot = new();
        private readonly List<int> requestSlot = new();
        private bool requested;

        // The copy: the agents of those slots, made inside SGModAPI.TrafficUpdated, when the traffic jobs are done. Reused; never shrunk.
        private TrafficAgent[] copy = new TrafficAgent[256];
        private int[] copyLot = new int[256];
        private int[] copySlot = new int[256];
        private int copyCount;
        private bool copyReady;

        /// <summary>Vehicles of the last read left out: no place written yet, or a stale slot.</summary>
        public int Skipped { get; private set; }

        /// <summary>True while a request waits for the next TrafficUpdated.</summary>
        public bool IsRequested => requested;

        /// <summary>True when a copy of the agents is ready to be built into vehicles.</summary>
        public bool HasCopy => copyReady;

        /// <summary>The copy was built into vehicles: it is not built again. It stays in memory for <see cref="Describe"/> until the next request.</summary>
        public void MarkBuilt()
        {
            copyReady = false;
        }

        private bool ownIndexKept;   // An agent was seen with allAgentsIndex equal to its slot: the game keeps that field

        /// <summary>
        /// A slot is stale when the agent it points to knows a different index of its own. Used only after an agent was
        /// seen with its own index in the field (the game keeps it); before that, nothing is stale.
        /// </summary>
        private bool StaleSlot(int slot, int agentIndex)
        {
            if (slot > 0 && agentIndex == slot)
            {
                ownIndexKept = true;
                return false;
            }
            return ownIndexKept && agentIndex != slot;
        }

        /// <summary>
        /// Asks for the vehicles of the given lots, every slot with a vehicle (also parked ones). Main thread, any time: it reads only the
        /// lots' own lists. The agents are copied by <see cref="CopyAgents"/> at the next SGModAPI.TrafficUpdated (the only moment the
        /// traffic jobs do not write them), and <see cref="Build"/> makes the vehicles from the copy.
        /// </summary>
        public void Request(IEnumerable<int> lots)
        {
            requestLot.Clear();
            requestSlot.Clear();
            copyReady = false;
            foreach (int lotIndex in lots)
            {
                LotUnit lu = GameServices.LotAt(lotIndex);
                if (lu?.data == null)
                {
                    continue;
                }

                LotHousehold[] list = IsDepot(lu) ? lu.data.households : lu.data.serviceFleet;
                if (list == null)
                {
                    continue;
                }

                for (int k = 0; k < list.Length; k++)
                {
                    int slot = list[k].allAgentsIndex;
                    if (slot < 0)
                    {
                        continue;
                    }
                    if (requestSlot.Count >= MaxSlots)
                    {
                        break;
                    }

                    requestLot.Add(lotIndex);
                    requestSlot.Add(slot);
                }
            }
            requested = true;
        }

        /// <summary>Forgets the request and the copy (a city unloads).</summary>
        public void Clear()
        {
            requested = false;
            copyReady = false;
            copyCount = 0;
            requestLot.Clear();
            requestSlot.Clear();
        }

        /// <summary>
        /// Call from SGModAPI.TrafficUpdated, on the main thread, every frame: it does nothing without a request. Copies the agent of each
        /// requested slot into the reused buffer (a struct: a copy) and never touches the other agents. No allocation after the buffers have grown.
        /// </summary>
        public void CopyAgents()
        {
            if (!requested)
            {
                return;
            }

            TrafficManager tm = TrafficManager._;
            if (tm == null || !TrafficManager.allAgents.IsCreated)
            {
                return;   // Not yet: the request stays
            }

            NativeArray<TrafficAgent> agents = TrafficManager.allAgents;
            int n = requestSlot.Count;
            if (copy.Length < n)
            {
                int size = Math.Max(n, copy.Length * 2);
                Array.Resize(ref copy, size);
                Array.Resize(ref copyLot, size);
                Array.Resize(ref copySlot, size);
            }

            int count = 0;
            int length = agents.Length;
            for (int k = 0; k < n; k++)
            {
                int slot = requestSlot[k];
                if (slot < 0 || slot >= length)
                {
                    continue;
                }

                copy[count] = agents[slot];
                copyLot[count] = requestLot[k];
                copySlot[count] = slot;
                count++;
            }
            copyCount = count;
            requested = false;
            copyReady = true;
        }

        /// <summary>
        /// The vehicles of the copy. <paramref name="busLines"/> are the ids of the bus lines (allPaths indexes). Reads no game data except
        /// the copy, so it can run at any time of the frame. The copy stays for <see cref="Describe"/> until the next request.
        /// </summary>
        public List<VehicleSnapshot> Build(ICollection<int> busLines)
        {
            List<VehicleSnapshot> result = new(copyCount);
            Skipped = 0;
            for (int k = 0; k < copyCount; k++)
            {
                TrafficAgent agent = copy[k];
                int index = copySlot[k];
                int lotIndex = copyLot[k];
                FleetKind? kind = FleetKinds.FromAgentType(agent.agentTypeIndex);
                float3 p = agent.lanePosition;
                if (!kind.HasValue)
                {
                    continue;   // Unknown agent types are ignored
                }
                if (!VehiclePositionCheck.IsValidPosition(p.x, p.y, p.z) || StaleSlot(index, agent.allAgentsIndex))
                {
                    Skipped++;   // Not placed yet, or the slot points to an agent that is now another one
                    continue;
                }

                // TrafficAgent.pathIndex is the step along the route, not the route: the route is allPaths[workPathIndex]
                // while goingToWork, else allPaths[homePathIndex] (TrafficAgent.GetNode, Census.DrawPath). A bus on a
                // line has the line id in both (TrafficManager.ManageBusLines).
                int route = RouteIdOf(agent);
                int line = kind.Value == FleetKind.Bus && busLines != null && busLines.Contains(route) ? route : -1;
                float heading = agent.rotation.eulerAngles.y;
                VehicleState state = VehicleStates.Map((byte)agent.state, route, agent.speed);
                result.Add(new VehicleSnapshot(index, kind.Value, lotIndex, p.x, p.y, p.z, heading, state, agent.speed, line, route, agent.pathIndex));
            }
            return result;
        }

        /// <summary>The allPaths index of the route an agent drives now, as TrafficAgent.GetNode reads it.</summary>
        private static int RouteIdOf(TrafficAgent agent)
        {
            return agent.goingToWork ? agent.workPathIndex : agent.homePathIndex;
        }

        /// <summary>One agent of the last copy, for the log of the position check: its speed values. "-" when it is not in the copy.</summary>
        public string Describe(int index)
        {
            for (int k = 0; k < copyCount; k++)
            {
                if (copySlot[k] != index)
                {
                    continue;
                }

                TrafficAgent a = copy[k];
                System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
                return "type=" + a.agentTypeIndex + " state=" + a.state + " allAgentsIndex=" + a.allAgentsIndex + " speed=" + a.speed.ToString("0.00", inv)
                    + " maxSpeed=" + a.maxSpeed.ToString("0.00", inv) + " route=" + RouteIdOf(a) + " step=" + a.pathIndex;
            }
            return "-";
        }

        /// <summary>The roads as polylines on their centre lines, for the position check. Read once.</summary>
        public static List<RoadShape> ReadRoads()
        {
            List<RoadShape> result = new();
            SplineComputer[] roads = RoadManager.allRoads;
            if (roads == null)
            {
                return result;
            }

            foreach (SplineComputer road in roads)
            {
                if (road == null)
                {
                    continue;
                }

                try
                {
                    Utils.SplineToBezierPoints(road, out Vector3 p0, out Vector3 p1, out Vector3 p2, out Vector3 p3);
                    List<MapPoint> points = new(RoadSamples + 1);
                    for (int i = 0; i <= RoadSamples; i++)
                    {
                        Vector3 p = Utils.GetPositionAlongBezierCurve(p0, p1, p2, p3, i / (float)RoadSamples);
                        points.Add(new MapPoint(p.x, p.y, p.z));
                    }
                    result.Add(new RoadShape(points, road.roadData != null ? road.roadData.halfSize : 4f));
                }
                catch (Exception)
                {
                    // A road without a shape is left out.
                }
            }
            return result;
        }

        /// <summary>
        /// The part of a vehicle's route still ahead of it (SPEC v8.8.1): from the vehicle, along the step it drives now
        /// (node <paramref name="step"/> - 1 to node <paramref name="step"/>), then the next steps to the end, in the
        /// order of allPaths[<paramref name="route"/>]. Each step is the game's curve (TrafficNetwork.GetBezierToOtherEnd
        /// (next, this), as Census.DrawPath); a step without one is a straight line between its node places.
        /// <paramref name="how"/> says what was used, for Player.log. Empty when the route is unknown.
        /// </summary>
        public static List<MapPoint> RouteOf(int route, int step, MapPoint vehicle, out string how)
        {
            Vector2Int[][] paths = TrafficManager.allPaths;
            if (paths == null || route < 0 || route >= paths.Length || paths[route] == null || paths[route].Length < 2)
            {
                how = "no path";
                return new List<MapPoint>();
            }

            Vector2Int[] path = paths[route];
            int first = Mathf.Clamp(step, 1, path.Length - 1);
            TrafficNetwork network = TrafficNetwork._;
            int curves = 0, straight = 0, missing = 0;
            string error = null;
            List<MapPoint> current = new(), rest = new();
            for (int i = first - 1; i < path.Length - 1; i++)
            {
                List<MapPoint> into = i == first - 1 ? current : rest;
                bool done = false;
                if (network != null)
                {
                    try
                    {
                        BezierPath bezier = network.GetBezierToOtherEnd(path[i + 1], path[i]);
                        float length = Utils.RoughBezierLength2D(bezier.p0, bezier.p1, bezier.p2, bezier.p3);
                        if (length >= 0.01f && Valid(bezier.p0) && Valid(bezier.p3))
                        {
                            int steps = Mathf.Clamp(Mathf.CeilToInt(length / RouteStepMeters), 2, 64);
                            for (int k = 0; k <= steps; k++)
                            {
                                Add(into, Utils.GetPositionAlongBezierCurve(bezier.p0, bezier.p1, bezier.p2, bezier.p3, k / (float)steps));
                            }
                            curves++;
                            done = true;
                        }
                    }
                    catch (Exception e)
                    {
                        error ??= e.GetType().Name + ": " + e.Message;
                    }
                }
                if (!done)
                {
                    bool a = NodePlace(path[i], out Vector3 from), b = NodePlace(path[i + 1], out Vector3 to);
                    if (a)
                    {
                        Add(into, from);
                    }
                    if (b)
                    {
                        Add(into, to);
                    }
                    if (a && b)
                    {
                        straight++;
                    }
                    else
                    {
                        missing++;
                    }
                }
            }

            List<MapPoint> points = RouteTrim.FromVehicle(vehicle, current, rest);
            how = "route=" + route + " step=" + step + "/" + path.Length + " curves=" + curves + " straight=" + straight + " missing=" + missing
                + " points=" + points.Count + (error != null ? " error=" + error : string.Empty);
            return points;
        }

        private const float RouteStepMeters = 8f;

        private static bool Valid(Vector3 p)
        {
            return VehiclePositionCheck.IsValidPosition(p.x, p.y, p.z);
        }

        /// <summary>The place of a node of a route, or false when its street is gone.</summary>
        internal static bool NodePlace(Vector2Int data, out Vector3 at)
        {
            at = default;
            try
            {
                TrafficNode node = RoadManager.TrafficNode(data);
                if (!node.exists || !Valid(node.position))
                {
                    return false;
                }

                at = node.position;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Adds a point, but not one on the last point (less than 0.5 m away).</summary>
        private static void Add(List<MapPoint> points, Vector3 p)
        {
            if (points.Count > 0)
            {
                MapPoint last = points[points.Count - 1];
                float dx = last.X - p.x, dz = last.Z - p.z;
                if ((dx * dx) + (dz * dz) < 0.25f)
                {
                    return;
                }
            }
            points.Add(new MapPoint(p.x, p.y, p.z));
        }

        /// <summary>Most metres between the end of a route and the entrance of the lot it goes to.</summary>
        public const float DestinationLotMeters = 80f;

        /// <summary>
        /// The lot at the end of a vehicle's route. The game gives no lot for the route, so the mod looks for it: the
        /// lots that enter from the road of the last node (LotData.accessAllRoadsIndex), and of them the one whose
        /// entrance (accessSplinePercent on that road) is nearest to the node. Without one there, the lot with the
        /// nearest centre within <see cref="DestinationLotMeters"/>. -1 when none is found.
        /// </summary>
        public static int DestinationLotOf(int pathIndex)
        {
            Vector2Int[][] paths = TrafficManager.allPaths;
            LotUnit[] lots = LotManager.lots;
            if (lots == null || paths == null || pathIndex < 0 || pathIndex >= paths.Length || paths[pathIndex] == null || paths[pathIndex].Length == 0)
            {
                return -1;
            }

            try
            {
                Vector2Int[] path = paths[pathIndex];
                TrafficNode node = RoadManager.TrafficNode(path[path.Length - 1]);
                if (!node.exists)
                {
                    return -1;
                }

                Vector3 at = node.position;
                int road = node.allRoadsIndex;
                SplineComputer[] roads = RoadManager.allRoads;
                SplineComputer spline = roads != null && road >= 0 && road < roads.Length ? roads[road] : null;
                bool hasCurve = false;
                Vector3 p0 = default, p1 = default, p2 = default, p3 = default;
                if (spline != null)
                {
                    Utils.SplineToBezierPoints(spline, out p0, out p1, out p2, out p3);
                    hasCurve = true;
                }

                int best = -1, nearest = -1;
                float bestSqr = DestinationLotMeters * DestinationLotMeters, nearestSqr = bestSqr;
                for (int i = 0; i < lots.Length; i++)
                {
                    LotUnit lu = lots[i];
                    if (lu?.data == null)
                    {
                        continue;
                    }

                    Vector3 centre = lu.data.center;
                    float d = Sqr2D(centre, at);
                    if (d < nearestSqr)
                    {
                        nearestSqr = d;
                        nearest = i;
                    }
                    if (lu.data.accessAllRoadsIndex == road)
                    {
                        Vector3 entrance = hasCurve
                            ? Utils.GetPositionAlongBezierCurve(p0, p1, p2, p3, Mathf.Clamp01(lu.data.accessSplinePercent))
                            : centre;
                        float e = Sqr2D(entrance, at);
                        if (e < bestSqr)
                        {
                            bestSqr = e;
                            best = i;
                        }
                    }
                }
                return best >= 0 ? best : nearest;
            }
            catch (Exception)
            {
                return -1;
            }
        }

        /// <summary>The game's text key of the lot's type (EstateUtils.GetEstateLocKey). Null when unknown.</summary>
        public static string LotTypeKey(int lotIndex)
        {
            LotUnit lu = GameServices.LotAt(lotIndex);
            if (lu?.data == null)
            {
                return null;
            }

            try
            {
                return EstateUtils.GetEstateLocKey(lu);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>The centre of a lot. Null when the lot is gone.</summary>
        public static MapPoint? LotCentre(int lotIndex)
        {
            LotUnit lu = GameServices.LotAt(lotIndex);
            if (lu?.data == null)
            {
                return null;
            }

            Vector3 c = lu.data.center;
            return Valid(c) ? new MapPoint(c.x, c.y, c.z) : (MapPoint?)null;
        }

        private static float Sqr2D(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (dx * dx) + (dz * dz);
        }

        /// <summary>
        /// The end of a vehicle's route: the last node of allPaths[pathIndex], placed with RoadManager.TrafficNode.
        /// Null when the route is null or empty, or the node does not exist.
        /// </summary>
        public static MapPoint? DestinationOf(int pathIndex)
        {
            Vector2Int[][] paths = TrafficManager.allPaths;
            if (paths == null || pathIndex < 0 || pathIndex >= paths.Length || paths[pathIndex] == null || paths[pathIndex].Length == 0)
            {
                return null;
            }

            try
            {
                Vector2Int[] path = paths[pathIndex];
                TrafficNode node = RoadManager.TrafficNode(path[path.Length - 1]);
                if (!node.exists)
                {
                    return null;
                }

                Vector3 p = node.position;
                return VehiclePositionCheck.IsValidPosition(p.x, p.y, p.z) ? new MapPoint(p.x, p.y, p.z) : (MapPoint?)null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>A bus depot keeps its buses in households; every other service in serviceFleet.</summary>
        private static bool IsDepot(LotUnit lu)
        {
            return lu.estate == EstateType.TRA || lu.serviceType == ServiceType.Depot;
        }
    }
}
