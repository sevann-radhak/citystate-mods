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

        /// <summary>
        /// Route from the access of one lot to the access of the other. <paramref name="speeds"/> has one speed for each point.
        /// Null: a lot is missing or has no road, or the game finds no way.
        /// </summary>
        /// <param name="startLeft">Side of the road where the route must start; null: the game chooses.</param>
        /// <param name="endLeft">Side of the road where the route ends: a next route that starts there needs no U-turn.</param>
        internal static RoadPath Find(LotUnit from, LotUnit to, bool? startLeft, out List<double> speeds, out bool endLeft)
        {
            speeds = null;
            endLeft = false;
            if (!HasRoad(from) || !HasRoad(to)) return null;

            Vector2Int[] nodes = TrafficNetwork._.PathfindLots(from.data, to.data, Commute, startLeft, true);
            if (nodes == null || nodes.Length < 2) return null;

            endLeft = nodes[nodes.Length - 2].y % LanesOfRoad >= FirstLeftLane;
            var curves = new List<Curve>(nodes.Length - 1);
            double known = double.NaN; // speed of the last road that has one
            for (int i = 0; i + 1 < nodes.Length; i++)
            {
                Vector2Int a = nodes[i], b = nodes[i + 1];
                float length = TrafficNetwork._.GetConnectionDistance(b, out bool outdated, a);
                if (outdated) continue;

                var bezier = TrafficNetwork._.GetBezierToOtherEnd(b, a);
                if (math.lengthsq(bezier.p0) == 0f && math.lengthsq(bezier.p3) == 0f) continue;

                // A road has its own speed (a.x is its number); a junction keeps the speed of the road before it.
                bool onRoad = a.x == b.x && a.x >= 0 && a.x < TrafficNetwork.roadDrivingSpeeds.Length;
                if (onRoad && TrafficNetwork.roadDrivingSpeeds[a.x] > 0f) known = TrafficNetwork.roadDrivingSpeeds[a.x];
                double speed = double.IsNaN(known) ? UnknownSpeed : Math.Max(MinSpeed, known);

                // The first curve starts at the access of the first lot, the last one ends at the access of the second lot.
                float start = i == 0 ? TrafficNetwork.LanePercent(a, from.data.accessSplinePercent) : 0f;
                float end = i == nodes.Length - 2 ? TrafficNetwork.LanePercent(a, to.data.accessSplinePercent) : 1f;
                curves.Add(new Curve(Point(bezier.p0), Point(bezier.p1), Point(bezier.p2), Point(bezier.p3), length, start, end, speed));
            }

            if (curves.Count == 0) return null;
            if (curves.Count == 1 && curves[0].End <= curves[0].Start) return null;

            RoadPath path = PathBuilder.Build(curves, out double[] array);
            speeds = new List<double>(array);
            return path;
        }

        private static bool HasRoad(LotUnit lot) =>
            lot != null && lot.data != null && !lot.lostRoadAccess && RoadManager._.GetRoad(lot.data.accessAllRoadsIndex) != null;

        private static RoadPoint Point(float3 p) => new RoadPoint(p.x, p.y, p.z);
    }
}
