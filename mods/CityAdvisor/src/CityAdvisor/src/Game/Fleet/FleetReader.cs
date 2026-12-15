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

        private readonly List<int> slots = new();

        /// <summary>Vehicles of the last read left out: no place written yet, or a stale slot.</summary>
        public int Skipped { get; private set; }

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

        /// <summary>True when the traffic job does not write the agents now: they can be read safely.</summary>
        public static bool CanRead()
        {
            TrafficManager tm = TrafficManager._;
            return tm != null && TrafficManager.allAgents.IsCreated && tm.dataHandle.IsCompleted;
        }

        /// <summary>
        /// The vehicles of the given lots, every slot with a vehicle (also parked ones). Call only when
        /// <see cref="CanRead"/> is true. <paramref name="busLines"/> are the ids of the bus lines (allPaths indexes).
        /// </summary>
        public List<VehicleSnapshot> Read(IEnumerable<int> lots, ICollection<int> busLines)
        {
            List<VehicleSnapshot> result = new();
            Skipped = 0;
            NativeArray<TrafficAgent> agents = TrafficManager.allAgents;
            int read = 0;
            foreach (int lotIndex in lots)
            {
                LotUnit lu = GameServices.LotAt(lotIndex);
                if (lu?.data == null)
                {
                    continue;
                }

                slots.Clear();
                LotHousehold[] list = IsDepot(lu) ? lu.data.households : lu.data.serviceFleet;
                if (list == null)
                {
                    continue;
                }

                for (int k = 0; k < list.Length; k++)
                {
                    slots.Add(list[k].allAgentsIndex);
                }

                foreach (int index in slots)
                {
                    if (index < 0 || index >= agents.Length || ++read > MaxSlots)
                    {
                        continue;
                    }

                    TrafficAgent agent = agents[index];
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

                    int line = kind.Value == FleetKind.Bus && busLines != null && busLines.Contains(agent.pathIndex) ? agent.pathIndex : -1;
                    float heading = agent.rotation.eulerAngles.y;
                    result.Add(new VehicleSnapshot(index, kind.Value, lotIndex, p.x, p.y, p.z, heading, StateOf(agent.state), agent.speed, line));
                }
            }
            return result;
        }

        /// <summary>One agent, for the log of the position check: its speed values.</summary>
        public static string Describe(int index)
        {
            NativeArray<TrafficAgent> agents = TrafficManager.allAgents;
            if (!agents.IsCreated || index < 0 || index >= agents.Length)
            {
                return "-";
            }

            TrafficAgent a = agents[index];
            System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
            return "type=" + a.agentTypeIndex + " state=" + a.state + " allAgentsIndex=" + a.allAgentsIndex + " speed=" + a.speed.ToString("0.00", inv)
                + " maxSpeed=" + a.maxSpeed.ToString("0.00", inv) + " path=" + a.pathIndex;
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
        /// Parked, Empty, Outdated and Local are off the road. On the road: Active, AtRedLight, WaitingAtStop,
        /// AtTransitStop, RoadsidePause and RidingTransit.
        /// </summary>
        private static VehicleState StateOf(AgentState state)
        {
            switch (state)
            {
                case AgentState.Parked:
                case AgentState.Empty:
                case AgentState.Outdated:
                case AgentState.Local:
                    return VehicleState.Parked;
                case AgentState.AtTransitStop:
                case AgentState.WaitingAtStop:
                    return VehicleState.AtStop;
                case AgentState.AtRedLight:
                case AgentState.RoadsidePause:
                    return VehicleState.Waiting;
                default:
                    return VehicleState.Moving;
            }
        }

        /// <summary>A bus depot keeps its buses in households; every other service in serviceFleet.</summary>
        private static bool IsDepot(LotUnit lu)
        {
            return lu.estate == EstateType.TRA || lu.serviceType == ServiceType.Depot;
        }
    }
}
