using CityAdvisor.src.Core.Domain;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Fleet
{
    /// <summary>
    /// The vehicle fleets the map can show. Open to more fleets: Tram, Train, Metro and Plane come later, each one
    /// more value here and one more agent type in <see cref="FleetKinds.FromAgentType"/>.
    /// </summary>
    public enum FleetKind
    {
        Bus,
        SchoolBus,
        Ambulance,
        Garbage,
        Police,
        // 1.8.0: fire trucks published by another mod (Fire Department). Kept last: the setting stores the number.
        Fire,
    }

    /// <summary>Helpers for <see cref="FleetKind"/>. Pure logic.</summary>
    public static class FleetKinds
    {
        // The game's agent types (TrafficManager.agentTypes, ServiceVehicleAgentType).
        public const int BusAgentType = 18;
        public const int SchoolBusAgentType = 19;
        public const int AmbulanceAgentType = 20;
        public const int GarbageAgentType = 21;
        public const int PoliceAgentType = 22;

        /// <summary>Every fleet, in the order of the options.</summary>
        public static readonly IReadOnlyList<FleetKind> All = new[]
        {
            FleetKind.Bus, FleetKind.Garbage, FleetKind.Ambulance, FleetKind.Police, FleetKind.Fire, FleetKind.SchoolBus,
        };

        /// <summary>The fleet of a game agent type. Null for every other agent (cars, walkers, unknown types).</summary>
        public static FleetKind? FromAgentType(int agentType)
        {
            switch (agentType)
            {
                case BusAgentType: return FleetKind.Bus;
                case SchoolBusAgentType: return FleetKind.SchoolBus;
                case AmbulanceAgentType: return FleetKind.Ambulance;
                case GarbageAgentType: return FleetKind.Garbage;
                case PoliceAgentType: return FleetKind.Police;
                default: return null;
            }
        }

        /// <summary>The panel category of a fleet: its colour and the filter that shows it.</summary>
        public static Category CategoryOf(FleetKind kind)
        {
            switch (kind)
            {
                case FleetKind.Bus: return Category.Transport;
                case FleetKind.SchoolBus: return Category.Education;
                case FleetKind.Ambulance: return Category.Health;
                case FleetKind.Garbage: return Category.Waste;
                case FleetKind.Fire: return Category.Security;
                default: return Category.Security;
            }
        }

        /// <summary>1.8.0: every fleet a category filter shows. Security: police and fire trucks.</summary>
        public static IReadOnlyList<FleetKind> AllForCategory(Category category)
        {
            if (category == Category.Security)
            {
                return new[] { FleetKind.Police, FleetKind.Fire };
            }

            FleetKind? kind = ForCategory(category);
            return kind.HasValue ? new[] { kind.Value } : new FleetKind[0];
        }

        /// <summary>The fleet a category filter shows. Null for categories without vehicles.</summary>
        public static FleetKind? ForCategory(Category category)
        {
            switch (category)
            {
                case Category.Transport: return FleetKind.Bus;
                case Category.Education: return FleetKind.SchoolBus;
                case Category.Health: return FleetKind.Ambulance;
                case Category.Waste: return FleetKind.Garbage;
                case Category.Security: return FleetKind.Police;
                default: return null;
            }
        }

        /// <summary>Lower-case name used inside localization keys, e.g. "garbage".</summary>
        public static string Key(this FleetKind kind)
        {
            switch (kind)
            {
                case FleetKind.SchoolBus: return "schoolBus";
                default: return kind.ToString().ToLowerInvariant();
            }
        }
    }
}
