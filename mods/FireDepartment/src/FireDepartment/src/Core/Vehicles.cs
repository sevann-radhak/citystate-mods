using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>What a fire is like, for the choice of vehicles.</summary>
    public readonly struct FireCall
    {
        public FireCall(BuildingKind kind, int floors, int engines, int ladders)
        {
            Kind = kind;
            Floors = floors;
            Engines = engines;
            Ladders = ladders;
        }

        public BuildingKind Kind { get; }
        public int Floors { get; }

        /// <summary>Engines that the station sends.</summary>
        public int Engines { get; }

        /// <summary>Ladder trucks that the station sends.</summary>
        public int Ladders { get; }
    }

    /// <summary>A kind of vehicle: model folder, length in metres, siren, and how many come to one fire.</summary>
    public sealed class VehicleType
    {
        public VehicleType(string id, double length, bool hasSiren, Func<FireCall, int> count)
        {
            Id = id;
            Length = length;
            HasSiren = hasSiren;
            Count = count;
        }

        /// <summary>Folder of the model. Never changes.</summary>
        public string Id { get; }

        /// <summary>Length in metres.</summary>
        public double Length { get; }

        /// <summary>True when the vehicle has a siren.</summary>
        public bool HasSiren { get; }

        /// <summary>Vehicles of this type for one fire.</summary>
        public Func<FireCall, int> Count { get; }
    }

    /// <summary>The only list of vehicles. No other file names a vehicle.</summary>
    public static class Vehicles
    {
        internal static readonly VehicleType Engine = new VehicleType("engine", 8.0, true, call => call.Engines);

        internal static readonly VehicleType Ladder = new VehicleType("ladder", 8.3, true,
            call => call.Ladders);

        /// <summary>All vehicle types, in the order of the list.</summary>
        public static readonly IReadOnlyList<VehicleType> All = new[] { Engine, Ladder };

        /// <summary>True for a ladder truck, false for an engine.</summary>
        public static bool IsLadder(VehicleType type) => type == Ladder;

        /// <summary>Vehicles for one fire, in the order of the list. A type appears once for each vehicle.</summary>
        public static IReadOnlyList<VehicleType> For(FireCall call)
        {
            var result = new List<VehicleType>();
            foreach (VehicleType type in All)
            {
                int count = type.Count(call);
                for (int i = 0; i < count; i++) result.Add(type);
            }
            return result;
        }
    }
}
