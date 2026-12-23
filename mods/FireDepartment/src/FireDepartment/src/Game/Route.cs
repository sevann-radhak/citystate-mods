using System.Collections.Generic;
using FireDepartment.Core;
using UnityEngine;

namespace FireDepartment.Game
{
    /// <summary>A lane for vehicles on a road of a route.</summary>
    internal readonly struct RoadLane
    {
        internal RoadLane(Vector2Int end, double side, bool sameWay)
        {
            End = TrafficManager.GetAllNodesIndex(end.x, end.y);
            Side = side;
            SameWay = sameWay;
        }

        /// <summary>Index of the node where the cars of this lane arrive.</summary>
        internal int End { get; }

        /// <summary>Metres to the right of the middle of the road, seen in the direction of the route.</summary>
        internal double Side { get; }

        /// <summary>The cars drive in the direction of the route.</summary>
        internal bool SameWay { get; }
    }

    /// <summary>A piece of a route: one road, or the way over one junction.</summary>
    internal sealed class RouteLeg
    {
        internal Vector2Int Start, End;
        internal bool OnRoad;
        internal double From, To;       // metres on the path of the route
        internal double First, Last;    // used part of the lane, 0 to 1
        internal double Lane;           // the lane of the route, as RoadLane.Side
        internal double Middle;         // middle of the corridor of the truck, as RoadLane.Side
        internal RoadLane[] Lanes;      // of the road; null for a junction

        /// <summary>Metres on the path for a place on a lane of this road (0 to 1 in the direction of the route).</summary>
        internal double At(double share) => From + (share - First) / (Last - First) * (To - From);

        /// <summary>Place on the lane (0 to 1 in the direction of the route) for metres on the path.</summary>
        internal double ShareAt(double metres) => First + (metres - From) / (To - From) * (Last - First);
    }

    /// <summary>A way over the roads between two lots.</summary>
    internal sealed class Route
    {
        internal RoadPath Path;
        internal List<double> Speeds;
        internal List<RouteLeg> Legs;
        internal double[] Shifts;       // metres to the right of the lane, for each point of the path

        /// <summary>Side of the road where the route ends: a next route that starts there needs no U-turn.</summary>
        internal bool EndLeft;

        /// <summary>Metres to the right of the lane at a distance on the path.</summary>
        internal double ShiftAt(double metres)
        {
            int low = 0, high = Path.Count - 1;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (Path.DistanceOf(middle) <= metres) low = middle;
                else high = middle - 1;
            }
            return Shifts[low];
        }
    }
}
