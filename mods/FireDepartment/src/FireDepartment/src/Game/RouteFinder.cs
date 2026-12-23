using System;
using System.Collections.Generic;
using FireDepartment.Core;
using Unity.Mathematics;
using UnityEngine;

namespace FireDepartment.Game
{
    /// <summary>The road route between two lots of the game, with the speed on each point. Main thread only: it reads the traffic network.</summary>
    internal static class RouteFinder
    {
        // Speed of a road that is not known yet, and the least speed of a road (both metres per second).
        private const double UnknownSpeed = 14.0;
        private const double MinSpeed = 5.0;

        // Commute 0: the route of a visit, not of a worker. Emergency true: the game lets an emergency vehicle use the bus lanes.
        private const byte Commute = 0;

        // A road has 10 lanes at most, 5 to 9 on its left side. Both ends of a lane have its number, one of them + 10.
        private const int LanesOfRoad = 10;
        private const int FirstLeftLane = 5;
        private const float NoLane = -99f;

        /// <summary>Route from the access of one lot to the access of the other. Null: a lot is missing or has no road, or there is no way.</summary>
        /// <param name="startLeft">Side of the road where the route must start; null: the game chooses.</param>
        /// <param name="corridor">True: the way between the lanes, for a truck that the cars let pass. False: the way in the lane.</param>
        internal static Route Find(LotUnit from, LotUnit to, bool? startLeft, bool corridor, double row = 0.0)
        {
            return HasRoad(from) && HasRoad(to) ? Find(from.data, to.data, startLeft, corridor, row, null) : null;
        }

        /// <summary>Route from a place on a road leg, for a truck that drives there now. Null: there is no way.</summary>
        /// <param name="metres">Place of the truck on the path of the leg.</param>
        internal static Route FindFrom(RouteLeg leg, double metres, RoadPoint place, LotUnit to, bool corridor, double row)
        {
            if (!HasRoad(to)) return null;
            // The game looks only for a road and a place on it. This lot is in no list of the game.
            float share = Mathf.Clamp01((float)leg.ShareAt(metres));
            var here = new LotData
            {
                accessAllRoadsIndex = leg.Start.x,
                accessSplinePercent = TrafficNetwork.LanePercent(leg.Start, share), // the same step in both directions
                center = new Vector3((float)place.X, (float)place.Y, (float)place.Z),
            };
            return Find(here, to.data, leg.Start.y % LanesOfRoad >= FirstLeftLane, corridor, row, place);
        }

        private static Route Find(LotData from, LotData to, bool? startLeft, bool corridor, double row, RoadPoint? place)
        {
            Vector2Int[] nodes = TrafficNetwork._.PathfindLots(from, to, Commute, startLeft, true);
            if (nodes == null || nodes.Length < 2) return null;

            var curves = new List<Curve>(nodes.Length - 1);
            var legs = new List<RouteLeg>(nodes.Length - 1);
            var sides = new List<double>(nodes.Length - 1);
            double known = double.NaN; // speed of the last road that has one
            for (int i = 0; i + 1 < nodes.Length; i++)
            {
                Vector2Int a = nodes[i], b = nodes[i + 1];
                float length = TrafficNetwork._.GetConnectionDistance(b, out bool outdated, a);
                if (outdated) continue;

                var bezier = TrafficNetwork._.GetBezierToOtherEnd(b, a);
                if (math.lengthsq(bezier.p0) == 0f && math.lengthsq(bezier.p3) == 0f) continue;

                // A road has its own speed (a.x is its number); a junction keeps the speed of the road before it.
                bool onRoad = TrafficManager.IsRoadEdge(a, b);
                if (onRoad && a.x < TrafficNetwork.roadDrivingSpeeds.Length && TrafficNetwork.roadDrivingSpeeds[a.x] > 0f) known = TrafficNetwork.roadDrivingSpeeds[a.x];
                double speed = double.IsNaN(known) ? UnknownSpeed : Math.Max(MinSpeed, known);

                // The first curve starts at the access of the first lot, the last one ends at the access of the second lot.
                float start = i == 0 ? TrafficNetwork.LanePercent(a, from.accessSplinePercent) : 0f;
                float end = i == nodes.Length - 2 ? TrafficNetwork.LanePercent(a, to.accessSplinePercent) : 1f;
                curves.Add(new Curve(Point(bezier.p0), Point(bezier.p1), Point(bezier.p2), Point(bezier.p3), length, start, end, speed));

                var leg = new RouteLeg { Start = a, End = b, OnRoad = onRoad, First = start, Last = end };
                sides.Add(onRoad ? ReadLanes(leg) : double.NaN);
                legs.Add(leg);
            }

            if (curves.Count == 0) return null;
            if (curves.Count == 1 && curves[0].End <= curves[0].Start) return null;

            RoadPath path = PathBuilder.Build(curves, corridor ? sides : null, out double[] speeds, out double[] starts, out double[] shifts, row, place);
            for (int i = 0; i < legs.Count; i++)
            {
                legs[i].From = starts[i];
                legs[i].To = i + 1 < legs.Count ? starts[i + 1] : path.Length;
            }
            return new Route
            {
                Path = path,
                Speeds = new List<double>(speeds),
                Legs = legs,
                Shifts = shifts,
                EndLeft = nodes[nodes.Length - 2].y % LanesOfRoad >= FirstLeftLane,
            };
        }

        // The lanes of the road of a leg and the middle of the corridor. Result: metres from the lane of the route to the corridor.
        private static double ReadLanes(RouteLeg leg)
        {
            RoadMesh mesh = RoadManager.allRoads[leg.Start.x].roadData.RoadMesh();
            int own = leg.End.y % LanesOfRoad;
            double sign = leg.Start.y < LanesOfRoad ? 1.0 : -1.0; // with or against the direction of the road
            bool against = sign < 0.0;
            var lanes = new List<RoadLane>(LanesOfRoad);
            var places = new List<double>(LanesOfRoad);
            for (int i = 0; i < LanesOfRoad && i < mesh.lanesOffset.Length; i++)
            {
                if (mesh.lanesOffset[i] < NoLane || (mesh.lanesCommute[i] != global::Commute.Car && mesh.lanesCommute[i] != global::Commute.Bus)) continue;
                bool laneAgainst = i >= FirstLeftLane && !mesh.OneWay;
                double side = sign * mesh.lanesOffset[i];
                lanes.Add(new RoadLane(new Vector2Int(leg.Start.x, laneAgainst ? i : i + LanesOfRoad), side, laneAgainst == against));
                places.Add(side);
            }
            leg.Lanes = lanes.ToArray();

            double lane = sign * mesh.lanesOffset[own];
            leg.Lane = lane;
            leg.Middle = mesh.lanesCommute[own] == global::Commute.Bus ? lane : Corridor.Middle(lane, places);
            return leg.Middle - lane;
        }

        private static bool HasRoad(LotUnit lot) =>
            lot != null && lot.data != null && !lot.lostRoadAccess && RoadManager._.GetRoad(lot.data.accessAllRoadsIndex) != null;

        private static RoadPoint Point(float3 p) => new RoadPoint(p.x, p.y, p.z);
    }
}
