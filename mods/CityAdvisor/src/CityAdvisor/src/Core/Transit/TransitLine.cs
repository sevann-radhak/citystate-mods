using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>One transit line: its shape, stops, colour and the game's numbers. No game types.</summary>
    public sealed record TransitLine
    {
        /// <summary>The game's id of the line (the TrafficManager.allPaths index of its route).</summary>
        public int Id { get; init; }

        public TransitMode Mode { get; init; }

        /// <summary>The number the player sees: 1 for the first line of the mode.</summary>
        public int Number { get; init; }

        /// <summary>Line colour, red, green and blue from 0 to 1. The same colour as the game's own line.</summary>
        public float R { get; init; }

        public float G { get; init; }

        public float B { get; init; }

        /// <summary>The route as a polyline.</summary>
        public IReadOnlyList<MapPoint> Points { get; init; } = Array.Empty<MapPoint>();

        /// <summary>The stops of the line.</summary>
        public IReadOnlyList<MapPoint> Stops { get; init; } = Array.Empty<MapPoint>();

        /// <summary>1.4.2 B6: the game's road index of each stop, in the order of <see cref="Stops"/>. Empty when not read.</summary>
        public IReadOnlyList<int> StopRoads { get; init; } = Array.Empty<int>();

        /// <summary>The game's numbers. Null when the game lists do not match.</summary>
        public TransitLineStats Stats { get; init; }

        /// <summary>1.5.0 P3: the time of the route and the streets that lose the most of it (top 3). Null when the route was not read.</summary>
        public LineTimeLoss Loss { get; init; }

        /// <summary>1.5.0 P5: the route as nodes of the lane graph (node = road × 20 + slot), with the stop visits. Empty when not read.</summary>
        public IReadOnlyList<RouteNode> Route { get; init; } = Array.Empty<RouteNode>();


        /// <summary>Lines of another mod: a number made from every point of the route and every stop. 0 for the lines of the game.</summary>
        public int ShapeStamp { get; init; }

        /// <summary>The middle of the route (the box centre), for the camera. Null without points.</summary>
        public MapPoint? Centre
        {
            get
            {
                if (Points.Count == 0)
                {
                    return null;
                }

                float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue, y = 0f;
                foreach (MapPoint p in Points)
                {
                    minX = Math.Min(minX, p.X);
                    maxX = Math.Max(maxX, p.X);
                    minZ = Math.Min(minZ, p.Z);
                    maxZ = Math.Max(maxZ, p.Z);
                    y += p.Y;
                }
                return new MapPoint((minX + maxX) / 2f, y / Points.Count, (minZ + maxZ) / 2f);
            }
        }

        /// <summary>A key that changes when the route or the stops change: the map layer is rebuilt only then.</summary>
        public string ShapeKey => Id + ":" + Number + ":" + Points.Count + ":" + Stops.Count + ":"
            + (Points.Count > 0 ? Points[Points.Count - 1].X.ToString("0", System.Globalization.CultureInfo.InvariantCulture) : "-")
            + (ShapeStamp != 0 ? ":" + ShapeStamp : string.Empty);
    }

    /// <summary>A vehicle on a line, at its place on the map now.</summary>
    public readonly struct TransitVehicle
    {
        public TransitVehicle(int id, int lineId, MapPoint position, bool onRoute)
        {
            Id = id;
            LineId = lineId;
            Position = position;
            OnRoute = onRoute;
        }

        public int Id { get; }

        public int LineId { get; }

        public MapPoint Position { get; }

        /// <summary>True when the vehicle drives the route of its line (not to or from its depot).</summary>
        public bool OnRoute { get; }
    }
}
