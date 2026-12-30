using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>What a line of another mod does now.</summary>
    public enum OutsideLineState
    {
        /// <summary>Also the state for a text that this version does not know.</summary>
        Paused,
        Running,

        /// <summary>No way on the water between the piers.</summary>
        NoRoute,
    }

    /// <summary>One stop (a pier) of a line of another mod. A number that the mod does not give is null, never 0.</summary>
    public sealed record OutsideStop
    {
        public int Id { get; init; }
        public string Name { get; init; }
        public MapPoint At { get; init; }

        /// <summary>False: no street reaches the stop. Null: not told.</summary>
        public bool? Connected { get; init; }

        /// <summary>False: the stop is closed. Null: not told.</summary>
        public bool? Open { get; init; }

        /// <summary>2.5.1: people at this stop now. Null: not told.</summary>
        public int? Waiting { get; init; }
    }

    /// <summary>
    /// A transit line of another mod (a ferry line). It is not in the list of the game's lines: the bus rules read streets, lanes and
    /// buses, and a ferry has none of them. <see cref="Shape"/> is what the map draws. A number that the mod does not give is null.
    /// </summary>
    public sealed record OutsideLine
    {
        /// <summary>"mod ID:line id". It stays the same after a save and a load: the cards use it.</summary>
        public string Key { get; init; }

        /// <summary>
        /// The key and the two ends of the route. The ferry mod can give the id of a removed line to a new one: what the advisor remembers
        /// of a line is kept under this text, so a new line starts with no past.
        /// </summary>
        public string MemoryKey
        {
            get
            {
                IReadOnlyList<MapPoint> ends = Shape.Points.Count > 0 ? Shape.Points : Shape.Stops;
                MapPoint a = ends[0], b = ends[ends.Count - 1];
                return Key + FormattableString.Invariant($"@{a.X:0},{a.Z:0}/{b.X:0},{b.Z:0}");
            }
        }

        public string ModId { get; init; }
        public OutsideLineState State { get; init; }

        /// <summary>The player removed the line and the last boats finish. No cards.</summary>
        public bool Closing { get; init; }

        /// <summary>The name the player gave, without tags. Null: the line shows its number.</summary>
        public string Name { get; init; }

        /// <summary>2.5.1: the name of the model or style the mod gives, in its own language. Null: not told (the mod's "style" id is never shown).</summary>
        public string StyleName { get; init; }

        /// <summary>2.5.1: the reason the mod gives for the line, in the player's language, at most 120 letters. Shown when your mod sends it. Null: the mod gives none.</summary>
        public string ReasonText { get; init; }

        /// <summary>Route, stops and colour for the map. Its Id is a number of this session (<see cref="OutsideTransit.FirstId"/> or more).</summary>
        public TransitLine Shape { get; init; }

        public IReadOnlyList<OutsideStop> Stops { get; init; } = Array.Empty<OutsideStop>();

        /// <summary>The last monthly count. Null before the first count after a load.</summary>
        public int? Riders { get; init; }

        /// <summary>People now: at the piers, and on the boats.</summary>
        public int? Waiting { get; init; }
        public int? OnBoard { get; init; }
        public int? Vehicles { get; init; }
        public int? Capacity { get; init; }
        public double? Cost { get; init; }
        public double? Income { get; init; }
        public bool Free { get; init; }
        public double? IntervalSeconds { get; init; }
        public double? LengthMeters { get; init; }
    }
}
