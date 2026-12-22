using CityAdvisor.src.Core.Transit;
using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;

namespace CityAdvisor.src.Game.Transit
{
    /// <summary>
    /// 1.5.0 P5: copies the game's lane graph (TrafficNetwork CSR, node rules, congestion, zones, speed limits) into a
    /// <see cref="LaneGraph"/>, on the main thread. A copy covers every node (about 163,840 nodes) and is made only when a settled
    /// line is slow, at most once every <see cref="CopyEveryScans"/> scans; between copies the last copy is kept (a stale
    /// congestion is acceptable for a suggestion). Null when no line is slow or the game's data is missing.
    /// </summary>
    public sealed class LaneGraphReader
    {
        /// <summary>At least this many scans between two copies.</summary>
        public const int CopyEveryScans = 5;

        private LaneGraph graph;
        private int scansSinceCopy;

        /// <summary>1.7.0 A2: the graph of the last copy, as it is (no new copy).</summary>
        public LaneGraph Current => graph;

        /// <summary>The graph for this scan, or null when no line is slow. Called on the main thread by the scan job.</summary>
        public LaneGraph Next(IReadOnlyList<TransitLine> lines)
        {
            bool slow = lines != null && lines.Any(l => l?.Stats != null && l.Stats.Speed > 0f && l.Stats.Speed < TransitAdvisor.LineSpeedWarning
                && l.Route != null && l.Route.Count > 0);
            if (!slow)
            {
                return null;
            }

            if (graph == null || scansSinceCopy >= CopyEveryScans)
            {
                graph = Copy() ?? graph;
                scansSinceCopy = 0;
            }
            else
            {
                scansSinceCopy++;
            }
            return graph;
        }

        /// <summary>A fresh copy of the game's graph, or null when the game's arrays are not there.</summary>
        public static LaneGraph Copy()
        {
            try
            {
                TrafficManager tm = TrafficManager._;
                float[] congestion = TrafficManager.allNodeCongestion;
                int[] edgeStart = TrafficNetwork.edgeStart;
                int[] edgeTarget = TrafficNetwork.edgeTarget;
                float[] edgeLength = TrafficNetwork.edgeLength;
                int[] zones = TrafficNetwork.localZones;
                float[] limits = TrafficNetwork.roadSpeedLimits;
                if (tm == null || !TrafficManager.nodeRules.IsCreated || congestion == null || edgeStart == null || edgeTarget == null
                    || edgeLength == null || zones == null || limits == null)
                {
                    return null;
                }

                NativeArray<NodeRule> rules = TrafficManager.nodeRules;
                // The game fills edgeStart only up to RoadManager.nextAvailableRoadIndex × 20 (TrafficNetwork links rebuild); the rest of
                // the array is stale. Past that bound there are no roads, so the copy stops there.
                int nodes = Math.Min(RoadManager.nextAvailableRoadIndex * LaneGraph.SlotsPerRoad,
                    Math.Min(congestion.Length, Math.Min(rules.Length, edgeStart.Length - 1)));
                int edges = Math.Min(edgeStart[nodes], Math.Min(edgeTarget.Length, edgeLength.Length));
                int[] start = new int[nodes + 1];
                for (int i = 0; i <= nodes; i++)
                {
                    start[i] = Math.Min(edgeStart[i], edges);
                }

                int[] target = new int[edges];
                double[] length = new double[edges];
                for (int j = 0; j < edges; j++)
                {
                    target[j] = edgeTarget[j];
                    length[j] = edgeLength[j];
                }

                byte[] commute = new byte[nodes];
                byte[] crossing = new byte[nodes];
                double[] cong = new double[nodes];
                for (int n = 0; n < nodes; n++)
                {
                    NodeRule rule = rules[n];
                    commute[n] = rule.commute;
                    crossing[n] = rule.crossingCost;
                    cong[n] = rule.commute == 2 ? 1f : congestion[n];   // 1.6.0 §1.9.2 rule 7: the game never measures a bus lane again
                }

                double[] speed = new double[limits.Length];
                for (int r = 0; r < limits.Length; r++)
                {
                    speed[r] = limits[r];
                }
                return new LaneGraph(start, target, length, commute, crossing, cong, (int[])zones.Clone(), speed,
                    tm.junctionSeconds, tm.junctionLightSeconds, tm.laneChangeSeconds);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
