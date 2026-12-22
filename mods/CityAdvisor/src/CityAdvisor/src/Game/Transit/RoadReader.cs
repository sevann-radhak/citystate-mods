using CityAdvisor.src.Core.Transit;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace CityAdvisor.src.Game.Transit
{
    /// <summary>
    /// Reads the roads for the bus advice (SPEC 1.2.1, A1). Static facts (shape, lanes, one-way, bus lane, speed
    /// limit) are read once and cached; call <see cref="Invalidate"/> when the road network changes. Flow and volume
    /// are read at every call from float arrays (cheap). Call it on the main thread, once per scan, never per frame.
    /// Every read is guarded: a road that fails is left out, a missing value gives a safe default.
    /// </summary>
    public sealed class RoadReader
    {
        private const int SideLanes = 5;          // RoadMesh.lanesOffset: 0..4 one way, 5..9 the other
        private const float NoLane = -99f;        // lanesOffset below this: the lane does not exist

        private List<RoadSnapshot> cache;
        private int cachedRoadCount = -1;
        private int cachedLinks = int.MinValue;

        /// <summary>Forgets the static road facts. Call it on RoadNetworkChanged.</summary>
        public void Invalidate()
        {
            cache = null;
            cachedRoadCount = -1;
        }

        /// <summary>TrafficNetwork.congestionPassesSinceLoad. 0 when it cannot be read.</summary>
        public static int CongestionPassesSinceLoad
        {
            get
            {
                try { return TrafficNetwork.congestionPassesSinceLoad; }
                catch (Exception) { return 0; }
            }
        }

        /// <summary>TrafficManager.busStopWalkingReach (400 by default).</summary>
        public static float BusStopWalkingReach
        {
            get
            {
                try
                {
                    TrafficManager tm = TrafficManager._;
                    return tm != null && tm.busStopWalkingReach > 0f ? tm.busStopWalkingReach : TransitAdvisor.DefaultReachMeters;
                }
                catch (Exception) { return TransitAdvisor.DefaultReachMeters; }
            }
        }

        /// <summary>TrafficManager.maxWalkingDistance (1500 by default).</summary>
        public static float MaxWalkingDistance
        {
            get
            {
                try
                {
                    TrafficManager tm = TrafficManager._;
                    return tm != null && tm.maxWalkingDistance > 0f ? tm.maxWalkingDistance : 1500f;
                }
                catch (Exception) { return 1500f; }
            }
        }

        /// <summary>Budget.WageIndex(). 1 when it cannot be read.</summary>
        public static float WageIndex
        {
            get
            {
                try
                {
                    Budget budget = Budget._;
                    float w = budget != null ? budget.WageIndex() : 1f;
                    return w > 0f ? w : 1f;
                }
                catch (Exception) { return 1f; }
            }
        }

        /// <summary>The roads with their flow and volume of now. Empty when the game has no roads yet.</summary>
        public IReadOnlyList<RoadSnapshot> Read()
        {
            SplineComputer[] roads = RoadManager.allRoads;
            if (roads == null)
            {
                return Array.Empty<RoadSnapshot>();
            }

            // 1.5.0: a road rebuilt in place (a bus lane added) keeps its index and the array its length; the game's links version
            // changes on every rebuild of the network, so the lanes are read again then.
            int links = TrafficNetwork.linksVersion;
            if (cache == null || cachedRoadCount != roads.Length || cachedLinks != links)
            {
                cache = ReadStatic(roads);
                cachedRoadCount = roads.Length;
                cachedLinks = links;
            }

            float[] flows = TrafficNetwork.roadFlows;
            List<RoadSnapshot> result = new(cache.Count);
            foreach (RoadSnapshot road in cache)
            {
                float flow = flows != null && road.Index >= 0 && road.Index < flows.Length ? flows[road.Index] : 1f;
                float volume = 0f;
                try
                {
                    SplineComputer spline = road.Index < roads.Length ? roads[road.Index] : null;
                    volume = spline != null && spline.roadData != null ? spline.roadData.pollutionEmitted : 0f;
                }
                catch (Exception)
                {
                    // Volume only breaks ties.
                }
                result.Add(road with { Flow = flow, Volume = volume });
            }
            return result;
        }

        private static List<RoadSnapshot> ReadStatic(SplineComputer[] roads)
        {
            List<RoadSnapshot> result = new(roads.Length);
            for (int i = 0; i < roads.Length; i++)
            {
                SplineComputer road = roads[i];
                if (road == null || road.roadData == null)
                {
                    continue;
                }

                try
                {
                    RoadData data = road.roadData;
                    Utils.SplineToBezierPoints(road, out Vector3 p0, out Vector3 p1, out Vector3 p2, out Vector3 p3);
                    Vector3 mid = Utils.GetPositionAlongBezierCurve(p0, p1, p2, p3, 0.5f);
                    int carLanes = 0;
                    bool busLane = false;
                    bool oneWay = false;
                    bool highway = false;
                    bool lanesKnown = false;
                    RoadMesh mesh = data.RoadMesh();
                    if (mesh != null)
                    {
                        oneWay = mesh.OneWay;
                        highway = mesh.sidewalkType == SidewalkType.Highspeed;
                        busLane = mesh.sidewalkType == SidewalkType.BusLane;
                        if (mesh.lanesOffset != null && mesh.lanesCommute != null)
                        {
                            lanesKnown = true;
                            int count = Math.Min(mesh.lanesOffset.Length, mesh.lanesCommute.Length);
                            for (int l = 0; l < count; l++)
                            {
                                if (mesh.lanesOffset[l] <= NoLane)
                                {
                                    continue;
                                }
                                if (mesh.lanesCommute[l] == Commute.Car)
                                {
                                    carLanes++;
                                }
                                else if (mesh.lanesCommute[l] == Commute.Bus)
                                {
                                    busLane = true;
                                }
                            }
                        }
                    }

                    result.Add(new RoadSnapshot
                    {
                        Index = i,
                        Start = new MapPoint(p0.x, p0.y, p0.z),
                        Mid = new MapPoint(mid.x, mid.y, mid.z),
                        End = new MapPoint(p3.x, p3.y, p3.z),
                        LengthMeters = data.splineLength,
                        OneWay = oneWay,
                        CarLanes = carLanes,
                        HasBusLane = busLane,
                        SpeedLimit = data.speedLimit,
                        IsHighway = highway,
                        IsPedestrian = lanesKnown && carLanes == 0 && !busLane,
                    });
                }
                catch (Exception)
                {
                    // A road that cannot be read is left out.
                }
            }
            return result;
        }
    }
}
